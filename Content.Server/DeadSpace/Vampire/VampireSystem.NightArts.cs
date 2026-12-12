// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;
using Content.Server.Polymorph.Systems;
using Content.Server.Roles.Jobs;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Inventory;
using Content.Shared.Overlays;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private JobSystem _vampireJobs = default!;
    [Dependency] private SharedStackSystem _vampireStacks = default!;
    [Dependency] private TagSystem _vampireTags = default!;
    [Dependency] private InventorySystem _gazeInventory = default!;
    [Dependency] private PolymorphSystem _vampireMorph = default!;
    private static readonly ProtoId<TagPrototype> BloodPackTag = "Bloodpack";

    private void InitializeBloodPacks()
    {
        SubscribeLocalEvent<VampireComponent, VampireBloodPackDoAfterEvent>(OnBloodPackComplete);
        SubscribeLocalEvent<VampireBloodPackComponent, GetVerbsEvent<AlternativeVerb>>(OnBloodPackVerb);
    }

    private void OnBloodPackVerb(Entity<VampireBloodPackComponent> pack, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !TryComp<VampireComponent>(args.User, out var vampire) ||
            vampire.Profile == null || vampire.Blood >= vampire.BloodCapacity)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("vampire-blood-bag-verb"),
            Act = () => TryStartDrinkingBloodPack((user, vampire), pack.Owner),
        });
    }

    private bool CanDrinkBloodPack(Entity<VampireComponent> vampire, EntityUid target) =>
        _vampireTags.HasTag(target, BloodPackTag) && _mobs.IsAlive(vampire) &&
        vampire.Comp.Profile != null && vampire.Comp.DominatedTarget == null &&
        !HasComp<VampireAwakeningComponent>(vampire) && vampire.Comp.Blood < vampire.Comp.BloodCapacity &&
        _interaction.InRangeUnobstructed(vampire.Owner, target, range: 1.5f);

    private bool TryStartDrinkingBloodPack(Entity<VampireComponent> vampire, EntityUid target)
    {
        if (!CanDrinkBloodPack(vampire, target) || FeedingBlocked(vampire))
            return false;

        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, vampire, TimeSpan.FromSeconds(1),
            new VampireBloodPackDoAfterEvent(), vampire, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = 1.5f,
        });
    }

    private void OnBloodPackComplete(Entity<VampireComponent> vampire, ref VampireBloodPackDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target ||
            !CanDrinkBloodPack(vampire, target) || FeedingBlocked(vampire, silent: true) || !_vampireStacks.TryUse(target, 1))
            return;

        var restored = Math.Min(vampire.Comp.ScaleWhole(6) / 2, vampire.Comp.BloodCapacity - vampire.Comp.Blood);
        ChangeBlood(vampire, restored);
        _popup.PopupEntity(Loc.GetString("vampire-blood-bag-drunk", ("restored", restored)), vampire, vampire);
        args.Handled = true;
    }

    private bool Mesmerize(Entity<VampireComponent> caster, EntityUid target, TimeSpan duration)
    {
        if (_gazeInventory.TryGetSlotEntity(target, "eyes", out var glasses) && HasComp<ShowJobIconsComponent>(glasses))
        {
            _popup.PopupEntity(Loc.GetString("vampire-gaze-blocked"), caster, caster);
            return false;
        }

        if (!_stun.TryUpdateStunDuration(target, duration, drop: false))
            return false;

        _stun.TryKnockdown(target, duration, drop: false);
        _popup.PopupEntity(Loc.GetString("vampire-gaze-victim"), target, target);
        return true;
    }

    private bool MorphVampire(Entity<VampireComponent> caster, VampireInvocation spell)
    {
        if (_containers.IsEntityInContainer(caster))
            return false;

        var position = Transform(caster).Coordinates;
        ProtoId<PolymorphPrototype> prototype = spell.Effect switch
        {
            VampireEffect.BatForm => "VampireBatForm",
            VampireEffect.HoundForm => "VampireHoundForm",
            _ => "VampireBloodForm",
        };
        if (_vampireMorph.PolymorphEntity(caster, prototype) is not { } form)
            return false;

        if (spell.Effect is VampireEffect.BatForm or VampireEffect.HoundForm)
            GrantHuntFormAction(caster, form, spell.Effect);

        FinishInvocation(caster, spell, position);
        return true;
    }

    private bool CanCastThroughFamiliar(Entity<VampireComponent> caster, EntityUid target, float range)
    {
        return caster.Comp.Familiar is { } familiar && !TerminatingOrDeleted(familiar) && _mobs.IsAlive(familiar) &&
               _interaction.InRangeUnobstructed(caster.Owner, familiar, range: 12f) &&
               _interaction.InRangeUnobstructed(familiar, target, range: range);
    }

    private void PlayHonk(EntityCoordinates position)
    {
        _vampireAudio.PlayPvs(new SoundPathSpecifier("/Audio/Items/bikehorn.ogg"), position);
    }
}
