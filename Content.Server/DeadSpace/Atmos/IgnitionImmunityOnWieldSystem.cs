// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Atmos.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Wieldable;

namespace Content.Server.DeadSpace.Atmos;

/// <summary>
///     Applies ignition immunity to whoever wields an item with
///     <see cref="IgnitionImmunityOnWieldComponent"/>.
/// </summary>
public sealed class IgnitionImmunityOnWieldSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IgnitionImmunityOnWieldComponent, ItemWieldedEvent>(OnWielded);
        SubscribeLocalEvent<IgnitionImmunityOnWieldComponent, ItemUnwieldedEvent>(OnUnwielded);
        SubscribeLocalEvent<IgnitionImmunityOnWieldComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnWielded(Entity<IgnitionImmunityOnWieldComponent> ent, ref ItemWieldedEvent args)
    {
        Apply(ent, args.User);
    }

    private void OnUnwielded(Entity<IgnitionImmunityOnWieldComponent> ent, ref ItemUnwieldedEvent args)
    {
        Remove(ent, args.User);
    }

    private void OnShutdown(Entity<IgnitionImmunityOnWieldComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.User is { } user)
            Remove(ent, user);
    }

    private void Apply(Entity<IgnitionImmunityOnWieldComponent> ent, EntityUid user)
    {
        if (ent.Comp.User is { } previous && previous != user)
            Remove(ent, previous);

        ent.Comp.User = user;

        var immune = EnsureComp<IgnitionImmuneComponent>(user);
        immune.Sources.Add(ent.Owner);
    }

    private void Remove(Entity<IgnitionImmunityOnWieldComponent> ent, EntityUid user)
    {
        if (ent.Comp.User == user)
            ent.Comp.User = null;

        if (TerminatingOrDeleted(user))
            return;

        if (!TryComp<IgnitionImmuneComponent>(user, out var immune))
            return;

        immune.Sources.Remove(ent.Owner);

        if (immune.Sources.Count == 0)
            RemComp<IgnitionImmuneComponent>(user);
    }
}
