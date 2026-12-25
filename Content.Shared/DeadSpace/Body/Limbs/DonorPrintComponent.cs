// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Part;
using Content.Shared.Hands.Components;

namespace Content.Shared.DeadSpace.Body.Limbs;

[RegisterComponent]
public sealed partial class DonorPrintComponent : Component
{
    [DataField] public string? Print;
}

[ByRefEvent]
public record struct ContactPrintEvent(EntityUid Target, string? Print);

public sealed partial class LimbWoundSystem
{
    private void OnContactPrint(Entity<LimbBodyComponent> ent, ref ContactPrintEvent args)
    {
        if (!TryComp<HandsComponent>(ent, out var hands))
            return;

        var id = _hands.IsHolding((ent, hands), args.Target, out var held) ? held : hands.ActiveHandId;
        if (!_hands.TryGetHand((ent, hands), id, out var hand) || hand.Value.Location == HandLocation.Middle)
            return;

        var side = hand.Value.Location == HandLocation.Left ? BodyPartSymmetry.Left : BodyPartSymmetry.Right;
        foreach (var part in _body.GetBodyChildrenOfType(ent, BodyPartType.Hand))
        {
            if (part.Component.Symmetry != side)
                continue;

            if (TryComp<DonorPrintComponent>(part.Id, out var donor))
                args.Print = donor.Print ?? args.Print;
            return;
        }
    }
}
