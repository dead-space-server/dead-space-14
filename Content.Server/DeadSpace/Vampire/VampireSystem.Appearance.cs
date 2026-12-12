// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Humanoid;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Rejuvenate;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private static readonly HumanoidVisualLayers[] ReplacedFeatures =
    [
        HumanoidVisualLayers.Eyes,
        HumanoidVisualLayers.HeadTop,
        HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.Special,
        HumanoidVisualLayers.Snout,
        HumanoidVisualLayers.SnoutCover,
        HumanoidVisualLayers.Hair,
        HumanoidVisualLayers.FacialHair,
    ];

    private void InitializeNosferatuAppearance()
    {
        SubscribeLocalEvent<NosferatuAppearanceComponent, RejuvenateEvent>(OnNosferatuRejuvenated,
            after: [typeof(LimbWoundSystem)]);
    }

    private void OnNosferatuRejuvenated(Entity<NosferatuAppearanceComponent> entity, ref RejuvenateEvent args)
    {
        if (TryComp<HumanoidAppearanceComponent>(entity, out var appearance))
            _humanoid.SetLayersVisibility((entity.Owner, appearance), ReplacedFeatures, visible: false);
    }

    private void ApplyNosferatuAppearance(EntityUid uid)
    {
        if (!TryComp<HumanoidAppearanceComponent>(uid, out var appearance) || HasComp<NosferatuAppearanceComponent>(uid))
            return;

        var original = AddComp<NosferatuAppearanceComponent>(uid);
        original.Skin = appearance.SkinColor;
        if (appearance.CustomBaseLayers.TryGetValue(HumanoidVisualLayers.Head, out var head))
            original.Head = head;
        original.NewlyHidden = Array.FindAll(ReplacedFeatures, layer => !appearance.PermanentlyHidden.Contains(layer));

        _humanoid.SetSkinColor(uid, Color.FromHex("#a89b86"), sync: false, verify: false, humanoid: appearance);
        _humanoid.SetBaseLayerId(uid, HumanoidVisualLayers.Head, "MobVampireNosferatuHead", sync: false, humanoid: appearance);
        _humanoid.SetBaseLayerColor(uid, HumanoidVisualLayers.Head, Color.White, sync: false, humanoid: appearance);
        _humanoid.SetLayersVisibility((uid, appearance), original.NewlyHidden, visible: false);
        Dirty(uid, appearance);
    }

    private void RestoreNosferatuAppearance(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<NosferatuAppearanceComponent>(uid, out var original))
            return;

        if (TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
        {
            if (original.Head is { } head)
                appearance.CustomBaseLayers[HumanoidVisualLayers.Head] = head;
            else
                appearance.CustomBaseLayers.Remove(HumanoidVisualLayers.Head);

            _humanoid.SetSkinColor(uid, original.Skin, sync: false, verify: false, humanoid: appearance);
            _humanoid.SetLayersVisibility((uid, appearance), original.NewlyHidden, visible: true);
            Dirty(uid, appearance);
        }

        RemComp<NosferatuAppearanceComponent>(uid);
    }
}
