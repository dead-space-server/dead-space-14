// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Surgery;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Chat;
using Content.Shared.Chemistry;
using Content.Shared.Buckle.Components;
using Content.Shared.Camera;
using Content.Shared.Body.Part;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Flash;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Speech;
using Content.Shared.Tag;
using Content.Shared.Wall;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private SurgeryCavitySystem _cavity = default!;
    [Dependency] private TagSystem _dietTags = default!;
    private static readonly ProtoId<TagPrototype> SoupTag = "Soup";
    private static readonly ProtoId<ReagentPrototype> Protein = "Protein";
    [Dependency] private SharedRottingSystem _dietRotting = default!;

    private void InitializeInheritedEffects()
    {
        SubscribeLocalEvent<GenomeComponent, GeneticPocketEvent>(OnPocket);
        SubscribeLocalEvent<GenomeComponent, GeneticStopwatchEvent>(OnStopwatch);
        SubscribeLocalEvent<GenomeComponent, GeneticSonarEvent>(OnGeneticSonar);
        SubscribeLocalEvent<GenomeComponent, IngestingEvent>(OnGeneticIngestion);
        SubscribeLocalEvent<GenomeComponent, ReactionEntityEvent>(OnLiquidContact);
        SubscribeLocalEvent<GenomeComponent, EmoteEvent>(OnGeneticEmote);
        SubscribeLocalEvent<GeneticDistanceVisionComponent, GetEyePvsScaleEvent>(OnDistanceVision);
        SubscribeLocalEvent<GenomeComponent, AfterFlashedEvent>(OnGeneticFlash);
        SubscribeLocalEvent<GenomeComponent, AccentGetEvent>(OnGeneticSpeech);
    }

    private void OnPocket(Entity<GenomeComponent> ent, ref GeneticPocketEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain) || !TryComp<SurgeryCavityComponent>(ent, out var cavity))
            return;

        if (cavity.Holds(LimbZone.Groin))
        {
            if (ent.Comp.Pocket == null || GetNetEntity(ent.Comp.Pocket.Value) != cavity.AbdomenItem ||
                !_cavity.TryWithdraw(ent, LimbZone.Groin, ent))
                return;
            ent.Comp.Pocket = null;
        }
        else
        {
            if (!_hands.TryGetActiveItem((ent.Owner, null), out var item) || HasComp<MobStateComponent>(item) ||
                HasComp<Content.Shared.Storage.StorageComponent>(item) ||
                !_cavity.TryLodge(ent, LimbZone.Groin, item.Value, ent))
                return;
            ent.Comp.Pocket = item;
        }
        ChargeAbility(ent, args, strain);
    }

    private void UpdateInheritedEffects(EntityUid patient, GenomeComponent genome)
    {
        if (!genome.Phenotypes.Contains("GeneticsPocket") && genome.Pocket is { } held)
        {
            if (Exists(held) && TryComp<SurgeryCavityComponent>(patient, out var cavity) &&
                GetNetEntity(held) == cavity.AbdomenItem)
                _cavity.TryWithdraw(patient, LimbZone.Groin, patient);
            genome.Pocket = null;
        }

        if (!genome.Phenotypes.Contains("GeneticsStopwatch"))
            genome.Stopwatch = null;
    }

    private void OnStopwatch(Entity<GenomeComponent> ent, ref GeneticStopwatchEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;
        var now = _timing.CurTime;
        var text = ent.Comp.Stopwatch is { } started
            ? Loc.GetString("genetics-stopwatch-stopped", ("seconds", Math.Round((now - started).TotalSeconds, 1)))
            : Loc.GetString("genetics-stopwatch-started");
        ent.Comp.Stopwatch = ent.Comp.Stopwatch.HasValue ? null : now;
        _popup.PopupEntity(text, ent, ent);
        ChargeAbility(ent, args, strain);
    }

    private void OnGeneticSonar(Entity<GenomeComponent> ent, ref GeneticSonarEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;
        var start = _transform.GetMapCoordinates(ent.Owner);
        var distances = new int[4];
        foreach (var wall in _geneAuraLookup.GetEntitiesInRange<WallComponent>(start, 7f))
        {
            var offset = _transform.GetMapCoordinates(wall.Owner).Position - start.Position;
            var distance = (int) MathF.Round(offset.Length());
            if (distance < 1 || Math.Min(Math.Abs(offset.X), Math.Abs(offset.Y)) > 0.55f)
                continue;
            var direction = Math.Abs(offset.X) > Math.Abs(offset.Y) ? offset.X > 0 ? 1 : 3 : offset.Y > 0 ? 0 : 2;
            if (distances[direction] == 0 || distance < distances[direction])
                distances[direction] = distance;
        }
        string D(int index) => distances[index] > 0 ? distances[index].ToString() : "-";
        _popup.PopupEntity(Loc.GetString("genetics-sonar-echo",
            ("n", D(0)), ("e", D(1)), ("s", D(2)), ("w", D(3))), ent, ent);
        _geneticAudio.PlayPvs(new Robust.Shared.Audio.SoundPathSpecifier("/Audio/Effects/beep1.ogg"), ent.Owner);
        ChargeAbility(ent, args, strain);
    }

    private void OnLiquidContact(Entity<GenomeComponent> ent, ref ReactionEntityEvent args)
    {
        if (args.Method == ReactionMethod.Touch && args.ReagentQuantity.Quantity >= 2 &&
            args.Reagent.ID is ("Water" or "Ethanol" or "Beer" or "Wine" or "Vodka") && ent.Comp.Phenotypes.Contains("GeneticsAquaphobia"))
            WetReaction(ent);
    }

    private void OnGeneticEmote(Entity<GenomeComponent> ent, ref EmoteEvent args)
    {
        if (!ent.Comp.Phenotypes.Contains("GeneticsEmotion"))
            return;

        ent.Comp.Expression = args.Emote.ID switch
        {
            "Scream" or "Gasp" => Color.FromHex("#BDAAF886"),
            "Cry" or "Sigh" => Color.FromHex("#7CAFD686"),
            "Laugh" or "Giggle" => Color.FromHex("#E9957386"),
            _ => Color.FromHex("#DAAC7380"),
        };
        ent.Comp.ExpressionEnds = _timing.CurTime + TimeSpan.FromSeconds(7);
        Recompute(ent.Owner, ent.Comp);
    }

    private void OnDistanceVision(Entity<GeneticDistanceVisionComponent> ent, ref GetEyePvsScaleEvent args)
    {
        if (CompOrNull<GeneticSharpEyeComponent>(ent)?.Scoped != true)
            args.Scale += 0.16f;
    }

    internal bool TryMoveOrgans(EntityUid patient)
    {
        if (!TryComp<LimbBodyComponent>(patient, out var limbs) || limbs.Soft ||
            CompOrNull<BuckleComponent>(patient)?.BuckledTo != null ||
            HasComp<SurgerySiteComponent>(patient) ||
            CompOrNull<HumanoidAppearanceComponent>(patient)?.Species.Id != "Human")
            return false;

        const LimbOrganMask required = LimbOrganMask.Stomach | LimbOrganMask.Liver;
        if ((limbs.Present & required) != required || limbs.Organs.Count <= (int) LimbOrgan.Liver)
            return false;
        var stomach = limbs.Organs[(int) LimbOrgan.Stomach];
        var liver = limbs.Organs[(int) LimbOrgan.Liver];
        if (stomach.Missing || liver.Missing || stomach.Ruptured || liver.Ruptured)
            return false;
        limbs.SwappedAbdominalOrgans = !limbs.SwappedAbdominalOrgans;
        Dirty(patient, limbs);
        return true;
    }

    private void OnGeneticFlash(Entity<GenomeComponent> ent, ref AfterFlashedEvent args)
    {
        if (ent.Comp.Phenotypes.Contains("GeneticsPhotophobia") && !ent.Comp.Phenotypes.Contains("GeneticsBlindness"))
            _stamina.TakeStaminaDamage(ent.Owner, ent.Comp.Phenotypes.Contains("GeneticsFlashShield") ? 4 :
                ent.Comp.Phenotypes.Contains("GeneticsDarksight") ? 18 : 12);
    }

    private void OnGeneticIngestion(Entity<GenomeComponent> ent, ref IngestingEvent args)
    {
        var expressed = ent.Comp.Phenotypes;
        if (args.Split.Volume <= 0)
            return;

        TriggerFood(ent, args);
        var liquid = CompOrNull<EdibleComponent>(args.Food)?.Edible == IngestionSystem.Drink ||
            _dietTags.HasTag(args.Food, SoupTag) || MetaData(args.Food).EntityPrototype?.ID.StartsWith("FoodSoup") == true;
        if (liquid && expressed.Contains("GeneticsAquaphobia"))
            WetReaction(ent);

        if (liquid || !TryComp<SatiationComponent>(ent, out var satiation))
            return;

        var amount = Math.Min(8, args.Split.Volume.Float());
        if (expressed.Contains("GeneticsMonophage") && !args.Split.ContainsPrototype(Protein))
            _geneticSatiation.ModifyValue((ent.Owner, satiation), SatiationSystem.Hunger, -amount * 0.5f);
        if (expressed.Contains("GeneticsReverseDigestion"))
            _geneticSatiation.ModifyValue((ent.Owner, satiation), SatiationSystem.Hunger, _dietRotting.IsRotten(args.Food) ? amount : -amount * 0.5f);
    }

    private void WetReaction(Entity<GenomeComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextReaction)
            return;
        ent.Comp.NextReaction = _timing.CurTime + TimeSpan.FromSeconds(5);
        _stamina.TakeStaminaDamage(ent.Owner, 6);
        _overloadJitter.DoJitter(ent.Owner, TimeSpan.FromSeconds(3), true, 12f, 6f);
        var dropped = _hands.TryGetActiveItem(ent.Owner, out var held) && _hands.TryDrop(ent.Owner, held.Value);
        _popup.PopupEntity(Loc.GetString(dropped ? "genetics-water-drop" : "genetics-water-panic"), ent, ent);
    }

    internal bool CanEcho(EntityUid patient, EntityUid speaker, GenomeComponent genome)
    {
        if (genome.NextEcho > _timing.CurTime || !_random.Prob(0.15f) ||
            !_geneAuraInteraction.InRangeUnobstructed(patient, speaker, 2f))
            return false;
        genome.NextEcho = _timing.CurTime + TimeSpan.FromSeconds(25);
        return true;
    }

    private void OnGeneticSpeech(EntityUid uid, GenomeComponent genome, AccentGetEvent args)
    {
        if (!genome.Phenotypes.Contains("GeneticsMirrorSpeech") || !_random.Prob(0.3f))
            return;
        var words = args.Message.Split(' ');
        var index = Array.FindIndex(words, word => word.Length > 2 && word.All(char.IsLetter));
        if (index >= 0)
            words[index] = new string(words[index].Reverse().ToArray());
        args.Message = string.Join(" ", words);
    }

    private void UpdateSymptoms(TimeSpan now)
    {
        var query = EntityQueryEnumerator<GenomeComponent>();
        while (query.MoveNext(out var patient, out var genome))
        {
            if (genome.Expression != null && now >= genome.ExpressionEnds)
            {
                genome.Expression = null;
                Recompute(patient, genome);
            }
            if (now >= genome.NextOrganShift && genome.Phenotypes.Contains("GeneticsMobileOrgans") && _mobs.IsAlive(patient))
            {
                if (TryMoveOrgans(patient))
                    genome.NextOrganShift = now + TimeSpan.FromSeconds(_random.Next(105, 181));
                else
                    genome.NextOrganShift = now + TimeSpan.FromSeconds(12);
            }
            if (genome.NextTic > now || !_mobs.IsAlive(patient))
                continue;

            genome.NextTic = now + TimeSpan.FromSeconds(_random.Next(30, 75));
            if (genome.Phenotypes.Contains("GeneticsAlienHand"))
                MoveRogueHand(patient, genome);

            if (genome.Phenotypes.Contains("GeneticsFurAllergy") &&
                CompOrNull<HumanoidAppearanceComponent>(patient)?.Species.Id is ("Tajaran" or "Vulpkanin" or "Felinid"))
                _popup.PopupEntity(Loc.GetString("genetics-fur-sneeze"), patient);

            if (genome.Phenotypes.Contains("GeneticsLanguageLoss") && TryComp<LanguageComponent>(patient, out var speech) &&
                speech.KnownLanguages.Count > 1)
            {
                var known = speech.KnownLanguages.Where(id => id.Id != speech.SelectedLanguage).ToArray();
                if (known.Length > 0)
                {
                    genome.Forgotten = _random.Pick(known).Id;
                    genome.ForgetUntil = now + TimeSpan.FromSeconds(18);
                    _popup.PopupEntity(Loc.GetString("genetics-language-block"), patient, patient);
                }
            }
        }
    }

    internal bool LanguageBlocked(EntityUid patient, string language)
    {
        return TryComp<GenomeComponent>(patient, out var genome) && genome.Forgotten == language &&
               genome.ForgetUntil > _timing.CurTime && genome.Phenotypes.Contains("GeneticsLanguageLoss");
    }
}
