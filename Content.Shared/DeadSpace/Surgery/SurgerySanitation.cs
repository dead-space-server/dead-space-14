// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Actions;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Surgery;

public sealed partial class ToggleSurgerySanitationEvent : InstantActionEvent;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SurgerySanitationViewComponent : Component
{
    public const int Radius = 3;
    public const int Width = Radius * 2 + 1;
    public const int Center = Radius * Width + Radius;
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField] public EntityUid? Grid;
    [AutoNetworkedField] public Vector2 Position;
    [AutoNetworkedField] public byte[] Levels = [];
    [AutoNetworkedField] public byte Total;
    public EntityUid Glasses;
}
