// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;

namespace Content.Server.DeadSpace.Surgery;

public sealed partial class SurgerySystem
{
    private bool CanContinue(EntityUid patient, SurgerySiteComponent site, SurgeryOperationPrototype operation)
    {
        return site.Part.Length == 0 && !operation.Field && !operation.Whole && !operation.Stump
            && (IsOpening(patient, site.Zone, operation)
                || operation.When.Length > 0 && operation.Steps.Count > 0
                && operation.Steps[0].Verb is SurgeryVerbKind.Incise or SurgeryVerbKind.Chop);
    }

    private static void ContinueWith(SurgerySiteComponent site, SurgeryOperationPrototype next)
    {
        site.Queued = next.ID;
        site.Step = SurgeryProcedure.CatchUp(next.Steps, site.Layers, 0);
        site.CloseStep = 0;
        site.Rolled = 255;
        site.Chosen = 255;
        site.Clamped = false;
        site.ConsumedOrgan = false;
        site.Sterile = next.Sterile;
        site.Revision++;
    }

    private IEnumerable<SurgeryOperationPrototype> RemainingCare(EntityUid patient, EntityUid user, SurgerySiteComponent site)
    {
        foreach (var next in _prototype.EnumeratePrototypes<SurgeryOperationPrototype>())
        {
            if (next.When.Length == 0 || site.Treated.Contains(next.ID) || !CanContinue(patient, site, next)
                || !SurgeryConditions.Order.Contains(next.When)
                || !SelfOk(user, patient, site.Zone, next.ID) || !FitsAsked(patient, user, site.Zone, next)
                || Covered(patient, site.Zone, site.Part, next.ID))
                continue;

            if (next.When == "Worn" && TryComp<LimbBodyComponent>(patient, out var limbs))
            {
                var pool = LimbWoundRules.HealthFor(site.Zone, limbs);
                var state = limbs.Zones[LimbWoundRules.Index(site.Zone)];
                if (state.Health + site.Cut * pool >= pool * SurgeryConditions.WornBelow)
                    continue;
            }

            if (SurgeryProcedure.CatchUp(next.Steps, site.Layers, 0) < next.Steps.Count)
                yield return next;
        }
    }

    private static bool NeedsBoneAccess(SurgeryOperationPrototype operation)
    {
        return operation.Steps.Exists(step => step is { Layer: SurgeryLayerKind.Bone, Verb: SurgeryVerbKind.SawBone });
    }

    private void DeferFixation(EntityUid patient, EntityUid user, SurgerySiteComponent site)
    {
        var deep = RemainingCare(patient, user, site).Where(NeedsBoneAccess)
            .OrderBy(operation => Array.IndexOf(SurgeryConditions.Order, operation.When)).FirstOrDefault();
        if (deep != null)
            ContinueWith(site, deep);
    }

    internal bool FollowCare(EntityUid patient, EntityUid user, SurgerySiteComponent site,
        SurgeryOperationPrototype finished, EntityUid? held)
    {
        if (!CanContinue(patient, site, finished) || site.Step < finished.Steps.Count || !WoundOpen(site))
            return false;

        site.Treated.Add(finished.ID);
        if (finished.Steps[^1] is { Verb: SurgeryVerbKind.Stanch, Layer: SurgeryLayerKind.Cavity })
        {
            foreach (var same in RemainingCare(patient, user, site).ToArray())
            {
                if (same.Steps is not [{ Verb: SurgeryVerbKind.Incise }, { Verb: SurgeryVerbKind.Retract },
                        { Verb: SurgeryVerbKind.Stanch, Layer: SurgeryLayerKind.Cavity, Need.Count: 0 } action]
                    || SurgeryProcedure.CatchUp(same.Steps, site.Layers, 0) != 2)
                    continue;

                site.Treated.Add(same.ID);
                if (action.Effect.Length == 0)
                    continue;

                var effect = new SurgeryEffectEvent(user, held, action.Effect);
                RaiseLocalEvent(patient, ref effect);
                _adminLog.Add(LogType.Surgery, LogImpact.Low, $"{ToPrettyString(user):user} applied {action.Effect} on {site.Zone} of {ToPrettyString(patient):target}");
            }
        }

        var next = RemainingCare(patient, user, site)
            .OrderByDescending(NeedsBoneAccess)
            .ThenBy(operation => operation.Steps[^1].Verb == SurgeryVerbKind.MendBone)
            .ThenBy(operation => Array.IndexOf(SurgeryConditions.Order, operation.When))
            .FirstOrDefault();
        if (next == null)
            return false;

        ContinueWith(site, next);
        return true;
    }
}
