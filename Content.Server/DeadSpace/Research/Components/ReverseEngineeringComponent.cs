// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;

namespace Content.Server.DeadSpace.Research.Components;

/// <summary>Стенд обратной разработки: уничтожает предмет ради данных или деталей.</summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ReverseEngineeringComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier ProcessSound = new SoundPathSpecifier("/Audio/Machines/scan_loop.ogg");

    [DataField]
    public SoundSpecifier FinishSound = new SoundPathSpecifier("/Audio/Machines/scan_finish.ogg");

    /// <summary>Когда закончится обработка, null если стенд простаивает.</summary>
    [DataField, AutoPausedField]
    public TimeSpan? FinishTime;

    [DataField]
    public bool Dismantle;
}
