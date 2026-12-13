// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Content.Shared.Roles;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    internal bool TrySetAdminClan(Entity<VampireComponent> vampire, VampireClan clan, out string? error)
    {
        error = null;
        if (!_mobs.IsAlive(vampire))
        {
            error = Loc.GetString("vampire-admin-clan-alive");
            return false;
        }

        if (vampire.Comp.Profile != null && vampire.Comp.Clan == clan)
            return true;

        var profile = _prototypes.Index<VampireClanPrototype>(clan.ToString());
        var inWar = TryComp<VampireRuleComponent>(vampire.Comp.ClanWar, out var war);
        if (inWar && vampire.Comp.Fledgling)
        {
            error = Loc.GetString("vampire-admin-clan-war-fledgling");
            return false;
        }

        if (war != null && war.Elders.TryGetValue(clan, out var elder) && elder != vampire.Owner)
        {
            error = Loc.GetString("vampire-admin-clan-taken", ("clan", Loc.GetString(profile.Name)));
            return false;
        }

        if (vampire.Comp.Profile == null)
        {
            var choose = new VampireChooseClanMessage(profile.ID) { Actor = vampire.Owner };
            OnChooseClan(vampire, ref choose);
            return vampire.Comp.Profile != null;
        }

        if (war != null)
        {
            var clanMembers = GetClanVampires(vampire);
            if (war.Elders.TryGetValue(vampire.Comp.Clan, out var oldElder) && oldElder == vampire.Owner)
                war.Elders.Remove(vampire.Comp.Clan);
            war.Elders[clan] = vampire.Owner;
            foreach (var member in clanMembers)
                SwitchAdminClan(member, profile);

            foreach (var participant in war.Participants)
            {
                if (TryComp<VampireComponent>(participant, out var member))
                    RefreshCodex((participant, member));
            }
        }
        else
        {
            SwitchAdminClan(vampire, profile);
            RefreshClanCodices(vampire);
        }

        return true;
    }

    private void SwitchAdminClan(Entity<VampireComponent> vampire, VampireClanPrototype profile)
    {
        EndDomination(vampire);
        StopGreaterRite(vampire, VampireEffect.BloodBond);
        StopGreaterRite(vampire, VampireEffect.EternalDarkness);
        Reveal(vampire);
        RestoreNosferatuAppearance(vampire);
        RemComp<VampireHuntComponent>(vampire);
        vampire.Comp.FrenzyUntil = null;
        if (vampire.Comp.ReturnSigil is { } sigil)
            QueueDel(sigil);

        foreach (var (lesson, action) in vampire.Comp.Learned.ToArray())
        {
            if (_prototypes.Index(lesson).Clan is not { } oldClan || oldClan == profile.Clan)
                continue;

            _actions.RemoveAction(vampire.Owner, action);
            vampire.Comp.Learned.Remove(lesson);
        }

        AssignClan(vampire, profile);
        _speed.RefreshMovementSpeedModifiers(vampire);
    }

    internal void AddAdminBlood(Entity<VampireComponent> vampire, int amount)
    {
        var blood = (int) Math.Clamp((long) vampire.Comp.Blood + amount, 0, vampire.Comp.BloodCapacity);
        ChangeBlood(vampire, blood - vampire.Comp.Blood);
    }

    internal void AddAdminInsight(Entity<VampireComponent> vampire, int amount)
    {
        vampire.Comp.Insight = (int) Math.Clamp((long) vampire.Comp.Insight + amount, 0, int.MaxValue);
        RefreshCodex(vampire);
    }

    internal bool TryAddAdminTestMind(EntityUid body, string? job)
    {
        if (!HasComp<HumanoidAppearanceComponent>(body) || !_mobs.IsAlive(body) ||
            _minds.TryGetMind(body, out _, out _) || job != null && !_prototypes.TryIndex<JobPrototype>(job, out _))
            return false;

        var mind = _minds.CreateMind(null, Name(body));
        _minds.TransferTo(mind, body);
        if (job != null)
            _vampireJobs.MindAddJob(mind, job);
        return true;
    }

    internal void ClearAdminEmbraceRecovery(Entity<VampireComponent> vampire)
    {
        vampire.Comp.EmbraceRecoveryUntil = TimeSpan.Zero;
        _status.TryRemoveStatusEffect(vampire.Owner, EmbraceRecoveryStatus);
    }
}
