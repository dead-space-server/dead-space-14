// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Lathe;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Containers;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoPrinterLogSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private LatheSystem _lathe = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoPrinterComponent, LatheQueueLogEvent>(OnQueue);
        SubscribeLocalEvent<GizmoPrinterComponent, LatheGetRecipesEvent>(OnRecipes);
        SubscribeLocalEvent<GizmoPrinterComponent, EntInsertedIntoContainerMessage>(OnUpgradeChanged);
        SubscribeLocalEvent<GizmoPrinterComponent, EntRemovedFromContainerMessage>(OnUpgradeChanged);
    }

    private void OnRecipes(EntityUid uid, GizmoPrinterComponent component, LatheGetRecipesEvent args)
    {
        if (args.Lathe == uid && HasComp<GizmoCombatUpgradeComponent>(_slots.GetItemOrNull(uid, "gizmo_combat")) &&
            TryComp<EmagLatheRecipesComponent>(uid, out var recipes))
            _lathe.AddRecipesFromPacks(args.Recipes, recipes.EmagStaticPacks);
    }

    private void OnUpgradeChanged(EntityUid uid, GizmoPrinterComponent component, ContainerModifiedMessage args)
    {
        if (args.Container.ID != "gizmo_combat" || TerminatingOrDeleted(uid))
            return;

        if (args is EntRemovedFromContainerMessage && TryComp<LatheComponent>(uid, out var lathe) &&
            TryComp<EmagLatheRecipesComponent>(uid, out var recipes))
        {
            var combat = new HashSet<ProtoId<LatheRecipePrototype>>();
            _lathe.AddRecipesFromPacks(combat, recipes.EmagStaticPacks);
            combat.ExceptWith(_lathe.GetAvailableRecipes(uid, lathe));
            _lathe.CancelRecipes((uid, lathe), combat);
        }
        _lathe.UpdateUserInterfaceState(uid);
    }

    private void OnQueue(Entity<GizmoPrinterComponent> ent, ref LatheQueueLogEvent args)
    {
        if (args.Recipe.Result is not { } result || !_proto.TryIndex(result, out var entity))
            return;

        if (entity.TryGetComponent<GizmoCaseComponent>(out var body, _factory) &&
            body.Kind is GizmoCaseKind.Turret or GizmoCaseKind.DirectionalMine or GizmoCaseKind.Gun or GizmoCaseKind.Grenade ||
            entity.TryGetComponent<GizmoPartComponent>(out var part, _factory) &&
            _proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto) && proto.Harmful)
            args.Impact = LogImpact.High;
    }
}
