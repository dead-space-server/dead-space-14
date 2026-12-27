// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Paper;
using Content.Shared.Power;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public readonly record struct ForensicSample(Guid Source, GeneticSpecimen Image,
    GeneticSpecimen? Original = null, FragmentAlignment? Alignment = null);

public sealed partial class GeneticsSystem
{
    private static readonly ProtoId<ReagentPrototype> SampleDiluent = "Water";
    public static readonly ProtoId<SourcePortPrototype> ForensicsSender = "GeneticsForensicsSender";
    public static readonly ProtoId<SinkPortPrototype> ForensicsReceiver = "GeneticsForensicsReceiver";

    private void InitializeForensics()
    {
        SubscribeLocalEvent<GeneticReconstructorComponent, LinkAttemptEvent>(OnProjectorLink);
        SubscribeLocalEvent<GeneticReconstructorComponent, PowerChangedEvent>(OnProjectorPower);
        SubscribeLocalEvent<GeneticReconstructorComponent, AnchorStateChangedEvent>(OnProjectorAnchor);
        SubscribeLocalEvent<GeneticReconstructorComponent, ComponentShutdown>(OnProjectorShutdown);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, ComponentShutdown>(OnForensicConsoleShutdown);
    }

    private void OnProjectorLink(Entity<GeneticReconstructorComponent> pad, ref LinkAttemptEvent args)
    {
        if (args.SinkPort == ForensicsReceiver.Id && (args.SourcePort != ForensicsSender.Id ||
            !HasComp<GeneticsWorkbenchComponent>(args.Source) || pad.Comp.Console != null))
            args.Cancel();
    }

    private void LinkProjector(Entity<GeneticsWorkbenchComponent> lab, Entity<GeneticReconstructorComponent> pad)
    {
        if (lab.Comp.Reconstructor != null || pad.Comp.Console != null)
            return;
        lab.Comp.Reconstructor = pad.Owner;
        pad.Comp.Console = lab.Owner;
        Refresh(lab);
    }

    private void OnProjectorPower(Entity<GeneticReconstructorComponent> pad, ref PowerChangedEvent args) =>
        CheckProjector(pad, _timing.CurTime);

    private void OnProjectorAnchor(Entity<GeneticReconstructorComponent> pad, ref AnchorStateChangedEvent args) =>
        CheckProjector(pad, _timing.CurTime);

    private void OnForensicConsoleShutdown(Entity<GeneticsWorkbenchComponent> lab, ref ComponentShutdown args) =>
        UnlinkProjector(lab);

    private void OnProjectorShutdown(Entity<GeneticReconstructorComponent> pad, ref ComponentShutdown args)
    {
        if (pad.Comp.Console is { } uid && TryComp<GeneticsWorkbenchComponent>(uid, out var lab) &&
            lab.Reconstructor == pad.Owner)
            UnlinkProjector((uid, lab));
    }

    private void UnlinkProjector(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (lab.Comp.Reconstructor is not { } uid)
            return;
        if (TryComp<GeneticReconstructorComponent>(uid, out var pad) && pad.Console == lab.Owner)
        {
            if (!TerminatingOrDeleted(uid))
                SetProjection((uid, pad), null, 0);
            pad.Console = null;
        }
        lab.Comp.Reconstructor = null;
        lab.Comp.ProjectorOnline = false;
        if (!TerminatingOrDeleted(lab.Owner))
            Refresh(lab);
    }

    private bool ReadyProjector(Entity<GeneticsWorkbenchComponent> lab, EntityUid pad) =>
        lab.Comp.Reconstructor == pad && !TerminatingOrDeleted(pad) && !TerminatingOrDeleted(lab.Owner) &&
        Transform(pad).Anchored && Transform(lab).Anchored && _power.IsPowered(lab.Owner) &&
        _power.IsPowered(pad) && TryComp<DeviceLinkSourceComponent>(lab, out var ports) &&
        _transform.GetMapCoordinates(pad).InRange(_transform.GetMapCoordinates(lab.Owner), ports.Range);

    private void UpdateProjectors(TimeSpan now)
    {
        var query = EntityQueryEnumerator<GeneticReconstructorComponent>();
        while (query.MoveNext(out var uid, out var pad))
            CheckProjector((uid, pad), now);
    }

    private void CheckProjector(Entity<GeneticReconstructorComponent> pad, TimeSpan now)
    {
        if (pad.Comp.Console is not { } owner || !TryComp<GeneticsWorkbenchComponent>(owner, out var lab) ||
            lab.Reconstructor != pad.Owner || TerminatingOrDeleted(owner))
            return;

        var online = ReadyProjector((owner, lab), pad.Owner);
        var expired = pad.Comp.Selection != 0 && (!online || now >= pad.Comp.Expires);
        if (expired)
            SetProjection(pad, null, 0);
        if (expired || lab.ProjectorOnline != online)
        {
            lab.ProjectorOnline = online;
            Refresh((owner, lab));
        }
    }

    private void SetProjection(Entity<GeneticReconstructorComponent> pad, GeneticSpecimen? image, int selection)
    {
        pad.Comp.Image = image;
        pad.Comp.Selection = selection;
        pad.Comp.Expires = _timing.CurTime + TimeSpan.FromMinutes(2);
        Dirty(pad);
    }

    private void StopProjection(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (lab.Comp.Reconstructor is { } uid && TryComp<GeneticReconstructorComponent>(uid, out var pad) &&
            pad.Console == lab.Owner && pad.Selection != 0 && !TerminatingOrDeleted(uid))
            SetProjection((uid, pad), null, 0);
    }

    private static string? InbornFeatures(HumanoidAppearanceComponent? appearance)
    {
        if (appearance == null)
            return null;
        var result = new List<string>();
        foreach (var category in new[] { MarkingCategories.HeadTop, MarkingCategories.HeadSide, MarkingCategories.Snout, MarkingCategories.Tail })
        {
            if (!appearance.MarkingSet.Markings.TryGetValue(category, out var marks))
                continue;
            foreach (var mark in marks.Take(3))
                result.Add($"{(byte) category}:{mark.ToString()}");
        }
        return result.Count == 0 ? null : string.Join('|', result);
    }

    private static Color? NaturalHair(HumanoidAppearanceComponent? appearance)
    {
        if (appearance == null)
            return null;
        if (appearance.CachedHairColor is { } cached)
            return cached;
        if (appearance.MarkingSet.Markings.TryGetValue(MarkingCategories.Hair, out var marks))
        {
            foreach (var mark in marks)
            {
                if (mark.MarkingColors.Count != 0)
                    return mark.MarkingColors[0];
            }
        }
        return null;
    }

    internal ForensicSample? AnalyzeBlood(GeneticBloodData data, Solution solution, bool processed)
    {
        if (data.Specimen is not { } image)
            return null;

        var age = _timing.CurTime - data.Collected;
        var quality = data.Spill && age >= TimeSpan.FromMinutes(10) ? 70 : 100;
        if (solution.Volume < 2 || processed)
            quality = Math.Min(quality, 70);
        if (solution.ContainsPrototype(SampleDiluent.Id))
            quality = Math.Min(quality, 45);
        if (solution.Temperature >= 370)
            quality = 20;
        return new(data.Source, Reconstruct(image, quality, false), image);
    }

    private static GeneticSpecimen Reconstruct(GeneticSpecimen image, int quality, bool refined)
    {
        var scale = image.Proportions;
        var precision = refined ? 100f : 10f;
        return image with
        {
            Quality = quality,
            Refined = refined,
            Features = quality == 100 ? image.Features : null,
            Hair = quality == 100 ? image.Hair : null,
            AgeBand = quality < 65 ? 0 : refined ? image.AgeBand : image.AgeBand / 10 * 10,
            Proportions = quality >= 65 && scale != default
                ? new Vector2(MathF.Round(scale.X * precision), MathF.Round(scale.Y * precision)) / precision : Vector2.One,
            Eyes = quality >= 65 ? image.Eyes : Color.Gray,
            Skin = quality >= 45 ? image.Skin : Color.Gray,
            Sex = quality >= 45 ? image.Sex : Sex.Unsexed,
        };
    }

    private void AlignFragment(Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage args)
    {
        if (args.Dose is not (1 or 2) ||
            (args.Dose == 1 ? lab.Comp.FirstSample : lab.Comp.SecondSample) is not
                { Original: { } image, Alignment: { } board } sample ||
            sample.Image.Refined || sample.Image.Quality <= FragmentAlignment.ExhaustedQuality)
            return;

        var check = args.Action == GeneticsAction.CheckAlignment;
        if (!check)
        {
            if (args.Segment is not (0 or 1))
                return;
            sample = sample with { Alignment = board.Shift(args.Segment, args.Reverse) };
        }
        else
        {
            if (board.Failed)
                return;

            var matched = board.Top == 0 && board.Bottom == 0;
            var quality = matched ? sample.Image.Quality switch
            {
                20 => 45,
                45 => 70,
                _ => 100,
            } : FragmentAlignment.Degrade(sample.Image.Quality);
            var result = Reconstruct(image, quality, matched);
            sample = sample with
            {
                Image = result,
                Alignment = board with { Failed = !matched },
                Source = sample.Image.Quality < 45 ? Guid.Empty : sample.Source,
            };
            if (matched)
                PrintSpecimen(lab, result);
            else
                lab.Comp.LastSpecimen = result;

            if (lab.Comp.Reconstructor is { } uid && TryComp<GeneticReconstructorComponent>(uid, out var pad) &&
                pad.Console == lab.Owner && pad.Selection == args.Dose && ReadyProjector(lab, uid))
            {
                pad.Image = result;
                Dirty(uid, pad);
            }
            lab.Comp.Public.Status = matched ? "genetics-align-finished" :
                quality <= FragmentAlignment.ExhaustedQuality ? "genetics-align-exhausted" : "genetics-align-failed";
        }

        if (args.Dose == 1)
            lab.Comp.FirstSample = sample;
        else
            lab.Comp.SecondSample = sample;
        Refresh(lab, advance: check);
    }

    internal void StoreEvidence(Entity<GeneticsWorkbenchComponent> lab, ForensicSample sample)
    {
        StopProjection(lab);
        if (sample.Original is { Species: not null } && !sample.Image.Refined)
        {
            int Offset() => _random.Next(2) == 0 ? _random.Next(1, 4) : FragmentAlignment.Columns - _random.Next(1, 4);
            sample = sample with { Alignment = new FragmentAlignment(_random.Next(1 << 22), Offset(), Offset()) };
        }
        if (lab.Comp.FirstSample == null)
            lab.Comp.FirstSample = sample;
        else
            lab.Comp.SecondSample = sample;
        lab.Comp.LastSpecimen = sample.Image;
    }

    internal static bool? CommonSource(ForensicSample? a, ForensicSample? b)
    {
        if (a == null || b == null || a.Value.Source == Guid.Empty || b.Value.Source == Guid.Empty ||
            a.Value.Image.Quality < 45 || b.Value.Image.Quality < 45)
            return null;
        return a.Value.Source == b.Value.Source;
    }

    private GeneticForensicsInfo ReadForensics(Entity<GeneticsWorkbenchComponent> lab)
    {
        var a = lab.Comp.FirstSample;
        var b = lab.Comp.SecondSample;
        var selection = 0;
        var online = false;
        if (lab.Comp.Reconstructor is { } uid && TryComp<GeneticReconstructorComponent>(uid, out var pad) &&
            pad.Console == lab.Owner)
        {
            online = ReadyProjector(lab, uid);
            if (online)
                selection = pad.Selection;
        }
        lab.Comp.ProjectorOnline = online;
        return new(a?.Image, b?.Image, CommonSource(a, b), lab.Comp.Reconstructor != null, online, selection,
            a?.Alignment, b?.Alignment);
    }

    internal string ProcessEvidence(Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage args)
    {
        var a = lab.Comp.FirstSample;
        var b = lab.Comp.SecondSample;
        switch (args.Action)
        {
            case GeneticsAction.ClearSamples:
                StopProjection(lab);
                lab.Comp.FirstSample = lab.Comp.SecondSample = null;
                lab.Comp.LastSpecimen = null;
                return "genetics-evidence-cleared";
            case GeneticsAction.ProjectSample:
                if (lab.Comp.Reconstructor is not { } uid || !TryComp<GeneticReconstructorComponent>(uid, out var pad) ||
                    pad.Console != lab.Owner || !ReadyProjector(lab, uid))
                    return "genetics-evidence-offline";
                if (args.Dose == 0)
                {
                    StopProjection(lab);
                    return "genetics-evidence-off";
                }
                if (args.Dose is not (1 or 2) ||
                    (args.Dose == 1 ? a : b) is not { Image.Species: not null } chosen)
                    return "genetics-evidence-no-image";
                SetProjection((uid, pad), chosen.Image, args.Dose);
                return "genetics-evidence-on";
            case GeneticsAction.CompareSamples when a != null && b != null:
                if (_timing.CurTime < lab.Comp.NextComparison)
                    return "genetics-evidence-cooling";
                lab.Comp.NextComparison = _timing.CurTime + TimeSpan.FromSeconds(10);
                var result = SpawnAtPosition("Paper", Transform(lab).Coordinates);
                var comparison = GeneticComparison.Describe(a.Value.Image, b.Value.Image, CommonSource(a, b));
                _geneticReports.SetContent((result, Comp<PaperComponent>(result)), comparison);
                _meta.SetEntityName(result, Loc.GetString("genetics-evidence-report"));
                return "genetics-evidence-printed";
            case GeneticsAction.SeparateSamples:
                return SeparateEvidence(lab, args.Actor);
            default:
                return "genetics-evidence-missing";
        }
    }

    private string SeparateEvidence(Entity<GeneticsWorkbenchComponent> lab, EntityUid user)
    {
        if (!_hands.TryGetActiveItem(user, out var held) || !TryComp<InjectorComponent>(held, out var injector) ||
            !_solutions.TryGetSolution(held.Value, injector.SolutionName, out var solution, out var contents))
            return "genetics-evidence-syringe";

        var samples = new List<GeneticBloodData>();
        var impurities = new List<string>();
        foreach (var item in contents.Contents)
        {
            if (item.Reagent.Prototype == SampleDiluent.Id)
                continue;

            var source = item.Reagent.Data?.OfType<GeneticBloodData>().FirstOrDefault();
            if (source?.Specimen == null || source.ReagentPrototype != item.Reagent.Prototype)
            {
                impurities.Add(item.Reagent.Prototype);
                continue;
            }
            if (!samples.Any(s => s.Source == source.Source && s.Specimen == source.Specimen))
                samples.Add(source);
        }
        if (impurities.Any(id => !samples.Any(sample => IsNativeCell(id, sample))))
            return "genetics-blood-contaminated";
        if (samples.Count is < 1 or > 2 || samples.Count == 1 && !contents.ContainsPrototype(SampleDiluent.Id))
            return "genetics-evidence-separate-error";

        if (lab.Comp.FirstSample != null || lab.Comp.SecondSample != null)
            return "genetics-evidence-clear-first";
        foreach (var sample in samples)
        {
            if (AnalyzeBlood(sample, contents, true) is { } evidence)
                StoreEvidence(lab, evidence);
        }
        _solutions.RemoveAllSolution(solution.Value);
        _logs.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user)} separated blood evidence at {ToPrettyString(lab.Owner)}");
        return "genetics-evidence-processed";
    }

    private static string SpecimenSummary(GeneticSpecimen specimen) => GeneticComparison.Details(specimen);
}
