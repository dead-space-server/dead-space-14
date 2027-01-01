// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text.Json;
using Content.Server.CartridgeLoader;
using Content.Server.EUI;
using Content.Server.Popups;
using Content.Shared.CartridgeLoader;
using Content.Shared.DeadSpace.PdaArcade;
using Content.Shared.Ghost;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.PdaArcade;

public sealed partial class PdaArcadeSystem : EntitySystem
{
    private const int MaxPerGame = 20;
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);
    private static readonly ResPath ScoresPath = new("/pda_arcade_scores.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { IncludeFields = true };

    [Dependency] private CartridgeLoaderSystem _loader = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly List<StoredScore> _scores = new();
    private PdaArcadeEntry[] _leaderboard = [];
    private bool _scoresChanged;
    private TimeSpan? _saveAt;
    private readonly List<Match> _matches = new();
    private readonly List<Invite> _invites = new();
    private int _nextInvite = 1;
    private int _nextMatch = 1;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PdaArcadeCartridgeComponent, CartridgeMessageEvent>(OnMessage);
        SubscribeLocalEvent<PdaArcadeCartridgeComponent, CartridgeUiReadyEvent>(OnReady);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMob);
        Load();
        RebuildLeaderboard();
    }

    public override void Shutdown()
    {
        if (_scoresChanged || _saveAt != null)
            Save();

        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        for (var i = _matches.Count - 1; i >= 0; i--)
        {
            var match = _matches[i];
            if (match.Over)
                continue;

            if (match.Game != PdaArcadeGame.Pong)
                continue;

            var over = false;
            var hostScore = 0;
            var guestScore = 0;
            PdaTablePlay.Step(match.Game, ref match.Board, match.HostHeld, match.GuestHeld, frameTime, Tune(match.Game), out over, out hostScore, out guestScore);
            if (over)
                Finish(match, hostScore, guestScore);
            else
                Show(match);
        }

        if (_scoresChanged)
        {
            _scoresChanged = false;
            _saveAt ??= _timing.RealTime + SaveInterval;
            RebuildLeaderboard();
            RefreshOpen();
        }

        if (_saveAt is { } due && _timing.RealTime >= due)
            Save();
    }

    private void OnReady(Entity<PdaArcadeCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        Push(args.Loader, Wearer(args.Loader));
    }

    private void OnMessage(Entity<PdaArcadeCartridgeComponent> ent, ref CartridgeMessageEvent args)
    {
        switch (args)
        {
            case PdaArcadeScoreMessage score:
                if (!string.IsNullOrEmpty(score.Game) &&
                    _prototypes.TryIndex<PdaArcadeGamePrototype>(score.Game, out var game) &&
                    !game.Together)
                    Record(game.ID, args.Actor, score.Score);
                break;
            case PdaArcadeNearbyMessage:
                Push(GetEntity(args.LoaderUid), args.Actor);
                break;
            case PdaArcadeInviteMessage invite:
                Offer(args.Actor, invite);
                break;
            case PdaArcadeMoveMessage move:
                Play(args.Actor, move.Move);
                break;
            case PdaArcadeLeaveMessage:
                Leave(args.Actor);
                break;
            case PdaArcadeAgainMessage:
                Again(args.Actor);
                break;
        }
    }

    private void OnMob(MobStateChangedEvent ev)
    {
        if (ev.NewMobState != MobState.Dead && ev.NewMobState != MobState.Critical)
            return;

        for (var i = _matches.Count - 1; i >= 0; i--)
        {
            var match = _matches[i];
            if (match.Over || (match.Host != ev.Target && match.Guest != ev.Target))
                continue;

        match.Over = true;
        Drop(match);
        _popup.PopupEntity(Loc.GetString("pda-arcade-interrupted"), ev.Target, PopupType.Medium);
        }
    }

    private void Offer(EntityUid actor, PdaArcadeInviteMessage invite)
    {
        if (!PdaArcadeGame.Together.Contains(invite.Game))
            return;

        if (!TryGetEntity(invite.Target, out var maybe) || maybe == null || maybe == actor)
            return;

        var target = maybe.Value;
        if (!Living(target) || !Near(actor, target) || !TryComp(target, out ActorComponent? guestActor))
            return;

        if (Pending(actor) || Pending(target))
            return;

        if (Busy(actor) || Busy(target))
        {
            _popup.PopupEntity(Loc.GetString("pda-arcade-busy"), actor, actor);
            return;
        }

        var id = _nextInvite++;
        var offer = new Invite(id, invite.Game, actor, target);
        _invites.Add(offer);
        var eui = new PdaInviteEui(this, id, Loc.GetString("pda-arcade-invite-text", ("name", MetaName(actor)), ("game", Loc.GetString("pda-arcade-game-" + invite.Game))));
        offer.Eui = eui;
        _eui.OpenEui(eui, guestActor.PlayerSession);
        _popup.PopupEntity(Loc.GetString("pda-arcade-invited", ("name", MetaName(target))), actor, actor);
    }

    public void AnswerInvite(int id, bool accept)
    {
        Invite? found = null;
        foreach (var invite in _invites)
        {
            if (invite.Id == id)
                found = invite;
        }

        if (found == null)
            return;

        _invites.Remove(found);
        if (!accept || !CanHost(found.Host) || !Living(found.Guest) || !CloseEnough(found.Host, found.Guest))
        {
            _popup.PopupEntity(Loc.GetString("pda-arcade-declined"), found.Host, found.Host);
            return;
        }

        var match = new Match(_nextMatch++, found.Game, found.Host, found.Guest, PdaTablePlay.Fresh(found.Game, Tune(found.Game)));
        _matches.Add(match);
        Show(match);
    }

    public void Play(EntityUid actor, string move)
    {
        var match = Find(actor);
        if (match == null)
            return;

        var host = match.Host == actor;
        if ((match.Game == PdaArcadeGame.Chess || match.Game == PdaArcadeGame.Checks) && !match.SidesReady)
        {
            RollSide(match, host);
            return;
        }

        var side = host;
        if (match.Game == PdaArcadeGame.Chess || match.Game == PdaArcadeGame.Checks)
            side = host == match.HostWhite;

        Move(match, side, move);
    }

    private void RollSide(Match match, bool host)
    {
        if (host)
        {
            if (match.HostDie != 0)
                return;

            match.HostDie = Random.Shared.Next(1, 7);
        }
        else
        {
            if (match.GuestDie != 0)
                return;

            match.GuestDie = Random.Shared.Next(1, 7);
        }

        if (match.HostDie == 0 || match.GuestDie == 0)
        {
            Show(match);
            return;
        }

        if (match.HostDie == match.GuestDie)
        {
            match.HostDie = 0;
            match.GuestDie = 0;
            Show(match);
            return;
        }

        match.HostWhite = match.HostDie > match.GuestDie;
        match.SidesReady = true;
        Show(match);
    }

    private IReadOnlyDictionary<string, float> Tune(string game)
    {
        return _prototypes.TryIndex<PdaArcadeGamePrototype>(game, out var proto) ? proto.Numbers : new Dictionary<string, float>();
    }

    public void Again(EntityUid actor)
    {
        var match = Find(actor);
        if (match == null || !match.Over)
            return;

        match.Board = PdaTablePlay.Fresh(match.Game, Tune(match.Game));
        match.Over = false;
        match.SidesReady = false;
        match.HostWhite = true;
        match.HostDie = 0;
        match.GuestDie = 0;
        match.HostHeld = 0;
        match.GuestHeld = 0;
        Show(match);
    }

    public void Leave(EntityUid actor)
    {
        var match = Find(actor);
        if (match == null)
            return;

        match.Over = true;
        Drop(match);
    }

    public void Move(Match match, bool host, string move)
    {
        if (match.Over)
            return;

        if (match.Game == PdaArcadeGame.Pong)
        {
            var held = move == "up" ? 1 : move == "down" ? -1 : 0;
            if (host)
                match.HostHeld = held;
            else
                match.GuestHeld = held;

            return;
        }

        var board = match.Board;
        if (!PdaTablePlay.TryMove(match.Game, ref board, host, move, out _, out var over, out var score))
        {
            Show(match);
            return;
        }

        match.Board = board;
        if (over)
            Finish(match, host ? score : 0, host ? 0 : score);
        else
            Show(match);
    }

    private void Finish(Match match, int hostScore, int guestScore)
    {
        match.Over = true;
        if (hostScore > 0)
            Record(match.Game, match.Host, hostScore);

        if (guestScore > 0)
            Record(match.Game, match.Guest, guestScore);

        string? winner = null;
        if (hostScore > guestScore)
            winner = MetaName(match.Host);
        else if (guestScore > hostScore)
            winner = MetaName(match.Guest);

        if (winner != null)
        {
            var text = Loc.GetString("pda-arcade-victor", ("name", winner));
            Announce(match.Host, text);
            Announce(match.Guest, text);
        }

        Show(match);
    }

    private void Announce(EntityUid player, string text)
    {
        if (!player.IsValid())
            return;

        _popup.PopupEntity(text, Pda(player) ?? player, player, PopupType.Large);
    }

    private EntityUid? Pda(EntityUid player)
    {
        if (!TryComp(player, out ContainerManagerComponent? manager))
            return null;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var item in container.ContainedEntities)
            {
                if (_loader.HasProgram<PdaArcadeCartridgeComponent>(item))
                    return item;
            }
        }

        return null;
    }

    private void Show(Match match)
    {
        PushPlayer(match.Host);
        PushPlayer(match.Guest);
    }

    private void Drop(Match match)
    {
        _matches.Remove(match);
        PushPlayer(match.Host);
        PushPlayer(match.Guest);
    }

    private void PushPlayer(EntityUid player)
    {
        if (!TryComp(player, out ContainerManagerComponent? manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var item in container.ContainedEntities)
            {
                if (TryComp(item, out CartridgeLoaderComponent? loader) && IsArcadeOpen(item, loader))
                    Push(item, player);
            }
        }
    }

    private EntityUid? Wearer(EntityUid item)
    {
        var current = item;
        for (var i = 0; i < 6; i++)
        {
            if (!TryComp(current, out TransformComponent? xform) || !xform.ParentUid.IsValid())
                return null;

            current = xform.ParentUid;
            if (HasComp<ActorComponent>(current))
                return current;
        }

        return null;
    }

    private Match? Find(EntityUid actor)
    {
        foreach (var match in _matches)
        {
            if (match.Host == actor || match.Guest == actor)
                return match;
        }

        return null;
    }

    private void Record(string game, EntityUid actor, int score)
    {
        if (score <= 0 || score > 1000000 || string.IsNullOrEmpty(game))
            return;

        var user = UserKey(actor);
        var name = MetaName(actor);
        if (string.IsNullOrWhiteSpace(name))
            name = "—";

        var count = 0;
        StoredScore? lowest = null;
        foreach (var entry in _scores)
        {
            if (entry.Game != game)
                continue;

            if (!SamePlayer(entry, user, name))
            {
                count++;
                if (lowest == null || entry.Score <= lowest.Score)
                    lowest = entry;
                continue;
            }

            if (!InRound(actor) || score <= entry.Score)
                return;

            entry.Score = score;
            entry.Name = name;
            if (entry.User == "")
                entry.User = user;

            _scoresChanged = true;
            return;
        }

        if (count >= MaxPerGame && lowest != null)
        {
            if (score <= lowest.Score)
                return;

            _scores.Remove(lowest);
        }

        _scores.Add(new StoredScore { Game = game, Name = name, Score = score, User = user });
        _scoresChanged = true;
    }

    private static bool SamePlayer(StoredScore entry, string user, string name)
    {
        if (entry.User != "" && entry.User == user)
            return true;

        return entry.User == "" && entry.Name == name;
    }

    private void Load()
    {
        if (!_resources.UserData.Exists(ScoresPath))
            return;

        try
        {
            using var reader = _resources.UserData.OpenText(ScoresPath);
            var text = reader.ReadToEnd();
            var loaded = JsonSerializer.Deserialize<List<StoredScore>>(text, JsonOpts);
            if (loaded == null)
                return;

            foreach (var group in loaded.GroupBy(entry => entry.Game))
                _scores.AddRange(group.OrderByDescending(entry => entry.Score).Take(MaxPerGame));
        }
        catch (Exception e)
        {
            _scores.Clear();
            Log.Error($"Failed to load PDA arcade scores: {e}");
        }
    }

    private void Save()
    {
        try
        {
            _resources.UserData.WriteAllText(ScoresPath, JsonSerializer.Serialize(_scores, JsonOpts));
            _saveAt = null;
        }
        catch (Exception e)
        {
            _saveAt = _timing.RealTime + RetryInterval;
            Log.Error($"Failed to save PDA arcade scores: {e}");
        }
    }

    private void RebuildLeaderboard()
    {
        _leaderboard = _scores
            .OrderByDescending(entry => entry.Score)
            .Select(entry => new PdaArcadeEntry(entry.Game, entry.Name, entry.Score))
            .ToArray();
    }

    private bool IsArcadeOpen(EntityUid uid, CartridgeLoaderComponent loader)
    {
        return loader.ActiveProgram is { } program &&
            HasComp<PdaArcadeCartridgeComponent>(program) &&
            _ui.IsUiOpen(uid, loader.UiKey);
    }

    private void RefreshOpen()
    {
        var query = EntityQueryEnumerator<CartridgeLoaderComponent>();
        while (query.MoveNext(out var uid, out var loader))
        {
            if (IsArcadeOpen(uid, loader))
                Push(uid, Wearer(uid), scoresOnly: true);
        }
    }

    private void Push(EntityUid loader, EntityUid? actor, bool scoresOnly = false)
    {
        var state = new PdaArcadeUiState();
        if (actor is { } player && Find(player) is { } match)
        {
            if (scoresOnly)
                return;

            FillMatch(state, match, player == match.Host);
        }
        else
        {
            state.Entries = _leaderboard;
            if (actor != null)
                state.Nearby = Nearby(actor.Value);
        }

        _loader.UpdateCartridgeUiState(loader, state);
    }

    private static void FillMatch(PdaArcadeUiState state, Match match, bool host)
    {
        state.InMatch = true;
        state.MatchGame = match.Game;
        state.MatchBoard = PdaTablePlay.View(match.Game, match.Board, host);
        state.MatchYours = Turn(match, host);
        state.MatchOver = match.Over;
        state.Rolling = (match.Game == PdaArcadeGame.Chess || match.Game == PdaArcadeGame.Checks) && !match.SidesReady;
        state.MineBottom = (match.Game == PdaArcadeGame.Chess || match.Game == PdaArcadeGame.Checks) && match.SidesReady && host != match.HostWhite;
        state.YourDie = host ? match.HostDie : match.GuestDie;
        state.TheirDie = host ? match.GuestDie : match.HostDie;
    }

    private static bool Turn(Match match, bool host)
    {
        var board = match.Board;
        if (match.Game == PdaArcadeGame.Cross)
        {
            var xs = 0;
            var os = 0;
            foreach (var ch in board)
            {
                if (ch == 'x')
                    xs++;
                else if (ch == 'o')
                    os++;
            }

            return host ? xs == os : xs == os + 1;
        }

        if (match.Game == PdaArcadeGame.Ships && match.Board.Length > 0)
        {
            var phase = match.Board[0];
            if (phase is 'H' or 'G')
                return host ? phase == 'H' : phase == 'G';

            return host ? phase == 'h' : phase == 'g';
        }

        if ((match.Game == PdaArcadeGame.Chess || match.Game == PdaArcadeGame.Checks) && match.Board.Length > 0)
        {
            if (!match.SidesReady)
                return host ? match.HostDie == 0 : match.GuestDie == 0;

            var white = host == match.HostWhite;
            return white ? match.Board[^1] == 'w' : match.Board[^1] == 'b';
        }

        return match.Game == PdaArcadeGame.Pong;
    }

    private PdaArcadePerson[] Nearby(EntityUid actor)
    {
        var list = new List<PdaArcadePerson>();
        var query = EntityQueryEnumerator<ActorComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out _, out _))
        {
            if (uid == actor || !Living(uid) || !Near(actor, uid))
                continue;

            list.Add(new PdaArcadePerson(GetNetEntity(uid), MetaName(uid)));
            if (list.Count >= 8)
                break;
        }

        return list.ToArray();
    }

    private bool Near(EntityUid a, EntityUid b)
    {
        if (!TryComp(a, out TransformComponent? from) || !TryComp(b, out TransformComponent? to))
            return false;

        return from.Coordinates.TryDistance(EntityManager, to.Coordinates, out var distance) && distance <= 3f;
    }

    private bool CloseEnough(EntityUid host, EntityUid guest)
    {
        if (Aghost(host))
            return Transform(host).MapID == Transform(guest).MapID;

        return Near(host, guest);
    }

    private bool Alive(EntityUid uid)
    {
        return TryComp(uid, out MobStateComponent? state) && state.CurrentState == MobState.Alive;
    }

    private bool Aghost(EntityUid uid)
    {
        return TryComp<GhostComponent>(uid, out var ghost) && ghost.CanGhostInteract;
    }

    private bool Living(EntityUid uid)
    {
        return Alive(uid) && !HasComp<GhostComponent>(uid);
    }

    private bool CanHost(EntityUid uid)
    {
        return Aghost(uid) || Living(uid);
    }

    private bool Busy(EntityUid uid)
    {
        foreach (var match in _matches)
        {
            if (!match.Over && (match.Host == uid || match.Guest == uid))
                return true;
        }

        return false;
    }

    private bool Pending(EntityUid uid)
    {
        foreach (var invite in _invites)
        {
            if (invite.Host == uid || invite.Guest == uid)
                return true;
        }

        return false;
    }

    private bool InRound(EntityUid uid)
    {
        return Alive(uid) && !HasComp<GhostComponent>(uid);
    }

    private string UserKey(EntityUid uid)
    {
        if (TryComp(uid, out ActorComponent? actor))
            return actor.PlayerSession.UserId.ToString();

        var name = MetaName(uid);
        return string.IsNullOrWhiteSpace(name) ? "—" : name;
    }

    private string MetaName(EntityUid uid)
    {
        return MetaData(uid).EntityName;
    }

    public sealed partial class Match
    {
        public int Id;
        public string Game;
        public EntityUid Host;
        public EntityUid Guest;
        public string Board;
        public bool HostWhite = true;
        public bool SidesReady;
        public int HostDie;
        public int GuestDie;
        public bool Over;
        public int HostHeld;
        public int GuestHeld;

        public Match(int id, string game, EntityUid host, EntityUid guest, string board)
        {
            Id = id;
            Game = game;
            Host = host;
            Guest = guest;
            Board = board;
        }
    }

    private sealed partial class StoredScore
    {
        public string Game = "";
        public string Name = "";
        public int Score;
        public string User = "";
    }

    private sealed partial class Invite
    {
        public int Id;
        public string Game;
        public EntityUid Host;
        public EntityUid Guest;
        public PdaInviteEui? Eui;

        public Invite(int id, string game, EntityUid host, EntityUid guest)
        {
            Id = id;
            Game = game;
            Host = host;
            Guest = guest;
        }
    }
}
