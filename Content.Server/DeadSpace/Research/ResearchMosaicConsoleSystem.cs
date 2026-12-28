// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.DeadSpace.Research.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Radio.EntitySystems;
using Content.Server.Research.Components;
using Content.Server.Research.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Components;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Emag.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Research;

/// <summary>
/// Консоль, в которую вставляют отчёт и решают его матрицу. Расставленные области хранятся в самом отчёте.
/// </summary>
public sealed partial class ResearchMosaicConsoleSystem : EntitySystem
{
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private ResearchDataSystem _data = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedResearchMosaicSystem _mosaic = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const string PrintoutSlot = "printout_slot";
    private const float RefundChance = 0.5f;
    private const int MaxCombineAmount = 10;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<ResearchMosaicConsoleComponent>(ResearchMosaicUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<MosaicPlaceMessage>(OnPlace);
            subs.Event<MosaicRemoveMessage>(OnRemove);
            subs.Event<MosaicClearMessage>(OnClear);
            subs.Event<MosaicCombineMessage>(OnCombine);
            subs.Event<MosaicSubmitMessage>(OnSubmit);
        });
        SubscribeLocalEvent<ResearchMosaicConsoleComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ResearchMosaicConsoleComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<ResearchMosaicConsoleComponent, ResearchDataChangedEvent>(OnDataChanged);
        SubscribeLocalEvent<ResearchMosaicConsoleComponent, ResearchRegistrationChangedEvent>(OnRegistrationChanged);
    }

    private void OnOpened(Entity<ResearchMosaicConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnInserted(Entity<ResearchMosaicConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateUi(ent);
    }

    private void OnRemoved(Entity<ResearchMosaicConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateUi(ent);
    }

    private void OnDataChanged(Entity<ResearchMosaicConsoleComponent> ent, ref ResearchDataChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnRegistrationChanged(Entity<ResearchMosaicConsoleComponent> ent, ref ResearchRegistrationChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnPlace(Entity<ResearchMosaicConsoleComponent> ent, ref MosaicPlaceMessage args)
    {
        if (!TryGetWork(ent, out var server, out var printout, out var tech, out var board) ||
            !_proto.TryIndex(args.Field, out var field))
        {
            return;
        }

        var cell = args.Cell;
        if (!board.GetCells().Contains(cell) ||
            board.Endpoints.Any(e => e.Pos == cell) ||
            printout.Comp.Placement.ContainsKey(cell))
        {
            return;
        }

        if (!_data.TrySpend(server, field.ID, _mosaic.GetCellCost(tech)))
        {
            UpdateUi(ent, Loc.GetString("research-mosaic-place-nodata", ("field", Loc.GetString(field.Name))), true);
            return;
        }

        printout.Comp.Placement[cell] = field.ID;
        Dirty(printout);
        UpdateUi(ent);
    }

    private void OnRemove(Entity<ResearchMosaicConsoleComponent> ent, ref MosaicRemoveMessage args)
    {
        if (!TryGetWork(ent, out var server, out var printout, out var tech, out _))
            return;

        TakeOff(server, printout, tech, args.Cell);
        UpdateUi(ent);
    }

    private void OnClear(Entity<ResearchMosaicConsoleComponent> ent, ref MosaicClearMessage args)
    {
        if (!TryGetWork(ent, out var server, out var printout, out var tech, out _))
            return;

        foreach (var cell in printout.Comp.Placement.Keys.ToList())
        {
            TakeOff(server, printout, tech, cell);
        }

        UpdateUi(ent);
    }

    /// <summary>Снятые данные теряются, если не изучено их восстановление.</summary>
    private void TakeOff(
        Entity<ResearchDataStorageComponent> server,
        Entity<ResearchPrintoutComponent> printout,
        TechnologyPrototype tech,
        Vector2i cell)
    {
        if (!printout.Comp.Placement.Remove(cell, out var field))
            return;

        Dirty(printout);
        if (HasRefund(server) && _random.Prob(RefundChance))
            _data.AddData(server, field, _mosaic.GetCellCost(tech));
    }

    private bool HasRefund(EntityUid server)
    {
        if (!TryComp<TechnologyDatabaseComponent>(server, out var database))
            return false;

        foreach (var id in database.UnlockedTechnologies)
        {
            if (_proto.TryIndex(id, out var tech) && tech.GrantsMosaicRefund)
                return true;
        }

        return false;
    }

    private void OnCombine(Entity<ResearchMosaicConsoleComponent> ent, ref MosaicCombineMessage args)
    {
        if (!this.IsPowered(ent, EntityManager) ||
            !_data.TryGetDataServer(ent, out var server) ||
            !_proto.HasIndex(args.A) ||
            !_proto.HasIndex(args.B) ||
            args.A == args.B)
        {
            return;
        }

        var pool = _data.GetAvailable(server);
        var amount = Math.Clamp(args.Amount, 1, MaxCombineAmount);
        amount = Math.Min(amount, Math.Min(pool.GetValueOrDefault(args.A), pool.GetValueOrDefault(args.B)));
        if (amount < 1)
        {
            UpdateUi(ent, Loc.GetString("research-mosaic-draft-nodata"), true);
            return;
        }

        if (!_mosaic.TryGetCombination(args.A, args.B, out var result))
        {
            // Ошибка стоит одной единицы, сколько бы ни пытались соединить.
            _data.TrySpend(server, args.A, 1);
            _data.TrySpend(server, args.B, 1);
            UpdateUi(ent, Loc.GetString("research-mosaic-draft-fail"), true);
            return;
        }

        if (!_data.HasRoom(server, new[] { result }))
        {
            UpdateUi(ent, Loc.GetString("research-mosaic-draft-noroom"), true);
            return;
        }

        _data.TrySpend(server, args.A, amount);
        _data.TrySpend(server, args.B, amount);
        _data.AddData(server, result, amount);
        UpdateUi(ent, Loc.GetString("research-mosaic-draft-success",
            ("field", Loc.GetString(_proto.Index(result).Name)),
            ("amount", amount)));
    }

    private void OnSubmit(Entity<ResearchMosaicConsoleComponent> ent, ref MosaicSubmitMessage args)
    {
        if (!TryGetWork(ent, out var server, out var printout, out var tech, out var board) ||
            !TryComp<TechnologyDatabaseComponent>(server, out var database))
        {
            return;
        }

        if (!_data.IsAvailable(server, database, tech))
        {
            UpdateUi(ent, Loc.GetString("research-mosaic-fail-notavailable"), true);
            return;
        }

        var placed = new Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>>(printout.Comp.Placement);
        foreach (var endpoint in board.Endpoints)
        {
            placed[endpoint.Pos] = endpoint.Field;
        }

        if (!_mosaic.IsSolved(board, placed))
        {
            UpdateUi(ent, Loc.GetString("research-mosaic-fail-invalid"), true);
            return;
        }

        printout.Comp.Fixed = true;
        Dirty(printout);
        _research.AddTechnology(server, tech);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):player} unlocked {tech.ID} by solving its matrix at {ToPrettyString(ent)}, for server {ToPrettyString(server)}.");
        _audio.PlayPvs(ent.Comp.UnlockSound, ent);

        if (TryComp<ResearchConsoleComponent>(ent, out var console) && !_emag.CheckFlag(ent, EmagType.Interaction))
        {
            var identity = new TryGetIdentityShortInfoEvent(ent, args.Actor);
            RaiseLocalEvent(identity);
            var message = Loc.GetString("research-mosaic-unlock-broadcast",
                ("technology", Loc.GetString(tech.Name)),
                ("approver", identity.Title ?? string.Empty));
            _radio.SendRadioMessage(ent, message, console.AnnouncementChannel, ent, escapeMarkup: false);
        }

        UpdateUi(ent, Loc.GetString("research-mosaic-success"));
    }

    /// <summary>Всё, что нужно для работы с матрицей: питание, сервер данных и нерешённый отчёт в слоте.</summary>
    private bool TryGetWork(
        EntityUid console,
        out Entity<ResearchDataStorageComponent> server,
        out Entity<ResearchPrintoutComponent> printout,
        out TechnologyPrototype tech,
        out MosaicBoard board)
    {
        server = default;
        printout = default;
        tech = default!;
        board = default!;
        if (!this.IsPowered(console, EntityManager) ||
            !_data.TryGetDataServer(console, out server) ||
            !TryGetPrintout(console, out printout) ||
            printout.Comp.Fixed ||
            printout.Comp.Board is not { } found ||
            !_proto.TryIndex(printout.Comp.Tech, out var foundTech))
        {
            return false;
        }

        board = found;
        tech = foundTech;
        return true;
    }

    private bool TryGetPrintout(EntityUid console, out Entity<ResearchPrintoutComponent> printout)
    {
        printout = default;
        if (_itemSlots.GetItemOrNull(console, PrintoutSlot) is not { } item ||
            !TryComp<ResearchPrintoutComponent>(item, out var comp))
        {
            return false;
        }

        printout = (item, comp);
        return true;
    }

    private void UpdateUi(EntityUid console, string? status = null, bool statusIsError = false)
    {
        if (!_ui.IsUiOpen(console, ResearchMosaicUiKey.Key))
            return;

        var data = _data.TryGetDataServer(console, out var server)
            ? _data.GetAvailable(server)
            : new Dictionary<ProtoId<ResearchFieldPrototype>, int>();

        TryGetPrintout(console, out var printout);
        _ui.SetUiState(console,
            ResearchMosaicUiKey.Key,
            new ResearchMosaicBuiState(
                data,
                printout.Comp?.Tech,
                printout.Comp?.Board,
                printout.Comp?.Placement,
                printout.Comp?.Fixed ?? false,
                status,
                statusIsError));
    }
}
