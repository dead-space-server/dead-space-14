using Content.Server.DeadSpace.Research; // DS14
using Content.Server.Research.Systems;
using Content.Server.Research.TechnologyDisk.Components;
using Content.Server.UserInterface;
using Content.Shared.DeadSpace.Research; // DS14
using Content.Shared.DeadSpace.Research.Prototypes; // DS14
using Content.Shared.Research;
using Content.Shared.Research.Components;
using Content.Shared.UserInterface;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes; // DS14
using Robust.Shared.Timing;

namespace Content.Server.Research.TechnologyDisk.Systems;

public sealed partial class DiskConsoleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    // DS14-start
    [Dependency] private ResearchDataSystem _data = default!;

    /// <summary>Чем платят за диск на серверах, которые копят данные вместо очков.</summary>
    private static readonly ProtoId<ResearchFieldPrototype> DiskField = "FieldInformation";
    // DS14-end

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<DiskConsoleComponent, DiskConsolePrintDiskMessage>(OnPrintDisk);
        SubscribeLocalEvent<DiskConsoleComponent, ResearchServerPointsChangedEvent>(OnPointsChanged);
        SubscribeLocalEvent<DiskConsoleComponent, ResearchRegistrationChangedEvent>(OnRegistrationChanged);
        SubscribeLocalEvent<DiskConsoleComponent, ResearchDataChangedEvent>(OnDataChanged); // DS14
        SubscribeLocalEvent<DiskConsoleComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);

        SubscribeLocalEvent<DiskConsolePrintingComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DiskConsolePrintingComponent, DiskConsoleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var printing, out var console, out var xform))
        {
            if (printing.FinishTime > _timing.CurTime)
                continue;

            RemComp(uid, printing);
            Spawn(console.DiskPrototype, xform.Coordinates);
        }
    }

    private void OnPrintDisk(EntityUid uid, DiskConsoleComponent component, DiskConsolePrintDiskMessage args)
    {
        if (HasComp<DiskConsolePrintingComponent>(uid))
            return;

        if (!_research.TryGetClientServer(uid, out var server, out var serverComp))
            return;

        // DS14-start
        if (_data.TryGetDataServer(uid, out var dataServer))
        {
            if (!_data.TrySpend(dataServer, DiskField, GetDataPrice(component)))
                return;
        }
        else
        {
            if (serverComp.Points < component.PricePerDisk)
                return;

            _research.ModifyServerPoints(server.Value, -component.PricePerDisk, serverComp);
        }
        // DS14-end
        _audio.PlayPvs(component.PrintSound, uid);

        var printing = EnsureComp<DiskConsolePrintingComponent>(uid);
        printing.FinishTime = _timing.CurTime + component.PrintDuration;
        UpdateUserInterface(uid, component);
    }

    private void OnPointsChanged(EntityUid uid, DiskConsoleComponent component, ref ResearchServerPointsChangedEvent args)
    {
        UpdateUserInterface(uid, component);
    }

    // DS14-start
    private void OnDataChanged(EntityUid uid, DiskConsoleComponent component, ref ResearchDataChangedEvent args)
    {
        UpdateUserInterface(uid, component);
    }

    private static int GetDataPrice(DiskConsoleComponent component)
    {
        return Math.Max(1, component.PricePerDisk / SharedResearchMosaicSystem.PointsPerData);
    }
    // DS14-end

    private void OnRegistrationChanged(EntityUid uid, DiskConsoleComponent component, ref ResearchRegistrationChangedEvent args)
    {
        UpdateUserInterface(uid, component);
    }

    private void OnBeforeUiOpen(EntityUid uid, DiskConsoleComponent component, BeforeActivatableUIOpenEvent args)
    {
        UpdateUserInterface(uid, component);
    }

    public void UpdateUserInterface(EntityUid uid, DiskConsoleComponent? component = null)
    {
        if (!Resolve(uid, ref component, false))
            return;

        var totalPoints = 0;
        if (_research.TryGetClientServer(uid, out _, out var server))
        {
            totalPoints = server.Points;
        }

        // DS14-start
        var price = component.PricePerDisk;
        var usesData = _data.TryGetDataServer(uid, out var dataServer);
        if (usesData)
        {
            totalPoints = _data.GetAvailable(dataServer).GetValueOrDefault(DiskField);
            price = GetDataPrice(component);
        }
        // DS14-end

        var canPrint = !(TryComp<DiskConsolePrintingComponent>(uid, out var printing) && printing.FinishTime >= _timing.CurTime) &&
                       totalPoints >= price; // DS14

        var state = new DiskConsoleBoundUserInterfaceState(totalPoints, price, canPrint) { UsesData = usesData }; // DS14
        _ui.SetUiState(uid, DiskConsoleUiKey.Key, state);
    }

    private void OnShutdown(EntityUid uid, DiskConsolePrintingComponent component, ComponentShutdown args)
    {
        UpdateUserInterface(uid);
    }
}
