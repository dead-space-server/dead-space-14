// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Alert.Components;
using Content.Shared.DeadSpace.Vampire;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireVitalsSystem : EntitySystem
{
    public override void Initialize()
    {
        SubscribeLocalEvent<VampireVitalsComponent, GetGenericAlertCounterAmountEvent>(OnCounter);
    }

    private static void OnCounter(Entity<VampireVitalsComponent> vampire, ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Alert.ID == VampireVitalsComponent.ReserveAlert.Id)
            args.Amount = vampire.Comp.Blood;
        else if (args.Alert.ID == VampireVitalsComponent.StudyAlert.Id)
            args.Amount = vampire.Comp.Insight;
    }
}
