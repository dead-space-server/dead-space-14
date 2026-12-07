// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoEtchBathSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    private const float Overcook = 1.6f;
    private readonly Dictionary<EntityUid, float> _lastQuality = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoEtchBathComponent, BoundUIOpenedEvent>((uid, comp, _) => UpdateUi((uid, comp)));
        SubscribeLocalEvent<GizmoEtchBathComponent, EntInsertedIntoContainerMessage>((uid, comp, _) => UpdateUi((uid, comp)));
        SubscribeLocalEvent<GizmoEtchBathComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<GizmoEtchBathComponent, ItemSlotEjectAttemptEvent>(OnEjectAttempt);
        SubscribeLocalEvent<GizmoEtchBathComponent, SolutionContainerChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<GizmoEtchBathComponent, GizmoEtchStartMessage>(OnStart);
        SubscribeLocalEvent<GizmoEtchBathComponent, GizmoEtchPullMessage>(OnPull);
        SubscribeLocalEvent<GizmoEtchBathComponent, GizmoEtchEjectMessage>(OnEject);
        SubscribeLocalEvent<GizmoEtchBathComponent, ComponentShutdown>((uid, _, _) => _lastQuality.Remove(uid));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<GizmoEtchBathComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Etching && Progress(comp) >= Overcook)
                Finish((uid, comp), null);
        }
    }

    private float Progress(GizmoEtchBathComponent comp)
    {
        return (float) (_timing.CurTime - comp.StartTime).TotalSeconds * comp.Rate;
    }

    private Entity<GizmoBoardComponent>? Board(Entity<GizmoEtchBathComponent> ent)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board || !TryComp<GizmoBoardComponent>(board, out var comp))
            return null;
        return (board, comp);
    }

    private (float Amount, float Strength) Acid(Entity<GizmoEtchBathComponent> ent)
    {
        if (!_solutions.TryGetSolution(ent.Owner, ent.Comp.Solution, out _, out var solution))
            return (0, 0);

        var amount = 0f;
        var weighted = 0f;
        foreach (var (reagent, strength) in ent.Comp.Acids)
        {
            var quantity = solution.GetTotalPrototypeQuantity(reagent).Float();
            amount += quantity;
            weighted += quantity * strength;
        }

        return amount <= 0 ? (0, 0) : (amount, weighted / amount);
    }

    private void UpdateUi(Entity<GizmoEtchBathComponent> ent)
    {
        var board = Board(ent);
        var (acid, _) = Acid(ent);
        var state = new GizmoEtchBathBoundUserInterfaceState(
            board != null,
            board?.Comp.Stage ?? GizmoBoardStage.Blank,
            ent.Comp.Etching,
            ent.Comp.StartTime,
            ent.Comp.Rate,
            acid,
            ent.Comp.MinAcid.Float(),
            ent.Comp.IdealLow,
            ent.Comp.IdealHigh,
            _lastQuality.GetValueOrDefault(ent, -1f),
            board?.Comp.Layout.Clone(),
            board?.Comp.Width ?? 0,
            board?.Comp.Height ?? 0);
        _ui.SetUiState(ent.Owner, GizmoEtchBathUiKey.Key, state);
    }

    private void OnSolutionChanged(Entity<GizmoEtchBathComponent> ent, ref SolutionContainerChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnRemoved(Entity<GizmoEtchBathComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        ent.Comp.Etching = false;
        UpdateUi(ent);
    }

    private void OnEjectAttempt(Entity<GizmoEtchBathComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (ent.Comp.Etching)
            args.Cancelled = true;
    }

    private void OnStart(Entity<GizmoEtchBathComponent> ent, ref GizmoEtchStartMessage args)
    {
        if (ent.Comp.Etching || Board(ent) is not { } board)
            return;

        if (board.Comp.Stage != GizmoBoardStage.Drawn || board.Comp.Layout.Traces.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-etch-not-drawn"), ent, args.Actor, PopupType.SmallCaution);
            return;
        }

        var (acid, strength) = Acid(ent);
        if (acid < ent.Comp.MinAcid.Float())
        {
            _popup.PopupEntity(Loc.GetString("gizmo-etch-no-acid", ("need", ent.Comp.MinAcid)), ent, args.Actor, PopupType.SmallCaution);
            return;
        }

        if (_solutions.TryGetSolution(ent.Owner, ent.Comp.Solution, out var soln, out var solution))
        {
            var left = ent.Comp.AcidPerEtch;
            foreach (var reagent in ent.Comp.Acids.Keys)
            {
                if (left <= FixedPoint2.Zero)
                    break;
                left -= _solutions.RemoveReagent(soln.Value, reagent, FixedPoint2.Min(left, solution.GetTotalPrototypeQuantity(reagent)));
            }
        }

        var concentration = Math.Clamp(acid / 60f, 0.6f, 1.4f);
        ent.Comp.Rate = strength * concentration / ent.Comp.BaseSeconds;
        ent.Comp.StartTime = _timing.CurTime;
        ent.Comp.Etching = true;
        _audio.PlayPvs(ent.Comp.BubbleSound, ent);
        UpdateUi(ent);
    }

    private void OnPull(Entity<GizmoEtchBathComponent> ent, ref GizmoEtchPullMessage args)
    {
        if (ent.Comp.Etching)
            Finish(ent, args.Actor);
    }

    private void OnEject(Entity<GizmoEtchBathComponent> ent, ref GizmoEtchEjectMessage args)
    {
        if (!ent.Comp.Etching && _itemSlots.TryGetSlot(ent, ent.Comp.BoardSlot, out var slot))
            _itemSlots.TryEjectToHands(ent, slot, args.Actor);
    }

    private void Finish(Entity<GizmoEtchBathComponent> ent, EntityUid? user)
    {
        ent.Comp.Etching = false;
        if (Board(ent) is not { } board)
            return;

        var progress = Progress(ent.Comp);
        var layout = board.Comp.Layout;
        var bridges = 0;
        var breaks = 0;
        if (progress < ent.Comp.IdealLow)
        {
            bridges = (int) MathF.Ceiling((ent.Comp.IdealLow - progress) * 25f);
            AddBridges(board, bridges);
        }
        else if (progress > ent.Comp.IdealHigh)
        {
            breaks = (int) MathF.Ceiling((progress - ent.Comp.IdealHigh) * 40f);
            for (var i = 0; i < breaks && layout.Traces.Count > 0; i++)
                layout.Traces.RemoveAt(_random.Next(layout.Traces.Count));
        }

        var middle = (ent.Comp.IdealLow + ent.Comp.IdealHigh) / 2f;
        var half = (ent.Comp.IdealHigh - ent.Comp.IdealLow) / 2f;
        var quality = Math.Clamp(1f - MathF.Max(0f, MathF.Abs(progress - middle) - half) * 2.5f, 0f, 1f);
        board.Comp.EtchQuality = quality;
        board.Comp.Stage = GizmoBoardStage.Etched;
        Dirty(board);
        _lastQuality[ent] = quality;

        var key = bridges > 0 ? "gizmo-etch-under" : breaks > 0 ? "gizmo-etch-over" : "gizmo-etch-perfect";
        _popup.PopupEntity(Loc.GetString(key, ("count", Math.Max(bridges, breaks))), ent, PopupType.Medium);
        UpdateUi(ent);
    }

    private void AddBridges(Entity<GizmoBoardComponent> board, int count)
    {
        var layout = board.Comp.Layout;
        if (layout.Traces.Count == 0)
            return;

        var existing = new HashSet<GizmoTrace>(layout.Traces);
        for (var attempt = 0; attempt < count * 12 && count > 0; attempt++)
        {
            var source = layout.Traces[_random.Next(layout.Traces.Count)];
            var (x, y) = _random.Prob(0.5f) ? (source.AX, source.AY) : (source.BX, source.BY);
            var nx = x + _random.Next(-1, 2);
            var ny = y + (nx == x ? (_random.Prob(0.5f) ? 1 : -1) : 0);
            var trace = new GizmoTrace(source.Layer, x, y, nx, ny);
            if (existing.Contains(trace))
                continue;

            layout.Traces.Add(trace);
            if (GizmoNetlist.Validate(layout, board.Comp.Width, board.Comp.Height, int.MaxValue, int.MaxValue, _proto) != GizmoLayoutError.None)
            {
                layout.Traces.RemoveAt(layout.Traces.Count - 1);
                continue;
            }

            existing.Add(trace);
            count--;
        }
    }
}
