// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Research.Components;
using Content.Server.GameTicking;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Components;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Research;

/// <summary>
/// Древо технологий на консоли НИО. «Изучить» печатает отчёт с матрицей.
/// </summary>
public sealed partial class ResearchPrinterSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private ResearchDataSystem _data = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<ResearchPrinterComponent>(ResearchPrinterUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<PrintResearchMessage>(OnPrint);
            subs.Event<OpenResearchMosaicMessage>(OnOpenMosaic);
        });
        SubscribeLocalEvent<ResearchPrinterComponent, TechnologyDatabaseModifiedEvent>(OnDatabaseModified);
        SubscribeLocalEvent<ResearchPrinterComponent, ResearchRegistrationChangedEvent>(OnRegistrationChanged);
        SubscribeLocalEvent<ResearchPrinterComponent, ResearchDataChangedEvent>(OnDataChanged);
    }

    private void OnOpened(Entity<ResearchPrinterComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnDatabaseModified(Entity<ResearchPrinterComponent> ent, ref TechnologyDatabaseModifiedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnRegistrationChanged(Entity<ResearchPrinterComponent> ent, ref ResearchRegistrationChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnDataChanged(Entity<ResearchPrinterComponent> ent, ref ResearchDataChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnOpenMosaic(Entity<ResearchPrinterComponent> ent, ref OpenResearchMosaicMessage args)
    {
        if (HasComp<ResearchMosaicConsoleComponent>(ent))
            _ui.OpenUi(ent.Owner, ResearchMosaicUiKey.Key, args.Actor);
    }

    private void OnPrint(Entity<ResearchPrinterComponent> ent, ref PrintResearchMessage args)
    {
        if (_timing.CurTime < ent.Comp.NextPrint ||
            !this.IsPowered(ent, EntityManager) ||
            !_proto.TryIndex(args.Tech, out var tech) ||
            !_data.TryGetDataServer(ent, out var server) ||
            !TryComp<TechnologyDatabaseComponent>(server, out var database) ||
            !_data.IsAvailable(server, database, tech))
        {
            return;
        }

        if (TryComp<AccessReaderComponent>(ent, out var access) && !_access.IsAllowed(args.Actor, ent, access))
        {
            _popup.PopupEntity(Loc.GetString("research-console-no-access-popup"), ent, args.Actor);
            return;
        }

        ent.Comp.NextPrint = _timing.CurTime + ent.Comp.PrintCooldown;

        var printout = Spawn(ent.Comp.PrintoutProto, Transform(ent).Coordinates);
        var comp = EnsureComp<ResearchPrintoutComponent>(printout);
        comp.Tech = tech.ID;
        comp.Board = _data.GetBoard(server, tech);
        Dirty(printout, comp);

        _paper.SetContent(printout, Loc.GetString("research-printout-content",
            ("tech", Loc.GetString(tech.Name)),
            ("time", _ticker.RoundDuration().ToString(@"hh\:mm\:ss"))));

        _audio.PlayPvs(ent.Comp.PrintSound, ent);
    }

    private void UpdateUi(EntityUid console)
    {
        if (!_ui.IsUiOpen(console, ResearchPrinterUiKey.Key))
            return;

        var available = new List<ProtoId<TechnologyPrototype>>();
        var unlocked = new List<ProtoId<TechnologyPrototype>>();
        var revealed = new List<ProtoId<TechnologyPrototype>>();
        var disciplines = new List<ProtoId<TechDisciplinePrototype>>();
        var experiments = new Dictionary<ProtoId<ResearchExperimentPrototype>, int>();
        if (_data.TryGetDataServer(console, out var server) &&
            TryComp<TechnologyDatabaseComponent>(server, out var database))
        {
            unlocked.AddRange(database.UnlockedTechnologies);
            disciplines.AddRange(database.SupportedDisciplines);
            revealed.AddRange(server.Comp.Revealed);
            foreach (var tech in _proto.EnumeratePrototypes<TechnologyPrototype>())
            {
                if (_data.IsAvailable(server, database, tech))
                    available.Add(tech.ID);
            }

            foreach (var (experiment, scanned) in server.Comp.Experiments)
            {
                experiments[experiment] = scanned.Count;
            }
        }

        _ui.SetUiState(console,
            ResearchPrinterUiKey.Key,
            new ResearchPrinterState(
                available,
                unlocked,
                revealed,
                disciplines,
                experiments,
                HasComp<ResearchMosaicConsoleComponent>(console)));
    }
}
