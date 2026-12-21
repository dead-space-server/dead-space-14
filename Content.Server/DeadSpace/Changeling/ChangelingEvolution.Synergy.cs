// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Changeling;
using Content.Shared.Changeling.Components;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingLentFaceComponent : Component
{
    public EntityUid Snapshot;
    public string Name = string.Empty;
    public TimeSpan Until;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private SharedHumanoidAppearanceSystem _faces = default!;
    [Dependency] private IdentitySystem _faceIdentity = default!;
    [Dependency] private SharedMeleeWeaponSystem _fakeSwings = default!;

    private static bool Paired(ChangelingGenomeComponent genome, ChangelingPair pair)
        => genome.Profile.Pair == pair && ChangelingPairs.Available(pair, genome.Forms);

    private bool HasPair(EntityUid owner, ChangelingPair pair)
        => HasComp<ChangelingEvolutionComponent>(owner) && TryGenome(owner, out _, out var genome) && Paired(genome, pair);

    private IEnumerable<EntityUid> StoredFaces(EntityUid owner)
    {
        if (!TryComp<ChangelingIdentityComponent>(owner, out var identities))
            yield break;
        foreach (var data in identities.ConsumedIdentities)
        {
            if (data.Identity is { } face && !TerminatingOrDeleted(face) && HasComp<HumanoidAppearanceComponent>(face) &&
                !ChangelingSkills.IsIpc(EntityManager, face))
                yield return face;
        }
    }

    private ChangelingFace[] Faces(EntityUid body, ChangelingGenomeComponent genome)
        => Paired(genome, ChangelingPair.Masquerade)
            ? StoredFaces(body).Select(id => new ChangelingFace(GetNetEntity(id).ToString(), Name(id))).ToArray()
            : [];

    internal void ConfigurePair(EntityUid owner, ChangelingGenomeComponent genome, ChangelingGenomeCommand command, string? key)
    {
        if (command == ChangelingGenomeCommand.Pair && Enum.TryParse<ChangelingPair>(key, out var pair) &&
            pair.ToString() == key && ChangelingPairs.Available(pair, genome.Forms))
        {
            genome.Profile.Pair = pair;
            genome.Profile.Face = null;
        }
        else if (command == ChangelingGenomeCommand.Face && Paired(genome, ChangelingPair.Masquerade))
        {
            if (key == null)
                genome.Profile.Face = null;
            else
                foreach (var id in StoredFaces(owner))
                    if (GetNetEntity(id).ToString() == key)
                    {
                        genome.Profile.Face = id;
                        return;
                    }
        }
    }

    internal bool LendFace(EntityUid body, ChangelingGenomeComponent genome, EntityUid target)
    {
        var extended = Paired(genome, ChangelingPair.Masquerade);
        var source = body;
        if (extended && genome.Profile.Face is { } face)
        {
            if (!StoredFaces(body).Contains(face))
                return PowerHint(body, "ling-pair-missing");
            source = face;
        }

        if (body == target || !genome.Forms.Contains(ChangelingForm.Envy) ||
            !HasComp<HumanoidAppearanceComponent>(source) || !HasComp<HumanoidAppearanceComponent>(target) ||
            HasComp<ChangelingLentFaceComponent>(target) || HasComp<ChangelingEvolutionComponent>(target) ||
            ChangelingSkills.IsIpc(EntityManager, target) || ChangelingSkills.IsIpc(EntityManager, source) ||
            !_mobs.IsAlive(target) || _containers.IsEntityOrParentInContainer(target) ||
            !_interaction.InRangeUnobstructed(body, target, extended ? 4f : 1.6f))
            return PowerHint(body, "ling-pair-invalid");

        var mask = AddComp<ChangelingLentFaceComponent>(target);
        mask.Name = Name(target);
        mask.Until = _timing.CurTime + TimeSpan.FromSeconds(45);
        mask.Snapshot = Spawn(null, MapCoordinates.Nullspace);
        EnsureComp<HumanoidAppearanceComponent>(mask.Snapshot);
        _faces.CloneAppearance(target, mask.Snapshot);
        _faces.CloneAppearance(source, target);
        _meta.SetEntityName(target, Name(source), raiseEvents: false);
        _faceIdentity.QueueIdentityUpdate(target);
        _popup.PopupEntity(Loc.GetString("ling-pair-mask"), target, target);
        return true;
    }

    private void OnFaceRemoved(Entity<ChangelingLentFaceComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Comp.Snapshot))
            return;
        if (!TerminatingOrDeleted(ent.Owner) && HasComp<HumanoidAppearanceComponent>(ent))
        {
            _faces.CloneAppearance(ent.Comp.Snapshot, ent);
            _meta.SetEntityName(ent, ent.Comp.Name, raiseEvents: false);
            _faceIdentity.QueueIdentityUpdate(ent);
        }
        QueueDel(ent.Comp.Snapshot);
    }

    private void UpdateFaces(TimeSpan now)
    {
        var faces = EntityQueryEnumerator<ChangelingLentFaceComponent>();
        while (faces.MoveNext(out var target, out var mask))
            if (now >= mask.Until || _mobs.IsDead(target))
                RemCompDeferred<ChangelingLentFaceComponent>(target);
    }

    private void OnFeastHit(Entity<MobStateComponent> victim, ref AttackedEvent args)
    {
        var user = args.User;
        if (!TryComp<ChangelingEvolutionComponent>(user, out var evolution) || evolution.Worm || evolution.Dragon ||
            HasComp<ChangelingMorphComponent>(user) || user == victim.Owner || !_mobs.IsAlive(victim.Owner) ||
            ChangelingSkills.IsIpc(EntityManager, victim.Owner) || !TryGenome(user, out _, out var genome) ||
            !Paired(genome, ChangelingPair.Feast) || _timing.CurTime < genome.Profile.NextFeast)
            return;
        genome.Profile.NextFeast = _timing.CurTime + TimeSpan.FromSeconds(1);
        ChangeReserve(user, 3);
    }

    private EntityUid? NearestPrey(EntityUid origin, EntityUid owner)
    {
        var start = _transform.GetMapCoordinates(origin);
        EntityUid? best = null;
        var distance = float.PositiveInfinity;
        foreach (var candidate in _lookup.GetEntitiesInRange(start, 5))
        {
            if (candidate == owner || !HasComp<InputMoverComponent>(candidate) || !Susceptible(origin, candidate) ||
                HasComp<ChangelingHonkDoubleComponent>(candidate) || HasComp<ChangelingCompelledComponent>(candidate))
                continue;
            var d = (_transform.GetMapCoordinates(candidate).Position - start.Position).LengthSquared();
            if (d >= distance)
                continue;
            distance = d;
            best = candidate;
        }
        return best;
    }

    private void CallToEye(EntityUid body, EntityUid marker)
    {
        if (TryGenome(body, out _, out var genome) && Paired(genome, ChangelingPair.Siren) &&
            _timing.CurTime >= genome.Profile.NextSiren && NearestPrey(marker, body) is { } target &&
            Compel(body, target, marker))
            genome.Profile.NextSiren = _timing.CurTime + TimeSpan.FromSeconds(25);
    }

    private bool ValidController(ChangelingCompelledComponent link)
    {
        var body = link.Controller ?? link.Source;
        return !TerminatingOrDeleted(body) && _mobs.IsAlive(body) && HasComp<ChangelingEvolutionComponent>(body) &&
            !HasComp<ChangelingMorphComponent>(body) && (body == link.Source ||
                HasPair(body, ChangelingPair.Siren) && TryComp<ChangelingRemoteEyeComponent>(body, out var eye) &&
                eye.Marker == link.Source && CompOrNull<EyeComponent>(body)?.Target == link.Source);
    }

    private Direction? Brawl(Entity<ChangelingHonkDoubleComponent> clone)
    {
        if (clone.Comp.Brawler is not { } body || TerminatingOrDeleted(body) || !HasPair(body, ChangelingPair.Brawl) ||
            NearestPrey(clone, body) is not { } target)
            return null;
        var delta = _transform.GetMapCoordinates(target).Position - _transform.GetMapCoordinates(clone.Owner).Position;
        if (delta.LengthSquared() <= 2.25f)
        {
            _fakeSwings.DoLunge(clone.Owner, clone.Owner, Angle.Zero, delta, "WeaponArcPunch", predicted: false);
            SpawnAtPosition("ChangelingHonkPieVisual", Transform(target).Coordinates);
        }
        return delta.LengthSquared() < 0.1f ? null : delta.GetDir();
    }

    private void TryShadowMeal(EntityUid body, EntityUid target)
    {
        if (!HasComp<ChangelingDevourComponent>(body) || !HasComp<HumanoidAppearanceComponent>(target))
            return;
        var start = new ChangelingDevourActionEvent { Performer = body, Target = target, Shadow = true };
        RaiseLocalEvent(body, start);
    }

    private void OnShadowMeal(Entity<ChangelingEvolutionComponent> ent, ref ShadowMealCheck check)
    {
        check.Allowed = HasPair(ent.Owner, ChangelingPair.Pit) && !TerminatingOrDeleted(check.Target) &&
            _shade.RealmLight<PointLightComponent>(Transform(ent).Coordinates).Shadow &&
            _shade.RealmLight<PointLightComponent>(Transform(check.Target).Coordinates).Shadow;
    }
}
