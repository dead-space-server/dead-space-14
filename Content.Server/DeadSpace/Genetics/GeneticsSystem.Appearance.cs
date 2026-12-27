// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Sprite;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private SharedHumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private SharedScaleVisualsSystem _scale = default!;
    [Dependency] private MarkingManager _markings = default!;

    private static readonly HumanoidVisualLayers[] ContourLayers =
    [
        HumanoidVisualLayers.Hair, HumanoidVisualLayers.FacialHair, HumanoidVisualLayers.Snout, HumanoidVisualLayers.HeadTop,
        HumanoidVisualLayers.HeadSide, HumanoidVisualLayers.Tail,
    ];

    private string Pigment(EntityUid user, EntityUid patient, HumanoidVisualLayers layer, string? rgb)
    {
        if (!IsSubject(patient) || !TryComp<HumanoidAppearanceComponent>(patient, out var appearance) ||
            rgb is not { Length: 7 } || rgb[0] != '#' || !Color.TryFromHex(rgb, out var color))
            return "genetics-pigment-invalid";

        switch (layer)
        {
            case HumanoidVisualLayers.Hair:
                if (!TintMarkings(appearance, layer, color))
                    return "genetics-no-hair";

                appearance.CachedHairColor = color;
                break;
            case HumanoidVisualLayers.FacialHair:
                if (!TintMarkings(appearance, layer, color))
                    return "genetics-no-hair";

                appearance.CachedFacialHairColor = color;
                break;
            case HumanoidVisualLayers.Eyes:
                appearance.EyeColor = color;
                break;
            case HumanoidVisualLayers.Head or HumanoidVisualLayers.Chest or HumanoidVisualLayers.Snout or HumanoidVisualLayers.Tail
                or HumanoidVisualLayers.HeadSide or HumanoidVisualLayers.HeadTop
                or HumanoidVisualLayers.LArm or HumanoidVisualLayers.RArm or HumanoidVisualLayers.LLeg or HumanoidVisualLayers.RLeg
                or HumanoidVisualLayers.LHand or HumanoidVisualLayers.RHand or HumanoidVisualLayers.LFoot or HumanoidVisualLayers.RFoot:
                var coloredMarking = TintMarkings(appearance, layer, color);
                if (!appearance.CustomBaseLayers.ContainsKey(layer) &&
                    !_prototypes.Index(_prototypes.Index(appearance.Species).SpriteSet).Sprites.ContainsKey(layer))
                {
                    if (!coloredMarking)
                        return "genetics-pigment-invalid";
                    break;
                }

                _humanoid.SetBaseLayerColor(patient, layer, color, sync: false, appearance);
                break;
            default:
                return "genetics-pigment-invalid";
        }

        Dirty(patient, appearance);
        _logs.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user)} changed the pigment of {layer} on {ToPrettyString(patient)}");
        return "genetics-appearance-changed";
    }

    private string PigmentWhole(EntityUid user, EntityUid patient, string? rgb, bool gradient)
    {
        if (!IsSubject(patient) || !TryComp<HumanoidAppearanceComponent>(patient, out var appearance) ||
            rgb is not { Length: 7 } || rgb[0] != '#' || !Color.TryFromHex(rgb, out var color))
            return "genetics-pigment-invalid";

        if (gradient)
        {
            appearance.HairGradientEnabled = true;
            appearance.HairGradientColor = color;
        }
        else
        {
            _humanoid.SetSkinColor(patient, color, sync: false, verify: false, appearance);
            TintMarkings(appearance, HumanoidVisualLayers.Tail, color);
        }

        Dirty(patient, appearance);
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(user)} changed {(gradient ? "the hair gradient" : "the base skin pigment")} of {ToPrettyString(patient)}");
        return "genetics-appearance-changed";
    }

    private bool TintMarkings(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer, Color color)
    {
        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        if (!appearance.MarkingSet.Markings.TryGetValue(category, out var markings))
            return false;

        var tinted = false;
        foreach (var marking in markings)
        {
            if (!_markings.TryGetMarking(marking, out var prototype) || prototype.BodyPart != layer)
                continue;

            marking.SetColor(color);
            tinted = true;
        }

        return tinted;
    }

    private static bool CanUseContour(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer, MarkingPrototype prototype)
    {
        return prototype.BodyPart == layer && !prototype.SponsorOnly &&
               (!appearance.MarkingSet.Points.TryGetValue(prototype.MarkingCategory, out var points) ||
                !points.OnlyWhitelisted || prototype.SpeciesRestrictions != null);
    }

    private int FindContour(HumanoidAppearanceComponent appearance, HumanoidVisualLayers layer, MarkingCategories category)
    {
        if (!appearance.MarkingSet.Markings.TryGetValue(category, out var markings))
            return -1;

        return markings.FindIndex(marking => _markings.TryGetMarking(marking, out var prototype) &&
                                             prototype.BodyPart == layer && !prototype.SponsorOnly);
    }

    private string Contour(EntityUid user, EntityUid patient, HumanoidVisualLayers layer, string? id)
    {
        if (!IsSubject(patient) || id is not { Length: > 0 and <= 128 } ||
            !TryComp<HumanoidAppearanceComponent>(patient, out var appearance) || !ContourLayers.Contains(layer))
            return "genetics-unavailable";

        var category = MarkingCategoriesConversion.FromHumanoidVisualLayers(layer);
        var index = FindContour(appearance, layer, category);
        if (index < 0 || !_markings.MarkingsByCategoryAndSpeciesAndSex(category, appearance.Species.Id, appearance.Sex)
                .TryGetValue(id, out var prototype) || !CanUseContour(appearance, layer, prototype))
            return "genetics-unavailable";

        var markings = appearance.MarkingSet.Markings[category];
        var previous = markings[index];
        var replacement = prototype.AsMarking();
        replacement.Visible = previous.Visible;
        replacement.Forced = previous.Forced;
        for (var i = 0; i < replacement.MarkingColors.Count && previous.MarkingColors.Count > 0; i++)
            replacement.SetColor(i, previous.MarkingColors[Math.Min(i, previous.MarkingColors.Count - 1)]);

        appearance.MarkingSet.Replace(category, index, replacement);
        Dirty(patient, appearance);
        _logs.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user)} reshaped {layer} on {ToPrettyString(patient)}");
        return "genetics-appearance-changed";
    }
}
