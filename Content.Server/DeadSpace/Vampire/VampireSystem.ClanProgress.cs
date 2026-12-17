// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private EntityUid FindClanElder(Entity<VampireComponent> vampire) => vampire.Comp.ClanFounder ?? vampire.Comp.Sire ?? vampire.Owner;

    private List<Entity<VampireComponent>> GetClanVampires(Entity<VampireComponent> member)
    {
        var elderId = FindClanElder(member);
        var clan = new List<Entity<VampireComponent>>();
        var vampires = AllEntityQuery<VampireComponent>();
        while (vampires.MoveNext(out var body, out var vampire))
        {
            if (FindClanElder((body, vampire)) == elderId)
                clan.Add((body, vampire));
        }

        return clan;
    }

    private IEnumerable<EntityUid> GetClanRetinue(Entity<VampireComponent> member) =>
        GetClanVampires(member).SelectMany(vampire => vampire.Comp.Fledgling && !_mobs.IsDead(vampire.Owner)
            ? GetRetinue(vampire).Append(vampire.Owner)
            : GetRetinue(vampire)).Distinct();

    private int CountLivingThralls(Entity<VampireComponent> member) =>
        GetRetinue(member).Count(body => HasComp<VampireThrallComponent>(body));

    private (int Thralls, int Followers, int PersonalThralls) CountClanProgress(Entity<VampireComponent> member)
    {
        var thralls = 0;
        var followers = 0;
        foreach (var body in GetClanRetinue(member))
        {
            if (HasComp<VampireThrallComponent>(body))
                thralls++;
            else if (HasComp<VampireComponent>(body))
                followers++;
        }

        return (thralls, followers, CountLivingThralls(member));
    }

    private void RefreshClanCodices(Entity<VampireComponent> member)
    {
        foreach (var vampire in GetClanVampires(member))
            RefreshCodex(vampire);
    }

    private void UpdateClanProgress(Entity<VampireComponent> member)
    {
        if (member.Comp.Codex == null || _timing.CurTime < member.Comp.ClanProgressDue)
            return;

        member.Comp.ClanProgressDue = _timing.CurTime + TimeSpan.FromSeconds(1);
        if (member.Comp.DisplayedClanProgress != CountClanProgress(member))
            RefreshCodex(member);
    }
}
