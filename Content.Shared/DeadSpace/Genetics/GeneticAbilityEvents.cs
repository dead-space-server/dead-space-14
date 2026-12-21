// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;

namespace Content.Shared.DeadSpace.Genetics;

public sealed partial class GeneticLightActionEvent : InstantActionEvent;

public sealed partial class GeneticRepairActionEvent : InstantActionEvent;

public sealed partial class GeneticDischargeActionEvent : EntityTargetActionEvent;

public sealed partial class GeneticFilterActionEvent : InstantActionEvent;

public sealed partial class GeneticKinesisActionEvent : EntityTargetActionEvent;

public sealed partial class GeneticHonkActionEvent : InstantActionEvent;

public sealed partial class GeneticPeelActionEvent : InstantActionEvent;
