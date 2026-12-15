// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoGameCartridgeSystem : EntitySystem
{
    [Dependency] private readonly CartridgeLoaderSystem _loader = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoGameCartridgeComponent, CartridgeUiReadyEvent>(OnReady);
    }

    private void OnReady(Entity<GizmoGameCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        var source = ent.Comp.Source.Length > GizmoGameCartridgeComponent.MaxSource ? "" : ent.Comp.Source;
        _loader.UpdateCartridgeUiState(args.Loader, new GizmoGameUiState(source));
    }
}
