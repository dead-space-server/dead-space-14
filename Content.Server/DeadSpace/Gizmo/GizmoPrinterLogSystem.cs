// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoPrinterLogSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly IComponentFactory _factory = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoPrinterComponent, LatheQueueRecipeMessage>(OnQueue);
    }

    private void OnQueue(EntityUid ent, GizmoPrinterComponent comp, LatheQueueRecipeMessage args)
    {
        if (!_proto.TryIndex<LatheRecipePrototype>(args.ID, out var recipe) ||
            recipe.Result is not { } result ||
            !_proto.TryIndex(result, out var entity) ||
            !entity.TryGetComponent<GizmoPartComponent>(out var part, _factory) ||
            !_proto.TryIndex<GizmoPartPrototype>(part.Part, out var partProto) ||
            !partProto.Harmful)
            return;

        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(args.Actor):player} queued {args.Quantity} dangerous gizmo part {result} at {ToPrettyString(ent):printer}");
    }
}
