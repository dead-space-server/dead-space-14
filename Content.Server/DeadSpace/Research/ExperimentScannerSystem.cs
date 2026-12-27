// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Anomaly;
using Content.Server.DeadSpace.Research.Components;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Research;

public sealed partial class ExperimentScannerSystem : EntitySystem
{
    [Dependency] private AnomalyResonanceSystem _resonance = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ResearchDataSystem _data = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ExperimentScannerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ExperimentScannerComponent, ExperimentScanDoAfterEvent>(OnScanned);
    }

    private void OnAfterInteract(Entity<ExperimentScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            args.User,
            ent.Comp.ScanDelay,
            new ExperimentScanDoAfterEvent(),
            ent,
            target,
            ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnScanned(Entity<ExperimentScannerComponent> ent, ref ExperimentScanDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        if (!_data.TryGetDataServer(ent, out var server))
        {
            Deny(ent, args.User, "experiment-scanner-no-server");
            return;
        }

        var matched = false;
        ResearchExperimentPrototype? needsField = null;
        foreach (var experiment in _proto.EnumeratePrototypes<ResearchExperimentPrototype>())
        {
            if (_data.IsCompleted(server, experiment.ID) || !Matches(experiment, target))
                continue;

            if (experiment.Resonance is { } field && !_resonance.IsInField(target, field))
            {
                needsField ??= experiment;
                continue;
            }

            matched = true;
            // Иначе награда за последний образец пропала бы.
            if (!_data.HasRoom(server, experiment.Reward.Keys))
            {
                Deny(ent, args.User, "research-disks-full");
                return;
            }

            if (!_data.AddSample(server, experiment, GetSample(experiment, target)))
                continue;

            var key = _data.IsCompleted(server, experiment.ID) ? "experiment-scanner-completed" : "experiment-scanner-accepted";
            _popup.PopupEntity(Loc.GetString(key,
                    ("experiment", Loc.GetString(experiment.Name)),
                    ("count", _data.GetProgress(server, experiment.ID)),
                    ("total", experiment.Count)),
                target,
                args.User,
                PopupType.Medium);
            _audio.PlayPvs(ent.Comp.AcceptSound, ent);
            return;
        }

        if (needsField != null)
        {
            Deny(ent,
                args.User,
                "experiment-scanner-no-field",
                ("experiment", Loc.GetString(needsField.Name)),
                ("condition", needsField.Condition is { } condition ? Loc.GetString(condition) : string.Empty));
            return;
        }

        Deny(ent, args.User, matched ? "experiment-scanner-duplicate" : "experiment-scanner-no-match");
    }

    private void Deny(Entity<ExperimentScannerComponent> ent, EntityUid user, string message, params (string, object)[] args)
    {
        _popup.PopupEntity(Loc.GetString(message, args), ent, user);
        _audio.PlayPvs(ent.Comp.DenySound, ent);
    }

    private bool Matches(ResearchExperimentPrototype experiment, EntityUid target)
    {
        if (experiment.State is { } state && (!TryComp<MobStateComponent>(target, out var mob) || mob.CurrentState != state))
            return false;

        return _whitelist.IsValid(experiment.Whitelist, target);
    }

    /// <summary>По этой строке образцы отличаются друг от друга.</summary>
    private string GetSample(ResearchExperimentPrototype experiment, EntityUid target)
    {
        if (!experiment.UniqueKinds)
            return target.ToString();

        if (TryComp<HumanoidAppearanceComponent>(target, out var humanoid))
            return humanoid.Species;

        return Prototype(target)?.ID ?? target.ToString();
    }
}
