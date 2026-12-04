// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Magic;
using Content.Shared.Actions;
using Content.Shared.DeadSpace.AIrev;
using Content.Shared.Magic.Events;
using Content.Shared.Mobs;
using Content.Shared.Popups;

namespace Content.Server.DeadSpace.AIrev;

/// <summary>
/// Counts the hosts of an <see cref="AIrevParasiteMasterComponent"/>, unlocks its abilities and frees the hosts when it
/// dies. The parasite itself is a <see cref="ChangeComponentsSpellEvent"/>: this system notes which of its components
/// the host lacked before the spell, and counts the host only once the magic system has really cast it.
/// </summary>
public sealed partial class AIrevParasiteMasterSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// The cast in flight: noted on the performer before the magic system handles the broadcast, used right after.
    /// </summary>
    private (ChangeComponentsSpellEvent Spell, EntityUid Host, HashSet<string> Given)? _casting;

    public override void Initialize()
    {
        base.Initialize();

        // The magic system adds the components in its broadcast handler. Once the event is ordered, directed and
        // broadcast handlers are sorted together, so this one is put before it explicitly; the count is made after it
        // by AIrevParasiteCastSystem, as one system may not subscribe to the same event with two different orders.
        SubscribeLocalEvent<AIrevParasiteMasterComponent, ChangeComponentsSpellEvent>(OnBeforeCast,
            before: [typeof(MagicSystem)]);
        SubscribeLocalEvent<AIrevParasiteMasterComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<AIrevParasiteMasterComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnBeforeCast(Entity<AIrevParasiteMasterComponent> ent, ref ChangeComponentsSpellEvent args)
    {
        _casting = null;
        if (args.Handled || MetaData(args.Action).EntityPrototype?.ID != ent.Comp.ParasiteAction.Id)
            return;

        var given = new HashSet<string>();
        foreach (var (name, data) in args.ToAdd)
        {
            if (!HasComp(args.Target, data.Component.GetType()))
                given.Add(name);
        }

        _casting = (args, args.Target, given);
    }

    /// <summary>
    /// Called by <see cref="AIrevParasiteCastSystem"/> once the magic system has handled the cast.
    /// </summary>
    public void FinishCast(ChangeComponentsSpellEvent args)
    {
        if (_casting is not { } casting || !ReferenceEquals(casting.Spell, args))
            return;

        _casting = null;

        // The magic system marks the spell handled only if it went off.
        if (!args.Handled || !TryComp<AIrevParasiteMasterComponent>(args.Performer, out var master))
            return;

        if (master.Victims.TryGetValue(casting.Host, out var given))
        {
            given.UnionWith(casting.Given);
            return;
        }

        master.Victims[casting.Host] = casting.Given;
        master.ParasiteCount++;

        var drone = args.Performer;
        _popup.PopupEntity(Loc.GetString("airev-parasite-implanted", ("count", master.ParasiteCount)), drone, drone,
            PopupType.Medium);

        if (master.AbilitiesToUnlock.TryGetValue(master.ParasiteCount, out var ability))
        {
            _actions.AddAction(drone, ability);
            _popup.PopupEntity(Loc.GetString("airev-parasite-ability-unlocked"), drone, drone, PopupType.Large);
        }
    }

    private void OnMobStateChanged(Entity<AIrevParasiteMasterComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            ReleaseAll(ent);
    }

    private void OnShutdown(Entity<AIrevParasiteMasterComponent> ent, ref ComponentShutdown args)
    {
        ReleaseAll(ent);
    }

    private void ReleaseAll(Entity<AIrevParasiteMasterComponent> ent)
    {
        foreach (var (host, given) in ent.Comp.Victims)
        {
            if (TerminatingOrDeleted(host))
                continue;

            foreach (var name in given)
            {
                if (Factory.TryGetRegistration(name, out var registration))
                    RemComp(host, registration.Type);
            }

            _popup.PopupEntity(Loc.GetString("airev-parasite-released"), host, host, PopupType.LargeCaution);
        }

        ent.Comp.Victims.Clear();
    }
}
