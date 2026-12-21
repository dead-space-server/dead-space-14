// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Surgery;

public sealed partial class SurgeryMannequinSystem
{
    [Dependency] private LimbWoundSystem _limbs = default!;
    [Dependency] private SurgeryLimbPort _port = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly string[] Parts =
    {
        "head", "torso", "arm-left", "arm-right", "leg-left", "leg-right",
        "hand-left", "hand-right", "foot-left", "foot-right", "groin",
    };

    private string Part(LimbZone zone) => Loc.GetString("limb-doll-short-" + Parts[(int) zone]);

    public static void RecordMistake(SurgeryMannequinComponent? mannequin, int amount)
    {
        if (mannequin?.Examiner != null)
            mannequin.Mistakes += Math.Clamp(amount, 0, 12);
    }

    private void Training(Entity<SurgeryMannequinComponent> ent, string species, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp<LimbBodyComponent>(ent, out var limbs))
            return;

        var teacher = args.User;
        var zone = ent.Comp.PracticeZone;
        var parts = new VerbCategory("ds-training-zone", null);
        var injury = new VerbCategory("ds-training-injury", null);
        var scenarios = new VerbCategory("ds-training-cases", null);

        void Add(string text, Action act, VerbCategory? category = null)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = text,
                Category = category,
                Act = () =>
                {
                    if (!TerminatingOrDeleted(ent) && (ent.Comp.Examiner == null || teacher == ent.Comp.Examiner))
                        act();
                },
            });
        }

        for (var i = 0; i < Parts.Length; i++)
        {
            var picked = (LimbZone) i;
            if (Available(limbs, picked))
                Add(Part(picked), () => ent.Comp.PracticeZone = picked, parts);
        }

        if (Available(limbs, zone))
        {
            foreach (var kind in Injuries(limbs, zone))
                Add(Part(zone) + ": " + Loc.GetString("ds-training-" + kind), () => Hurt(ent, zone, kind), injury);
        }

        foreach (var organ in Enum.GetValues<LimbOrgan>())
        {
            if ((limbs.Present & (LimbOrganMask) (1 << (int) organ)) == 0
                || !Available(limbs, LimbOrganHomes.Home(organ)))
                continue;
            var name = SurgerySpeciesPrototype.OrganName(_prototype, species, organ.ToString());
            Add(Loc.GetString("ds-training-rupture", ("organ", name)), () =>
                _limbs.ApplyOrganEdit(ent, organ, new LimbOrganEdit { SetRuptured = true, Ruptured = true }), injury);
        }

        Add(Loc.GetString("ds-training-random"), () => Scenario(ent, limbs, "random"), scenarios);
        Add(Loc.GetString("ds-training-shots"), () => Scenario(ent, limbs, "shots"), scenarios);
        Add(Loc.GetString("ds-training-blast"), () => Scenario(ent, limbs, "blast"), scenarios);
        if (!limbs.Soft && limbs.Bleeds)
            Add(Loc.GetString("ds-training-air"), () => Scenario(ent, limbs, "air"), scenarios);

        Add(Loc.GetString("ds-training-reset"), () => ResetTraining(ent));
        if (ent.Comp.Examiner == null)
        {
            Add(Loc.GetString("ds-training-start"), () =>
            {
                ent.Comp.Examiner = teacher;
                ent.Comp.Mistakes = 0;
                _popup.PopupEntity(Loc.GetString("ds-training-started"), ent, teacher);
            });
        }
        else
        {
            Add(Loc.GetString("ds-training-report"), () =>
            {
                var left = Remaining(ent, limbs, species);
                var result = left.Count == 0 ? Loc.GetString("ds-training-clear") : string.Join(", ", left);
                _popup.PopupEntity(Loc.GetString("ds-training-summary", ("errors", ent.Comp.Mistakes), ("left", result)), ent, teacher);
            });
            Add(Loc.GetString("ds-training-end"), () => ent.Comp.Examiner = null);
        }
    }

    public void ResetTraining(Entity<SurgeryMannequinComponent> ent)
    {
        _port.Restore(ent);
        _damage.SetDamage(ent.Owner, new DamageSpecifier());
        ent.Comp.Mistakes = 0;
        Hold(ent);
    }

    private static bool Available(LimbBodyComponent limbs, LimbZone zone)
    {
        var index = LimbWoundRules.Index(zone);
        return (uint) index < (uint) limbs.Zones.Count && !limbs.Zones[index].Severed;
    }

    private static IEnumerable<string> Injuries(LimbBodyComponent body, LimbZone zone)
    {
        yield return "shard";
        yield return "wound";
        if (!body.Soft && zone != LimbZone.Groin)
        {
            yield return "crack";
            yield return "fracture";
            yield return "open";
        }

        if (body.Bleeds && !body.Soft)
            yield return "bleed";
    }

    private void Hurt(EntityUid patient, LimbZone zone, string injury)
    {
        _limbs.ApplyEdit(patient, zone, injury switch
        {
            "shard" => new LimbEdit { SetEmbedded = true, Embedded = true },
            "crack" => new LimbEdit { SetBone = true, Bone = LimbWoundRules.StrainBone },
            "fracture" => new LimbEdit { SetBone = true, Bone = LimbWoundRules.BreakBone },
            "open" => new LimbEdit { SetBone = true, Bone = LimbWoundRules.BreakBone, SetFlesh = true, Flesh = LimbWoundRules.StrainFlesh },
            "bleed" => new LimbEdit { SetBleed = true, Bleed = 2f },
            _ => new LimbEdit { SetFlesh = true, Flesh = LimbWoundRules.BreakFlesh },
        });
    }

    private void Scenario(EntityUid patient, LimbBodyComponent limbs, string scenario)
    {
        var zones = Enumerable.Range(0, Parts.Length).Select(i => (LimbZone) i).Where(z => Available(limbs, z)).ToList();
        _random.Shuffle(zones);
        if (scenario == "air" && zones.Remove(LimbZone.Torso))
            zones.Insert(0, LimbZone.Torso);
        for (var i = 0; i < Math.Min(3, zones.Count); i++)
        {
            var zone = zones[i];
            var allowed = Injuries(limbs, zone).ToList();
            var kind = scenario switch
            {
                "shots" => i == 2 ? "bleed" : "shard",
                "blast" => i == 0 ? "open" : "shard",
                "air" => i == 0 ? "fracture" : "bleed",
                _ => _random.Pick(allowed),
            };
            Hurt(patient, zone, allowed.Contains(kind) ? kind : "wound");
        }
    }

    private List<string> Remaining(EntityUid patient, LimbBodyComponent limbs, string species)
    {
        var results = new List<string>();
        for (var i = 0; i < Parts.Length; i++)
        {
            var zone = (LimbZone) i;
            var index = LimbWoundRules.Index(zone);
            if ((uint) index >= (uint) limbs.Zones.Count)
                continue;
            var part = limbs.Zones[index];
            var kinds = new List<string>();
            if (part.Severed)
                kinds.Add("lost");
            if (part.Bone >= LimbWoundRules.StrainBone)
                kinds.Add(part.Bone >= LimbWoundRules.BreakBone ? "fracture" : "crack");
            if (part.Flesh >= LimbWoundRules.StrainFlesh)
                kinds.Add("wound");
            if (part.Bleed > 0f)
                kinds.Add("bleed");
            if (part.Embedded)
                kinds.Add("shard");
            if (kinds.Count > 0)
                results.Add(Part(zone) + ": " + string.Join(", ", kinds.Select(k => Loc.GetString("ds-training-" + k))));
        }

        foreach (var organ in Enum.GetValues<LimbOrgan>())
        {
            if ((limbs.Present & (LimbOrganMask) (1 << (int) organ)) == 0 || (int) organ >= limbs.Organs.Count)
                continue;
            var state = limbs.Organs[(int) organ];
            if (state.Ruptured || state.Missing || state.Damage > 0f)
                results.Add(SurgerySpeciesPrototype.OrganName(_prototype, species, organ.ToString()));
        }

        if (TryComp<SurgerySiteComponent>(patient, out var site) && !site.Done)
            results.Add(Loc.GetString("ds-training-unfinished"));
        return results;
    }
}
