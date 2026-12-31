// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Shared.DeadSpace.NewYear;
using Content.Shared.GameTicking;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Throwing;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.NewYear;

public sealed partial class NewYearItemSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private IRobustRandom _random = default!;
    private readonly HashSet<NetUserId> _claimed = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<NewYearGlobeComponent, UseInHandEvent>(OnShake);
        SubscribeLocalEvent<NewYearCitrusComponent, MapInitEvent>(OnPeeled);
        SubscribeLocalEvent<NewYearTreeComponent, InteractHandEvent>(OnGift);
        SubscribeLocalEvent<NewYearMistletoeComponent, ActivateInWorldEvent>(OnWish);
        SubscribeLocalEvent<NewYearChampagneComponent, OpenableOpenedEvent>(OnPop);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _claimed.Clear());
    }

    private void OnGift(Entity<NewYearTreeComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !NewYearSeason.Enabled(_cfg) || !TryComp<ActorComponent>(args.User, out var actor))
            return;

        args.Handled = true;
        if (!_claimed.Add(actor.PlayerSession.UserId))
        {
            _popup.PopupEntity(Loc.GetString("new-year-claimed"), ent, args.User);
            return;
        }

        _hands.PickupOrDrop(args.User, SpawnAttachedTo("NewYearPresent", Transform(args.User).Coordinates));
        SpawnAttachedTo("NewYearConfetti", Transform(ent).Coordinates);
    }

    private void OnWish(Entity<NewYearMistletoeComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("new-year-wish", ("player", args.User)), args.User);
        SpawnAttachedTo("NewYearConfetti", Transform(ent).Coordinates);
    }

    private void OnPeeled(Entity<NewYearCitrusComponent> ent, ref MapInitEvent args)
    {
        if (Transform(ent).MapUid != null)
            _popup.PopupEntity(Loc.GetString("new-year-citrus"), ent);
    }

    private void OnPop(Entity<NewYearChampagneComponent> ent, ref OpenableOpenedEvent args)
    {
        var origin = args.User ?? ent.Owner;
        var coords = Transform(origin).Coordinates;
        SpawnAttachedTo("NewYearConfetti", coords);
        var cork = SpawnAttachedTo("NewYearCork", coords);
        var angle = _random.NextFloat() * MathF.Tau;
        _throwing.TryThrow(cork, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 3, 5, args.User, recoil: false);
    }

    private void OnShake(Entity<NewYearGlobeComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.Until = _timing.CurTime + TimeSpan.FromSeconds(5.52);
        _appearance.SetData(ent, NewYearGlobeVisuals.Snow, true);
    }

    public override void Update(float frameTime)
    {
        var globes = EntityQueryEnumerator<NewYearGlobeComponent>();
        while (globes.MoveNext(out var uid, out var globe))
        {
            if (globe.Until is not { } until || until > _timing.CurTime)
                continue;

            globe.Until = null;
            _appearance.SetData(uid, NewYearGlobeVisuals.Snow, false);
        }
    }
}
