// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Server.Light.EntitySystems;
using Content.Shared.Body.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Content.Shared.Light.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private PoweredLightSystem _vampireLights = default!;

    private const string ShadowStride = "VampireShadowStride";
    private const string CloakRank = "VampireObfuscateRank";
    private const string WhisperRank = "VampireWhisperRank";
    private const string HuntRank = "VampireHuntRank";

    private bool IsInShadow(EntityCoordinates position)
    {
        foreach (var light in _lookup.GetEntitiesInRange<PoweredLightComponent>(position, 6f))
        {
            if (light.Comp.CurrentLit &&
                _interaction.InRangeUnobstructed(light.Owner, position, range: 6f))
                return false;
        }

        foreach (var light in _lookup.GetEntitiesInRange<HandheldLightComponent>(position, 4f, flags: LookupFlags.All))
        {
            if (light.Comp.Activated && TryComp<SharedPointLightComponent>(light.Owner, out var point) &&
                point.Enabled && !point.ContainerOccluded && _interaction.InRangeUnobstructed(light.Owner, position, range: 4f))
                return false;
        }

        return true;
    }

    private void UpdateShadow(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.Clan != VampireClan.Nosferatu || _timing.CurTime < vampire.Comp.ShadowCheckAt ||
            (!vampire.Comp.Learned.ContainsKey(ShadowStride) && vampire.Comp.UncloakAt == null))
            return;

        vampire.Comp.ShadowCheckAt = _timing.CurTime + TimeSpan.FromSeconds(0.35);
        var shadow = IsInShadow(Transform(vampire).Coordinates);
        if (shadow != vampire.Comp.InShadow)
        {
            vampire.Comp.InShadow = shadow;
            _speed.RefreshMovementSpeedModifiers(vampire);
        }

        if (!shadow && vampire.Comp.UncloakAt is { } end)
        {
            var limit = _timing.CurTime + TimeSpan.FromSeconds(2);
            if (end > limit)
                vampire.Comp.UncloakAt = limit;
        }
    }

    private bool DouseLights(EntityCoordinates centre, float radius, TimeSpan duration)
    {
        var changed = false;
        foreach (var light in _lookup.GetEntitiesInRange<PoweredLightComponent>(centre, radius))
        {
            if ((!light.Comp.CurrentLit && !HasComp<VampireDousedLightComponent>(light.Owner)) ||
                !_interaction.InRangeUnobstructed(light.Owner, centre, range: radius))
                continue;

            var doused = EnsureComp<VampireDousedLightComponent>(light.Owner);
            var until = _timing.CurTime + duration;
            if (doused.Expires < until)
                doused.Expires = until;

            _vampireLights.SetState(light.Owner, light.Comp.On, light.Comp);
            changed = true;
        }

        return changed;
    }

    private void UpdateDousedLights()
    {
        var lights = EntityQueryEnumerator<VampireDousedLightComponent, PoweredLightComponent>();
        while (lights.MoveNext(out var uid, out var doused, out var light))
        {
            if (doused.Expires > _timing.CurTime)
                continue;

            RemComp<VampireDousedLightComponent>(uid);
            _vampireLights.SetState(uid, light.On, light);
        }
    }

    private bool SnareShadows(Entity<VampireComponent> caster, EntityCoordinates centre, VampireInvocation spell)
    {
        if (!IsInShadow(centre))
        {
            _popup.PopupEntity(Loc.GetString("vampire-needs-shadow"), caster, caster);
            return false;
        }

        var caught = false;
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(centre, spell.Magnitude))
        {
            if (target.Owner == caster.Owner || HasComp<VampireComponent>(target.Owner) ||
                !_mobs.IsAlive(target.Owner) || !_interaction.InRangeUnobstructed(target.Owner, centre, range: spell.Magnitude) ||
                TryComp<VampireThrallComponent>(target.Owner, out var thrall) && thrall.Sire == caster.Owner)
                continue;

            caught |= ApplyClingingBlood(target.Owner, TimeSpan.FromSeconds(spell.Seconds));
        }

        if (!caught)
            _popup.PopupEntity(Loc.GetString("vampire-snare-no-target"), caster, caster);
        return caught;
    }

    private bool StartHunt(Entity<VampireComponent> vampire, float range, bool trails = false)
    {
        if (HasComp<VampireHuntComponent>(vampire))
            return false;

        var hunt = AddComp<VampireHuntComponent>(vampire);
        hunt.TrailOnly = trails;
        hunt.Expires = _timing.CurTime + TimeSpan.FromSeconds((trails ? 18 : 10) * vampire.Comp.PowerMultiplier);
        hunt.Range = range + (vampire.Comp.Learned.ContainsKey(HuntRank) ? 4 * vampire.Comp.PowerMultiplier : 0);
        UpdateHunt(vampire, hunt);
        return true;
    }

    private void UpdateHunt(EntityUid vampire, VampireHuntComponent hunt)
    {
        if (_timing.CurTime >= hunt.Expires || _mobs.IsDead(vampire))
        {
            RemComp<VampireHuntComponent>(vampire);
            return;
        }

        if (_timing.CurTime < hunt.RefreshAt)
            return;

        var xform = Transform(vampire);
        hunt.RefreshAt = _timing.CurTime + TimeSpan.FromSeconds(hunt.TrailOnly ? 0.45 : 0.16);
        if (xform.MapUid is not { } map)
        {
            RemComp<VampireHuntComponent>(vampire);
            return;
        }

        var netMap = GetNetEntity(map);
        if (hunt.Map != netMap)
        {
            hunt.Trails.Clear();
            hunt.LastTrail.Clear();
        }
        hunt.Map = netMap;

        hunt.Hearts.Clear();
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(xform.Coordinates, hunt.Range))
        {
            if (target.Owner == vampire || HasComp<VampireComponent>(target.Owner) ||
                !HasCompatibleBlood(target.Owner) || _mobs.IsDead(target.Owner))
                continue;

            var position = _transform.GetWorldPosition(target.Owner);
            if (!hunt.TrailOnly)
            {
                hunt.Hearts[GetNetEntity(target.Owner)] = position;
                continue;
            }

            var bleeding = Comp<BloodstreamComponent>(target.Owner).BleedAmount > 0 ||
                TryComp<LimbBodyComponent>(target.Owner, out var limbs) && limbs.Zones.Any(zone => zone.Bleed > 0f);
            if (!bleeding || !_interaction.InRangeUnobstructed(vampire, target.Owner, range: hunt.Range, overlapCheck: false) ||
                hunt.LastTrail.TryGetValue(target.Owner, out var last) && Vector2.DistanceSquared(last, position) < 0.38f)
                continue;

            hunt.LastTrail[target.Owner] = position;
            hunt.Trails.Add(position);
            if (hunt.Trails.Count > 72)
                hunt.Trails.RemoveAt(0);
        }

        Dirty(vampire, hunt);
    }
}
