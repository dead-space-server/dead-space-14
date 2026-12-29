// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoGameCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _loader = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoGameCartridgeComponent, CartridgeAddedEvent>(OnAdded);
        SubscribeLocalEvent<GizmoGameCartridgeComponent, CartridgeUiReadyEvent>(OnReady);
    }

    private void OnAdded(Entity<GizmoGameCartridgeComponent> ent, ref CartridgeAddedEvent args)
    {
        if (!TryComp<CartridgeComponent>(ent, out var program) ||
            program.InstallationStatus != InstallationStatus.Installed ||
            !TryComp<CartridgeLoaderComponent>(args.Loader, out var loader) ||
            !TryComp<GizmoGameCartridgeComponent>(loader.CartridgeSlot.Item, out var cartridge))
            return;

        ent.Comp.Source = SafeSource(cartridge);
        ent.Comp.Portraits = new HashSet<string>(cartridge.Portraits);
    }

    private void OnReady(Entity<GizmoGameCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        _loader.UpdateCartridgeUiState(args.Loader, new GizmoGameUiState(SafeSource(ent.Comp)));
    }

    internal static string SafeSource(GizmoGameCartridgeComponent cartridge) =>
        cartridge.Source is { Length: <= GizmoGameCartridgeComponent.MaxSource } source ? source : "";
}
