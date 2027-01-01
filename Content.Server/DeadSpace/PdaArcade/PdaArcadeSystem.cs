// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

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
    private const int MessageBudgetPerSecond = 30;
    private static readonly TimeSpan SaveCooldown = TimeSpan.FromSeconds(2);
    private static readonly ResPath ScoresPath = new("/pda_arcade_scores.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { IncludeFields = true };

    [Dependency] private CartridgeLoaderSystem _loader = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<StoredScore> _scores = new();
    private readonly List<Match> _matches = new();
    private readonly List<Invite> _invites = new();
    private readonly Dictionary<NetUserId, (TimeSpan Start, int Count)> _messageBudget = new();
    private bool _scoresDirty;
    private TimeSpan _nextSave;
    private int _nextInvite = 1;
    private int _nextMatch = 1;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PdaArcadeCartridgeComponent, CartridgeMessageEvent>(OnMessage);
        SubscribeLocalEvent<PdaArcadeCartridgeComponent, CartridgeUiReadyEvent>(OnReady);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMob);
        Load();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_scoresDirty && _timing.CurTime >= _nextSave)
        {
            _scoresDirty = false;
            _nextSave = _timing.CurTime + SaveCooldown;
            Save();
        }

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
    }

    private void OnReady(Entity<PdaArcadeCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        Push(args.Loader, Wearer(args.Loader));
    }

    private void OnMessage(Entity<PdaArcadeCartridgeComponent> ent, ref CartridgeMessageEvent args)
    {
        if (!AllowMessage(args.Actor))
            return;

        switch (args)
        {
            case PdaArcadeScoreMessage score:
                Record(score.Game, args.Actor, score.Score);
                Push(GetEntity(score.LoaderUid), args.Actor);
                RefreshOpen();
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
        RefreshOpen();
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
                if (_loader.HasProgram<PdaArcadeCartridgeComponent>(item))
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

    private bool AllowMessage(EntityUid actor)
    {
        if (!TryComp(actor, out ActorComponent? player))
            return true;

        var userId = player.PlayerSession.UserId;
        var now = _timing.CurTime;
        if (!_messageBudget.TryGetValue(userId, out var bucket) || now - bucket.Start >= TimeSpan.FromSeconds(1))
        {
            _messageBudget[userId] = (now, 1);
            return true;
        }

        if (bucket.Count >= MessageBudgetPerSecond)
            return false;

        _messageBudget[userId] = (bucket.Start, bucket.Count + 1);
        return true;
    }

    private void Record(string game, EntityUid actor, int score)
    {
        if (score <= 0 || score > 1000000 || string.IsNullOrEmpty(game) ||
            !_prototypes.HasIndex<PdaArcadeGamePrototype>(game))
            return;

        var user = UserKey(actor);
        var name = MetaName(actor);
        if (string.IsNullOrWhiteSpace(name))
            name = "—";

        var playing = InRound(actor);
        for (var i = 0; i < _scores.Count; i++)
        {
            var entry = _scores[i];
            if (entry.Game != game || !SamePlayer(entry, user, name))
                continue;

            if (!playing || score <= entry.Score)
                return;

            entry.Score = score;
            entry.Name = name;
            if (entry.User == "")
                entry.User = user;

            _scoresDirty = true;
            return;
        }

        _scores.Add(new StoredScore { Game = game, Name = name, Score = score, User = user });
        Trim(game);
        _scoresDirty = true;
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

            _scores.AddRange(loaded);
            var games = new HashSet<string>();
            foreach (var entry in _scores)
                games.Add(entry.Game);

            foreach (var game in games)
                Trim(game);
        }
        catch (Exception)
        {
            _scores.Clear();
        }
    }

    private void Save()
    {
        var text = JsonSerializer.Serialize(_scores, JsonOpts);
        using var writer = _resources.UserData.OpenWriteText(ScoresPath);
        writer.Write(text);
    }

    private void Trim(string game)
    {
        var ranked = new List<int>();
        for (var i = 0; i < _scores.Count; i++)
        {
            if (_scores[i].Game == game)
                ranked.Add(i);
        }

        if (ranked.Count <= MaxPerGame)
            return;

        ranked.Sort((a, b) =>
        {
            var byScore = _scores[b].Score.CompareTo(_scores[a].Score);
            return byScore != 0 ? byScore : a.CompareTo(b);
        });

        var drop = new HashSet<int>();
        for (var i = MaxPerGame; i < ranked.Count; i++)
            drop.Add(ranked[i]);

        for (var i = _scores.Count - 1; i >= 0; i--)
        {
            if (drop.Contains(i))
                _scores.RemoveAt(i);
        }
    }

    private void RefreshOpen()
    {
        var query = EntityQueryEnumerator<PdaArcadeCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out _, out _, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loader)
                continue;

            Push(loader, Wearer(loader));
        }
    }

    private void Push(EntityUid loader, EntityUid? actor)
    {
        var copy = new PdaArcadeEntry[_scores.Count];
        for (var i = 0; i < _scores.Count; i++)
            copy[i] = new PdaArcadeEntry(_scores[i].Game, _scores[i].Name, _scores[i].Score);

        Array.Sort(copy, (a, b) => b.Score.CompareTo(a.Score));
        var state = new PdaArcadeUiState { Entries = copy };
        if (actor != null)
        {
            state.Nearby = Nearby(actor.Value);
            FillMatch(state, actor.Value);
        }

        _loader.UpdateCartridgeUiState(loader, state);
    }

    private void FillMatch(PdaArcadeUiState state, EntityUid actor)
    {
        var match = Find(actor);
        if (match == null)
            return;

        var host = match.Host == actor;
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
