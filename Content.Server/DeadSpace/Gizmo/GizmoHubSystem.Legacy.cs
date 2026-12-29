// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Server.Database;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

internal sealed class GizmoLegacyArchive
{
    private const int FileCount = 8;
    private const int SchemeCount = 16;
    private const int SourceLimit = FileCount * (6 * GizmoLayout.Limit + 512);
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };
    private sealed record StoredFile(string Name, string Source, bool Game);
    private readonly List<GizmoHubContent> _items = [];
    public bool Skipped { get; private set; }

    public static GizmoLegacyArchive Read(IWritableDirProvider data, NetUserId owner)
    {
        var archive = new GizmoLegacyArchive();
        archive.ReadFile(data, new ResPath($"/gizmo/files/{owner}.json"), SourceLimit, archive.ReadPrograms);
        archive.ReadFile(data, new ResPath($"/gizmo/schematics/{owner}.json"), GizmoBoardTemplate.MaxEncodedLength, archive.ReadSchemes);
        return archive;
    }

    private void ReadFile(IWritableDirProvider data, ResPath path, int limit, Action<JsonElement> load)
    {
        try
        {
            if (!data.Exists(path))
                return;
            using var reader = data.OpenText(path);
            using var document = GizmoJson.Read<JsonDocument>(reader, limit);
            if (document == null)
                Skipped = true;
            else
                load(document.RootElement);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or System.Text.DecoderFallbackException)
        {
            Skipped = true;
        }
    }

    private void ReadPrograms(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() > FileCount)
        {
            Skipped = true;
            return;
        }

        var names = new HashSet<string>();
        foreach (var item in data.EnumerateArray())
        {
            try
            {
                if (item.Deserialize<StoredFile>() is not { Name: { } name, Source: { } source } file ||
                    !GizmoOs.ValidName(name) || string.IsNullOrWhiteSpace(source) || source.Length > GizmoOs.FileLimit(source) ||
                    source.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n')) ||
                    file.Game && !GizmoTerminalSystem.ValidProject("game", source) || !names.Add(name))
                {
                    Skipped = true;
                    continue;
                }

                var kind = file.Game ? "game" : source.TrimStart().StartsWith("<screen", StringComparison.Ordinal) ? "ui" : "code";
                _items.Add(new GizmoHubContent { Name = name, Kind = kind, Text = source, Revision = 1 });
            }
            catch (JsonException)
            {
                Skipped = true;
            }
        }
    }

    private void ReadSchemes(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || data.EnumerateObject().Take(SchemeCount + 1).Count() > SchemeCount)
        {
            Skipped = true;
            return;
        }

        var names = new HashSet<string>();
        foreach (var entry in data.EnumerateObject())
        {
            try
            {
                if (!GizmoBoardTemplate.ValidName(entry.Name) || !GizmoLayout.PlainText(entry.Name) ||
                    entry.Value.Deserialize<GizmoBoardLayout>(Options) is not { } layout || !names.Add(entry.Name))
                {
                    Skipped = true;
                    continue;
                }
                _items.Add(new GizmoHubContent { Name = entry.Name, Kind = "scheme", Layout = layout, Revision = 1 });
            }
            catch (JsonException)
            {
                Skipped = true;
            }
        }
    }

    public GizmoHubContent Prepare(IPrototypeManager proto)
    {
        if (_items.RemoveAll(item => item.Kind == "scheme" && !GizmoHubSystem.Design(item.Layout, proto)) > 0)
            Skipped = true;
        return new GizmoHubContent { Name = Loc.GetString("gizmo-hub-archive"), Changes = _items };
    }
}
