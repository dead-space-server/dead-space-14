// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Surgery;
using Content.Server.DeadSpace.Prison.Components;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Languages.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private static readonly TimeSpan PulseHeatUnit = TimeSpan.FromSeconds(2);
    private static readonly ProtoId<DamageTypePrototype> PulseRadiation = "Radiation";
    private const string GuideBarcode = "8659B177D03C";
    private Guid _roundSequenceSeed = Guid.NewGuid();

    internal enum SequenceKind : byte
    {
        Arms, Legs, Heads, EyeCount, Species, Sex, Age, Proportions, Eyes, Skin, HairGradient, Pigment, Contour, Circuit, Form, Language,
    }

    internal readonly record struct SequenceLocus(SequenceKind Kind, HumanoidVisualLayers Layer = default,
        GeneticTraitPrototype? Trait = null, string? Language = null);

    private static readonly SequenceLocus[] BodyLoci =
    [
        new(SequenceKind.Arms), new(SequenceKind.Legs), new(SequenceKind.Heads), new(SequenceKind.EyeCount),
        new(SequenceKind.Species), new(SequenceKind.Sex), new(SequenceKind.Age), new(SequenceKind.Proportions),
        new(SequenceKind.Eyes), new(SequenceKind.Skin), new(SequenceKind.HairGradient),
    ];

    private static readonly HumanoidVisualLayers[] SequencePigments =
    [
        HumanoidVisualLayers.Hair, HumanoidVisualLayers.FacialHair, HumanoidVisualLayers.Head, HumanoidVisualLayers.Chest,
        HumanoidVisualLayers.LArm, HumanoidVisualLayers.RArm, HumanoidVisualLayers.LLeg, HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LHand, HumanoidVisualLayers.RHand, HumanoidVisualLayers.LFoot, HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.Snout, HumanoidVisualLayers.Tail, HumanoidVisualLayers.HeadTop, HumanoidVisualLayers.HeadSide,
    ];

    internal SequenceLocus[] GetSequenceLayout(EntityUid patient)
    {
        var seed = GetGenome(patient).SequenceLayoutSeed.GetValueOrDefault();
        var key = seed == Guid.Empty ? GuideBarcode : seed.ToString("N");
        var layout = BodyLoci.Concat(SequencePigments.Select(layer => new SequenceLocus(SequenceKind.Pigment, layer)))
            .Concat(ContourLayers.Select(layer => new SequenceLocus(SequenceKind.Contour, layer)))
            .Concat(_prototypes.EnumeratePrototypes<GeneticTraitPrototype>().Where(trait =>
                    !trait.ExposureOnly && trait.TrophyAnalog == null && trait.Trigger == GeneticTrigger.Immediate && (seed != Guid.Empty || !trait.Morphogenic))
                .Select(trait => new SequenceLocus(SequenceKind.Circuit, Trait: trait)))
            .Append(new SequenceLocus(SequenceKind.Form))
            .Concat(_prototypes.EnumeratePrototypes<LanguagePrototype>()
                .Select(language => new SequenceLocus(SequenceKind.Language, Language: language.ID)))
            .Where(locus => seed == Guid.Empty || locus.Kind != SequenceKind.Proportions)
            .OrderBy(locus => seed == Guid.Empty ? GuideSequenceGroup(locus) : 0)
            .ThenBy(locus => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{key}:{locus.Kind}:{locus.Layer}:{locus.Language ?? locus.Trait?.SequenceKey ?? locus.Trait?.ID}"))), StringComparer.Ordinal).ToArray();
        if (seed == Guid.Empty && ReadMorphogenicLocus(patient) is { } special)
            return [.. layout, new SequenceLocus(SequenceKind.Circuit, Trait: _prototypes.Index<GeneticTraitPrototype>(special))];

        return layout;
    }

    private static int GuideSequenceGroup(SequenceLocus locus)
    {
        if (locus.Kind == SequenceKind.Language)
            return 4;

        if (locus.Trait?.SequenceExpansion == true)
            return 3;

        if (locus.Trait?.NativeSpecies != null)
            return 2;

        return locus.Kind == SequenceKind.Form || locus.Trait?.SequenceExtension == true ? 1 : 0;
    }

    private SpeciesPrototype[] SequenceSpecies()
    {
        return _prototypes.EnumeratePrototypes<SpeciesPrototype>()
            .Where(species => species.RoundStart && !species.SponsorOnly && !ExcludedSpecies(species.ID) &&
                              !SurgerySpeciesPrototype.IsMachine(_prototypes, species.ID))
            .OrderBy(species => species.ID, StringComparer.Ordinal).ToArray();
    }

    private string[] ReadSequence(EntityUid patient, GeneticLabSession? session = null)
    {
        var genome = GetGenome(patient);
        var layout = GetSequenceLayout(patient);
        return ReadSequenceCodes(patient, genome, layout)
            .Select((value, address) => session != null && layout[address].Trait is { } gene &&
                Concealed(genome, session, patient, gene.ID)
                    ? (0x02000000u | (value & 0xFF)).ToString("X8", CultureInfo.InvariantCulture)
                    : VisibleCode(genome, address, value).ToString("X8", CultureInfo.InvariantCulture))
            .ToArray();
    }

    private static uint VisibleCode(GenomeComponent genome, int address, uint canonical)
    {
        return genome.SequenceVariants.TryGetValue(address, out var saved) && saved.Canonical == canonical ? saved.Raw : canonical;
    }

    private uint[] ReadSequenceCodes(EntityUid patient, GenomeComponent genome, SequenceLocus[] layout)
    {
        var appearance = CompOrNull<HumanoidAppearanceComponent>(patient);
        var formVariant = AnimalForm(patient)?.Variant ?? genome.FormVariant;
        var species = SequenceSpecies();
        var anatomy = MeasureAnatomy(patient);
        var signatureBase = genome.SequenceLayoutSeed == Guid.Empty ? GuideBarcode[^1] : genome.SequenceLayoutSeed.GetHashCode();
        var native = ReadMorphogenicLocus(patient);
        var speech = CompOrNull<LanguageComponent>(patient);
        var read = new uint[layout.Length];
        for (var address = 0; address < layout.Length; address++)
        {
            var locus = layout[address];
            var signature = (byte) (address + signatureBase);
            if (locus.Kind == SequenceKind.Form)
            {
                read[address] = Pack((appearance == null ? 128 : 0) | formVariant, 0, signature, 0);
                continue;
            }

            if (locus.Language is { } language)
            {
                var known = speech?.KnownLanguages.Contains(language) == true;
                var passive = speech?.CantSpeakLanguages.Contains(language) == true;
                read[address] = Pack(known ? passive ? 0x42 : 0x82 : 0x02, 0, 0, signature);
                continue;
            }

            if (appearance == null && locus.Kind != SequenceKind.Circuit)
            {
                read[address] = Pack(0, 0, signature, 0);
                continue;
            }

            read[address] = locus.Kind switch
            {
                SequenceKind.Arms => Pack(anatomy.Arms, 0, signature, 0),
                SequenceKind.Legs => Pack(anatomy.Legs, 0, signature, 0),
                SequenceKind.Heads => Pack(anatomy.Heads, 0, signature, 0),
                SequenceKind.EyeCount => Pack(anatomy.Eyes, 0, signature, 0),
                SequenceKind.Species => Pack(Array.FindIndex(species, entry => entry.ID == appearance!.Species.Id) + 1, 0, signature, 0),
                SequenceKind.Sex => Pack((int) appearance!.Sex, 0, signature, 0),
                SequenceKind.Age => Pack(0, 0, appearance!.Age >> 8, appearance.Age),
                SequenceKind.Eyes => PackColor(appearance!.EyeColor, signature),
                SequenceKind.Skin => PackColor(appearance!.SkinColor, signature),
                SequenceKind.HairGradient => PackColor(appearance!.HairGradientColor, appearance.HairGradientEnabled ? 128 : 0),
                SequenceKind.Pigment => PackColor(ReadLayerColor(appearance!, locus.Layer), signature),
                SequenceKind.Contour => (uint) ReadContourIndex(appearance!, locus.Layer),
                SequenceKind.Circuit => ReadCircuit(genome, locus.Trait!, signature, native),
                _ => 0u,
            };
        }

        return read;
    }

    private static uint Pack(int a, int b, int c, int d) =>
        (uint) ((byte) a << 24 | (byte) b << 16 | (byte) c << 8 | (byte) d);

    private static uint PackColor(Color color, int suffix) => Pack(color.RByte, color.GByte, color.BByte, suffix);

    private Color ReadLayerColor(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer)
    {
        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        if (appearance.MarkingSet.Markings.TryGetValue(category, out var markings))
        {
            foreach (var marking in markings)
            {
                if (_markings.TryGetMarking(marking, out var prototype) && prototype.BodyPart == layer && marking.MarkingColors.Count > 0)
                    return marking.MarkingColors[0];
            }
        }

        return appearance.CustomBaseLayers.TryGetValue(layer, out var current) && current.Color is { } color
            ? color
            : appearance.SkinColor;
    }

    private MarkingPrototype[] SequenceContours(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer)
    {
        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        return _markings.MarkingsByCategoryAndSpeciesAndSex(category, appearance.Species.Id, appearance.Sex)
            .Values.Where(marking => CanUseContour(appearance, layer, marking))
            .OrderBy(marking => marking.ID, StringComparer.Ordinal).ToArray();
    }

    private int ReadContourIndex(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer)
    {
        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        var index = FindContour(appearance, layer, category);
        if (index < 0)
            return 0;

        var current = appearance.MarkingSet.Markings[category][index].MarkingId;
        return Array.FindIndex(SequenceContours(appearance, layer), marking => marking.ID == current) + 1;
    }

    private static uint ReadCircuit(GenomeComponent genome, GeneticTraitPrototype trait, byte signature, string? native)
    {
        var active = native == trait.ID || genome.Active.Contains(trait.ID);
        var circuit = genome.Circuits.GetValueOrDefault(trait.ID, GeneCircuit.Default);
        return Pack((active ? 128 : 0) | (circuit.Dose - 1), (int) circuit.Route << 2 | ((int) circuit.Driver & 3) | ((int) circuit.Driver & 12) << 2,
            (int) circuit.Regulator | Math.Max(0, circuit.Decay - 1) << 2 | (circuit.Hidden ? 16 : 0), signature);
    }

    private bool CanPulseSubject(EntityUid patient, bool covert) =>
        TryComp<SeedComponent>(patient, out var seed)
            ? !covert && _geneticBotany.CanEditSeed(seed)
            : covert ? IsSubject(patient) : CanEditSequence(patient) || IsMorphogenicDonor(patient);

    private SequenceLocus[] PulseLayout(EntityUid patient, bool covert) =>
        covert
            ? _prototypes.EnumeratePrototypes<GeneticTraitPrototype>()
                .Where(trait => trait.Trigger != GeneticTrigger.Immediate && !trait.Morphogenic)
                .OrderBy(trait => trait.ID, StringComparer.Ordinal)
                .Select(trait => new SequenceLocus(SequenceKind.Circuit, Trait: trait)).ToArray()
            : GetSequenceLayout(patient);

    private static uint ServiceCode(GenomeComponent genome, string id, int address) =>
        Pack(genome.Latent.ContainsKey(id) || genome.Active.Contains(id) ? 0x82 : 0x02, 0, 0, address);

    private string[] ReadServiceSequence(EntityUid patient)
    {
        var genome = GetGenome(patient);
        return PulseLayout(patient, true).Select((entry, address) => ServiceCode(genome, entry.Trait!.ID, address)
            .ToString("X8", CultureInfo.InvariantCulture)).ToArray();
    }

    private bool RewriteServiceGene(EntityUid machine, EntityUid patient, GeneticTraitPrototype trait, uint code)
    {
        var genome = GetGenome(patient);
        if ((code & 0x80000000u) != 0)
        {
            if (genome.Latent.ContainsKey(trait.ID) || genome.Active.Contains(trait.ID))
                return true;

            if (trait.Trigger != GeneticTrigger.Signal)
                return Introduce(patient, [trait]);

            var transmitter = SpawnAtPosition("GeneticsSignalTransmitter", Transform(machine).Coordinates);
            if (!Introduce(patient, [trait], transmitter))
            {
                QueueDel(transmitter);
                return false;
            }

            Comp<GeneticsTransmitterComponent>(transmitter).Target = patient;
            return true;
        }

        ForgetLocus(genome, trait.ID);
        Recompute(patient, genome);
        return true;
    }

    private static GeneticLabSession PulseSession(GeneticsWorkbenchComponent lab, GeneticsMessage pulse) =>
        pulse.UiKey is GeneticsUiKey.Covert ? lab.Covert : lab.Public;

    private void StartPulse(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, GeneticsMessage pulse)
    {
        var covert = pulse.UiKey is GeneticsUiKey.Covert;
        var session = PulseSession(lab.Comp, pulse);
        var plant = HasComp<SeedComponent>(patient);
        var extract = pulse.Action == GeneticsAction.ExtractVoice;
        if (extract && FindVoice(lab, patient, pulse) == null)
        {
            session.Status = "genetics-voice-missing";
            Refresh(lab);
            return;
        }
        if (!CanPulseSubject(patient, covert) || pulse.Digit is < 0 or > 7 ||
            pulse.Strength is < 1 or > 4 || !Enum.IsDefined(pulse.Focus) ||
            (plant ? pulse.Resonance || (uint) pulse.Segment >= Content.Shared.Botany.Systems.BotanySystem.GeneticLineCount :
                !IsEditableAddress(PulseLayout(patient, covert), pulse.Segment)))
        {
            session.Status = "genetics-sequence-invalid";
            Refresh(lab);
            return;
        }

        if (pulse.Resonance && !extract && (covert || lab.Comp.ResonanceCharges <= 0 || !CanResonate(patient)))
        {
            session.Status = "genetics-resonance-unavailable";
            Refresh(lab);
            return;
        }

        var job = new GeneticPulseAimEvent();
        lab.Comp.PendingPulse = (job, patient, pulse, null);
        session.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, Aiming: true);
        session.Status = "genetics-pulse-aiming";
        var args = new DoAfterArgs(EntityManager, pulse.Actor, GeneticsPulseRules.AimSeconds(pulse.Focus),
            job, lab.Owner, target: lab.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = null,
        };
        if (!_doAfter.TryStartDoAfter(args, out var id))
            InterruptPulse(lab);
        else if (lab.Comp.PendingPulse is { } pending && pending.Job == job)
        {
            lab.Comp.PendingPulse = (job, patient, pulse, id);
            Refresh(lab);
        }
    }

    private void OnPulseAimed(Entity<GeneticsWorkbenchComponent> lab, ref GeneticPulseAimEvent args)
    {
        if (lab.Comp.PendingPulse is not { } pending || pending.Job != args)
            return;

        var key = (GeneticsUiKey) pending.Command.UiKey;
        if (args.Cancelled || Subject(lab) != pending.Patient || !CanPulseSubject(pending.Patient, key == GeneticsUiKey.Covert) ||
            !_ui.IsUiOpen(lab.Owner, key, args.User) || !CanOperate(lab, key, args.User))
        {
            InterruptPulse(lab);
            return;
        }

        lab.Comp.PendingPulse = null;
        var session = PulseSession(lab.Comp, pending.Command);
        session.Pulse = null;
        if (pending.Command.Action == GeneticsAction.ExtractVoice)
            session.Status = ExtractVoice(lab, pending.Patient, pending.Command);
        else if (TryComp<SeedComponent>(pending.Patient, out var seed))
            session.Status = PulsePlant(lab, pending.Patient, seed, pending.Command);
        else
            session.Status = PulseSequence(lab, pending.Patient, pending.Command);
        Refresh(lab);
    }

    private void ClearPulse(Entity<GeneticsWorkbenchComponent> lab)
    {
        var id = lab.Comp.PendingPulse?.Id;
        lab.Comp.PendingPulse = null;
        if (id != null)
            _doAfter.Cancel(id);
    }

    private void InterruptPulse(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (lab.Comp.PendingPulse is not { } pending)
            return;

        var session = PulseSession(lab.Comp, pending.Command);
        ClearPulse(lab);
        session.Pulse = null;
        session.Status = "genetics-pulse-interrupted";
        Refresh(lab);
    }

    private static bool IsEditableAddress(SequenceLocus[] layout, int address) =>
        (uint) address < layout.Length && layout[address].Kind != SequenceKind.Proportions;

    private static int ReadPulseHeat(GeneticsWorkbenchComponent lab, TimeSpan now) =>
        (int) Math.Clamp(Math.Ceiling((lab.PulseCooledAt - now) / PulseHeatUnit), 0, GeneticsPulseRules.MaximumHeat);

    private (uint Code, bool Missed, bool OffCenter, int Hit, int Contacts) ApplyBeam(
        Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage pulse, uint code)
    {
        var direction = pulse.Reverse ? -1 : 1;
        var step = GeneticsPulseRules.Step(pulse.Strength, pulse.Resonance);
        var now = _timing.CurTime;
        var deviation = GeneticsPulseRules.DeviationChance(ReadPulseHeat(lab.Comp, now), pulse.Focus);
        if ((lab.Comp.Upgrades & 4) != 0)
            deviation /= 2;
        var cooledAt = lab.Comp.PulseCooledAt > now ? lab.Comp.PulseCooledAt : now;
        cooledAt += PulseHeatUnit * GeneticsPulseRules.HeatPerPulse(pulse.Strength, pulse.Focus, pulse.Resonance);
        if ((lab.Comp.Upgrades & 1) != 0)
            cooledAt -= PulseHeatUnit * GeneticsPulseRules.HeatPerPulse(pulse.Strength, pulse.Focus, pulse.Resonance) * 0.2;
        var maximum = now + PulseHeatUnit * GeneticsPulseRules.MaximumHeat;
        lab.Comp.PulseCooledAt = cooledAt < maximum ? cooledAt : maximum;
        var roll = deviation > 0 ? _random.Next(100) : 100;
        var offCenter = roll < deviation;
        var missed = roll < deviation / 2;
        var hit = pulse.Digit;
        var contacts = 0;
        if (offCenter)
        {
            step = _random.Next(1, step + 1);
            var neighbor = pulse.Digit switch { 0 => 1, 7 => 6, _ => pulse.Digit + (_random.Prob(0.5f) ? -1 : 1) };
            contacts |= 1 << neighbor;
            var neighborStep = _random.Next(1, (pulse.Focus == GeneticsBeamMode.Focused ? 1 : Math.Min(3, step)) + 1);
            code = ShiftDigit(code, neighbor, direction * neighborStep);
            if (missed)
                hit = neighbor;
        }

        if (!missed)
        {
            contacts |= 1 << pulse.Digit;
            code = ShiftDigit(code, pulse.Digit, direction * step);
        }

        return (code, missed, offCenter, hit, contacts);
    }

    private string PulseSequence(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, GeneticsMessage pulse)
    {
        var covert = pulse.UiKey is GeneticsUiKey.Covert;
        var session = PulseSession(lab.Comp, pulse);
        var genome = GetGenome(patient);
        var layout = PulseLayout(patient, covert);
        var address = pulse.Segment;
        if (!IsEditableAddress(layout, address))
            return "genetics-sequence-invalid";

        if (pulse.Resonance && (covert || lab.Comp.ResonanceCharges <= 0 || !CanResonate(patient)))
            return "genetics-resonance-unavailable";

        var locus = layout[address];
        if (!covert && locus.Trait is { } concealed && Concealed(genome, session, patient, concealed.ID))
            return "genetics-sequence-invalid";
        var sourceOnly = !covert && (locus.Trait?.Morphogenic == true || !CanEditSequence(patient));
        var original = covert
            ? ServiceCode(genome, locus.Trait!.ID, address)
            : VisibleCode(genome, address, ReadSequenceCodes(patient, genome, layout)[address]);
        var (code, missed, offCenter, hit, contacts) = ApplyBeam(lab, pulse, original);

        if (!missed && !covert && !sourceOnly && HasComp<GeneticExposureComponent>(patient))
        {
            ClearIncident(patient);
            session.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, Aiming: false, hit, contacts);
            return "genetics-event-cleared";
        }

        string? refusal = null;
        var accepted = covert ? RewriteServiceGene(lab.Owner, patient, locus.Trait!, code) : (sourceOnly
            ? locus.Trait is { Morphogenic: true } source && ReadMorphogenicLocus(patient) == source.ID
            : ExpressSequence(lab, patient, pulse.Actor, locus, code, out refusal));
        var updated = Subject(lab) ?? patient;
        if (pulse.Resonance)
        {
            lab.Comp.ResonanceCharges--;
            if (!TerminatingOrDeleted(updated) && IsSubject(updated))
                ApplyResonancePulse(updated, pulse.Actor, pulse.Strength, pulse.Focus, offCenter);
        }
        else if (!TerminatingOrDeleted(updated))
        {
            var irradiation = new DamageSpecifier(_prototypes.Index(PulseRadiation),
                GeneticsPulseRules.Radiation(pulse.Strength, pulse.Focus));
            _damage.TryChangeDamage(updated, irradiation, ignoreResistances: true);
        }

        session.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, Aiming: false, hit, accepted ? contacts : 0);
        if (!accepted)
            return refusal ?? "genetics-sequence-rejected";

        if (!sourceOnly && !covert && Subject(lab) != null)
        {
            var updatedGenome = GetGenome(updated);
            updatedGenome.Modified = true;
            if (!missed && !offCenter)
                IdentifyTrace(lab, updatedGenome);
            var canonical = ReadSequenceCodes(updated, updatedGenome, layout)[address];
            updatedGenome.SequenceVariants[address] = (code, canonical);
        }
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(pulse.Actor)} irradiated sequence {address:X2} of genome {genome.Barcode} to {code:X8} ({locus.Kind}, {locus.Layer}, {locus.Trait?.ID})");
        if (!missed && locus.Language is { } language && Subject(lab) == patient)
        {
            session.Pulse = session.Pulse.Value with { Locus = language };
            return "genetics-language-found";
        }

        if (!missed && locus.Trait is { } trait && (sourceOnly || (code & 0x80000000u) != 0) &&
            Subject(lab) == patient && CanPulseSubject(patient, covert))
        {
            session.Pulse = session.Pulse.Value with { Locus = trait.ID };
            if (sourceOnly)
            {
                session.Isolated = trait.ID;
                return "genetics-isolated";
            }

            if (!covert && !offCenter && Archive(lab).RegulatorSources.Add(trait.ID))
                RefreshOtherLabs(lab.Owner);
            return "genetics-trait-found";
        }

        return missed ? "genetics-sequence-missed" : offCenter ? "genetics-sequence-scatter" : "genetics-sequence-recorded";
    }

    private static uint ShiftDigit(uint code, int digit, int shift)
    {
        var bits = (7 - digit) * 4;
        var value = ((int) (code >> bits & 15) + shift) & 15;
        return code & ~(15u << bits) | (uint) value << bits;
    }

    private bool ExpressSequence(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient,
        EntityUid actor, SequenceLocus locus, uint code, out string? refusal)
    {
        refusal = null;
        var first = (byte) (code >> 24);
        var second = (byte) (code >> 16);
        var third = (byte) (code >> 8);
        var fourth = (byte) code;
        if (locus.Kind == SequenceKind.Form)
            return RewriteFormSequence(lab, patient, (first & 128) != 0, first & 127);

        if (locus.Language is { } language)
        {
            if (HasComp<PrisonBoundComponent>(patient))
                return false;

            var speech = EnsureComp<LanguageComponent>(patient);
            var active = (first & 128) != 0;
            if (!active && (first & 64) != 0 && speech.CantSpeakLanguages.Contains(language))
                return true;
            var known = speech.KnownLanguages.Select(id => id.Id).Where(id => id != language);
            var passive = speech.CantSpeakLanguages.Select(id => id.Id).Where(id => id != language);
            ApplyLanguages(patient, active ? known.Append(language) : known, passive);
            return true;
        }

        if (locus.Kind == SequenceKind.Circuit)
        {
            var trait = locus.Trait!;
            if (trait.Morphogenic || !SupportsGene(patient, trait))
                return false;

            var editing = GetGenome(patient);
            if (editing.Temporary.ContainsKey(trait.ID) ||
                (first & 128) != 0 && editing.Active.Any(id => _prototypes.Index(id).TrophyAnalog?.Id == trait.ID))
                return false;
            var driver = (GeneDriver) ((second & 3) | ((second >> 2) & 12));
            if ((first & 128) != 0 && (!Enum.IsDefined(driver) ||
                driver != editing.Circuits.GetValueOrDefault(trait.ID).Driver &&
                GeneticRegulation.Source(driver) is { } source && !Archive(lab).RegulatorSources.Contains(source)))
            {
                refusal = "genetics-reg-invalid";
                return false;
            }
            var previouslyActive = editing.Active.Contains(trait.ID);
            ExpressCircuitSequence(patient, trait, first, second, third, driver);
            if (!previouslyActive && editing.Phenotypes.Contains(trait.ID) &&
                InjectionMorph(patient, editing, [trait]) is { } result && ChangeForm(patient, result, null, lab) == null)
            {
                ForgetLocus(editing, trait.ID);
                Recompute(patient, editing);
                return false;
            }
            if ((third & 16) != 0)
                lab.Comp.Public.Inspected = null;
            editing.Modified = true;
            return true;
        }

        if (!TryComp<HumanoidAppearanceComponent>(patient, out var appearance))
            return false;

        var word = (ushort) code;
        var rgb = $"#{first:X2}{second:X2}{third:X2}";
        switch (locus.Kind)
        {
            case SequenceKind.Arms:
            case SequenceKind.Legs:
            case SequenceKind.Heads:
            case SequenceKind.EyeCount:
                var layout = MeasureAnatomy(patient);
                var rewritten = locus.Kind switch
                {
                    SequenceKind.Arms => layout with { Arms = Math.Min(GenomeAnatomy.Limit, first & 31) },
                    SequenceKind.Legs => layout with { Legs = Math.Min(GenomeAnatomy.Limit, first & 31) },
                    SequenceKind.Heads => layout with { Heads = Math.Clamp(first & 7, 1, GenomeAnatomy.HeadLimit) },
                    _ => layout with { Eyes = Math.Min(GenomeAnatomy.EyeLimit, first & 15) },
                };
                if (rewritten == layout)
                    return true;

                refusal = PayForGrowth(lab.Owner, patient, rewritten);
                if (refusal != null)
                    return false;
                ApplyAnatomy(patient, GetGenome(patient), rewritten);
                return true;
            case SequenceKind.Species:
                var catalog = SequenceSpecies();
                if (catalog.Length == 0 || first == 0)
                    return false;
                var species = catalog[(first - 1) % catalog.Length];
                return RewriteSpeciesSequence(lab, patient, species);
            case SequenceKind.Sex:
                if (!_prototypes.TryIndex(appearance.Species, out var sexSpecies) || sexSpecies.Sexes.Count == 0)
                    return false;
                if (!sexSpecies.Sexes.Contains((Sex) (first % 3)))
                    return false;
                var sex = (Sex) (first % 3);
                if (appearance.Sex != sex)
                {
                    _humanoid.SetSex(patient, sex, false, appearance);
                    _humanoid.SetGender((patient, appearance), sex switch
                    {
                        Sex.Male => Gender.Male,
                        Sex.Female => Gender.Female,
                        _ => Gender.Epicene,
                    });
                    Dirty(patient, appearance);
                }

                return true;
            case SequenceKind.Age:
                if (!_prototypes.TryIndex(appearance.Species, out var ageSpecies))
                    return false;
                appearance.Age = Math.Clamp((int) (word & 65535), ageSpecies.ID == "Human" ? 18 : ageSpecies.MinAge, ageSpecies.MaxAge);
                Dirty(patient, appearance);
                return true;
            case SequenceKind.Eyes:
                return Pigment(actor, patient, HumanoidVisualLayers.Eyes, rgb) == "genetics-appearance-changed";
            case SequenceKind.Skin:
                return PigmentWhole(actor, patient, rgb, gradient: false) == "genetics-appearance-changed";
            case SequenceKind.HairGradient:
                if (PigmentWhole(actor, patient, rgb, gradient: true) != "genetics-appearance-changed")
                    return false;
                appearance.HairGradientEnabled = (fourth & 128) != 0;
                Dirty(patient, appearance);
                return true;
            case SequenceKind.Pigment:
                return Pigment(actor, patient, locus.Layer, rgb) == "genetics-appearance-changed";
            case SequenceKind.Contour:
                return RewriteContourSequence(actor, patient, appearance, locus.Layer, word);
            default:
                return false;
        }
    }

    private void ApplyLanguages(EntityUid patient, IEnumerable<string> known, IEnumerable<string> passive)
    {
        if (HasComp<PrisonBoundComponent>(patient))
            return;

        ClearIncident(patient);
        var speech = EnsureComp<LanguageComponent>(patient);
        speech.KnownLanguages = new(known.Select(id => (Robust.Shared.Prototypes.ProtoId<LanguagePrototype>) id));
        speech.CantSpeakLanguages = new(passive.Select(id => (Robust.Shared.Prototypes.ProtoId<LanguagePrototype>) id));
        if (string.IsNullOrEmpty(speech.SelectedLanguage) ||
            !speech.KnownLanguages.Contains(speech.SelectedLanguage) ||
            speech.CantSpeakLanguages.Contains(speech.SelectedLanguage))
        {
            speech.SelectedLanguage = speech.KnownLanguages.Except(speech.CantSpeakLanguages)
                .Select(id => id.Id).OrderByDescending(id => id == "GeneralLanguage")
                .ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty;
        }

        Dirty(patient, speech);
    }

    private bool RewriteContourSequence(EntityUid actor, EntityUid patient,
        HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer, ushort allele)
    {
        var options = SequenceContours(appearance, layer);
        if (options.Length == 0)
            return false;

        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        var index = FindContour(appearance, layer, category);
        if (allele == 0)
        {
            if (index >= 0)
            {
                appearance.MarkingSet.Remove(category, index);
                Dirty(patient, appearance);
            }

            return true;
        }

        var option = options[(allele - 1) % options.Length];
        if (index >= 0)
        {
            if (Contour(actor, patient, layer, option.ID) != "genetics-appearance-changed")
                return false;
        }
        else
        {
            var added = option.AsMarking();
            if (layer == HumanoidVisualLayers.Hair && appearance.CachedHairColor is { } hair)
                added.SetColor(hair);
            if (layer == HumanoidVisualLayers.FacialHair && appearance.CachedFacialHairColor is { } facial)
                added.SetColor(facial);
            appearance.MarkingSet.AddBack(category, added);
            Dirty(patient, appearance);
        }

        return true;
    }

    private void ExpressCircuitSequence(EntityUid patient, GeneticTraitPrototype trait,
        byte gate, byte trigger, byte regulator, GeneDriver driver)
    {
        var genome = GetGenome(patient);
        if ((gate & 128) == 0)
        {
            if (genome.Active.Contains(trait.ID))
            {
                ForgetLocus(genome, trait.ID);
                Recompute(patient, genome);
            }

            return;
        }

        var previous = genome.Circuits.GetValueOrDefault(trait.ID, GeneCircuit.Default);
        var route = (GeneticLineage) ((trigger >> 2) & 3);
        var circuit = new GeneCircuit(driver, route, (GeneRegulator) (regulator & 3), (byte) (1 + (gate & 7) % 5),
            driver is GeneDriver.Continuous or GeneDriver.Manual ? (byte) 0 : (byte) (1 + ((regulator >> 2) & 3) % 3),
            driver is not (GeneDriver.Continuous or GeneDriver.Manual) && (regulator & 16) != 0);
        if (previous.Driver != driver || previous.Hidden != circuit.Hidden)
        {
            genome.ExpressionUntil.Remove(trait.ID);
            genome.ObservedCircuits.Remove(trait.ID);
        }
        genome.Circuits[trait.ID] = circuit;
        if (genome.Active.Add(trait.ID))
            BeginBoost(genome, trait);
        Recompute(patient, genome);
    }

    private bool RewriteSpeciesSequence(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, SpeciesPrototype species)
    {
        if (Comp<HumanoidAppearanceComponent>(patient).Species.Id == species.ID)
            return true;

        if (ReadGenome(patient, includeLineage: true) is not { } record ||
            RemodelBody(lab, patient, species.Prototype) is not { } transformed)
            return false;

        ApplyCrossSpeciesAppearance(transformed, species, record);
        ApplyIdentity(transformed, record);
        ApplyStructural(transformed, record, onlyPublic: false, issueTransmitter: true, keepNative: true);
        ExpressInheritedLineage(transformed, record.Lineage);
        TransferCondition(patient, transformed);
        var genome = GetGenome(transformed);
        genome.Strain = Math.Min(30, genome.Strain + 8);
        TransferHeadOccupants(patient, transformed);
        SeedTransformedTissues(transformed);
        RemComp<Content.Server.Polymorph.Components.PolymorphedEntityComponent>(transformed);
        PlayFormAnimation(patient, transformed);
        QueueDel(patient);
        return true;
    }

    private void ApplyCrossSpeciesAppearance(EntityUid transformed, SpeciesPrototype species, GenomeRecord record)
    {
        var appearance = Comp<HumanoidAppearanceComponent>(transformed);
        var sex = species.Sexes.Contains(record.Sex) ? record.Sex : appearance.Sex;
        _humanoid.SetSex(transformed, sex, false, appearance);
        _humanoid.SetGender((transformed, appearance), record.Gender);
        appearance.Age = Math.Clamp(record.Age, species.ID == "Human" ? 18 : species.MinAge, species.MaxAge);
        appearance.EyeColor = record.Eyes;
        Dirty(transformed, appearance);
    }
}
