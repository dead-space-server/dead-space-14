// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Maps;
using Content.Shared.CCVar;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.Maps;
using Content.Shared.Pinpointer;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoHubSystem
{
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IComponentFactory _factory = default!;

    internal sealed record Marker(string Prototype, string Label, float X, float Y, int Parent);
    private sealed record Station(string Id, string Name, GizmoStationPoint[] Points);
    private Station[]? _stations;
    private bool _started;

    public override void Update(float frameTime)
    {
        if (_started)
            return;
        _started = true;
        IndexStations(_stop.Token);
    }

    private GizmoHubResult Stations(GizmoHubRequest request)
    {
        if (_stations == null)
            return new("stations", "indexing");
        if (request.Page >= _stations.Length)
            return new("stations", "no-stations");
        var entry = _stations[request.Page];
        return new("stations")
        {
            Station = entry.Name, Map = entry.Id, Points = entry.Points,
            Stations = _stations.Select(m => m.Name).ToArray(),
        };
    }

    private async void IndexStations(CancellationToken cancel)
    {
        var stations = new List<Station>();
        try
        {
            if (!_proto.TryIndex<GameMapPoolPrototype>(_cfg.GetCVar(CCVars.GameMapPool), out var pool))
                return;
            foreach (var id in pool.Maps.Order(StringComparer.Ordinal).Take(128).ToArray())
            {
                if (cancel.IsCancellationRequested)
                    return;
                try
                {
                    if (!_proto.TryIndex<GameMapPrototype>(id, out var map) ||
                        !_resources.TryContentFileRead(map.MapPath, out var stream))
                        continue;
                    Marker[] markers;
                    using (stream)
                    {
                        using var copy = stream.CanSeek ? null : await Task.Run(() => CopyMap(stream, cancel), cancel);
                        cancel.ThrowIfCancellationRequested();
                        var data = stream.CanSeek ? stream : copy;
                        if (data == null || data.Length is <= 0 or > MapLimit)
                            continue;
                        var digest = await Task.Run(() => "1/" + Convert.ToHexString(SHA256.HashData(data)), cancel);
                        cancel.ThrowIfCancellationRequested();
                        var cached = await _db.GizmoMapAsync(id, digest);
                        cancel.ThrowIfCancellationRequested();
                        if (cached != null)
                            markers = JsonSerializer.Deserialize<Marker[]>(cached) ?? [];
                        else
                        {
                            data.Position = 0;
                            markers = await Task.Run(() => ReadMarkers(data, cancel), cancel);
                            cancel.ThrowIfCancellationRequested();
                            await _db.GizmoMapAsync(id, digest, JsonSerializer.Serialize(markers));
                            cancel.ThrowIfCancellationRequested();
                        }
                    }
                    var points = Labels(markers);
                    if (points.Length > 0)
                        stations.Add(new(id, map.MapName, points));
                    else
                        Log.Warning($"GizmoHUB: no public beacons on {id}");
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    Log.Warning($"GizmoHUB map {id}: {e.GetType().Name}");
                }
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            Log.Error($"GizmoHUB map index: {e.GetType().Name}");
        }
        finally
        {
            _stations = stations.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    private const int MapLimit = 32 * 1024 * 1024;

    private static Stream? CopyMap(Stream stream, CancellationToken cancel)
    {
        var buffer = new MemoryStream();
        var block = new byte[65536];
        try
        {
            int read;
            while ((read = stream.Read(block)) > 0)
            {
                cancel.ThrowIfCancellationRequested();
                if (buffer.Length + read > MapLimit)
                {
                    buffer.Dispose();
                    return null;
                }
                buffer.Write(block, 0, read);
            }
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    internal GizmoStationPoint[] Labels(Marker[] markers)
    {
        var output = new List<GizmoStationPoint>();
        foreach (var point in markers.Take(256))
        {
            if (!_proto.TryIndex<EntityPrototype>(point.Prototype, out var proto) ||
                !proto.TryComp<NavMapBeaconComponent>(out var beacon, _factory) || !beacon.Enabled)
                continue;
            var text = point.Label.Length > 0 ? point.Label : beacon.Text ??
                (beacon.DefaultText is { } loc ? Loc.GetString(loc) : "");
            if (text.Length is 0 or > 72 || text.Any(char.IsControl) || text.Contains('[') || text.Contains(']'))
                continue;
            output.Add(new(text, point.X, point.Y));
        }
        return output.Distinct().OrderBy(p => p.Label).ThenBy(p => p.X).ThenBy(p => p.Y).ToArray();
    }

    internal static Marker[] ReadMarkers(Stream stream, CancellationToken cancel = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        var candidates = new List<Marker>();
        var stations = new HashSet<int>();
        var prototype = "";
        var station = false;
        var entity = 0;
        var parent = 0;
        var label = "";
        var pos = "";
        var enabled = true;
        var component = "";
        var lineNumber = 0;
        void Finish()
        {
            if (entity <= 0)
                return;
            if (station)
                stations.Add(entity);
            if (!enabled || parent <= 0 || !prototype.StartsWith("DefaultStationBeacon", StringComparison.Ordinal) ||
                label.Length > 72 || candidates.Count >= 512)
                return;
            var split = pos.IndexOf(',');
            if (split <= 0 || !float.TryParse(pos.AsSpan(0, split), CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(pos.AsSpan(split + 1), CultureInfo.InvariantCulture, out var y) ||
                !float.IsFinite(x) || !float.IsFinite(y) || Math.Abs(x) > 8192 || Math.Abs(y) > 8192)
                return;
            candidates.Add(new(prototype, label, x, y, parent));
        }
        while (reader.ReadLine() is { } line)
        {
            if (++lineNumber % 1024 == 0)
                cancel.ThrowIfCancellationRequested();
            if (line.StartsWith("- proto:", StringComparison.Ordinal))
            {
                Finish();
                entity = 0;
                prototype = line[8..].Trim();
            }
            else if (line.StartsWith("  - uid: ", StringComparison.Ordinal))
            {
                Finish();
                int.TryParse(line.AsSpan(9), out entity);
                station = false;
                parent = 0;
                enabled = true;
                label = pos = component = "";
            }
            else if (line.StartsWith("    - type: ", StringComparison.Ordinal))
            {
                component = line[12..];
                station |= component == "BecomesStation";
            }
            else if (component == "Transform")
            {
                if (line.StartsWith("      parent: ", StringComparison.Ordinal))
                    int.TryParse(line.AsSpan(14), out parent);
                else if (line.StartsWith("      pos: ", StringComparison.Ordinal))
                    pos = line[11..].Trim('"', '\'');
                else if (line == "      anchored: false")
                    enabled = false;
            }
            else if (component == "NavMapBeacon")
            {
                if (line.StartsWith("      text: ", StringComparison.Ordinal))
                    label = line[12..].Trim('"', '\'');
                else if (line == "      enabled: false")
                    enabled = false;
            }
        }
        Finish();
        return candidates.Where(p => stations.Contains(p.Parent)).GroupBy(p => p.Parent)
            .OrderByDescending(group => group.Count()).FirstOrDefault()?.Take(256).ToArray() ?? [];
    }
}
