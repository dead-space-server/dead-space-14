// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Humanoid;
using Robust.Shared.Serialization;

namespace Content.Shared.Humanoid;

public abstract partial class SharedHumanoidAppearanceSystem
{
    public void CopyAppearanceGradients(EntityUid uid,
        HumanoidCharacterAppearance appearance,
        HumanoidAppearanceComponent? humanoid = null)
    {
        if (!Resolve(uid, ref humanoid))
            return;

        humanoid.HairGradientEnabled = appearance.HairGradientEnabled;
        humanoid.HairGradientColor = appearance.HairGradientColor;
        humanoid.HairGradientStyle = appearance.HairGradientStyle;
        humanoid.HairGradientDensity = appearance.HairGradientDensity;

        humanoid.FacialHairGradientEnabled = appearance.FacialHairGradientEnabled;
        humanoid.FacialHairGradientColor = appearance.FacialHairGradientColor;
        humanoid.FacialHairGradientStyle = appearance.FacialHairGradientStyle;
        humanoid.FacialHairGradientDensity = appearance.FacialHairGradientDensity;

        humanoid.BodyGradientEnabled = appearance.BodyGradientEnabled;
        humanoid.BodyGradientColor = appearance.BodyGradientColor;
        humanoid.BodyGradientStyle = appearance.BodyGradientStyle;
        humanoid.BodyGradientDensity = appearance.BodyGradientDensity;

        Dirty(uid, humanoid);
    }

    public void SetHairGradient(EntityUid uid,
        bool enabled,
        Color color,
        GradientStyle style,
        float density,
        HumanoidAppearanceComponent? humanoid = null)
    {
        SetZoneGradient(uid, enabled, color, style, density, humanoid, HumanoidGradientZone.Hair);
    }

    public void SetFacialHairGradient(EntityUid uid,
        bool enabled,
        Color color,
        GradientStyle style,
        float density,
        HumanoidAppearanceComponent? humanoid = null)
    {
        SetZoneGradient(uid, enabled, color, style, density, humanoid, HumanoidGradientZone.FacialHair);
    }

    public void SetBodyGradient(EntityUid uid,
        bool enabled,
        Color color,
        GradientStyle style,
        float density,
        HumanoidAppearanceComponent? humanoid = null)
    {
        SetZoneGradient(uid, enabled, color, style, density, humanoid, HumanoidGradientZone.Body);
    }

    private void SetZoneGradient(EntityUid uid,
        bool enabled,
        Color color,
        GradientStyle style,
        float density,
        HumanoidAppearanceComponent? humanoid,
        HumanoidGradientZone zone)
    {
        if (!Resolve(uid, ref humanoid))
            return;

        color = new Color(color.RByte, color.GByte, color.BByte);
        style = Enum.IsDefined(style) ? style : GradientStyle.Classic;
        density = Math.Clamp(float.IsFinite(density) ? density : 0.5f, 0f, 1f);

        switch (zone)
        {
            case HumanoidGradientZone.Hair:
                humanoid.HairGradientEnabled = enabled;
                humanoid.HairGradientColor = color;
                humanoid.HairGradientStyle = style;
                humanoid.HairGradientDensity = density;
                break;
            case HumanoidGradientZone.FacialHair:
                humanoid.FacialHairGradientEnabled = enabled;
                humanoid.FacialHairGradientColor = color;
                humanoid.FacialHairGradientStyle = style;
                humanoid.FacialHairGradientDensity = density;
                break;
            case HumanoidGradientZone.Body:
                humanoid.BodyGradientEnabled = enabled;
                humanoid.BodyGradientColor = color;
                humanoid.BodyGradientStyle = style;
                humanoid.BodyGradientDensity = density;
                break;
        }

        Dirty(uid, humanoid);
    }
}

[Serializable, NetSerializable]
public enum HumanoidGradientZone : byte
{
    Hair,
    FacialHair,
    Body,
}
