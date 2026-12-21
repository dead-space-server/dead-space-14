// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.DeadSpace.Surgery;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private bool TryStockWorkbench(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || EntityManager.IsQueuedForDeletion(args.Used) ||
            !CanOperate(lab, GeneticsUiKey.Laboratory, args.User))
            return false;

        var id = MetaData(args.Used).EntityPrototype?.ID;
        if (id == "Syringe" && TryComp<InjectorComponent>(args.Used, out var injector) &&
            _solutions.TryGetSolution(args.Used, injector.SolutionName, out _, out var contents) && contents.Volume == 0)
            lab.Comp.Syringes++;
        else if (id == "ResearchDisk" || id == "GeneticsGenomeCassette" &&
                 TryComp<GenomeCassetteComponent>(args.Used, out var disk) && disk.Record == null)
            lab.Comp.Disks++;
        else
            return false;

        args.Handled = true;
        QueueDel(args.Used);
        _popup.PopupEntity(Loc.GetString("genetics-restocked", ("syringes", lab.Comp.Syringes),
            ("disks", lab.Comp.Disks)), lab.Owner, args.User);
        Refresh(lab);
        return true;
    }

    private static readonly ProtoId<SurgeryGraftPrototype> GraftRules = "Default";

    private string DescribeSolution(Solution contents, Solution? blood = null)
    {
        var cells = blood != null && _prototypes.TryIndex(GraftRules, out var rules)
            ? rules.Cells : null;
        return string.Join("\n", contents.Contents
            .Where(item => blood?.ContainsPrototype(item.Reagent.Prototype) != true &&
                (string.IsNullOrEmpty(cells) || !item.Reagent.Prototype.StartsWith(cells, StringComparison.Ordinal)))
            .GroupBy(item => item.Reagent.Prototype)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => Loc.GetString("genetics-reagent-amount",
                ("name", _prototypes.Index<ReagentPrototype>(group.Key).LocalizedName),
                ("amount", group.Sum(item => item.Quantity.Float()).ToString("0.##")))));
    }

    private GeneticsMedication ReadMedication(GeneticsWorkbenchComponent lab, EntityUid? patient)
    {
        var available = 0f;
        var reservoir = string.Empty;
        var circulating = string.Empty;
        if (lab.ChamberEntity is { } chamber &&
            _solutions.TryGetSolution(chamber, "medication", out _, out var solution))
        {
            reservoir = DescribeSolution(solution);
            available = solution.Volume.Float();
        }

        var injectable = false;
        if (patient is { } uid && TryComp<BloodstreamComponent>(uid, out var blood) &&
            _solutions.TryGetInjectableSolution(uid, out _, out var chemicals))
        {
            circulating = DescribeSolution(chemicals, blood.BloodReferenceSolution);
            injectable = !_mobs.IsDead(uid);
        }

        return new(reservoir, circulating, available, injectable);
    }

    private string InjectMedication(Entity<GeneticsWorkbenchComponent> lab, EntityUid actor, EntityUid patient, int dose)
    {
        if (dose is < 1 or > 100 || lab.Comp.ChamberEntity is not { } chamber ||
            !HasComp<BloodstreamComponent>(patient) || _mobs.IsDead(patient) ||
            !_solutions.TryGetSolution(chamber, "medication", out var reservoir, out var mixture) ||
            !_solutions.TryGetInjectableSolution(patient, out var destination, out var chemicals) ||
            mixture.Volume < dose || chemicals.AvailableVolume < dose)
            return "genetics-inject-failed";

        var portion = _solutions.SplitSolution(reservoir.Value, dose);
        if (!_solutions.TryAddSolution(destination.Value, portion))
        {
            _solutions.TryAddSolution(reservoir.Value, portion);
            return "genetics-inject-failed";
        }

        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(actor)} injected {dose} units of {portion} into {ToPrettyString(patient)} using {ToPrettyString(chamber)}");
        return "genetics-injected";
    }
}
