// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.CartridgeLoader;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Hands.Systems;
using Content.Server.Inventory;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Server.Station.Components;
using Content.Server.Storage.EntitySystems;
using Content.Shared.CartridgeLoader;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.PDA;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.NewYear;

public sealed partial class SecretSantaSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _protos = default!;
    [Dependency] private ServerInventorySystem _inventory = default!;
    [Dependency] private StorageSystem _storage = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private CartridgeLoaderSystem _loader = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private MindSystem _minds = default!;
    [Dependency] private RoleSystem _roles = default!;

    private readonly Dictionary<NetUserId, Participant> _pending = new();
    private readonly HashSet<NetUserId> _assigned = new();
    private TimeSpan _nextDraw;

    private readonly record struct Participant(EntityUid Mob, EntityUid Station, string Job);

    public override void Initialize()
    {
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnSpawn);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _pending.Clear();
            _assigned.Clear();
            _nextDraw = TimeSpan.Zero;
        });
    }

    private void OnSpawn(PlayerSpawnCompleteEvent ev)
    {
        if (ev.Silent || ev.JobId == null || _assigned.Contains(ev.Player.UserId) ||
            !HasComp<StationEventEligibleComponent>(ev.Station) || !HasComp<HandsComponent>(ev.Mob) ||
            !NewYearSeason.Enabled(_cfg) || !_protos.TryIndex<JobPrototype>(ev.JobId, out var job))
            return;

        if (_pending.Count == 0)
            _nextDraw = _timing.CurTime + TimeSpan.FromSeconds(10);

        _pending[ev.Player.UserId] = new Participant(ev.Mob, ev.Station, job.LocalizedName);
    }

    public override void Update(float frameTime)
    {
        if (_pending.Count < 2 || _timing.CurTime < _nextDraw || _ticker.RunLevel != GameRunLevel.InRound)
            return;

        _nextDraw = _timing.CurTime + TimeSpan.FromSeconds(30);
        if (!NewYearSeason.Enabled(_cfg))
            return;

        foreach (var group in _pending.GroupBy(pair => pair.Value.Station))
        {
            var crew = new List<Participant>();
            foreach (var (id, person) in group)
            {
                if (Deleted(person.Mob))
                    _pending.Remove(id);
                else if (TryComp<ActorComponent>(person.Mob, out var actor) && actor.PlayerSession.UserId == id)
                    crew.Add(person);
            }

            if (crew.Count < 2)
                continue;

            _random.Shuffle(crew);
            for (var i = 0; i < crew.Count; i++)
            {
                var santa = crew[i].Mob;
                var player = Comp<ActorComponent>(santa).PlayerSession;
                _pending.Remove(player.UserId);
                _assigned.Add(player.UserId);
                var recipient = crew[(i + 1) % crew.Count];
                var message = Loc.GetString("new-year-assignment",
                    ("name", Name(recipient.Mob)), ("job", recipient.Job));
                Notify(santa, player, message);
                Give(santa, "NewYearWrap");
                Give(santa, "NewYearCard");

                if (_minds.TryGetMind(santa, out var mind, out _) && _roles.MindIsAntagonist(mind))
                    _chat.DispatchServerMessage(player, Loc.GetString($"new-year-bonus-{_random.Next(1, 6)}"), true);
            }
        }
    }

    private void Notify(EntityUid mob, ICommonSession player, string message)
    {
        if (_inventory.TryGetSlotEntity(mob, "id", out var id) &&
            TryComp<PdaComponent>(id, out var pda) && !pda.SilentMode &&
            TryComp<CartridgeLoaderComponent>(id, out var loader) && loader.NotificationsEnabled)
        {
            _loader.SendNotification(id.Value, Loc.GetString("new-year-santa"), message, loader);
            return;
        }

        _chat.DispatchServerMessage(player, message, true);
    }

    private void Give(EntityUid mob, string prototype)
    {
        var item = SpawnAttachedTo(prototype, Transform(mob).Coordinates);
        if (_inventory.TryGetSlotEntity(mob, "back", out var bag) && HasComp<StorageComponent>(bag) &&
            _storage.Insert(bag.Value, item, out _, playSound: false))
            return;

        _hands.PickupOrDrop(mob, item);
    }
}
