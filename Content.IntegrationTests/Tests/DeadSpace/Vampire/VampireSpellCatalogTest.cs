// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Vampire;
using Content.Server.Light.EntitySystems;
using Content.Server.Mind;
using Content.Server.Power.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants;
using Content.Shared.Interaction;
using Content.Shared.Light.Components;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Roles;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

[TestFixture]
public sealed class VampireSpellCatalogTest
{
    [Test]
    public async Task EveryPassiveAndUpgradeCanBeLearnedAndChangesItsMechanic()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var actions = server.System<SharedActionsSystem>();
        var maps = server.System<SharedMapSystem>();
        var damage = server.System<DamageableSystem>();
        var blood = server.System<BloodstreamSystem>();

        await server.WaitAssertion(() =>
        {
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            entities.EnsureComponent<GravityComponent>(map.Grid.Owner).Enabled = true;
            var lessons = prototypes.EnumeratePrototypes<VampireLessonPrototype>()
                .Where(lesson => lesson.Passive || lesson.Upgrade).OrderBy(lesson => lesson.ID).ToArray();
            Assert.That(lessons, Is.Not.Empty);
            for (var i = 0; i < lessons.Length; i++)
            {
                var lesson = lessons[i];
                var origin = map.GridCoords.Offset(new Vector2(32 * i, 0));
                for (var x = 0; x < 5; x++)
                    maps.SetTile(map.Grid.Owner, map.Grid.Comp, origin.Offset(new Vector2(x, 0)), map.Tile.Tile);

                var caster = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(0.5f, 0.5f)));
                var target = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(1.7f, 0.5f)));
                var vampire = entities.EnsureComponent<VampireComponent>(caster);
                entities.EventBus.RaiseLocalEvent(caster, (object) new VampireChooseClanMessage(lesson.Clan.ToString())
                    { Actor = caster }, broadcast: true);
                vampire.Insight = 500;
                vampire.Blood = vampire.Profile.Capacity;
                Learn(lesson);
                Assert.That(vampire.Learned[lesson.ID], Is.Null, lesson.ID);

                void Learn(VampireLessonPrototype current)
                {
                    if (vampire.Learned.ContainsKey(current.ID))
                        return;
                    if (current.Requires is { } requirement)
                        Learn(prototypes.Index(requirement));
                    var insight = vampire.Insight;
                    entities.EventBus.RaiseLocalEvent(caster, (object) new VampireLearnMessage(current.ID)
                        { Actor = caster }, broadcast: true);
                    Assert.That(vampire.Learned.ContainsKey(current.ID), Is.True, current.ID);
                    Assert.That(vampire.Insight, Is.EqualTo(insight - current.Price), current.ID);
                }

                void Cast(string learned, EntityUid victim, EntityCoordinates position)
                {
                    var uid = vampire.Learned[learned].GetValueOrDefault();
                    Assert.That(Perform(entities, actions, caster, uid, victim, position), Is.True, learned);
                }

                switch (lesson.ID)
                {
                    case "VampireShadowStride":
                        Assert.That(entities.GetComponent<MovementSpeedModifierComponent>(caster).SprintSpeedModifier,
                            Is.EqualTo(1.18f).Within(0.001));
                        break;
                    case "VampireObfuscateRank":
                        Cast("VampireObfuscate", target, origin);
                        Assert.That(vampire.UncloakAt - now, Is.EqualTo(TimeSpan.FromSeconds(9)));
                        break;
                    case "VampireWhisperRank":
                        Cast("VampireStolenWhisper", target, origin);
                        var status = server.System<StatusEffectsSystem>();
                        Assert.That(status.TryGetTime(target, "StatusEffectMuted", out var mute), Is.True);
                        Assert.That(mute.EndEffectTime - now, Is.EqualTo(TimeSpan.FromSeconds(25)));
                        break;
                    case "VampireHuntRank":
                        Cast("VampireBloodCompassWide", target, origin);
                        var huntAction = (VampireSelfInvocationEvent) actions.GetEvent(vampire.Learned["VampireBloodCompassWide"].Value);
                        Assert.That(entities.GetComponent<VampireHuntComponent>(caster).Range, Is.EqualTo(huntAction.Spell.Range + 4));
                        break;
                    case "VampireWarFlesh":
                        Cast("VampireFrenzy", target, origin);
                        damage.TryChangeDamage(caster, new DamageSpecifier { DamageDict = { ["Blunt"] = 20 } }, origin: target);
                        Assert.That(entities.GetComponent<DamageableComponent>(caster).Damage.DamageDict["Blunt"].Double(),
                            Is.EqualTo(14).Within(0.01));
                        break;
                    case "VampireFrenzyRank":
                        Cast("VampireFrenzy", target, origin);
                        Assert.That(vampire.FrenzyUntil - now, Is.EqualTo(TimeSpan.FromSeconds(12)));
                        Assert.That(entities.HasComponent<KnockedDownComponent>(target), Is.True);
                        break;
                    case "VampireBloodEconomy":
                        Cast("VampireBloodHex", target, origin);
                        Assert.That(vampire.Blood, Is.EqualTo(vampire.Profile.Capacity - 8));
                        break;
                    case "VampireHexRank":
                        var targetBlood = entities.GetComponent<BloodstreamComponent>(target);
                        var before = blood.GetBloodLevel((target, targetBlood));
                        var volume = targetBlood.BloodReferenceSolution.Volume;
                        Cast("VampireBloodHex", target, origin);
                        Assert.That((before - blood.GetBloodLevel((target, targetBlood))) * volume.Float(),
                            Is.InRange(17.9f, 21.1f), "18 units from the hex, plus up to 3 from a critical piercing hit.");
                        break;
                    case "VampireWardRank":
                        Cast("VampireWard", target, origin.Offset(new Vector2(3.5f, 0.5f)));
                        Cast("VampireWard", target, origin.Offset(new Vector2(4.5f, 0.5f)));
                        Assert.That(vampire.ActiveWards, Has.Count.EqualTo(2));
                        Assert.That(entities.GetComponent<VampireWardComponent>(vampire.ActiveWards[0]).BurstRadius,
                            Is.EqualTo(3f));
                        break;
                    default:
                        Assert.Fail($"No effect assertion for {lesson.ID}");
                        break;
                }
            }
            TestContext.Progress.WriteLine($"Validated the effects of {lessons.Length} passive lessons and upgrades.");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HungerAndSustainedMagicChargeAtTheirOwnIntervals()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var timing = server.ResolveDependency<IGameTiming>();
        var caster = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            caster = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(caster);
            var choose = new VampireChooseClanMessage("Nosferatu") { Actor = caster };
            entities.EventBus.RaiseLocalEvent(caster, (object) choose, broadcast: true);
            Assert.That(vampire.BloodDue - timing.CurTime, Is.EqualTo(TimeSpan.FromSeconds(90)));
            vampire.BloodDue = timing.CurTime;
            vampire.Blood = 7.5f;

            var actions = server.System<SharedActionsSystem>();
            var action = actions.AddAction(caster, (EntProtoId) "ActionVampireEternalDarkness").Value;
            vampire.Learned.Add("VampireEternalDarkness", action);
            actions.PerformAction(caster, actions.GetAction(action).Value, predicted: false);
            Assert.That(vampire.Blood, Is.EqualTo(5f));
            Assert.That(entities.GetComponent<VampireActionComponent>(action).BloodCost, Is.EqualTo(2.5f));
        });

        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(caster);
            Assert.That(vampire.Blood, Is.EqualTo(3f));
            Assert.That((vampire.BloodDue - timing.CurTime).TotalSeconds, Is.InRange(89.9, 90.0));
        });

        await pair.RunTicksSync(timing.TickRate + 2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(caster);
            Assert.That(vampire.Blood, Is.EqualTo(0.5f));
            Assert.That(vampire.EternalDarknessPulse, Is.Not.Null);
        });

        await pair.RunTicksSync(timing.TickRate + 2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(caster);
            Assert.That(vampire.Blood, Is.EqualTo(0.5f));
            Assert.That(vampire.EternalDarknessPulse, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EveryVampireActionAcceptsAValidCast()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var players = new Queue<Robust.Shared.Player.ICommonSession>(await server.AddDummySessions(8));
        var actions = server.System<SharedActionsSystem>();
        var minds = server.System<MindSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var maps = server.System<SharedMapSystem>();
        var tiles = server.ResolveDependency<ITileDefinitionManager>();
        var damage = server.System<DamageableSystem>();
        var stamina = server.System<SharedStaminaSystem>();
        var transform = server.System<SharedTransformSystem>();
        var timing = server.ResolveDependency<IGameTiming>();
        var delayed = new List<(VampireRite Rite, EntityUid Target, VampireComponent Vampire)>();
        EntityUid feeder = default;
        EntityUid recall = default;
        EntityUid recallCoffin = default;
        EntityUid recallAction = default;
        var recallReserve = 0f;
        EntityUid originalMindShield = default;
        var count = 0;

        await server.WaitAssertion(() =>
        {
            entities.EnsureComponent<GravityComponent>(map.Grid.Owner).Enabled = true;
            var lessons = prototypes.EnumeratePrototypes<VampireLessonPrototype>()
                .Where(lesson => lesson.Action.HasValue)
                .ToDictionary(lesson => lesson.Action.Value.Id);
            var spells = prototypes.EnumeratePrototypes<EntityPrototype>()
                .Where(proto => !proto.Abstract && proto.Components.ContainsKey("VampireAction"))
                .OrderBy(proto => proto.ID).ToArray();
            Assert.That(lessons.Keys, Is.SubsetOf(spells.Select(proto => proto.ID)));
            Assert.That(spells, Is.Not.Empty);

            using var assertions = Assert.EnterMultipleScope();
            foreach (var proto in spells)
            {
                var id = proto.ID;
                TestContext.Progress.WriteLine($"Casting {id}");
                var origin = map.GridCoords.Offset(new Vector2(32 * count++, 0));
                var floor = new Tile(tiles["FloorTechMaint"].TileId);
                for (var x = -2; x <= 5; x++)
                for (var y = -2; y <= 3; y++)
                    maps.SetTile(map.Grid.Owner, map.Grid.Comp, origin.Offset(new Vector2(x, y)), floor);

                var caster = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(0.5f, 0.5f)));
                var targetX = id == "ActionVampireFeed" ? 0.9f : 1.7f;
                var target = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(targetX, 0.5f)));
                var destination = origin.Offset(new Vector2(
                    id is "ActionVampireBlindCorner" or "ActionVampireShadowStep" ? 3.5f : 2.5f, 0.5f));
                var vampire = entities.EnsureComponent<VampireComponent>(caster);
                lessons.TryGetValue(id, out var lesson);
                var clan = lesson?.Clan ?? VampireClan.Tremere;
                entities.EventBus.RaiseLocalEvent(caster, (object) new VampireChooseClanMessage(clan.ToString())
                    { Actor = caster }, broadcast: true);
                vampire.Blood = vampire.Profile.Capacity;

                switch (id)
                {
                    case "ActionVampireCommune":
                    case "ActionVampirePilotFamiliar":
                    case "ActionVampireReleaseFamiliar":
                        minds.ControlMob(players.Dequeue().UserId, caster);
                        break;
                    case "ActionVampireDominate":
                    case "ActionVampireFamiliarPuppet":
                        minds.ControlMob(players.Dequeue().UserId, target);
                        break;
                }

                var performer = caster;
                EntityUid? action = null;
                if (id is "ActionVampireReleaseFamiliar" or "ActionVampirePilotFamiliar" or
                    "ActionVampireFamiliarPuppet" or "ActionVampireFamiliarSwap")
                {
                    var summon = actions.AddAction(caster, (EntProtoId) "ActionVampireFamiliar").GetValueOrDefault();
                    Assert.That(Cast(caster, summon, target, destination), Is.True, $"{id}: create familiar");
                    vampire.Blood = vampire.Profile.Capacity;
                    if (id == "ActionVampirePilotFamiliar")
                        action = vampire.FamiliarControl;
                    if (id == "ActionVampireReleaseFamiliar")
                    {
                        Assert.That(Cast(caster, vampire.FamiliarControl.GetValueOrDefault(), target, destination),
                            Is.True, $"{id}: pilot familiar");
                        performer = vampire.Familiar.GetValueOrDefault();
                        action = entities.GetComponent<VampireFamiliarComponent>(performer).ReleaseAction;
                    }
                }
                else if (id is "ActionVampireBatShriek" or "ActionVampireHoundPounce")
                {
                    var morph = id == "ActionVampireBatShriek" ? "ActionVampireBatForm" : "ActionVampireHoundForm";
                    var morphAction = actions.AddAction(caster, morph).GetValueOrDefault();
                    Assert.That(Cast(caster, morphAction, target, destination), Is.True, $"{id}: enter form");
                    performer = entities.EntityQuery<VampireHuntFormComponent>()
                        .Single(form => form.Vampire == caster).Owner;
                    action = entities.GetComponent<ActionsComponent>(performer).Actions
                        .Single(uid => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == id);
                    vampire.Blood = vampire.Profile.Capacity;
                }

                action ??= id == "ActionVampireFeed" ? vampire.Feed : null;
                if (action == null && lesson != null)
                    vampire.Learned.TryGetValue(lesson.ID, out action);
                action ??= actions.AddAction(performer, id);
                Assert.That(action, Is.Not.Null, id);
                var uid = action.GetValueOrDefault();
                if (lesson != null)
                    vampire.Learned[lesson.ID] = uid;

                var ev = actions.GetEvent(uid);
                Assert.That(ev, Is.Not.Null, id);
                var effect = ev switch
                {
                    VampireSelfInvocationEvent self => (VampireEffect?) self.Spell.Effect,
                    VampireWorldInvocationEvent world => world.Spell.Effect,
                    VampireTargetInvocationEvent directed => directed.Spell.Effect,
                    _ => null,
                };

                var healsCaster = ev is VampireMendActionEvent || effect is VampireEffect.Heal or VampireEffect.DeepMend or VampireEffect.Rebirth;
                if (healsCaster)
                {
                    Wound(caster);
                    damage.TryChangeDamage(caster, new DamageSpecifier { DamageDict = { ["Holy"] = 3 } }, ignoreResistances: true);
                    Assert.That(entities.GetComponent<DamageableComponent>(caster).Damage.DamageDict["Holy"].Double(), Is.EqualTo(3), id);
                }
                if (effect == VampireEffect.DeepMend)
                {
                    server.System<BloodstreamSystem>().TryModifyBleedAmount(caster, 5);
                    stamina.TakeStaminaDamage(caster, 100, visual: false);
                    Assert.That(entities.GetComponent<StaminaComponent>(caster).Critical, Is.True);
                }
                if (effect == VampireEffect.Sanguine)
                    stamina.TryTakeStamina(caster, 45, visual: false);
                EntityUid? light = null;
                if (effect is VampireEffect.Camouflage or VampireEffect.Recall or VampireEffect.HealingCoffin)
                {
                    var coffin = entities.SpawnAtPosition("VampirePersonalCoffin", origin.Offset(new Vector2(0.5f, 1.5f)));
                    vampire.Coffin = coffin;
                    entities.GetComponent<VampireHavenComponent>(coffin).Master = caster;
                    if (effect == VampireEffect.Recall)
                    {
                        recall = caster;
                        recallCoffin = coffin;
                        recallAction = uid;
                        recallReserve = vampire.Blood;
                    }
                }

                if (effect == VampireEffect.Blackout)
                {
                    light = entities.SpawnAtPosition("Poweredlight", destination.Offset(new Vector2(0f, 1f)));
                    var power = entities.GetComponent<ApcPowerReceiverComponent>(light.Value);
                    power.NeedsPower = false;
                    power.Powered = true;
                    server.System<PoweredLightSystem>().SetState(light.Value, true);
                    Assert.That(entities.GetComponent<PoweredLightComponent>(light.Value).CurrentLit, Is.True, id);
                }

                if (effect == VampireEffect.OrganTrophy)
                    target = entities.SpawnAtPosition("OrganHumanHeart", origin.Offset(new Vector2(1.7f, 0.5f)));

                if (effect is VampireEffect.Command or VampireEffect.Rouse or VampireEffect.Soothe or VampireEffect.BloodBond ||
                    ev is VampireRiteActionEvent)
                {
                    var mind = minds.CreateMind(null, $"{id} target");
                    minds.TransferTo(mind, target);

                    if (ev is not VampireRiteActionEvent { Rite: VampireRite.Bind })
                    {
                        var thrall = entities.EnsureComponent<VampireThrallComponent>(target);
                        thrall.Sire = caster;
                        thrall.Mind = mind;
                        vampire.BoundMinds.Add(mind);
                        server.System<SharedRoleSystem>().MindAddRole(mind, "MindRoleVampireThrall");
                    }

                    if (effect == VampireEffect.Rouse)
                        Wound(target);
                    if (effect == VampireEffect.Soothe)
                        stamina.TryTakeStamina(target, 45, visual: false);

                    if (ev is VampireRiteActionEvent rite)
                    {
                        if (rite.Rite == VampireRite.Bind)
                        {
                            originalMindShield = server.System<SharedSubdermalImplantSystem>()
                                .AddImplant(target, "MindShieldImplant").GetValueOrDefault();
                            Assert.That(entities.HasComponent<MindShieldComponent>(target), Is.True);
                            vampire.LastFedTarget = target;
                            vampire.BindingExpires = timing.CurTime + TimeSpan.FromSeconds(90);
                        }
                        if (rite.Rite == VampireRite.Devour)
                            server.System<MobStateSystem>().ChangeMobState(target, MobState.Dead);
                        delayed.Add((rite.Rite, target, vampire));
                    }
                }

                if (ev is VampireFeedActionEvent)
                    feeder = caster;

                var reserve = vampire.Blood;
                var costsBlood = effect is not null and not VampireEffect.OrganTrophy ||
                    ev is VampireMendActionEvent or VampireStrikeActionEvent or VampireBloodHexActionEvent or
                        VampireObfuscateActionEvent or VampireShadowStepActionEvent or VampireHeartbeatActionEvent or
                        VampireRushActionEvent or VampireFrenzyActionEvent or VampireBrandActionEvent or
                        VampireWardActionEvent or VampireRiteActionEvent;
                if (costsBlood)
                {
                    vampire.Blood = 0;
                    Assert.That(Cast(performer, uid, target, destination), Is.False, $"{id}: rejected with no blood");
                    Assert.That(vampire.Blood, Is.Zero, $"{id}: no charge on rejection");
                    vampire.Blood = reserve;
                }

                if (effect == VampireEffect.BloodBarrier)
                {
                    var occupied = entities.GetComponent<TransformComponent>(target).Coordinates;
                    Assert.That(Cast(performer, uid, target, occupied), Is.False, "Cannot place a barrier on a mob.");
                }

                Assert.That(Cast(performer, uid, target, destination), Is.True, $"{id}: valid cast");
                if (healsCaster)
                    Assert.That(entities.GetComponent<DamageableComponent>(caster).Damage.DamageDict["Holy"].Double(), Is.Zero, id);
                if (effect == VampireEffect.DeepMend)
                {
                    Assert.That(entities.GetComponent<BloodstreamComponent>(caster).BleedAmount, Is.Zero);
                    Assert.That(entities.GetComponent<StaminaComponent>(caster).Critical, Is.False);
                    var status = server.System<StatusEffectsSystem>();
                    Assert.That(status.TryGetStatusEffect(caster, SharedStunSystem.StunId, out var stun), Is.True);
                    Assert.That(entities.IsQueuedForDeletion(stun.Value), Is.True);
                }
                if (effect == VampireEffect.Recall)
                    Assert.That(vampire.Blood, Is.EqualTo(reserve), $"{id}: charges only after the return");
                else if (costsBlood && ev is not VampireRiteActionEvent)
                    Assert.That(vampire.Blood, Is.LessThan(reserve), $"{id}: spends blood");
                if (entities.TryGetComponent<ActionComponent>(uid, out var component) &&
                    component.UseDelay is { } delay && delay > TimeSpan.Zero)
                    Assert.That(component.Cooldown.HasValue, Is.True, $"{id}: starts cooldown");

                switch (effect)
                {
                    case VampireEffect.Heal:
                    case VampireEffect.DeepMend:
                    case VampireEffect.Rebirth:
                        Assert.That(entities.GetComponent<DamageableComponent>(caster).TotalDamage.Double(), Is.LessThan(20), id);
                        break;
                    case VampireEffect.Damage:
                    case VampireEffect.Bloodquake:
                    case VampireEffect.Eruption:
                    case VampireEffect.BloodTithe:
                        Assert.That(entities.GetComponent<DamageableComponent>(target).TotalDamage.Double(), Is.GreaterThan(0), id);
                        break;
                    case VampireEffect.ColdPanic:
                        Assert.That(entities.GetComponent<StaminaComponent>(target).StaminaDamage, Is.EqualTo(80f), id);
                        break;
                    case VampireEffect.DarkTrip:
                        Assert.That(entities.HasComponent<StunnedComponent>(target), Is.True, id);
                        Assert.That(entities.HasComponent<KnockedDownComponent>(target), Is.True, id);
                        break;
                    case VampireEffect.Daze:
                    case VampireEffect.Mesmerize:
                        Assert.That(entities.HasComponent<KnockedDownComponent>(target), Is.True, id);
                        break;
                    case VampireEffect.Pacify:
                        Assert.That(entities.HasComponent<PacifiedComponent>(target), Is.True, id);
                        break;
                    case VampireEffect.Lure:
                        Assert.That(entities.GetComponent<MovementRelayTargetComponent>(target).Source, Is.EqualTo(caster));
                        goto case VampireEffect.Puppet;
                    case VampireEffect.Puppet:
                    case VampireEffect.FamiliarPuppet:
                        Assert.That(vampire.DominatedTarget, Is.EqualTo(target), id);
                        break;
                    case VampireEffect.Slow:
                    case VampireEffect.Tendrils:
                    case VampireEffect.ShadowSnare:
                        Assert.That(server.System<StatusEffectsSystem>()
                            .TryGetStatusEffect(target, "VampireClingingBloodStatus", out _), Is.True, id);
                        Assert.That(entities.GetComponent<MovementSpeedModifierComponent>(target).SprintSpeedModifier,
                            Is.LessThan(1f), id);
                        break;
                    case VampireEffect.Blink:
                        Assert.That(transform.GetWorldPosition(caster), Is.EqualTo(transform.ToMapCoordinates(destination).Position), id);
                        break;
                    case VampireEffect.Hunt:
                    case VampireEffect.BloodTrail:
                        Assert.That(entities.GetComponent<VampireHuntComponent>(caster).TrailOnly,
                            Is.EqualTo(effect == VampireEffect.BloodTrail), id);
                        break;
                    case VampireEffect.VaultMist:
                        var beyondMist = destination.Offset(new Vector2(1f, 0f));
                        var interaction = server.System<SharedInteractionSystem>();
                        Assert.That(interaction.InRangeUnobstructed(caster, beyondMist, range: 4f), Is.False,
                            "The mist blocks interaction rays.");
                        break;
                    case VampireEffect.Claws:
                        var hands = server.System<SharedHandsSystem>();
                        var claws = hands.EnumerateHeld(caster).Single(entities.HasComponent<VampireClawsComponent>);
                        Assert.That(hands.TryDrop(caster, claws), Is.False);
                        Assert.That(hands.TryPickupAnyHand(target, claws), Is.False);
                        Assert.That(hands.IsHolding(caster, claws), Is.True);
                        break;
                    case VampireEffect.OrganTrophy:
                        Assert.That(vampire.OrganTrophies, Is.EqualTo(1), id);
                        Assert.That(entities.IsQueuedForDeletion(target), Is.True, id);
                        break;
                    case VampireEffect.Blackout:
                        Assert.That(entities.GetComponent<PoweredLightComponent>(light.Value).CurrentLit, Is.False, id);
                        break;
                    case VampireEffect.Camouflage:
                        Assert.That(entities.GetComponent<VampireHavenComponent>(vampire.Coffin.Value).Disguised, Is.True, id);
                        break;
                    case VampireEffect.Recall:
                        var casting = entities.GetComponent<ActionComponent>(uid).Cooldown.Value;
                        Assert.That(casting.End - casting.Start, Is.EqualTo(TimeSpan.FromSeconds(3)));
                        Wound(caster);
                        break;
                }
            }
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(recall);
            Assert.That(vampire.Blood, Is.EqualTo(recallReserve));
            Assert.That(entities.GetComponent<ActionComponent>(recallAction).Cooldown, Is.Null);
            Assert.That(Cast(recall, recallAction, recallCoffin, map.GridCoords), Is.True);
        });

        await pair.RunTicksSync(timing.TickRate * 9);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireComponent>(feeder).HumanBloodDrunk.Int(), Is.EqualTo(54));
            foreach (var (rite, target, vampire) in delayed)
            {
                switch (rite)
                {
                    case VampireRite.Bind:
                        var thrall = entities.GetComponent<VampireThrallComponent>(target);
                        Assert.That(entities.EntityExists(originalMindShield), Is.False);
                        Assert.That(entities.HasComponent<MindShieldComponent>(target), Is.False);

                        var implants = server.System<SharedSubdermalImplantSystem>();
                        implants.AddImplant(target, "MindShieldImplant");
                        Assert.That(entities.HasComponent<MindShieldComponent>(target), Is.True);
                        Assert.That(entities.HasComponent<VampireThrallComponent>(target), Is.False);
                        Assert.That(vampire.BoundMinds, Does.Not.Contain(thrall.Mind.Value));

                        var broken = implants.AddImplant(thrall.Sire, "MindShieldImplant");
                        Assert.That(broken.HasValue && entities.IsQueuedForDeletion(broken.Value), Is.True);
                        Assert.That(entities.HasComponent<MindShieldComponent>(thrall.Sire), Is.False);
                        break;
                    case VampireRite.Embrace:
                        Assert.That(entities.GetComponent<VampireComponent>(target).Fledgling, Is.True);
                        break;
                    case VampireRite.Devour:
                        Assert.That(vampire.DevouredMinds, Has.Count.EqualTo(1));
                        break;
                }
            }

            Assert.That(Vector2.Distance(transform.GetWorldPosition(recall), transform.GetWorldPosition(recallCoffin)),
                Is.LessThan(1f), "Recall completes at the sarcophagus");
            Assert.That(entities.GetComponent<VampireComponent>(recall).Blood, Is.EqualTo(recallReserve - 6));
            var cooldown = entities.GetComponent<ActionComponent>(recallAction).Cooldown.Value;
            Assert.That(cooldown.End - cooldown.Start, Is.EqualTo(TimeSpan.FromSeconds(180)));
        });
        TestContext.Progress.WriteLine($"Validated {count} vampire action prototypes.");
        await pair.CleanReturnAsync();

        void Wound(EntityUid entity) =>
            damage.TryChangeDamage(entity, new DamageSpecifier { DamageDict = { ["Slash"] = 20 } }, ignoreResistances: true);

        bool Cast(EntityUid performer, EntityUid action, EntityUid target, EntityCoordinates position) =>
            Perform(entities, actions, performer, action, target, position);
    }

    private static bool Perform(IEntityManager entities, SharedActionsSystem actions, EntityUid performer, EntityUid action,
        EntityUid target, EntityCoordinates position)
    {
        var ev = actions.GetEvent(action);
        if (ev is EntityTargetActionEvent entityEvent)
        {
            var entityAction = entities.GetComponent<EntityTargetActionComponent>(action);
            Assert.That(actions.ValidateEntityTarget(performer, target, (action, entityAction)), Is.True,
                $"{entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID}: accepts entity target");
            entityEvent.Target = target;
        }
        if (ev is WorldTargetActionEvent worldEvent)
        {
            var worldAction = entities.GetComponent<WorldTargetActionComponent>(action);
            Assert.That(actions.ValidateWorldTarget(performer, position, (action, worldAction)), Is.True,
                $"{entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID}: accepts floor target");
            worldEvent.Target = position;
        }

        actions.PerformAction(performer, (action, entities.GetComponent<ActionComponent>(action)), ev, predicted: false);
        return ev.Handled;
    }
}
