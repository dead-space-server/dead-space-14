// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.NewYear;

[RegisterComponent]
public sealed partial class NewYearGlobeComponent : Component
{
    public TimeSpan? Until;
}

[RegisterComponent]
public sealed partial class NewYearMistletoeComponent : Component;

[RegisterComponent]
public sealed partial class NewYearChampagneComponent : Component;

[RegisterComponent]
public sealed partial class NewYearTreeComponent : Component;

[RegisterComponent]
public sealed partial class NewYearCitrusComponent : Component;

[RegisterComponent]
public sealed partial class NewYearBarComponent : Component
{
    [DataField(required: true)]
    public Vector2i Tree;

    [DataField(required: true)]
    public Vector2i Crate;
}
