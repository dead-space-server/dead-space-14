// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoWorkbenchSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStackSystem _stack = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoWorkbenchComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<GizmoWorkbenchComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<GizmoWorkbenchComponent, EntInsertedIntoContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<GizmoWorkbenchComponent, EntRemovedFromContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<GizmoWorkbenchComponent, BoundUIOpenedEvent>(OnOpened);
        SubscribeLocalEvent<GizmoWorkbenchComponent, GizmoWorkbenchSaveLayoutMessage>(OnSave);
        SubscribeLocalEvent<GizmoWorkbenchComponent, GizmoWorkbenchWipeMessage>(OnWipe);
        SubscribeLocalEvent<GizmoWorkbenchComponent, GizmoWorkbenchSolderMessage>(OnSolder);
        SubscribeLocalEvent<GizmoWorkbenchComponent, GizmoWorkbenchEjectMessage>(OnEject);
    }

    private void OnInit(Entity<GizmoWorkbenchComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, ent.Comp.PartsContainer);
    }

    private void OnInteractUsing(Entity<GizmoWorkbenchComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<GizmoPartComponent>(args.Used) && !HasComp<GizmoSolderComponent>(args.Used))
            return;

        var storage = _container.EnsureContainer<Container>(ent, ent.Comp.PartsContainer);
        if (storage.ContainedEntities.Count >= ent.Comp.MaxStoredParts)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-workbench-full"), ent, args.User);
            args.Handled = true;
            return;
        }

        if (!_container.Insert(args.Used, storage))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("gizmo-workbench-stored", ("item", args.Used)), ent, args.User);
    }

    private void OnContainerChanged(EntityUid uid, GizmoWorkbenchComponent comp, ContainerModifiedMessage args)
    {
        UpdateUi((uid, comp));
    }

    private void OnOpened(Entity<GizmoWorkbenchComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private Entity<GizmoBoardComponent>? Board(Entity<GizmoWorkbenchComponent> ent)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board || !TryComp<GizmoBoardComponent>(board, out var comp))
            return null;
        return (board, comp);
    }

    private void UpdateUi(Entity<GizmoWorkbenchComponent> ent)
    {
        var stored = new Dictionary<string, int>();
        var solder = 0;
        if (_container.TryGetContainer(ent, ent.Comp.PartsContainer, out var storage))
        {
            foreach (var item in storage.ContainedEntities)
            {
                if (TryComp<GizmoPartComponent>(item, out var part))
                    stored[part.Part] = stored.GetValueOrDefault(part.Part) + 1;
                else if (HasComp<GizmoSolderComponent>(item))
                    solder += _stack.GetCount(item);
            }
        }

        var hasIron = _itemSlots.GetItemOrNull(ent, ent.Comp.IronSlot) != null;
        var board = Board(ent);
        var state = board is { } b
            ? new GizmoWorkbenchBoundUserInterfaceState(true, b.Comp.Width, b.Comp.Height, b.Comp.Copper, b.Comp.MaxParts,
                b.Comp.Stage, b.Comp.Layout.Clone(), new Dictionary<string, float>(b.Comp.Joints), stored, hasIron, solder)
            : new GizmoWorkbenchBoundUserInterfaceState(false, 0, 0, 0, 0, GizmoBoardStage.Blank, new GizmoBoardLayout(),
                new Dictionary<string, float>(), stored, hasIron, solder);

        _ui.SetUiState(ent.Owner, GizmoWorkbenchUiKey.Key, state);
    }

    private void OnSave(Entity<GizmoWorkbenchComponent> ent, ref GizmoWorkbenchSaveLayoutMessage args)
    {
        if (Board(ent) is not { } board || board.Comp.Stage is not (GizmoBoardStage.Blank or GizmoBoardStage.Drawn))
            return;

        var layout = args.Layout;
        var error = GizmoNetlist.Validate(layout, board.Comp.Width, board.Comp.Height, board.Comp.Copper, board.Comp.MaxParts, _proto);
        if (error != GizmoLayoutError.None)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-layout-error-" + error.ToString().ToLowerInvariant()), ent, args.Actor, PopupType.SmallCaution);
            UpdateUi(ent);
            return;
        }

        board.Comp.Layout = layout.Clone();
        board.Comp.Stage = layout.Parts.Count > 0 || layout.Traces.Count > 0 ? GizmoBoardStage.Drawn : GizmoBoardStage.Blank;
        Dirty(board);
        _popup.PopupEntity(Loc.GetString("gizmo-workbench-saved"), ent, args.Actor);
        UpdateUi(ent);
    }

    private void OnWipe(Entity<GizmoWorkbenchComponent> ent, ref GizmoWorkbenchWipeMessage args)
    {
        if (Board(ent) is not { } board || board.Comp.Stage != GizmoBoardStage.Drawn)
            return;

        board.Comp.Layout = new GizmoBoardLayout();
        board.Comp.Stage = GizmoBoardStage.Blank;
        Dirty(board);
        UpdateUi(ent);
    }

    private void OnSolder(Entity<GizmoWorkbenchComponent> ent, ref GizmoWorkbenchSolderMessage args)
    {
        if (Board(ent) is not { } board || board.Comp.Stage != GizmoBoardStage.Etched)
            return;

        if (_itemSlots.GetItemOrNull(ent, ent.Comp.IronSlot) == null)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-workbench-no-iron"), ent, args.Actor, PopupType.SmallCaution);
            return;
        }

        if (!_container.TryGetContainer(ent, ent.Comp.PartsContainer, out var storage))
            return;

        var pool = storage.ContainedEntities.ToList();
        var used = new List<EntityUid>();
        foreach (var placed in board.Comp.Layout.Parts)
        {
            var match = pool.FirstOrDefault(e => TryComp<GizmoPartComponent>(e, out var p) && p.Part == placed.Part);
            if (match == default)
            {
                var name = _proto.TryIndex<GizmoPartPrototype>(placed.Part, out var proto) ? Loc.GetString(proto.Name) : placed.Part;
                _popup.PopupEntity(Loc.GetString("gizmo-workbench-missing-part", ("part", name)), ent, args.Actor, PopupType.SmallCaution);
                return;
            }

            pool.Remove(match);
            used.Add(match);
        }

        var need = board.Comp.Layout.Parts.Count;
        var solders = pool.Where(HasComp<GizmoSolderComponent>).ToList();
        if (solders.Sum(s => _stack.GetCount(s)) < need)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-workbench-no-solder", ("count", need)), ent, args.Actor, PopupType.SmallCaution);
            return;
        }

        var joints = new Dictionary<string, float>();
        foreach (var placed in board.Comp.Layout.Parts)
        {
            if (!_proto.TryIndex<GizmoPartPrototype>(placed.Part, out var proto))
                continue;
            foreach (var pin in proto.Pins)
            {
                var key = GizmoNetlist.JointKey(placed, pin);
                joints[key] = Math.Clamp(args.Joints.GetValueOrDefault(key), 0f, 1f);
            }
        }

        foreach (var solder in solders)
        {
            if (need <= 0)
                break;
            var take = Math.Min(need, _stack.GetCount(solder));
            need -= take;
            if (take >= _stack.GetCount(solder))
                QueueDel(solder);
            else
                _stack.ReduceCount(solder, take);
        }

        foreach (var item in used)
            QueueDel(item);

        board.Comp.Joints = joints;
        board.Comp.Stage = GizmoBoardStage.Soldered;
        Dirty(board);

        _audio.PlayPvs(ent.Comp.SolderSound, ent);
        var cold = joints.Count(j => j.Value < GizmoNetlist.ColdJoint);
        _popup.PopupEntity(Loc.GetString(cold > 0 ? "gizmo-workbench-soldered-cold" : "gizmo-workbench-soldered", ("count", cold)), ent, args.Actor);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):user} soldered gizmo board {ToPrettyString(board):board} with {board.Comp.Layout.Parts.Count} parts");
        UpdateUi(ent);
    }

    private void OnEject(Entity<GizmoWorkbenchComponent> ent, ref GizmoWorkbenchEjectMessage args)
    {
        switch (args.What)
        {
            case GizmoWorkbenchEject.Board:
                if (_itemSlots.TryGetSlot(ent, ent.Comp.BoardSlot, out var board))
                    _itemSlots.TryEjectToHands(ent, board, args.Actor);
                break;
            case GizmoWorkbenchEject.Iron:
                if (_itemSlots.TryGetSlot(ent, ent.Comp.IronSlot, out var iron))
                    _itemSlots.TryEjectToHands(ent, iron, args.Actor);
                break;
            case GizmoWorkbenchEject.Parts:
                if (_container.TryGetContainer(ent, ent.Comp.PartsContainer, out var storage))
                    _container.EmptyContainer(storage);
                break;
        }

        UpdateUi(ent);
    }
}
