// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Content.Server.Antag.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Polymorph.Components;
using Content.Shared.Body.Components;
using Content.Shared.Changeling.Components;
using Content.Shared.Cloning.Events;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Polymorph;
using Robust.Shared.Enums;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed record GenomeRecord(
    string Label,
    string Barcode,
    ProtoId<SpeciesPrototype>? Species,
    Sex Sex,
    Gender Gender,
    int Age,
    Color Skin,
    Color Eyes,
    Vector2 Proportions,
    MarkingSet Markings,
    Color? HairColor,
    Color? FacialHairColor,
    Dictionary<HumanoidVisualLayers, CustomBaseLayerInfo> Layers,
    bool Gradient,
    Color GradientColor,
    Dictionary<string, string> Voices,
    string Voice,
    Color SpeakerColor,
    string? Dna,
    string? Fingerprint,
    GeneticLineage Affinity,
    GeneticLineage Sensitivity,
    int Tolerance,
    Dictionary<ProtoId<GeneticTraitPrototype>, GeneCircuit> Genes,
    HashSet<ProtoId<GeneticTraitPrototype>> ActiveGenes,
    GenomeAnatomy? Anatomy,
    Dictionary<int, (uint Raw, uint Canonical)> SequenceVariants,
    GenomeLineage Lineage,
    ProtoId<GeneticFormPrototype>? AnimalForm = null,
    bool HasAppearance = true,
    byte FormVariant = 0,
    Guid SequenceLayoutSeed = default,
    string[]? Languages = null,
    string[]? PassiveLanguages = null,
    string? Isolated = null);

public sealed partial class GeneticsSystem
{
    private static readonly EntProtoId ChangelingInheritance = "Changeling";
    private static readonly EntProtoId GenomeCassette = "GeneticsGenomeCassette";

    [Dependency] private PolymorphSystem _polymorph = default!;

    private void InitializeInheritance()
    {
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnCharacterSpawned);
        SubscribeLocalEvent<GenomeComponent, CloningEvent>(OnGeneticClone);
        SubscribeLocalEvent<Content.Shared.DeadSpace.Changeling.ChangelingEvolutionComponent,
            Content.Shared.Changeling.AfterChangelingTransformEvent>(OnMimicGenome);
    }

    [Dependency] private Content.Shared.Whitelist.EntityWhitelistSystem _traitEligibility = default!;

    private void OnCharacterSpawned(PlayerSpawnCompleteEvent args)
    {
        if (!HasComp<HumanoidAppearanceComponent>(args.Mob) || GeneticsExcluded(args.Mob))
            return;

        var genome = GetGenome(args.Mob);
        var key = args.Profile.GenomeKey ?? $"{args.Player.UserId}:{args.Profile.Name}";
        var signature = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        genome.Barcode = Convert.ToHexString(signature.AsSpan(0, 6));
        genome.Tolerance = 30 + signature[6] % 13;
        var axis = signature[7] % 3;
        genome.Affinity = (GeneticLineage) (axis + 1);
        genome.Sensitivity = (GeneticLineage) ((axis + 1 + signature[8] % 2) % 3 + 1);
        if (args.JobId == null || !_prototypes.TryIndex<Content.Shared.Roles.JobPrototype>(args.JobId, out var job) || !job.ApplyTraits)
        {
            Recompute(args.Mob, genome);
            return;
        }

        foreach (var choice in args.Profile.TraitPreferences)
        {
            if (!choice.Id.StartsWith("InheritedGenetics", StringComparison.Ordinal))
                continue;
            var id = choice.Id["Inherited".Length..];
            if (!_prototypes.TryIndex<GeneticTraitPrototype>(id, out var condition) ||
                !_prototypes.TryIndex<Content.Shared.Traits.TraitPrototype>(choice, out var selected) ||
                _traitEligibility.IsWhitelistFail(selected.Whitelist, args.Mob) ||
                _traitEligibility.IsWhitelistPass(selected.Blacklist, args.Mob) || !SupportsGene(args.Mob, condition))
                continue;
            genome.InheritedConditions.Add(id);
            genome.Active.Add(id);
        }
        Recompute(args.Mob, genome);
    }

    internal GenomeRecord? ReadGenome(EntityUid donor, bool includeLineage, string? isolated = null)
    {
        if (GeneticsExcluded(donor))
            return null;

        var appearance = CompOrNull<HumanoidAppearanceComponent>(donor);
        var form = appearance == null ? AnimalForm(donor) : null;
        if (appearance == null && form == null && isolated == null)
            return null;

        var genome = GetGenome(donor);
        if (isolated == null && genome.StoredMimicGenome is { } stored)
            return includeLineage ? stored : stored with { Lineage = GenomeLineage.None };
        var dormant = form != null ? genome.DormantHumanoid : null;
        var lineage = new ReadGenomeLineageEvent(genome.Lineage);
        if (includeLineage)
        {
            if (HasComp<ChangelingIdentityComponent>(donor))
                lineage.Lineage |= GenomeLineage.Changeling;

            RaiseLocalEvent(donor, ref lineage);
        }

        var exposure = CompOrNull<GeneticExposureComponent>(donor);
        var languages = CompOrNull<Content.Shared.DeadSpace.Languages.Components.LanguageComponent>(donor);
        var active = genome.Active.Where(id => !genome.Temporary.ContainsKey(id) && !genome.Conflict.Contains(id) && !_prototypes.Index(id).Morphogenic).ToHashSet();
        return new(Name(donor), genome.Barcode, appearance?.Species ?? form?.Humanoid,
            appearance?.Sex ?? dormant?.Sex ?? Sex.Unsexed, appearance?.Gender ?? dormant?.Gender ?? Gender.Epicene,
            exposure?.ActualAge ?? appearance?.Age ?? dormant?.Age ?? 0,
            appearance?.SkinColor ?? dormant?.Skin ?? Color.White, appearance?.EyeColor ?? dormant?.Eyes ?? Color.White,
            dormant?.Proportions ?? _scale.GetSpriteScale(donor),
            appearance != null ? new(appearance.MarkingSet) : dormant?.Markings ?? new(),
            appearance?.CachedHairColor ?? dormant?.HairColor, appearance?.CachedFacialHairColor ?? dormant?.FacialHairColor,
            appearance != null ? new(appearance.CustomBaseLayers.Where(pair => !appearance.PermanentlyHidden.Contains(pair.Key))) : dormant?.Layers ?? new(),
            appearance?.HairGradientEnabled ?? dormant?.Gradient ?? false, appearance?.HairGradientColor ?? dormant?.GradientColor ?? Color.White,
            appearance != null ? new(appearance.TtsVoices) : dormant?.Voices ?? new(), appearance?.Voice.Id ?? dormant?.Voice ?? string.Empty,
            appearance?.SpeakerColor ?? dormant?.SpeakerColor ?? Color.White,
            CompOrNull<DnaComponent>(donor)?.DNA, CompOrNull<FingerprintComponent>(donor)?.Fingerprint,
            genome.Affinity, genome.Sensitivity, genome.Tolerance,
            active.Union(genome.Latent.Keys).ToDictionary(id => id,
                id => genome.Circuits.GetValueOrDefault(id, GeneCircuit.Default)),
            active, genome.AnatomyProgram, new(genome.SequenceVariants),
            includeLineage ? lineage.Lineage : GenomeLineage.None,
            form != null ? new ProtoId<GeneticFormPrototype>(form.ID) : (ProtoId<GeneticFormPrototype>?) null,
            appearance != null || dormant?.HasAppearance == true,
            form?.Variant ?? genome.FormVariant, genome.SequenceLayoutSeed.GetValueOrDefault(),
            languages?.KnownLanguages.Where(id => exposure?.AddedUnderstanding != true || id.Id != "GeneralLanguage").Select(id => id.Id).ToArray(),
            languages?.CantSpeakLanguages.Where(id => exposure?.AddedUnderstanding != true || id.Id != "GeneralLanguage").Select(id => id.Id).ToArray(), isolated);
    }

    private void OnGeneticClone(Entity<GenomeComponent> source, ref CloningEvent args)
    {
        if (!TryComp<HumanoidAppearanceComponent>(args.CloneUid, out _) || GeneticsExcluded(args.CloneUid) ||
            ReadGenome(source, includeLineage: false) is not { } record)
            return;

        ApplyLook(args.CloneUid, record);
        if (args.Settings.ID == "ChangelingCloningSettings")
        {
            GetGenome(args.CloneUid).StoredMimicGenome = record;
            return;
        }

        if (args.Settings.ID is not ("CloningPod" or "ParadoxCloningSettings"))
            return;

        var descendant = GetGenome(args.CloneUid);
        SetSequenceIdentity(descendant, record.Barcode, record.SequenceLayoutSeed);
        if (args.Settings.ID == "CloningPod")
            InheritDrift(source.Comp, descendant);
        ApplyStructural(args.CloneUid, record, onlyPublic: false);
    }

    private void OnMimicGenome(Entity<Content.Shared.DeadSpace.Changeling.ChangelingEvolutionComponent> ent,
        ref Content.Shared.Changeling.AfterChangelingTransformEvent args)
    {
        if (GeneticsExcluded(ent.Owner) || ReadGenome(args.StoredIdentity, includeLineage: false) is not { } record)
            return;

        var genome = GetGenome(ent.Owner);
        genome.MimicRoot = record.Barcode;
        ApplyIdentity(ent.Owner, record, rename: false);
        ApplyStructural(ent.Owner, record, onlyPublic: false);
        RefreshChamber(ent.Owner);
    }

    internal void AlignChangelingGenome(EntityUid body, string phase)
    {
        if (GeneticsExcluded(body))
            return;

        var genome = GetGenome(body);
        if (genome.MimicPhase == phase)
            return;

        genome.MimicPhase = phase;
        genome.MimicRoot ??= genome.Barcode;
        var identity = SHA256.HashData(Encoding.UTF8.GetBytes($"{genome.MimicRoot}:{phase}"));
        SetSequenceIdentity(genome, Convert.ToHexString(identity.AsSpan(0, 6)), _roundSequenceSeed);
        RefreshChamber(body);
    }

    private GenomeRecordInfo? InspectRecord(GenomeRecord? record, bool covert)
    {
        if (record == null)
            return null;

        var body = RecordBody(record);
        return new(record.Label, record.AnimalForm != null && body is { } animal ? animal.Id : record.Species?.Id ?? record.AnimalForm?.Id ?? string.Empty, record.Genes.Count,
            covert ? record.Lineage : GenomeLineage.None, record.Anatomy,
            record.Isolated);
    }

    private string HandleRecord(Entity<GeneticsWorkbenchComponent> lab, EntityUid operatorUid, EntityUid? patient,
        GeneticsMessage args, bool covert)
    {
        var buffers = covert ? lab.Comp.CovertRecords : lab.Comp.Records;
        if (args.Buffer < 0 || args.Buffer >= buffers.Length)
            return "genetics-record-unavailable";

        if (args.Action == GeneticsAction.ScanGenome && patient is { } donor)
        {
            var isolated = args.Trait;
            if (isolated != null && (covert || lab.Comp.Public.Isolated != isolated || ReadMorphogenicLocus(donor) != isolated))
                return "genetics-record-unavailable";
            if (HasComp<GeneticShellComponent>(donor) || ReadGenome(donor, covert, isolated) is not { } scan)
                return "genetics-record-unavailable";

            buffers[args.Buffer] = scan;
            return "genetics-record-captured";
        }

        if (args.Action == GeneticsAction.ClearGenome)
        {
            buffers[args.Buffer] = null;
            return "genetics-record-cleared";
        }

        if (buffers[args.Buffer] is not { } record)
            return "genetics-record-empty";
        if (ExcludedSpecies(record.Species?.Id) || args.Transfer is not
            (GenomeTransfer.Species or GenomeTransfer.Appearance or GenomeTransfer.Structural or GenomeTransfer.Full) ||
            record.Isolated != null && args.Action != GeneticsAction.ExportGenome && args.Transfer != GenomeTransfer.Structural)
            return "genetics-record-unavailable";

        switch (args.Action)
        {
            case GeneticsAction.ExportGenome:
                if (_timing.CurTime < lab.Comp.NextPrint)
                    return "genetics-print-cooling";

                if (lab.Comp.Disks <= 0)
                    return "genetics-no-disk";

                var cassette = SpawnAtPosition(GenomeCassette.Id, Transform(lab).Coordinates);
                Comp<GenomeCassetteComponent>(cassette).Record = record with
                {
                    Lineage = covert ? record.Lineage : GenomeLineage.None,
                };
                lab.Comp.Disks--;
                var label = record.Isolated is { } isolatedId
                    ? Loc.GetString(_prototypes.Index<GeneticTraitPrototype>(isolatedId).Name)
                    : record.Label;
                _meta.SetEntityName(cassette, Loc.GetString("genetics-cassette-label", ("donor", label)));
                lab.Comp.NextPrint = _timing.CurTime + TimeSpan.FromSeconds(8);
                return "genetics-record-exported";
            case GeneticsAction.RewriteGenome when patient is { } recipient:
                return RewriteRecipient(lab, operatorUid, recipient, record, args.Transfer, covert);
            case GeneticsAction.PrintGenomeGraft:
                if (lab.Comp.Syringes <= 0)
                    return "genetics-no-syringe";

                if (_timing.CurTime < lab.Comp.NextPrint)
                    return "genetics-print-cooling";

                if (args.Transfer == GenomeTransfer.Appearance && (!record.HasAppearance || record.AnimalForm != null))
                    return "genetics-record-species";
                if (PayForTransfer(lab.Owner, null, record, args.Transfer) is { } missing)
                    return missing;

                PrintGenomeGraft(lab, operatorUid, record, args.Transfer, covert);
                lab.Comp.Syringes--;
                return "genetics-genome-graft-ready";
            default:
                return "genetics-record-unavailable";
        }
    }

    private void OnCassetteInsert(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<GenomeCassetteComponent>(args.Used, out var cassette) ||
            cassette.Record is not { } record)
            return;

        var covert = lab.Comp.Operator == args.User && _ui.IsUiOpen(lab.Owner, GeneticsUiKey.Covert, args.User);
        var key = covert ? GeneticsUiKey.Covert : GeneticsUiKey.Laboratory;
        if (!CanOperate(lab, key, args.User))
            return;

        args.Handled = true;
        var buffers = covert ? lab.Comp.CovertRecords : lab.Comp.Records;
        var free = Array.FindIndex(buffers, entry => entry == null);
        var session = covert ? lab.Comp.Covert : lab.Comp.Public;
        if (ExcludedSpecies(record.Species?.Id) || free < 0)
        {
            session.Status = ExcludedSpecies(record.Species?.Id) ? "genetics-record-unavailable" : "genetics-record-full";
            _popup.PopupEntity(Loc.GetString(session.Status), lab.Owner, args.User);
        }
        else
        {
            buffers[free] = covert ? record : record with { Lineage = GenomeLineage.None };
            session.Status = "genetics-record-imported";
        }

        Refresh(lab);
    }

    private string? PayForTransfer(EntityUid lab, EntityUid? patient, GenomeRecord record, GenomeTransfer transfer)
    {
        var appearance = record.HasAppearance && record.AnimalForm == null &&
            transfer is GenomeTransfer.Appearance or GenomeTransfer.Full;
        var anatomy = transfer is GenomeTransfer.Structural or GenomeTransfer.Full ? record.Anatomy : null;
        return PayForGrowth(lab, patient, anatomy, appearance ? 12 : 0);
    }

    private string RewriteRecipient(Entity<GeneticsWorkbenchComponent>? lab, EntityUid operatorUid, EntityUid patient,
        GenomeRecord record, GenomeTransfer transfer, bool covert)
    {
        if (!Enum.IsDefined(transfer) || !IsSubject(patient) || ExcludedSpecies(record.Species?.Id))
            return "genetics-record-unavailable";

        if (record.Isolated is { } isolated)
        {
            if (transfer != GenomeTransfer.Structural || !_prototypes.TryIndex<GeneticTraitPrototype>(isolated, out var special) ||
                !special.Morphogenic || !Introduce(patient, [special]))
                return "genetics-record-unavailable";

            _logs.Add(LogType.Action, LogImpact.High,
                $"{ToPrettyString(operatorUid)} transferred {isolated} to {ToPrettyString(patient)}");
            return "genetics-record-rewritten";
        }

        var previousBody = patient;
        var appearance = CompOrNull<HumanoidAppearanceComponent>(patient);
        var beforeTransfer = GetGenome(patient).Active.ToHashSet();
        var animal = AnimalForm(patient);
        var sameForm = record.AnimalForm is { } lower ? animal?.ID == lower.Id : appearance?.Species == record.Species;
        GenomeRecord? original = null;
        if (transfer == GenomeTransfer.Appearance && (!sameForm || appearance == null || !record.HasAppearance))
            return "genetics-record-species";
        if (lab is { } terminal && PayForTransfer(terminal.Owner, sameForm ? patient : null, record, transfer) is { } missing)
            return missing;
        if ((transfer is GenomeTransfer.Species or GenomeTransfer.Full) && !sameForm)
        {
            if (RecordBody(record) is not { } targetBody)
                return "genetics-record-species";

            if (transfer == GenomeTransfer.Species)
            {
                original = ReadGenome(patient, includeLineage: true);
                if (original == null)
                    return "genetics-record-unavailable";
            }
            if (RemodelBody(lab, patient, targetBody) is not { } next)
                return "genetics-record-unavailable";

            patient = next;
            if (original != null && record.AnimalForm == null && record.Species is { } species)
                ApplyCrossSpeciesAppearance(patient, _prototypes.Index(species), original);
        }

        if (record.HasAppearance && (transfer is GenomeTransfer.Appearance or GenomeTransfer.Full))
            ApplyLook(patient, record);
        if (original != null)
        {
            ApplyIdentity(patient, original, rename: record.AnimalForm == null);
            if (record.AnimalForm != null)
                GetGenome(patient).DormantHumanoid = original;
            ApplyStructural(patient, original, onlyPublic: false, issueTransmitter: true, keepNative: true);
            ExpressInheritedLineage(patient, original.Lineage);
        }
        if (transfer == GenomeTransfer.Full)
            ApplyIdentity(patient, record, rename: false);
        if (transfer is GenomeTransfer.Structural or GenomeTransfer.Full)
            ApplyStructural(patient, record, onlyPublic: !covert, issueTransmitter: covert);
        if (transfer == GenomeTransfer.Full && AnimalForm(patient) != null)
        {
            var size = CompOrNull<GenomeComponent>(previousBody)?.DormantHumanoid?.Proportions
                ?? _scale.GetSpriteScale(previousBody);
            GetGenome(patient).DormantHumanoid = record.HasAppearance ? record with { Proportions = size } : null;
        }
        if (transfer == GenomeTransfer.Full && covert)
            ExpressInheritedLineage(patient, record.Lineage);
        if (previousBody != patient)
        {
            TransferCondition(previousBody, patient);
            TransferHeadOccupants(previousBody, patient);
            SeedTransformedTissues(patient);
            PlayFormAnimation(previousBody, patient);
            RemComp<PolymorphedEntityComponent>(patient);
            QueueDel(previousBody);
        }

        var edited = GetGenome(patient);
        edited.Modified = true;
        if (previousBody != patient && record.AnimalForm == null)
            edited.Strain = Math.Min(30, edited.Strain + 8);
        if (transfer is GenomeTransfer.Structural or GenomeTransfer.Full)
        {
            foreach (var id in edited.Active)
            {
                if (!beforeTransfer.Contains(id))
                    BeginBoost(edited, _prototypes.Index(id));
            }
            Recompute(patient, edited);
        }
        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(operatorUid)} applied a {transfer} genetic transfer to {ToPrettyString(patient)}");
        return "genetics-record-rewritten";
    }

    private EntProtoId? RecordBody(GenomeRecord record)
    {
        if (ExcludedSpecies(record.Species?.Id))
            return null;

        if (record.AnimalForm is { } animal)
            return _prototypes.TryIndex(animal, out var form) ? form.Animal : (EntProtoId?) null;

        return record.Species is { } humanoid && _prototypes.TryIndex(humanoid, out var species) ? species.Prototype : (EntProtoId?) null;
    }

    private EntityUid? RemodelBody(Entity<GeneticsWorkbenchComponent>? lab, EntityUid patient, EntProtoId target)
    {
        var chamber = CompOrNull<GeneticsChamberComponent>(lab?.Comp.ChamberEntity);
        if (chamber == null || !chamber.Locked)
            return ReplaceBody(lab, patient, target);
        chamber.Remodeling = true;
        try
        {
            return ReplaceBody(lab, patient, target);
        }
        finally
        {
            chamber.Remodeling = false;
        }
    }

    private EntityUid? ReplaceBody(Entity<GeneticsWorkbenchComponent>? lab, EntityUid patient, EntProtoId target)
    {
        if (target.Id == SyndicatBody || GeneticsExcluded(patient))
            return null;

        BaseContainer? chamber = null;
        if (lab is { } machine)
        {
            if (ChamberStatus(machine) != null || machine.Comp.ChamberEntity is not { } chamberUid ||
                !_containers.TryGetContainer(chamberUid, GeneticsChamberComponent.Slot, out chamber) ||
                !_containers.RemoveEntity(chamberUid, patient))
                return null;
        }
        else if (_containers.TryGetContainingContainer((patient, null, null), out _))
        {
            return null;
        }

        var canTransferInventory = HasComp<InventoryComponent>(patient) &&
            _prototypes.Index(target).TryComp<InventoryComponent>(out _, _components);
        var transformed = _polymorph.PolymorphEntity(patient, new PolymorphConfiguration
        {
            Entity = target,
            Inventory = canTransferInventory ? PolymorphInventoryChange.Transfer : PolymorphInventoryChange.Drop,
            TransferDamage = true,
            Forced = true,
            RevertOnCrit = false,
            RevertOnDeath = false,
            RevertOnDelete = false,
            AllowRepeatedMorphs = true,
        });
        if (transformed is { } body)
        {
            if (chamber == null || _containers.Insert(body, chamber))
            {
                if (HasComp<HumanoidAppearanceComponent>(body))
                {
                    RemComp<Content.Shared.NameIdentifier.NameIdentifierComponent>(body);
                    _meta.SetEntityName(body, Name(patient));
                }
                else
                    _meta.SetEntityName(body, _prototypes.Index(target).Name);
                TransferResonance(patient, body);
                if (TryComp<GenomeComponent>(patient, out var metabolism) && metabolism.BufferUntil > _timing.CurTime)
                    GetGenome(body).BufferUntil = metabolism.BufferUntil;
                return body;
            }

            _polymorph.Revert(body);
        }

        if (chamber != null)
            _containers.Insert(patient, chamber);
        return null;
    }

    private void ApplyLook(EntityUid target, GenomeRecord record)
    {
        if (!TryComp<HumanoidAppearanceComponent>(target, out var appearance))
            return;

        appearance.SkinColor = record.Skin;
        appearance.EyeColor = record.Eyes;
        ClearIncident(target);
        appearance.Age = record.Age;
        appearance.MarkingSet = new(record.Markings);
        appearance.CustomBaseLayers = new(record.Layers);
        appearance.HairGradientEnabled = record.Gradient;
        appearance.HairGradientColor = record.GradientColor;
        appearance.CachedHairColor = record.HairColor;
        appearance.CachedFacialHairColor = record.FacialHairColor;
        _humanoid.SetSex(target, record.Sex, false, appearance);
        _humanoid.SetGender((target, appearance), record.Gender);
        Dirty(target, appearance);
    }

    private void ApplyIdentity(EntityUid target, GenomeRecord record, bool rename = true)
    {
        if (rename)
            _meta.SetEntityName(target, record.Label);
        if (TryComp<HumanoidAppearanceComponent>(target, out var appearance))
        {
            if (record.Voice.Length > 0)
                _humanoid.SetTTSVoice(target, record.Voice, appearance, record.Voices);
            appearance.SpeakerColor = record.SpeakerColor;
            Dirty(target, appearance);
        }

        if (record.Dna is { } dna)
        {
            var forensic = EnsureComp<DnaComponent>(target);
            forensic.DNA = dna;
            var changed = new GenerateDnaEvent(target, dna);
            RaiseLocalEvent(target, ref changed);
            Dirty(target, forensic);
        }

        if (record.Fingerprint is { } fingerprint)
        {
            var prints = EnsureComp<FingerprintComponent>(target);
            prints.Fingerprint = fingerprint;
            Dirty(target, prints);
        }

        SetSequenceIdentity(GetGenome(target), record.Barcode, record.SequenceLayoutSeed);
    }

    private static void SetSequenceIdentity(GenomeComponent genome, string barcode, Guid layoutSeed)
    {
        if (genome.Barcode != barcode || genome.SequenceLayoutSeed != layoutSeed)
            genome.SequenceVariants.Clear();

        genome.Barcode = barcode;
        genome.SequenceLayoutSeed = layoutSeed;
    }

    private void ApplyStructural(EntityUid target, GenomeRecord record, bool onlyPublic, bool issueTransmitter = false,
        bool keepNative = false)
    {
        var genome = GetGenome(target);
        if (record.Languages != null)
            ApplyLanguages(target, record.Languages, record.PassiveLanguages ?? []);
        genome.Affinity = record.Affinity;
        genome.Sensitivity = record.Sensitivity;
        genome.Tolerance = record.Tolerance;
        if (record.Species is { } humanoid && CompOrNull<HumanoidAppearanceComponent>(target)?.Species == humanoid)
            genome.FormVariant = record.FormVariant;
        var toReplace = genome.Active.Concat(genome.Latent.Keys)
            .Where(id => !onlyPublic || _prototypes.TryIndex(id, out var trait) && trait.Trigger == GeneticTrigger.Immediate)
            .Distinct().ToArray();
        foreach (var id in toReplace)
        {
            if (keepNative && _prototypes.TryIndex(id, out var native) && native.NativeSpecies ==
                CompOrNull<HumanoidAppearanceComponent>(target)?.Species && native.NativeSpecies != null)
                continue;
            ForgetLocus(genome, id);
        }

        EntityUid? transmitter = null;
        foreach (var (id, circuit) in record.Genes)
        {
            if (!_prototypes.TryIndex(id, out var trait) || trait.Morphogenic || !SupportsGene(target, trait) ||
                onlyPublic && trait.Trigger != GeneticTrigger.Immediate)
                continue;

            genome.Circuits[id] = circuit;
            if (trait.Trigger == GeneticTrigger.Immediate || record.ActiveGenes.Contains(id))
                genome.Active.Add(id);
            else
            {
                var seconds = trait.Trigger == GeneticTrigger.Delayed ? _random.Next(50, 81) : 0;
                genome.Latent[id] = _timing.CurTime + TimeSpan.FromSeconds(seconds);
                if (trait.Trigger == GeneticTrigger.Signal && issueTransmitter)
                {
                    transmitter ??= SpawnAtPosition("GeneticsSignalTransmitter", Transform(target).Coordinates);
                    genome.Receivers[id] = transmitter.Value;
                    Comp<GeneticsTransmitterComponent>(transmitter.Value).Target = target;
                }
            }
        }

        if (CanRewriteAnatomy(target) && (record.Anatomy != null || genome.AnatomyProgram != null || genome.SuspendedParts.Count > 0))
            ApplyAnatomy(target, genome, record.Anatomy);
        if (AnimalForm(target) != null)
            genome.AnatomyProgram = record.Anatomy;
        if (genome.Barcode == record.Barcode && genome.SequenceLayoutSeed == record.SequenceLayoutSeed)
        {
            genome.SequenceVariants.Clear();
            foreach (var (address, variant) in record.SequenceVariants)
                genome.SequenceVariants.Add(address, variant);
        }
        Recompute(target, genome);
    }

    private void ExpressInheritedLineage(EntityUid target, GenomeLineage lineage)
    {
        var genome = GetGenome(target);
        genome.Lineage |= lineage;
        if ((lineage & GenomeLineage.Changeling) != 0 && !HasComp<ChangelingIdentityComponent>(target) &&
            _prototypes.Index(ChangelingInheritance).TryComp<AntagSelectionComponent>(out var selection, _components) &&
            selection.Definitions.Count > 0)
            EntityManager.AddComponents(target, selection.Definitions[0].Components);

        var express = new ExpressGenomeLineageEvent(lineage);
        RaiseLocalEvent(target, ref express);
    }
}
