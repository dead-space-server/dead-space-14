// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.DeadSpace.FrameProbe;
using Content.Shared.Verbs;
using Robust.Server.Player;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Server.DeadSpace.FrameProbe;

/// <summary>
/// Requests a viewport frame from a client for staff with <see cref="AdminFlags.Ban"/> or
/// <see cref="AdminFlags.Moderator"/>, validates it, stores it and forwards it.
/// </summary>
public sealed partial class FrameProbeServerSystem : EntitySystem
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private const float MinDelay = 0.2f;
    private const float MaxDelay = 2f;

    private TimeSpan _nextPart;

    private static readonly ResPath Folder = new("/frame_probes");

    /// <summary>Stored frames older than this are deleted.</summary>
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(14);

    private const string FileDateFormat = "yyyy-MM-dd_HH-mm-ss";

    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IRobustRandom _random = default!;

    private sealed class Pending
    {
        public required ICommonSession Admin;
        public required ICommonSession Target;
        public required TimeSpan Expires;
        public byte[]?[]? Parts;
        public int Received;
        public int Bytes;
    }

    private readonly Dictionary<int, Pending> _pending = new();
    private readonly List<int> _expired = new();
    private readonly Dictionary<NetUserId, TimeSpan> _nextAllowed = new();
    private readonly Queue<(ICommonSession Admin, FrameProbePartEvent Part)> _outgoing = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<FrameProbePartEvent>(OnPart);
        SubscribeLocalEvent<GetVerbsEvent<Verb>>(OnGetVerbs);
        _players.PlayerStatusChanged += OnPlayerStatusChanged;
        DeleteOld();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    public bool CanProbe(ICommonSession session)
    {
        return _admins.GetAdminData(session) is { } data &&
               (data.HasFlag(AdminFlags.Ban) || data.HasFlag(AdminFlags.Moderator));
    }

    /// <summary>
    /// Asks the target's client for a frame on behalf of the admin. Returns a reason when it cannot.
    /// </summary>
    public bool TryRequest(ICommonSession admin, ICommonSession target, out string error)
    {
        error = string.Empty;
        var now = _timing.RealTime;

        if (!CanProbe(admin))
        {
            error = "Нужен флаг Ban или Moderator.";
            return false;
        }

        if (target.Status != SessionStatus.InGame)
        {
            error = $"Игрок {target.Name} сейчас не в игре.";
            return false;
        }

        if (_nextAllowed.TryGetValue(admin.UserId, out var next) && now < next)
        {
            error = $"Подождите {(int) Math.Ceiling((next - now).TotalSeconds)} с перед следующим замером.";
            return false;
        }

        foreach (var pending in _pending.Values)
        {
            if (pending.Target == target)
            {
                error = $"Замер кадра игрока {target.Name} уже выполняется.";
                return false;
            }
        }

        int token;
        do
        {
            token = _random.Next(1, int.MaxValue);
        } while (_pending.ContainsKey(token));

        _pending[token] = new Pending { Admin = admin, Target = target, Expires = now + Timeout };
        _nextAllowed[admin.UserId] = now + Cooldown;

        RaiseNetworkEvent(new FrameProbeRequestEvent(token, _random.NextFloat(MinDelay, MaxDelay)), target);
        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium, $"{admin.Name} requested a frame probe of {target.Name}");
        return true;
    }

    private void OnGetVerbs(GetVerbsEvent<Verb> args)
    {
        if (!TryComp<ActorComponent>(args.User, out var userActor) ||
            !TryComp<ActorComponent>(args.Target, out var targetActor) ||
            !CanProbe(userActor.PlayerSession))
            return;

        var admin = userActor.PlayerSession;
        var target = targetActor.PlayerSession;
        args.Verbs.Add(new Verb
        {
            Text = "Замер кадра",
            Category = VerbCategory.Admin,
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/examine.svg.192dpi.png")),
            Impact = LogImpact.Medium,
            Act = () => _chat.DispatchServerMessage(admin, TryRequest(admin, target, out var error)
                ? $"Замер кадра игрока {target.Name} запрошен."
                : error),
        });
    }

    private void OnPart(FrameProbePartEvent ev, EntitySessionEventArgs args)
    {
        // Everything here comes from a client and is checked again; a part nobody asked for is dropped.
        if (!_pending.TryGetValue(ev.Token, out var pending) || pending.Target != args.SenderSession)
            return;

        if (ev.Count == 0)
        {
            Fail(ev.Token, pending, FailReason.Failed);
            return;
        }

        if (ev.Count < 0 || ev.Count > FrameProbeLimits.MaxParts ||
            ev.Index < 0 || ev.Index >= ev.Count ||
            ev.Data.Length == 0 || ev.Data.Length > FrameProbeLimits.PartSize ||
            pending.Parts != null && pending.Parts.Length != ev.Count)
        {
            Fail(ev.Token, pending, FailReason.BadData);
            return;
        }

        pending.Parts ??= new byte[ev.Count][];
        if (pending.Parts[ev.Index] != null)
            return;

        pending.Bytes += ev.Data.Length;
        if (pending.Bytes > FrameProbeLimits.MaxBytes)
        {
            Fail(ev.Token, pending, FailReason.BadData);
            return;
        }

        pending.Parts[ev.Index] = ev.Data;
        if (++pending.Received < ev.Count)
            return;

        _pending.Remove(ev.Token);
        Complete(pending);
    }

    private void Complete(Pending pending)
    {
        var data = new byte[pending.Bytes];
        var offset = 0;
        foreach (var part in pending.Parts!)
        {
            part!.CopyTo(data, offset);
            offset += part.Length;
        }

        // Only the header is read here: a picture that claims to be huge is thrown away before anything decodes it.
        ImageInfo info;
        try
        {
            info = Image.Identify(data);
        }
        catch (Exception)
        {
            Report(pending.Admin, $"Клиент {pending.Target.Name} прислал некорректный снимок.");
            return;
        }

        if (data.Length < 3 || data[0] != 0xFF || data[1] != 0xD8 || data[2] != 0xFF ||
            info.Width <= 0 || info.Height <= 0 ||
            info.Width > FrameProbeLimits.MaxSide || info.Height > FrameProbeLimits.MaxSide)
        {
            Report(pending.Admin, $"Клиент {pending.Target.Name} прислал некорректный снимок.");
            return;
        }

        // The client's bytes are never stored or passed on as they are: the picture is decoded to pixels and encoded
        // afresh, so anything else smuggled into the file (trailing data, metadata, another format) is dropped.
        try
        {
            if (Image.DetectFormat(data) is not JpegFormat)
                throw new InvalidDataException("Not a JPEG.");

            using var image = Image.Load<Rgb24>(data);
            if (image.Width != info.Width || image.Height != info.Height)
                throw new InvalidDataException("Size differs from the header.");

            image.Metadata.ExifProfile = null;
            image.Metadata.IccProfile = null;
            image.Metadata.XmpProfile = null;
            using var clean = new MemoryStream();
            image.SaveAsJpeg(clean);
            data = clean.ToArray();
        }
        catch (Exception)
        {
            Report(pending.Admin, $"Клиент {pending.Target.Name} прислал некорректный снимок.");
            return;
        }

        var file = Save(pending, data);
        var saved = file != null ? $", saved as {file}" : string.Empty;
        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium,
            $"{pending.Admin.Name} received a frame probe of {pending.Target.Name} ({info.Width}x{info.Height}, {data.Length} bytes){saved}");

        if (pending.Admin.Status != SessionStatus.InGame)
            return;

        var count = (data.Length + FrameProbeLimits.PartSize - 1) / FrameProbeLimits.PartSize;
        var token = _random.Next(1, int.MaxValue);
        var title = $"Кадр: {pending.Target.Name} ({DateTime.Now:HH:mm:ss})";
        RaiseNetworkEvent(new FrameProbeHeaderEvent(token, count, title), pending.Admin);
        for (var i = 0; i < count; i++)
        {
            var start = i * FrameProbeLimits.PartSize;
            var part = data.AsSpan(start, Math.Min(FrameProbeLimits.PartSize, data.Length - start)).ToArray();
            _outgoing.Enqueue((pending.Admin, new FrameProbePartEvent(token, i, count, part)));
        }
    }

    private string? Save(Pending pending, byte[] data)
    {
        try
        {
            _resources.UserData.CreateDir(Folder);
            var name = $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{pending.Target.Name}_by_{pending.Admin.Name}.jpg";
            var path = Folder / name;
            using (var stream = _resources.UserData.Open(path, FileMode.Create))
            {
                stream.Write(data);
            }

            DeleteOld();
            return path.ToString();
        }
        catch (Exception e)
        {
            Log.Error($"Could not save a frame probe: {e}");
            return null;
        }
    }

    /// <summary>
    /// Deletes stored frames older than <see cref="KeepFor"/>, going by the date their name starts with.
    /// </summary>
    private void DeleteOld()
    {
        try
        {
            if (!_resources.UserData.Exists(Folder))
                return;

            var cutoff = DateTime.Now - KeepFor;
            foreach (var name in _resources.UserData.DirectoryEntries(Folder).ToList())
            {
                if (name.Length < FileDateFormat.Length ||
                    !DateTime.TryParseExact(name[..FileDateFormat.Length], FileDateFormat,
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None,
                        out var taken) ||
                    taken >= cutoff)
                    continue;

                _resources.UserData.Delete(Folder / name);
            }
        }
        catch (Exception e)
        {
            Log.Error($"Could not clean up old frame probes: {e}");
        }
    }

    private void Fail(int token, Pending pending, FailReason reason)
    {
        _pending.Remove(token);
        var player = pending.Target.Name;
        Report(pending.Admin, reason switch
        {
            FailReason.Failed => $"Клиент {player} не смог снять кадр.",
            FailReason.Timeout => $"Клиент {player} не ответил.",
            _ => $"Клиент {player} прислал некорректный снимок.",
        });
    }

    private enum FailReason
    {
        Failed,
        Timeout,
        BadData,
    }

    private void Report(ICommonSession admin, string message)
    {
        if (admin.Status == SessionStatus.InGame)
            _chat.DispatchServerMessage(admin, message);
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Disconnected)
            return;

        _expired.Clear();
        foreach (var (token, pending) in _pending)
        {
            if (pending.Target == args.Session || pending.Admin == args.Session)
                _expired.Add(token);
        }

        foreach (var token in _expired)
        {
            var pending = _pending[token];
            _pending.Remove(token);
            if (pending.Target == args.Session && pending.Admin != args.Session)
                Report(pending.Admin, $"Игрок {pending.Target.Name} отключился, замер кадра отменён.");
        }

        // Parts still queued for an admin who left would only be dropped one by one; drop them now.
        if (_outgoing.Count > 0)
        {
            var kept = _outgoing.Where(item => item.Admin != args.Session).ToList();
            _outgoing.Clear();
            foreach (var item in kept)
            {
                _outgoing.Enqueue(item);
            }
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pending.Count > 0)
        {
            var now = _timing.RealTime;
            _expired.Clear();
            foreach (var (token, pending) in _pending)
            {
                if (now >= pending.Expires)
                    _expired.Add(token);
            }

            foreach (var token in _expired)
            {
                Fail(token, _pending[token], FailReason.Timeout);
            }
        }

        // One part at a time, so a picture does not choke the admin's connection.
        if (_outgoing.Count > 0 && _timing.RealTime >= _nextPart && _outgoing.TryDequeue(out var item))
        {
            if (item.Admin.Status == SessionStatus.InGame)
                RaiseNetworkEvent(item.Part, item.Admin);

            _nextPart = _timing.RealTime + TimeSpan.FromSeconds(FrameProbeLimits.PartInterval);
        }
    }
}
