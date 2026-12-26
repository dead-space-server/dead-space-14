// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Mindshield;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private const int ThrallLimit = 5;
    private static readonly TimeSpan EmbraceRecovery = TimeSpan.FromSeconds(600);
    private static readonly EntProtoId EmbraceRecoveryStatus = "StatusEffectVampireEmbraceRecovery";

    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private MobThresholdSystem _embraceThresholds = default!;
    [Dependency] private SharedSubdermalImplantSystem _vampireImplants = default!;

    private void InitializeRites()
    {
        SubscribeLocalEvent<VampireComponent, VampireRiteActionEvent>(OnRite);
        SubscribeLocalEvent<VampireComponent, VampireRiteDoAfterEvent>(OnRiteComplete);
        SubscribeLocalEvent<VampireComponent, MobStateChangedEvent>(OnSireStateChanged);
        SubscribeLocalEvent<VampireRiteObjectiveComponent, ObjectiveGetProgressEvent>(OnRiteProgress);
        SubscribeLocalEvent<VampireLoyaltyObjectiveComponent, ObjectiveGetProgressEvent>(OnLoyaltyProgress);
        SubscribeLocalEvent<VampireThrallComponent, MindAddedMessage>(OnThrallMindAdded);
        SubscribeLocalEvent<VampireComponent, MindAddedMessage>(OnFledglingMindAdded);
        SubscribeLocalEvent<VampireComponent, MindShieldImplantAttemptEvent>(OnVampireMindShield);
        SubscribeLocalEvent<VampireThrallComponent, MindShieldImplantAttemptEvent>(OnThrallMindShield);
    }

    private static int RiteCost(VampireRite rite) => rite switch
    {
        VampireRite.Bind => 6,
        VampireRite.Embrace => 11,
        _ => 4,
    };

    private bool IsMindlessThrall(EntityUid body, EntityUid sire) =>
        TryComp<VampireThrallComponent>(body, out var thrall) && thrall.Sire == sire && thrall.Mind == null;

    private int CountThralls(Entity<VampireComponent> sire) =>
        sire.Comp.BoundBodies.Count(body => IsMindlessThrall(body, sire)) +
        sire.Comp.BoundMinds.Count(mindId =>
            TryComp<MindComponent>(mindId, out var mind) &&
            TryComp<VampireThrallComponent>(mind.OwnedEntity, out var thrall) &&
            thrall.Sire == sire.Owner && thrall.Mind == mindId);

    private bool CanPerformRite(Entity<VampireComponent> caster, EntityUid target, VampireRite rite, EntityUid? mind)
    {
        if (!_mobs.IsAlive(caster) || caster.Comp.Fledgling && rite == VampireRite.Devour ||
            caster.Owner == target || caster.Comp.Profile == null ||
            !HasComp<HumanoidAppearanceComponent>(target) || !HasCompatibleBlood(target) ||
            !_interaction.InRangeUnobstructed(caster.Owner, target, range: 1.5f))
            return false;

        var boundByCaster = TryComp<VampireThrallComponent>(target, out var thrall) && thrall.Sire == caster.Owner;
        switch (rite)
        {
            case VampireRite.Bind:
                if (thrall != null || HasComp<VampireComponent>(target) || _mobs.IsDead(target) ||
                    CountThralls(caster) >= ThrallLimit ||
                    mind is { } mindId && (_roles.MindIsExclusiveAntagonist(mindId) || caster.Comp.BoundMinds.Contains(mindId)))
                    return false;

                return _mobs.IsCritical(target) ||
                    (caster.Comp.LastFedTarget == target && _timing.CurTime < caster.Comp.BindingExpires);
            case VampireRite.Embrace:
                return boundByCaster && !_mobs.IsDead(target);
            case VampireRite.Devour:
                return (boundByCaster || HasComp<VampireComponent>(target)) &&
                    _mobs.IsDead(target) && !HasComp<VampireDevouredComponent>(target);
            default:
                return false;
        }
    }

    private void OnRite(Entity<VampireComponent> caster, ref VampireRiteActionEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<HumanoidAppearanceComponent>(args.Target) &&
            !CheckBloodSpellTarget(caster, args.Target))
            return;

        if (args.Rite == VampireRite.Bind && HasComp<VampireThrallComponent>(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("vampire-rite-already-thrall"), caster, caster);
            return;
        }

        if (args.Rite == VampireRite.Bind && CountThralls(caster) >= ThrallLimit)
        {
            _popup.PopupEntity(Loc.GetString("vampire-rite-bind-limit", ("limit", ThrallLimit)), caster, caster);
            return;
        }

        var mind = _minds.TryGetMind(args.Target, out var mindId, out _) ? (EntityUid?) mindId : null;
        if (!CanPerformRite(caster, args.Target, args.Rite, mind))
        {
            _popup.PopupEntity(Loc.GetString(args.Rite switch
            {
                VampireRite.Bind => "vampire-rite-bind-invalid",
                VampireRite.Embrace => "vampire-rite-embrace-invalid",
                _ => "vampire-rite-devour-invalid",
            }), caster, caster);
            return;
        }

        if (TryFatalEmbrace(caster, args.Rite))
        {
            args.Handled = true;
            return;
        }

        if (!CanSpend(caster, RiteCost(args.Rite)))
            return;

        var action = new VampireRiteDoAfterEvent { Rite = args.Rite };
        var delay = args.Rite == VampireRite.Bind ? 6 : 8;
        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, caster, TimeSpan.FromSeconds(delay / caster.Comp.PowerMultiplier),
            action, caster, target: args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = 1.5f,
        });
        if (args.Handled)
            Reveal(caster);
    }

    private void OnRiteComplete(Entity<VampireComponent> caster, ref VampireRiteDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target)
            return;

        var mindId = _minds.TryGetMind(target, out var foundMind, out var mind) ? (EntityUid?) foundMind : null;
        if (!CanPerformRite(caster, target, args.Rite, mindId))
            return;

        if (TryFatalEmbrace(caster, args.Rite))
        {
            args.Handled = true;
            return;
        }

        if (!CanSpend(caster, RiteCost(args.Rite)))
            return;

        ChangeBlood(caster, -RiteCost(args.Rite));
        switch (args.Rite)
        {
            case VampireRite.Bind:
            {
                var languages = CompOrNull<LanguageComponent>(target);
                var known = languages?.KnownLanguages.ToArray();
                var passive = languages?.CantSpeakLanguages.ToArray();
                BreakThrallMindShield(target);
                var thrall = EnsureComp<VampireThrallComponent>(target);
                thrall.Sire = caster;
                var icon = EnsureComp<VampireThrallIconComponent>(target);
                icon.Elder = GetNetEntity(FindClanElder(caster));
                Dirty(target, icon);
                if (caster.Comp.LastFedTarget == target)
                    caster.Comp.LastFedTarget = null;
                if (mindId is { } thrallMind && mind != null)
                    BindThrallMind(caster, (target, thrall), (thrallMind, mind));
                else
                    caster.Comp.BoundBodies.Add(target);
                if (known != null && passive != null)
                {
                    var speech = EnsureComp<LanguageComponent>(target);
                    speech.KnownLanguages.UnionWith(known);
                    speech.CantSpeakLanguages.UnionWith(passive);
                    Dirty(target, speech);
                }
                GrantCommuneReply(target, caster);
                RefreshClanCodices(caster);
                if (_mobs.IsCritical(target))
                    _bloodstream.TryModifyBloodLevel(target, 16);
                break;
            }
            case VampireRite.Embrace:
            {
                RemComp<VampireThrallComponent>(target);
                if (mindId is { } soul && mind != null)
                    RegisterFledglingMind(caster, (soul, mind));
                var fledgling = EnsureComp<VampireComponent>(target);
                fledgling.Sire = caster;
                var elder = FindClanElder(caster);
                fledgling.ClanFounder = elder;
                fledgling.ClanWar = caster.Comp.ClanWar;
                if (TryComp<VampireRuleComponent>(fledgling.ClanWar, out var war))
                    war.Participants.Add(target);
                fledgling.Fledgling = true;
                caster.Comp.EmbraceRecoveryUntil = fledgling.EmbraceRecoveryUntil = _timing.CurTime + EmbraceRecovery;
                _status.TrySetStatusEffectDuration(caster.Owner, EmbraceRecoveryStatus, EmbraceRecovery);
                _status.TrySetStatusEffectDuration(target, EmbraceRecoveryStatus, EmbraceRecovery);
                _bloodstream.TryModifyBloodLevel(target, 30);
                AssignClan((target, fledgling), caster.Comp.Profile);
                GrantCommuneReply(target, caster);
                RefreshClanCodices(caster);
                OpenCodex((target, fledgling));
                _antags.SendBriefing(target, Loc.GetString("vampire-fledgling-briefing", ("sire", Name(caster)), ("elder", Name(elder))), Color.Red, null);
                break;
            }
            case VampireRite.Devour:
            {
                EnsureComp<VampireDevouredComponent>(target);
                RemComp<VampireThrallComponent>(target);
                if (TryComp<VampireComponent>(target, out var consumed) && consumed.ClanWar is { })
                {
                    if (TryComp<VampireRuleComponent>(consumed.ClanWar, out var war))
                        war.BloodOfFallen[consumed.Clan] = war.BloodOfFallen.GetValueOrDefault(consumed.Clan) + consumed.HumanBloodDrunk.Float();
                }

                RemComp<VampireComponent>(target);
                if (mindId is { } soul && mind != null)
                {
                    var vampireRoles = mind.MindRoleContainer.ContainedEntities
                        .Select(role => MetaData(role).EntityPrototype?.ID)
                        .Where(id => id is "MindRoleVampireThrall" or "MindRoleVampireFledgling" or "MindRoleVampire")
                        .Distinct().ToArray();
                    foreach (var role in vampireRoles)
                        _roles.MindRemoveRole((soul, mind), role!);
                    caster.Comp.DevouredMinds.Add(soul);
                }
                caster.Comp.Insight += caster.Comp.ScaleWhole(35);
                ChangeBlood(caster, caster.Comp.ScaleWhole(22));
                if (caster.Comp.ClanWar == null)
                {
                    foreach (var item in _gazeInventory.GetHandOrInventoryEntities(target).ToArray())
                        _transform.DropNextTo(item, target);

                    SpawnAtPosition("Ash", Transform(target).Coordinates);
                    QueueDel(target);
                }
                break;
            }
        }

        var position = Transform(target).Coordinates;
        PlayMagic(args.Rite switch
        {
            VampireRite.Bind => VampireEffect.Command,
            VampireRite.Embrace => VampireEffect.Rouse,
            _ => VampireEffect.Drain,
        }, position);
        if (args.Rite != VampireRite.Bind)
        {
            SpawnAtPosition(RiteFx, position);
            ScatterBats(position, 6);
        }
        RefreshCodex(caster);
        Witness(caster, target);
        args.Handled = true;
    }

    private void BreakThrallMindShield(EntityUid target)
    {
        if (TryComp<ImplantedComponent>(target, out var implanted))
        {
            var implants = implanted.ImplantContainer.ContainedEntities
                .Where(implant => HasComp<MindShieldImplantComponent>(implant)).ToArray();
            if (implants.Length != 0)
                _popup.PopupEntity(Loc.GetString("vampire-mindshield-break"), target);

            foreach (var implant in implants)
                _vampireImplants.ForceRemove((target, implanted), implant);
        }

        RemComp<MindShieldComponent>(target);
    }

    private void OnVampireMindShield(Entity<VampireComponent> vampire, ref MindShieldImplantAttemptEvent args)
    {
        args.Cancelled = true;
        _popup.PopupEntity(Loc.GetString("vampire-mindshield-break"), vampire);
    }

    private void OnThrallMindShield(Entity<VampireThrallComponent> thrall, ref MindShieldImplantAttemptEvent args)
    {
        var sire = thrall.Comp.Sire;
        FreeThrall(thrall, "vampire-thrall-freed");
        if (TryComp<VampireComponent>(sire, out var vampire))
            RefreshClanCodices((sire, vampire));
    }

    private void OnSireStateChanged(Entity<VampireComponent> sire, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        var bound = new List<Entity<VampireThrallComponent>>();
        var thralls = AllEntityQuery<VampireThrallComponent>();
        while (thralls.MoveNext(out var uid, out var thrall))
        {
            if (thrall.Sire == sire.Owner)
                bound.Add((uid, thrall));
        }

        foreach (var thrall in bound)
            FreeThrall(thrall, "vampire-thrall-sire-dead");

        if (bound.Count > 0)
            RefreshClanCodices(sire);
    }

    private void FreeThrall(Entity<VampireThrallComponent> thrall, LocId message)
    {
        if (thrall.Comp.Mind is { } mindId)
        {
            if (TryComp<VampireComponent>(thrall.Comp.Sire, out var sire))
                sire.BoundMinds.Remove(mindId);

            if (TryComp<MindComponent>(mindId, out var mind))
            {
                _roles.MindRemoveRole((mindId, mind), "MindRoleVampireThrall");
                for (var i = mind.Objectives.Count - 1; i >= 0; i--)
                {
                    var objective = mind.Objectives[i];
                    if (HasComp<VampireLoyaltyObjectiveComponent>(objective) || HasComp<VampireClanWarObjectiveComponent>(objective))
                        _minds.TryRemoveObjective(mindId, mind, i);
                }
            }
        }

        RemComp(thrall, thrall.Comp);
        _popup.PopupEntity(Loc.GetString(message), thrall, thrall);
    }

    private void OnFledglingMindAdded(EntityUid uid, VampireComponent vampire, MindAddedMessage args)
    {
        if (vampire.Fledgling && vampire.Sire is { } sire && TryComp<VampireComponent>(sire, out var caster))
            RegisterFledglingMind((sire, caster), args.Mind);
    }

    private void RegisterFledglingMind(Entity<VampireComponent> caster, Entity<MindComponent> mind)
    {
        if (!caster.Comp.EmbracedMinds.Add(mind.Owner))
            return;

        _roles.MindRemoveRole((mind.Owner, mind.Comp), "MindRoleVampireThrall");
        _roles.MindAddRole(mind.Owner, "MindRoleVampireFledgling", mind.Comp);
    }

    private void OnThrallMindAdded(EntityUid uid, VampireThrallComponent thrall, MindAddedMessage args)
    {
        if (thrall.Mind != null || !TryComp<VampireComponent>(thrall.Sire, out var vampire) ||
            !vampire.BoundBodies.Remove(uid))
            return;

        var caster = (thrall.Sire, vampire);
        BindThrallMind(caster, (uid, thrall), args.Mind);
        RefreshClanCodices(caster);
    }

    private void BindThrallMind(Entity<VampireComponent> caster, Entity<VampireThrallComponent> thrall, Entity<MindComponent> mind)
    {
        thrall.Comp.Mind = mind.Owner;
        caster.Comp.BoundMinds.Add(mind.Owner);
        _roles.MindAddRole(mind.Owner, "MindRoleVampireThrall", mind.Comp);
        _minds.TryAddObjective(mind.Owner, mind.Comp, "VampireLoyaltyObjective");
        if (caster.Comp.ClanWar != null)
            _minds.TryAddObjective(mind.Owner, mind.Comp, "VampireClanWarObjective");
        _antags.SendBriefing(thrall.Owner, Loc.GetString("vampire-thrall-briefing", ("sire", Name(caster))), Color.Red, null);
    }

    private bool TryFatalEmbrace(Entity<VampireComponent> caster, VampireRite rite)
    {
        if (rite != VampireRite.Embrace || _timing.CurTime >= caster.Comp.EmbraceRecoveryUntil)
            return false;

        _popup.PopupEntity(Loc.GetString("vampire-embrace-fatal"), caster, caster, PopupType.LargeCaution);
        PlayMagic(VampireEffect.Drain, Transform(caster).Coordinates);
        if (_embraceThresholds.TryGetDeadThreshold(caster, out var threshold))
        {
            _damage.TryChangeDamage(caster.Owner,
                new DamageSpecifier { DamageDict = { ["Cellular"] = threshold.Value } }, ignoreResistances: true);
        }

        if (!_mobs.IsDead(caster))
            _mobs.ChangeMobState(caster, MobState.Dead);
        return true;
    }

    private void OnRiteProgress(Entity<VampireRiteObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        if (!TryComp<VampireComponent>(args.Mind.OwnedEntity, out var vampire))
            return;

        var completed = objective.Comp.Rite switch
        {
            VampireRite.Bind => vampire.BoundMinds.Count + vampire.BoundBodies.Count,
            VampireRite.Embrace => CountLivingFledglings(vampire),
            _ => vampire.DevouredMinds.Count,
        };
        args.Progress = Math.Clamp((float) completed / objective.Comp.Count, 0, 1);
    }

    private int CountLivingFledglings(VampireComponent vampire)
    {
        var count = 0;
        foreach (var mindId in vampire.EmbracedMinds)
        {
            if (TryComp<MindComponent>(mindId, out var mind) && mind.OwnedEntity is { } body &&
                HasComp<VampireComponent>(body) && !_mobs.IsDead(body))
                count++;
        }

        return count;
    }

    private void OnLoyaltyProgress(Entity<VampireLoyaltyObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        var body = args.Mind.OwnedEntity;
        var sire = TryComp<VampireThrallComponent>(body, out var thrall) ? thrall.Sire :
            TryComp<VampireComponent>(body, out var vampire) ? vampire.Sire : null;
        if (sire is { } owner && HasComp<VampireComponent>(owner) && !_mobs.IsDead(owner))
            args.Progress = 1;
    }
}
