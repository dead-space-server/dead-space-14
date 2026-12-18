using Content.Client.Effects;
using Content.Client.Smoking;
using Content.Shared.Chemistry.Components;
using Content.Shared.Polymorph.Components;
using Content.Shared.Polymorph.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes; // DS14

namespace Content.Client.Polymorph.Systems;

public sealed partial class ChameleonProjectorSystem : SharedChameleonProjectorSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IPrototypeManager _prototypes = default!; // DS14

    private EntityQuery<AppearanceComponent> _appearanceQuery;
    private EntityQuery<SpriteComponent> _spriteQuery;

    public override void Initialize()
    {
        base.Initialize();

        _appearanceQuery = GetEntityQuery<AppearanceComponent>();
        _spriteQuery = GetEntityQuery<SpriteComponent>();

        SubscribeLocalEvent<ChameleonDisguiseComponent, AfterAutoHandleStateEvent>(OnHandleState);
        SubscribeLocalEvent<ChameleonDisguiseComponent, ComponentStartup>(OnDisguiseStartup); // DS14

        SubscribeLocalEvent<ChameleonDisguisedComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ChameleonDisguisedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ChameleonDisguisedComponent, GetFlashEffectTargetEvent>(OnGetFlashEffectTargetEvent);
    }

    private void OnHandleState(Entity<ChameleonDisguiseComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        // DS14-start
        if (ent.Comp.Running)
            UpdateDisguise(ent);
    }

    private void OnDisguiseStartup(Entity<ChameleonDisguiseComponent> ent, ref ComponentStartup args)
    {
        UpdateDisguise(ent);
    }

    private void UpdateDisguise(Entity<ChameleonDisguiseComponent> ent)
    {
        if (ent.Comp.SourceEntity != ent.Owner &&
            _spriteQuery.TryComp(ent.Comp.SourceEntity, out var sourceSprite) && sourceSprite.Initialized)
        {
            var sprite = EnsureComp<SpriteComponent>(ent);
            _sprite.CopySprite((ent.Comp.SourceEntity, sourceSprite), (ent.Owner, sprite));

            var shaders = _sprite.GetPostShaders(sprite);
            for (var i = shaders.Count - 1; i >= 0; i--)
            {
                if (shaders[i].Prototype.Id == null)
                    _sprite.RemovePostShader(sprite, shaders[i].Id);
            }
        }
        else
        {
            CopyDisguisePrototypeSprite(ent);
        }
        // DS14-end
        CopyComp<GenericVisualizerComponent>(ent);
        CopyComp<SolutionContainerVisualsComponent>(ent);
        CopyComp<BurnStateVisualsComponent>(ent);

        // reload appearance to hopefully prevent any invisible layers
        if (_appearanceQuery.TryComp(ent, out var appearance))
            _appearance.QueueUpdate(ent, appearance);
    }

    // DS14-start
    private void CopyDisguisePrototypeSprite(Entity<ChameleonDisguiseComponent> ent)
    {
        if (ent.Comp.SourceProto is not { } sourceProto ||
            !_prototypes.TryIndex<EntityPrototype>(sourceProto, out var prototype))
            return;

        if (!prototype.TryComp<SpriteComponent>(out var sprite, EntityManager.ComponentFactory))
            return;

        CopyComp(ent.Comp.SourceEntity, ent, sprite);
    }
    // DS14-end

    private void OnStartup(Entity<ChameleonDisguisedComponent> ent, ref ComponentStartup args)
    {
        if (!_spriteQuery.TryComp(ent, out var sprite))
            return;

        ent.Comp.WasVisible = sprite.Visible;
        _sprite.SetVisible((ent.Owner, sprite), false);
    }

    private void OnShutdown(Entity<ChameleonDisguisedComponent> ent, ref ComponentShutdown args)
    {
        if (_spriteQuery.TryComp(ent, out var sprite))
            _sprite.SetVisible((ent.Owner, sprite), ent.Comp.WasVisible);
    }

    private void OnGetFlashEffectTargetEvent(Entity<ChameleonDisguisedComponent> ent, ref GetFlashEffectTargetEvent args)
    {
        args.Target = ent.Comp.Disguise;
    }
}
