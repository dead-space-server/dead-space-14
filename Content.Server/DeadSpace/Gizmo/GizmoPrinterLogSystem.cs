// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Lathe;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoPrinterLogSystem : EntitySystem
{
    [Dependency] private readonly IComponentFactory _factory = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoPrinterComponent, LatheQueueLogEvent>(OnQueue);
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
