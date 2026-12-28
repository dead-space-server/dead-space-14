// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Lavaland.Components;

/// <summary>
/// Map component: now and then one of these tracks plays to those on the map, under the boss music settings.
/// Played by the client, each player on their own.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LavalandAmbientMusicComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<SoundCollectionPrototype> Collection;

    [DataField, AutoNetworkedField]
    public TimeSpan MinInterval = TimeSpan.FromMinutes(30);

    [DataField, AutoNetworkedField]
    public TimeSpan MaxInterval = TimeSpan.FromMinutes(45);
}
