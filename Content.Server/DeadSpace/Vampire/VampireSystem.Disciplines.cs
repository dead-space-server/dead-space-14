// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Shared.Bed.Sleep;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using System.Numerics;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    private const string WarFlesh = "VampireWarFlesh";
    private const string FrenzyRank = "VampireFrenzyRank";
    private const string WardRank = "VampireWardRank";
    private const string HexRank = "VampireHexRank";
    private const string BloodEconomy = "VampireBloodEconomy";

    private static float RitualCost(VampireComponent vampire, float cost) =>
        vampire.Learned.ContainsKey(BloodEconomy) ? Math.Max(0.5f, cost - 1) : cost;

    private static readonly EntProtoId Ward = "VampireBloodWard";

    private void InitializeDisciplines()
    {
        SubscribeLocalEvent<VampireComponent, VampireShadowStepActionEvent>(OnShadowStep);
        SubscribeLocalEvent<VampireComponent, VampireHeartbeatActionEvent>(OnHeartbeat);
        SubscribeLocalEvent<VampireComponent, VampireRushActionEvent>(OnRush);
        SubscribeLocalEvent<VampireComponent, VampireFrenzyActionEvent>(OnFrenzy);
        SubscribeLocalEvent<VampireComponent, VampireBrandActionEvent>(OnBrand);
        SubscribeLocalEvent<VampireComponent, VampireWardActionEvent>(OnWard);
        SubscribeLocalEvent<VampireComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
    }

    private void RefreshCombatState(Entity<VampireComponent> vampire)
    {
        var state = EnsureComp<VampireCombatComponent>(vampire);
        var frenzy = vampire.Comp.Learned.ContainsKey(WarFlesh) ? vampire.Comp.FrenzyUntil : null;
        var power = vampire.Comp.MidroundElder ? vampire.Comp.PowerMultiplier : 1f;
        var elder = GetNetEntity(FindClanElder(vampire));
        if (state.Elder == elder && state.ArmorUntil == vampire.Comp.BloodArmorUntil &&
            state.FrenzyUntil == frenzy && state.Power == power)
            return;

        state.Elder = elder;
        state.ArmorUntil = vampire.Comp.BloodArmorUntil;
        state.FrenzyUntil = frenzy;
        state.Power = power;
        Dirty(vampire, state);
    }

    private bool IsMaintenance(EntityUid entity) =>
        IsMaintenance(_transform.GetMapCoordinates(entity));

    private bool IsMaintenance(MapCoordinates location) =>
        _map.TryFindGridAt(location, out var gridUid, out var grid) &&
        _map.TryGetTileRef(gridUid, grid, _map.TileIndicesFor(gridUid, grid, location), out var tile) &&
        _tiles[tile.Tile.TypeId].ID.StartsWith("FloorTechMaint", StringComparison.Ordinal);

    private bool TryGetFloor(EntityUid caster, EntityCoordinates target, float range, out EntityCoordinates floor)
    {
        floor = EntityCoordinates.Invalid;
        if (_containers.IsEntityInContainer(caster) || !_interaction.InRangeUnobstructed(caster, target, range: range))
            return false;

        var location = _transform.ToMapCoordinates(target);
        if (!_map.TryFindGridAt(location, out var gridUid, out var grid) ||
            !_map.TryGetTileRef(gridUid, grid, _map.TileIndicesFor(gridUid, grid, location), out var tile) ||
            tile.Tile.IsEmpty || _atmosphere.IsTileAirBlockedCached(gridUid, tile.GridIndices))
            return false;

        floor = _map.GridTileToLocal(gridUid, grid, tile.GridIndices);
        return _interaction.InRangeUnobstructed(caster, floor, range: range);
    }

    private void OnShadowStep(Entity<VampireComponent> vampire, ref VampireShadowStepActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Nosferatu ||
            !CanSpend(vampire, cost) ||
            !TryGetFloor(vampire, args.Target, 5f * vampire.Comp.PowerMultiplier, out var floor))
            return;

        var origin = Transform(vampire).Coordinates;
        if (!(IsMaintenance(vampire.Owner) && IsMaintenance(_transform.ToMapCoordinates(floor))) &&
            !(IsInShadow(origin) && IsInShadow(floor)))
        {
            _popup.PopupEntity(Loc.GetString("vampire-shadow-step-invalid"), vampire, vampire);
            return;
        }

        if (_lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(floor, 0.65f).Count > 0)
            return;

        PlayMagic(VampireEffect.Blink, Transform(vampire).Coordinates);
        _transform.SetCoordinates(vampire.Owner, floor);
        PlayMagic(VampireEffect.Blink, floor);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnHeartbeat(Entity<VampireComponent> vampire, ref VampireHeartbeatActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Nosferatu ||
            !CanSpend(vampire, cost))
            return;

        var origin = _transform.GetMapCoordinates(vampire.Owner);
        var count = 0;
        var nearest = 100f;
        var offset = Vector2.Zero;
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, 12f * vampire.Comp.PowerMultiplier))
        {
            if (target.Owner == vampire.Owner || HasComp<VampireComponent>(target.Owner) ||
                !HasCompatibleBlood(target.Owner) || !_mobs.IsAlive(target.Owner))
                continue;

            count++;
            var delta = _transform.GetMapCoordinates(target.Owner).Position - origin.Position;
            var distance = delta.Length();
            if (distance < nearest)
            {
                nearest = distance;
                offset = delta;
            }
        }

        var bearing = Math.Abs(offset.X) > Math.Abs(offset.Y)
            ? (offset.X > 0 ? "vampire-bearing-east" : "vampire-bearing-west")
            : (offset.Y > 0 ? "vampire-bearing-north" : "vampire-bearing-south");
        var message = count == 0 ? Loc.GetString("vampire-no-heartbeats") :
            Loc.GetString("vampire-heartbeats", ("count", count), ("bearing", Loc.GetString(bearing)),
                ("distance", (int)Math.Ceiling(nearest)));
        _popup.PopupEntity(message, vampire, vampire);
        PlayMagic(VampireEffect.Sense, Transform(vampire).Coordinates);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnRush(Entity<VampireComponent> vampire, ref VampireRushActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Brujah || !CanSpend(vampire, cost) ||
            !TryGetFloor(vampire, args.Target, 4f * vampire.Comp.PowerMultiplier, out var floor))
            return;

        var delta = _transform.ToMapCoordinates(floor).Position - _transform.GetWorldPosition(vampire.Owner);
        if (delta.LengthSquared() < 0.25f)
            return;

        _throwing.TryThrow(vampire.Owner, delta, 8f * vampire.Comp.PowerMultiplier, playSound: false, doSpin: false);
        PlayMagic(VampireEffect.Dash, Transform(vampire).Coordinates);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnFrenzy(Entity<VampireComponent> vampire, ref VampireFrenzyActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Brujah ||
            !CanSpend(vampire, cost))
            return;

        var ascended = vampire.Comp.Learned.ContainsKey(FrenzyRank);
        vampire.Comp.FrenzyUntil = _timing.CurTime + TimeSpan.FromSeconds((ascended ? 12 : 8) * vampire.Comp.PowerMultiplier);
        RefreshCombatState(vampire);
        if (ascended)
        {
            var centre = Transform(vampire).Coordinates;
            foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(centre, 3.5f * vampire.Comp.PowerMultiplier))
            {
                if (target.Owner == vampire.Owner || HasComp<VampireComponent>(target.Owner) ||
                    !_mobs.IsAlive(target.Owner) || !_interaction.InRangeUnobstructed(vampire.Owner, target.Owner, range: 3.5f * vampire.Comp.PowerMultiplier) ||
                    TryComp<VampireThrallComponent>(target.Owner, out var thrall) && thrall.Sire == vampire.Owner)
                    continue;

                _stun.TryKnockdown(target.Owner, TimeSpan.FromSeconds(1.5 * vampire.Comp.PowerMultiplier), drop: false);
                PlayMagic(VampireEffect.Daze, Transform(target.Owner).Coordinates);
            }
        }
        _speed.RefreshMovementSpeedModifiers(vampire);
        PlayMagic(VampireEffect.Haste, Transform(vampire).Coordinates);
        Witness(vampire);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnSpeed(EntityUid uid, VampireComponent vampire, RefreshMovementSpeedModifiersEvent args)
    {
        if (vampire.FrenzyUntil is not null)
            args.ModifySpeed(1f + 0.2f * vampire.PowerMultiplier, 1f + 0.4f * vampire.PowerMultiplier);
        else if (vampire.HasteUntil is not null)
            args.ModifySpeed(vampire.Haste, vampire.Haste);
        else if (vampire.InShadow && vampire.Learned.ContainsKey(ShadowStride))
            args.ModifySpeed(1f + 0.12f * vampire.PowerMultiplier, 1f + 0.18f * vampire.PowerMultiplier);
    }

    private void OnBrand(Entity<VampireComponent> vampire, ref VampireBrandActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Tremere || args.Target == vampire.Owner ||
            !_interaction.InRangeUnobstructed(vampire.Owner, args.Target, range: 4f * vampire.Comp.PowerMultiplier) ||
            !_mobs.IsAlive(args.Target) || !CheckBloodSpellTarget(vampire, args.Target) || !CanSpend(vampire, cost))
            return;

        vampire.Comp.BrandedTarget = args.Target;
        vampire.Comp.BrandExpires = _timing.CurTime + TimeSpan.FromSeconds(20 * vampire.Comp.PowerMultiplier);
        PlayMagic(VampireEffect.Mark, Transform(args.Target).Coordinates);
        _popup.PopupEntity(Loc.GetString("vampire-brand-victim"), args.Target, args.Target, PopupType.MediumCaution);
        Witness(vampire);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnWard(Entity<VampireComponent> vampire, ref VampireWardActionEvent args)
    {
        var cost = GetBloodCost(vampire, args);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Tremere ||
            !CanSpend(vampire, cost) ||
            !TryGetFloor(vampire, args.Target, 4f * vampire.Comp.PowerMultiplier, out var floor))
            return;

        PlaceWard(vampire, floor, 2.5f * vampire.Comp.PowerMultiplier, vampire.Comp.Learned.ContainsKey(WardRank) ? 3f * vampire.Comp.PowerMultiplier : 0f);
        PlayMagic(VampireEffect.Glyph, floor);
        Witness(vampire);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void PlaceWard(Entity<VampireComponent> vampire, EntityCoordinates floor, float knockdownSeconds, float burstRadius = 0f)
    {
        var wards = vampire.Comp.ActiveWards;
        wards.RemoveAll(ward => !Exists(ward));
        var limit = vampire.Comp.Learned.ContainsKey(WardRank) ? 3 : 1;
        if (wards.Count >= limit)
        {
            QueueDel(wards[0]);
            wards.RemoveAt(0);
        }

        var ward = SpawnAtPosition(Ward, floor);
        var component = Comp<VampireWardComponent>(ward);
        component.Caster = vampire;
        component.ArmsAt = _timing.CurTime + TimeSpan.FromSeconds(2);
        component.KnockdownSeconds = knockdownSeconds;
        component.BurstRadius = burstRadius;
        wards.Add(ward);
    }

    private void UpdateWards()
    {
        var wards = EntityQueryEnumerator<VampireWardComponent, TransformComponent>();
        while (wards.MoveNext(out var uid, out var ward, out var xform))
        {
            if (_timing.CurTime < ward.ArmsAt || ward.Caster is not { } caster ||
                !TryComp<VampireComponent>(caster, out var vampire) || !vampire.ActiveWards.Contains(uid))
                continue;

            var centre = xform.Coordinates;
            var triggered = false;
            foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(centre, 0.65f))
            {
                if (!ValidWardTarget(uid, caster, target.Owner, 0.75f))
                    continue;

                _stun.TryKnockdown(target.Owner, TimeSpan.FromSeconds(ward.KnockdownSeconds), drop: false);
                if (ward.BurstRadius > 0)
                {
                    foreach (var nearby in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(centre, ward.BurstRadius))
                    {
                        if (nearby.Owner != target.Owner && ValidWardTarget(uid, caster, nearby.Owner, ward.BurstRadius))
                            _stun.TryKnockdown(nearby.Owner, TimeSpan.FromSeconds(1.75), drop: false);
                    }
                }
                triggered = true;
                break;
            }

            if (!triggered)
                continue;

            PlayMagic(VampireEffect.Daze, centre);
            vampire.ActiveWards.Remove(uid);
            QueueDel(uid);
        }
    }

    private bool ValidWardTarget(EntityUid ward, EntityUid caster, EntityUid target, float radius) =>
        caster != target && !HasComp<VampireComponent>(target) && _mobs.IsAlive(target) && HasCompatibleBlood(target) &&
        (!TryComp<VampireThrallComponent>(target, out var thrall) || thrall.Sire != caster) &&
        _interaction.InRangeUnobstructed(ward, target, range: radius);

    private void Witness(Entity<VampireComponent> vampire, EntityUid? victim = null, bool silent = false)
    {
        var before = vampire.Comp.Witnesses.Count;
        foreach (var observer in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(Transform(vampire).Coordinates, 5f))
        {
            var uid = observer.Owner;
            if (uid == vampire.Owner || uid == victim || HasComp<VampireComponent>(uid) ||
                HasComp<VampireThrallComponent>(uid) ||
                HasComp<SleepingComponent>(uid) || !_mobs.IsAlive(uid) ||
                !_minds.TryGetMind(uid, out var mind, out _) ||
                !_interaction.InRangeUnobstructed(uid, vampire.Owner, range: 5f))
                continue;

            if (vampire.Comp.Witnesses.Add(mind) && !silent)
                _popup.PopupEntity(Loc.GetString("vampire-witness-observer", ("vampire", Name(vampire))), uid, uid,
                    PopupType.MediumCaution);
        }

        if (before == vampire.Comp.Witnesses.Count)
            return;

        var witnesses = CountMasqueradeWitnesses(vampire.Comp);
        if (!silent)
            _popup.PopupEntity(Loc.GetString("vampire-witness-count", ("count", witnesses)),
                vampire, vampire, PopupType.MediumCaution);
        RefreshMasquerade(vampire, witnesses);
    }

    private void Reveal(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.UncloakAt == null)
            return;

        vampire.Comp.UncloakAt = null;
        if (vampire.Comp.ObfuscateProtection is { Deleted: false } protection)
            RemComp(vampire, protection);
        vampire.Comp.ObfuscateProtection = null;
        RemComp<StealthComponent>(vampire);
    }

    private void ChangeBlood(Entity<VampireComponent> vampire, float change)
    {
        var wasEmpty = vampire.Comp.Blood == 0;
        vampire.Comp.Blood = Math.Clamp(vampire.Comp.Blood + change, 0, vampire.Comp.BloodCapacity);
        if (wasEmpty != (vampire.Comp.Blood == 0))
            RefreshStarvation(vampire);
        RefreshCodex(vampire);
    }
}
