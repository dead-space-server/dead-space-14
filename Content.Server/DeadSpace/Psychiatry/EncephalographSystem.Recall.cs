// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class EncephalographSystem
{
    private void OnCardOpened(Entity<MemoryCardComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is MemoryCardUiKey.Key)
            CardResponse(args.Actor, ent.Comp);
    }

    private void OnCardPickedUp(Entity<MemoryCardComponent> ent, ref GotEquippedHandEvent args)
    {
        CardResponse(args.User, ent.Comp);
    }

    private void CardResponse(EntityUid viewer, MemoryCardComponent card)
    {
        if (!TryComp<EncephalographSubjectComponent>(viewer, out var subject) || !_mobState.IsAlive(viewer))
            return;

        Pulse(viewer, PsychiatryBrainRegion.Vision, 0.62f);
        Pulse(viewer, PsychiatryBrainRegion.Memory, 0.52f);
        if (_psychiatry.CardPerception(viewer).Show(card.Picture) != card.Picture)
            subject.MemoryPeakUntil = _timing.CurTime + TimeSpan.FromSeconds(1.2);
        subject.NextUiPush = TimeSpan.Zero;
    }
}
