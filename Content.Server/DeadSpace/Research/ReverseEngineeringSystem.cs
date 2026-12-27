// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Diagnostics.CodeAnalysis;
using Content.Server.Administration.Logs;
using Content.Server.DeadSpace.Research.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Research.Components;
using Content.Shared.Tag;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Research;

public sealed partial class ReverseEngineeringSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private ResearchDataSystem _data = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const string SlotId = "item_slot";
    private static readonly ProtoId<TagPrototype> HighRiskTag = "HighRiskItem";

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<ReverseEngineeringComponent>(ReverseEngineeringUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>(OnOpened);
                subs.Event<ReverseEngineeringStartMessage>(OnStart);
            });
        SubscribeLocalEvent<ReverseEngineeringComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ReverseEngineeringComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<ReverseEngineeringComponent, ResearchRegistrationChangedEvent>(OnRegistrationChanged);
        SubscribeLocalEvent<ReverseEngineeringComponent, PowerChangedEvent>(OnPowerChanged);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<ReverseEngineeringComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.FinishTime is { } finish && _timing.CurTime >= finish)
                Finish((uid, comp));
        }
    }

    private void OnOpened(Entity<ReverseEngineeringComponent> ent, ref BoundUIOpenedEvent args)
    {
        Refresh(ent);
    }

    private void OnInserted(Entity<ReverseEngineeringComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        Refresh(ent);
    }

    private void OnRemoved(Entity<ReverseEngineeringComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Refresh(ent);
    }

    private void OnRegistrationChanged(Entity<ReverseEngineeringComponent> ent, ref ResearchRegistrationChangedEvent args)
    {
        Refresh(ent);
    }

    /// <summary>Без питания обработка прерывается, предмет остаётся целым.</summary>
    private void OnPowerChanged(Entity<ReverseEngineeringComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered && ent.Comp.FinishTime != null)
            Stop(ent);
    }

    private void OnStart(Entity<ReverseEngineeringComponent> ent, ref ReverseEngineeringStartMessage args)
    {
        if (ent.Comp.FinishTime != null ||
            !this.IsPowered(ent, EntityManager) ||
            _itemSlots.GetItemOrNull(ent, SlotId) is not { } item ||
            !TryGetEntry(item, out var entry) ||
            !(args.Dismantle ? entry.Parts.Count > 0 : CanStudy(ent, item, entry)))
        {
            return;
        }

        ent.Comp.Dismantle = args.Dismantle;
        ent.Comp.FinishTime = _timing.CurTime + ent.Comp.Duration;
        _itemSlots.SetLock(ent, SlotId, true);
        _audio.PlayPvs(ent.Comp.ProcessSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):player} started {(args.Dismantle ? "dismantling" : "studying")} {ToPrettyString(item)} at {ToPrettyString(ent)}.");
        Refresh(ent);
    }

    private void Stop(Entity<ReverseEngineeringComponent> ent)
    {
        ent.Comp.FinishTime = null;
        _itemSlots.SetLock(ent, SlotId, false);
        Refresh(ent);
    }

    private void Finish(Entity<ReverseEngineeringComponent> ent)
    {
        Stop(ent);
        if (_itemSlots.GetItemOrNull(ent, SlotId) is not { } item || !TryGetEntry(item, out var entry))
            return;

        if (ent.Comp.Dismantle)
        {
            foreach (var (part, amount) in entry.Parts)
            {
                for (var i = 0; i < amount; i++)
                {
                    Spawn(part, Transform(ent).Coordinates);
                }
            }
        }
        else if (!TryStudy(ent, item, entry))
        {
            return;
        }

        _audio.PlayPvs(ent.Comp.FinishSound, ent);
        QueueDel(item);
    }

    private bool TryStudy(Entity<ReverseEngineeringComponent> ent, EntityUid item, ReverseEngineeringPrototype entry)
    {
        if (!_data.TryGetDataServer(ent, out var server) || !CanStudy(ent, item, entry))
            return false;

        if (!_data.HasRoom(server, entry.Data.Keys))
        {
            _popup.PopupEntity(Loc.GetString("research-disks-full"), ent, PopupType.Medium);
            return false;
        }

        server.Comp.Studied.Add(Prototype(item)!.ID);
        _data.AddData(server, entry.Data);
        if (entry.Technology is { } tech && _data.Reveal(server, tech))
        {
            _popup.PopupEntity(Loc.GetString("reverse-engineering-revealed", ("technology", Loc.GetString(_proto.Index(tech).Name))),
                ent,
                PopupType.Large);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("reverse-engineering-studied"), ent, PopupType.Medium);
        }

        return true;
    }

    private bool CanStudy(EntityUid machine, EntityUid item, ReverseEngineeringPrototype entry)
    {
        return (entry.Data.Count > 0 || entry.Technology != null) &&
               _data.TryGetDataServer(machine, out var server) &&
               !IsStudied(server, item);
    }

    private bool IsStudied(Entity<ResearchDataStorageComponent> server, EntityUid item)
    {
        return Prototype(item) is not { } proto || server.Comp.Studied.Contains(proto.ID);
    }

    private bool TryGetEntry(EntityUid item, [NotNullWhen(true)] out ReverseEngineeringPrototype? entry)
    {
        entry = null;
        if (Prototype(item) is not { } proto || _tag.HasTag(item, HighRiskTag))
            return false;

        foreach (var candidate in _proto.EnumeratePrototypes<ReverseEngineeringPrototype>())
        {
            if (candidate.Items.Contains(proto.ID))
            {
                entry = candidate;
                return true;
            }

            if (entry == null && candidate.Whitelist != null && _whitelist.IsValid(candidate.Whitelist, item))
                entry = candidate;
        }

        return entry != null;
    }

    private void Refresh(Entity<ReverseEngineeringComponent> ent)
    {
        var processing = ent.Comp.FinishTime != null;
        var item = _itemSlots.GetItemOrNull(ent, SlotId);
        var state = processing
            ? ReverseEngineeringState.Processing
            : item == null ? ReverseEngineeringState.Empty : ReverseEngineeringState.Loaded;
        _appearance.SetData(ent, ReverseEngineeringVisuals.State, state);

        if (!_ui.IsUiOpen(ent.Owner, ReverseEngineeringUiKey.Key))
            return;

        var canStudy = false;
        var studied = false;
        var canDismantle = false;
        if (item is { } uid && TryGetEntry(uid, out var entry))
        {
            canStudy = CanStudy(ent, uid, entry);
            studied = _data.TryGetDataServer(ent, out var server) && IsStudied(server, uid);
            canDismantle = entry.Parts.Count > 0;
        }

        _ui.SetUiState(ent.Owner,
            ReverseEngineeringUiKey.Key,
            new ReverseEngineeringBuiState(item is { } shown ? Name(shown) : null, canStudy, studied, canDismantle, processing));
    }
}
