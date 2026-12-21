using System.Numerics;
using Content.Shared.DeadSpace.Genetics; //DS-14
using Content.Shared.Sprite;
using Robust.Client.GameObjects;

namespace Content.Client.Sprite;

public sealed partial class ScaleVisualsSystem : SharedScaleVisualsSystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    private static readonly Vector2 HulkScale = new(1.23f, 1.15f); //DS-14

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ScaleVisualsComponent, AppearanceChangeEvent>(OnChangeData);
        //DS-14 start
        SubscribeLocalEvent<GeneticHulkComponent, ComponentStartup>(OnHulkStarted);
        SubscribeLocalEvent<GeneticHulkComponent, ComponentShutdown>(OnHulkEnded);
        //DS-14 end
    }

    private void OnChangeData(Entity<ScaleVisualsComponent> ent, ref AppearanceChangeEvent args)
    {
        if (!args.AppearanceData.TryGetValue(ScaleVisuals.Scale, out var scale) ||
            args.Sprite == null) return;

        // save the original scale
        ent.Comp.OriginalScale ??= args.Sprite.Scale;

        var vecScale = (Vector2)scale;
        _sprite.SetScale((ent.Owner, args.Sprite), HasComp<GeneticHulkComponent>(ent) ? vecScale * HulkScale : vecScale); //DS-14
    }

    // revert to the original scale
    protected override void ResetScale(Entity<ScaleVisualsComponent> ent)
    {
        base.ResetScale(ent);

        if (ent.Comp.OriginalScale != null)
            _sprite.SetScale(ent.Owner, ent.Comp.OriginalScale.Value * (HasComp<GeneticHulkComponent>(ent) ? HulkScale : Vector2.One)); //DS-14
    }

    //DS-14 start
    private void OnHulkStarted(Entity<GeneticHulkComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetScale((ent.Owner, sprite), sprite.Scale * HulkScale);
    }

    private void OnHulkEnded(Entity<GeneticHulkComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetScale((ent.Owner, sprite), sprite.Scale / HulkScale);
    }
    //DS-14 end
}
