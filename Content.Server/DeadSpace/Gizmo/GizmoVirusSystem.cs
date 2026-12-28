// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration.Logs;
using Content.Server.Power.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoVirusSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan SpreadInterval = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Immunity = TimeSpan.FromMinutes(15);
    private const float SpreadRange = 10f;
    private const float SpreadChance = 0.2f;

    private readonly HashSet<Entity<GizmoInfectableComponent>> _nearby = new();
    private TimeSpan _nextSpread;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoDiskComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<GizmoDiskComponent, GizmoDiskDoAfterEvent>(OnDiskDoAfter);
        SubscribeLocalEvent<GizmoDiskComponent, ExaminedEvent>(OnDiskExamined);
        SubscribeLocalEvent<GizmoVirusComponent, ExaminedEvent>(OnInfectedExamined);
    }

    public bool Infect(EntityUid target, GizmoDiskKind kind)
    {
        if (kind is not (GizmoDiskKind.VirusSpider or GizmoDiskKind.VirusGlitch or GizmoDiskKind.VirusAdware) ||
            !HasComp<GizmoInfectableComponent>(target))
            return false;

        if (TryComp<GizmoVirusImmuneComponent>(target, out var immune))
        {
            if (immune.Until > _timing.CurTime)
                return false;
            RemComp<GizmoVirusImmuneComponent>(target);
        }

        var virus = EnsureComp<GizmoVirusComponent>(target);
        virus.Kind = kind;
        virus.ContagiousAt = _timing.CurTime + SpreadInterval;
        Dirty(target, virus);
        return true;
    }

    private static bool Counters(GizmoDiskKind disk, GizmoDiskKind virus) => disk switch
    {
        GizmoDiskKind.Antivirus => true,
        GizmoDiskKind.AntivirusSpider => virus == GizmoDiskKind.VirusSpider,
        GizmoDiskKind.AntivirusGlitch => virus == GizmoDiskKind.VirusGlitch,
        GizmoDiskKind.AntivirusAdware => virus == GizmoDiskKind.VirusAdware,
        _ => false,
    };

    public bool Cure(EntityUid target)
    {
        var had = RemComp<GizmoVirusComponent>(target);
        EnsureComp<GizmoVirusImmuneComponent>(target).Until = _timing.CurTime + Immunity;
        return had;
    }

    private void OnAfterInteract(Entity<GizmoDiskComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<GizmoInfectableComponent>(target))
            return;

        if (ent.Comp.Kind == GizmoDiskKind.Empty)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-disk-empty"), target, args.User);
            args.Handled = true;
            return;
        }

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.UseDelay, new GizmoDiskDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnDiskDoAfter(Entity<GizmoDiskComponent> ent, ref GizmoDiskDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        if (ent.Comp.IsAntivirus)
        {
            if (TryComp<GizmoVirusComponent>(target, out var virus) && !Counters(ent.Comp.Kind, virus.Kind))
            {
                _popup.PopupEntity(Loc.GetString("gizmo-antivirus-wrong"), target, args.User);
                return;
            }

            var cured = Cure(target);
            _popup.PopupEntity(Loc.GetString(cured ? "gizmo-antivirus-cured" : "gizmo-antivirus-clean"), target, args.User);
            return;
        }

        if (Infect(target, ent.Comp.Kind))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-virus-installed"), target, args.User);
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} infected {ToPrettyString(target):target} with {ent.Comp.Kind}");
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("gizmo-virus-blocked"), target, args.User);
        }
    }

    private void OnDiskExamined(Entity<GizmoDiskComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;
        args.PushMarkup(Loc.GetString("gizmo-disk-kind-" + ent.Comp.Kind.ToString().ToLowerInvariant()));
    }

    private void OnInfectedExamined(Entity<GizmoVirusComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("gizmo-virus-examine"));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_timing.CurTime < _nextSpread)
            return;
        _nextSpread = _timing.CurTime + SpreadInterval;

        var infected = new List<(EntityUid Uid, GizmoDiskKind Kind)>();
        var query = EntityQueryEnumerator<GizmoVirusComponent>();
        while (query.MoveNext(out var uid, out var virus))
        {
            if (virus.ContagiousAt <= _timing.CurTime && Powered(uid) && _random.Prob(SpreadChance))
                infected.Add((uid, virus.Kind));
        }

        _random.Shuffle(infected);
        var spread = new HashSet<EntityUid>();
        var candidates = new List<EntityUid>();
        foreach (var (uid, kind) in infected)
        {
            var xform = Transform(uid);
            if (xform.GridUid is not { } grid || spread.Contains(grid))
                continue;

            _nearby.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, SpreadRange, _nearby);
            candidates.Clear();
            foreach (var other in _nearby)
            {
                if (Transform(other).GridUid != grid || HasComp<GizmoVirusComponent>(other) ||
                    !Powered(other) || TryComp<GizmoVirusImmuneComponent>(other, out var immune) && immune.Until > _timing.CurTime)
                    continue;
                candidates.Add(other.Owner);
            }

            if (candidates.Count > 0 && Infect(_random.Pick(candidates), kind))
                spread.Add(grid);
        }
    }

    private bool Powered(EntityUid uid) =>
        !TryComp<ApcPowerReceiverComponent>(uid, out var power) || power.Powered;
}
