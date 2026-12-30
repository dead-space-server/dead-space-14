// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Disposal.Components;

namespace Content.Shared.Disposal.Mailing;

public abstract partial class SharedMailingUnitSystem
{
    public bool SelectGizmoDestination(EntityUid uid, string label)
    {
        if (label.Length is 0 or > 64 || !TryComp<MailingUnitComponent>(uid, out var mail) || !mail.TargetList.Contains(label))
            return false;
        mail.Target = label;
        Dirty(uid, mail);
        return true;
    }
}
