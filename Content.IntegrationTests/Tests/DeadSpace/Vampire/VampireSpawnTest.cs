// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Nutrition.Components;
using System.Linq;
using System.Numerics;
using Content.Server.Administration.Managers;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Atmos.Components;
using Content.Server.CrewManifest;
using Content.Server.Backmen.Body.Components;
using Content.Server.DeadSpace.Languages;
using Content.Server.DeadSpace.Vampire;
using Content.Server.GameTicking;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.NPC.HTN;
using Content.Server.Preferences.Managers;
using Content.Server.Roles.Jobs;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationEvents;
using Content.Shared.Access.Components;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.Administration.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.CCVar;
using Content.Shared.Verbs;
using Robust.Shared.Localization;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Roles;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Eye;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost.Roles;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Implants;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Preferences;
using Content.Shared.Prying.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Speech.Components;
using Content.Shared.Stacks;
using Content.Shared.StatusEffectNew;
using Content.Shared.Station;
using Content.Shared.StationRecords;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Strip.Components;
using Content.Shared.Weapons.Melee;
using Robust.Client.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using FinishedDoAfter = Content.Shared.DoAfter.DoAfter;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

[TestFixture]
public sealed class VampireSpawnTest
{
    [Test]
    public async Task SarcophagusKeepsStoneLayersAndLidAnimatesEveryTime()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = true,
            PreloadClientResources = true,
        });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var entities = client.EntMan;
        EntityUid serverCoffin = default;
        await server.WaitPost(() => serverCoffin = server.EntMan.SpawnAtPosition("VampirePersonalCoffin", map.GridCoords));
        await pair.RunTicksSync(5);
        var coffin = pair.ToClientUid(serverCoffin);

        await client.WaitAssertion(() =>
        {
            var sprite = entities.GetComponent<SpriteComponent>(coffin);
            var sprites = client.System<SpriteSystem>();
            var appearance = client.System<AppearanceSystem>();
            Assert.That(sprites.TryGetLayer(coffin, "sarcophagusBase", out var stone, false), Is.True);
            Assert.That(sprites.TryGetLayer(coffin, "sarcophagusLid", out var lid, false), Is.True);

            appearance.SetData(coffin, StorageVisuals.Open, false);
            appearance.OnChangeData(coffin, sprite);
            Assert.That(stone.Visible && lid.Visible, Is.True);

            for (var i = 0; i < 2; i++)
            {
                appearance.SetData(coffin, StorageVisuals.Open, true);
                appearance.OnChangeData(coffin, sprite);
                Assert.That(stone.Visible && lid.Visible, Is.True);
                Assert.That(lid.AutoAnimated, Is.True);
                sprites.LayerSetAutoAnimated(coffin, "sarcophagusLid", false);

                appearance.SetData(coffin, StorageVisuals.Open, false);
                appearance.OnChangeData(coffin, sprite);
                Assert.That(stone.Visible && lid.Visible, Is.True);
                Assert.That(lid.AutoAnimated, Is.False);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BloodMagicRejectsIncompatibleSpeciesAndAcidicBloodPoisonsTheVampire()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var sire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(sire);
            var choose = new VampireChooseClanMessage("Tremere") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) choose, broadcast: true);
            var minds = server.System<SharedMindSystem>();
            var blood = server.System<BloodstreamSystem>();
            var damage = entities.GetComponent<DamageableComponent>(sire);
            var reserve = vampire.Blood;
            var now = server.ResolveDependency<IGameTiming>().CurTime;

            foreach (var (prototype, acidic) in new[]
                     {
                         ("MobSlimePerson", false), ("MobIPC", false), ("MobDiona", false),
                         ("MobXenomorph", true), ("MobXeno", true),
                     })
            {
                var target = entities.SpawnAtPosition(prototype, map.GridCoords.Offset(new Vector2(0.2f, 0)));
                minds.TransferTo(minds.CreateMind(null, prototype), target);
                var bloodstream = entities.GetComponentOrNull<BloodstreamComponent>(target);

                var hex = new VampireBloodHexActionEvent { Performer = sire, Target = target };
                entities.EventBus.RaiseLocalEvent(sire, (object) hex, broadcast: true);
                Assert.That(hex.Handled, Is.False, prototype);
                var spell = new VampireTargetInvocationEvent
                {
                    Performer = sire,
                    Target = target,
                    Spell = new VampireInvocation { Effect = VampireEffect.Tendrils, Blood = 5, Range = 4, Seconds = 4 },
                };
                entities.EventBus.RaiseLocalEvent(sire, (object) spell, broadcast: true);
                Assert.That(spell.Handled, Is.False, prototype);

                vampire.LastFedTarget = target;
                vampire.BindingExpires = now + TimeSpan.FromSeconds(90);
                var bind = new VampireRiteDoAfterEvent { Rite = VampireRite.Bind };
                bind.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, sire, TimeSpan.Zero, bind, sire, target: target), now);
                entities.EventBus.RaiseLocalEvent(sire, (object) bind, broadcast: true);
                Assert.That(entities.HasComponent<VampireThrallComponent>(target), Is.False, prototype);

                var poison = damage.Damage.DamageDict.GetValueOrDefault("Poison");
                var before = bloodstream == null ? 0f : blood.GetBloodLevel((target, bloodstream));
                var sip = new VampireFeedDoAfterEvent();
                sip.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, sire, TimeSpan.Zero, sip, sire, target: target), now);
                entities.EventBus.RaiseLocalEvent(sire, (object) sip, broadcast: true);
                Assert.That(sip.Handled, Is.EqualTo(acidic), prototype);
                Assert.That(sip.Repeat, Is.False, prototype);
                Assert.That(damage.Damage.DamageDict.GetValueOrDefault("Poison") > poison, Is.EqualTo(acidic), prototype);
                if (bloodstream != null)
                    Assert.That(blood.GetBloodLevel((target, bloodstream)) < before, Is.EqualTo(acidic), prototype);
                Assert.That(vampire.Blood, Is.EqualTo(reserve), prototype);
                Assert.That(vampire.Insight, Is.Zero, prototype);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HolyWaterContactForcesOneScreamPerBurst()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var body = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.EnsureComponent<VampireComponent>(body);
            var vocal = entities.GetComponent<VocalComponent>(body);
            vocal.WilhelmProbability = 1f;
            var screamFile = ((SoundPathSpecifier) vocal.Wilhelm).Path.ToString();
            int CountScreams() => entities.EntityQuery<AudioComponent>().Count(audio => audio.FileName == screamFile);

            var screams = CountScreams();
            var reactive = server.System<ReactiveSystem>();
            reactive.DoEntityReaction(body, new Solution("Holywater", 5), ReactionMethod.Touch);
            Assert.That(CountScreams(), Is.EqualTo(screams + 1));

            reactive.DoEntityReaction(body, new Solution("Holywater", 5), ReactionMethod.Touch);
            Assert.That(CountScreams(), Is.EqualTo(screams + 1));
        });

        await pair.CleanReturnAsync();
    }

    [TestCase("Vampire")]
    [TestCase("Donor")]
    [TestCase("Observer")]
    public async Task FeedingCountsWitnessesWithoutPopups(string viewer)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var sire = EntityUid.Invalid;
        var donor = EntityUid.Invalid;
        var recipient = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            sire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            donor = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.4f, 0)));
            var observer = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(Vector2.UnitY));
            var minds = server.System<SharedMindSystem>();
            minds.TransferTo(minds.CreateMind(null, "Donor"), donor);
            minds.TransferTo(minds.CreateMind(null, "Observer"), observer);
            entities.EnsureComponent<VampireComponent>(sire);
            var choose = new VampireChooseClanMessage("Tremere") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) choose, broadcast: true);
            recipient = viewer switch
            {
                "Vampire" => sire,
                "Donor" => donor,
                "Observer" => observer,
                _ => throw new ArgumentOutOfRangeException(nameof(viewer)),
            };
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), recipient);
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var feed = new VampireFeedActionEvent { Performer = sire, Target = donor };
            entities.EventBus.RaiseLocalEvent(sire, (object) feed, broadcast: true);
            Assert.That(feed.Handled, Is.True);
        });
        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var popups = client.System<Content.Client.Popups.PopupSystem>();
            Assert.That(popups.WorldLabels, Is.Empty);
            Assert.That(popups.CursorLabels, Is.Empty);
        });

        await pair.RunTicksSync(server.ResolveDependency<IGameTiming>().TickRate * 2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(sire);
            Assert.That(vampire.HumanBloodDrunk.Int(), Is.EqualTo(15));
            Assert.That(vampire.Witnesses, Has.Count.EqualTo(2));
            server.System<Content.Shared.Popups.SharedPopupSystem>().PopupEntity("control", recipient, recipient);
        });
        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var popups = client.System<Content.Client.Popups.PopupSystem>();
            Assert.That(popups.WorldLabels.Select(label => label.Text), Is.EquivalentTo(new[] { "control" }));
            Assert.That(popups.CursorLabels, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task MasqueradeRecoversWhenTheWitnessIsBoundOrDies(bool bind)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var sire = EntityUid.Invalid;
        var capacity = 0;
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;

        await server.WaitAssertion(() =>
        {
            var minds = server.System<SharedMindSystem>();
            sire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var mindId = minds.CreateMind(null, "Vampire");
            minds.TransferTo(mindId, sire);
            var vampire = entities.EnsureComponent<VampireComponent>(sire);
            var choose = new VampireChooseClanMessage("Tremere") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) choose, broadcast: true);
            capacity = vampire.BloodCapacity;
            vampire.Blood = capacity;

            var donor = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.2f, 0)));
            var donorMind = minds.CreateMind(null, "Donor");
            minds.TransferTo(donorMind, donor);
            foreach (var offset in new[] { Vector2.UnitY, -Vector2.UnitY })
            {
                var observer = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(offset));
                minds.TransferTo(minds.CreateMind(null, "Observer"), observer);
            }

            var inventory = server.System<InventorySystem>();
            var garlic = entities.SpawnAtPosition("FoodGarlic", map.GridCoords);
            Assert.That(inventory.TryEquip(donor, garlic, "neck", force: true), Is.True);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            VampireFeedDoAfterEvent Sip()
            {
                var sip = new VampireFeedDoAfterEvent();
                sip.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, sire, TimeSpan.Zero, sip, sire, target: donor), now);
                entities.EventBus.RaiseLocalEvent(sire, (object) sip, broadcast: true);
                return sip;
            }

            Assert.That(Sip().Handled, Is.False);
            Assert.That(vampire.Witnesses, Is.Empty);
            Assert.That(inventory.TryUnequip(donor, "neck", force: true), Is.True);
            Assert.That(Sip().Handled, Is.True);
            Assert.That(vampire.Witnesses, Has.Count.EqualTo(3));
            Assert.That(vampire.Witnesses, Does.Contain(donorMind.Owner));
            Assert.That(vampire.BloodCapacity, Is.EqualTo((int) MathF.Round(capacity * 0.8f)));
            Assert.That(vampire.Blood, Is.EqualTo(vampire.BloodCapacity));
            Assert.That(server.System<StatusEffectsSystem>().TryGetStatusEffect(sire, "VampireBrokenMasqueradeStatus", out _), Is.True);

            var mind = entities.GetComponent<MindComponent>(mindId);
            var goal = mind.Objectives.Single(uid => entities.HasComponent<VampireMasqueradeObjectiveComponent>(uid));
            var objectives = server.System<Content.Server.Objectives.ObjectivesSystem>();
            Assert.That(objectives.GetProgress(goal, (mindId, mind)), Is.EqualTo(0f));

            if (bind)
            {
                var rite = new VampireRiteDoAfterEvent { Rite = VampireRite.Bind };
                rite.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, sire, TimeSpan.Zero, rite, sire, target: donor), now);
                entities.EventBus.RaiseLocalEvent(sire, (object) rite, broadcast: true);
                Assert.That(entities.HasComponent<VampireThrallComponent>(donor), Is.True);
            }
            else
            {
                server.System<MobStateSystem>().ChangeMobState(donor, MobState.Dead);
            }

            Assert.That(objectives.GetProgress(goal, (mindId, mind)), Is.EqualTo(1f));
        });

        await pair.RunTicksSync(tickRate * 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireComponent>(sire).BloodCapacity, Is.EqualTo(capacity));
            Assert.That(server.System<StatusEffectsSystem>().TryGetStatusEffect(sire, "VampireBrokenMasqueradeStatus", out _), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VampireDropsHolyItemsAndIsPoisonedByGarlicFood()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var vampire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.EnsureComponent<VampireComponent>(vampire);
            var nearby = map.GridCoords.Offset(new Vector2(0.5f, 0));
            var donor = entities.SpawnAtPosition("MobHuman", nearby);
            var garlic = entities.SpawnAtPosition("FoodGarlic", nearby);
            var hands = server.System<SharedHandsSystem>();
            var inventory = server.System<InventorySystem>();
            var transform = server.System<SharedTransformSystem>();
            var solutions = server.System<SharedSolutionContainerSystem>();
            var damage = entities.GetComponent<DamageableComponent>(vampire);
            var now = server.ResolveDependency<IGameTiming>().CurTime;

            Assert.That(hands.TryPickup(vampire, garlic), Is.False);
            Assert.That(inventory.TryEquip(donor, garlic, "neck", force: true), Is.True);
            var strip = new StrippableDoAfterEvent(false, true, "neck");
            strip.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, vampire, TimeSpan.Zero, strip, vampire, donor, garlic), now);
            entities.EventBus.RaiseLocalEvent(vampire, strip);
            Assert.That(inventory.TryGetSlotEntity(donor, "neck", out _), Is.False);
            Assert.That(hands.IsHolding(vampire, garlic), Is.False);
            Assert.That(transform.GetMapCoordinates(garlic), Is.EqualTo(transform.GetMapCoordinates(donor)));
            Assert.That(damage.TotalDamage.Int(), Is.Zero);

            void Eat(EntityUid eater, EntityUid food)
            {
                Assert.That(solutions.TryGetSolution(food, "food", out _, out var before), Is.True);
                var volume = before.Volume.Float();
                var eating = new EatingDoAfterEvent();
                eating.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, eater, TimeSpan.Zero, eating, eater, target: food), now);
                entities.EventBus.RaiseLocalEvent(eater, eating);
                if (entities.EntityExists(food))
                {
                    Assert.That(solutions.TryGetSolution(food, "food", out _, out var after), Is.True);
                    Assert.That(after.Volume.Float(), Is.LessThan(volume));
                }
            }

            Eat(vampire, entities.SpawnAtPosition("FoodBreadPlainSlice", nearby));
            Assert.That(damage.Damage.DamageDict.GetValueOrDefault("Poison").Int(), Is.Zero);
            Eat(vampire, entities.SpawnAtPosition("FoodBreadGarlicSlice", nearby));
            Assert.That(damage.Damage.DamageDict["Poison"].Int(), Is.EqualTo(5));
            Eat(donor, entities.SpawnAtPosition("FoodBreadGarlicSlice", nearby));
            Assert.That(entities.GetComponent<DamageableComponent>(donor).Damage.DamageDict.GetValueOrDefault("Poison").Int(), Is.Zero);

            var taco = entities.SpawnAtPosition("FoodTacoShell", nearby);
            var addGarlic = new InteractUsingEvent(donor, garlic, taco, nearby);
            entities.EventBus.RaiseLocalEvent(taco, addGarlic);
            Assert.That(addGarlic.Handled, Is.True);
            Eat(vampire, taco);
            Assert.That(damage.Damage.DamageDict["Poison"].Int(), Is.EqualTo(10));

            var bible = entities.SpawnAtPosition("Bible", nearby);
            Assert.That(hands.TryPickup(vampire, bible), Is.False);
            Assert.That(hands.IsHolding(vampire, bible), Is.False);
            Assert.That(transform.GetMapCoordinates(bible), Is.EqualTo(transform.GetMapCoordinates(vampire)));
            Assert.That(damage.Damage.DamageDict["Holy"].Int(), Is.EqualTo(10));
            Assert.That(entities.GetComponent<FlammableComponent>(vampire).OnFire, Is.True);
            Assert.That(hands.TryPickup(donor, bible), Is.True);

            var elder = entities.SpawnAtPosition("MobHuman", nearby);
            entities.EnsureComponent<VampireComponent>(elder).MidroundElder = true;
            entities.EventBus.RaiseLocalEvent(elder, (object) new VampireChooseClanMessage("Tremere") { Actor = elder }, broadcast: true);
            var meleeDamage = entities.GetComponent<MeleeWeaponComponent>(bible).Damage;
            for (var hit = 0; hit < 4; hit++)
                Assert.That(server.System<DamageableSystem>().TryChangeDamage(elder, meleeDamage, origin: donor), Is.True);

            Assert.That(entities.GetComponent<DamageableComponent>(elder).Damage.DamageDict["Holy"].Double(), Is.EqualTo(16));
            Assert.That(server.System<MobStateSystem>().IsAlive(elder), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrokenBloodBondsStopCountingTowardsTheBindingObjective()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var minds = server.System<SharedMindSystem>();
            var sire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var sireMind = minds.CreateMind(null, "Vampire");
            minds.TransferTo(sireMind, sire);
            var vampire = entities.EnsureComponent<VampireComponent>(sire);
            var choose = new VampireChooseClanMessage("Tremere") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) choose, broadcast: true);

            var target = entities.SpawnAtPosition("MobReptilian", map.GridCoords.Offset(new Vector2(0.5f, 0)));
            var targetMind = minds.CreateMind(null, "Donor");
            minds.TransferTo(targetMind, target);
            var languages = server.System<LanguageSystem>();
            var speech = entities.GetComponent<LanguageComponent>(target);
            speech.SelectedLanguage = "ReptilianLanguage";
            speech.KnownLanguages.Add("MothLanguage");
            speech.CantSpeakLanguages.Add("MothLanguage");
            var known = speech.KnownLanguages.ToArray();
            Assert.That(sireMind.Comp.Objectives.Any(uid =>
                entities.TryGetComponent<VampireRiteObjectiveComponent>(uid, out var rite) && rite.Rite == VampireRite.Devour), Is.False);
            var goal = sireMind.Comp.Objectives.Single(uid =>
                entities.TryGetComponent<VampireRiteObjectiveComponent>(uid, out var objective) && objective.Rite == VampireRite.Bind);
            var objectives = server.System<Content.Server.Objectives.ObjectivesSystem>();
            var mobs = server.System<MobStateSystem>();

            bool Bind()
            {
                var now = server.ResolveDependency<IGameTiming>().CurTime;
                vampire.Blood = vampire.BloodCapacity;
                vampire.LastFedTarget = target;
                vampire.BindingExpires = now + TimeSpan.FromSeconds(90);
                var rite = new VampireRiteDoAfterEvent { Rite = VampireRite.Bind };
                rite.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, sire, TimeSpan.Zero, rite, sire, target: target), now);
                entities.EventBus.RaiseLocalEvent(sire, (object) rite, broadcast: true);
                return rite.Handled;
            }

            Assert.That(Bind(), Is.True);
            var boundSpeech = entities.GetComponent<LanguageComponent>(target);
            Assert.That(boundSpeech.KnownLanguages, Is.EquivalentTo(known));
            Assert.That(boundSpeech.SelectedLanguage, Is.EqualTo("ReptilianLanguage"));
            Assert.That(boundSpeech.CantSpeakLanguages.Contains("MothLanguage"), Is.True);
            Assert.That(languages.KnowsLanguage(target, "MothLanguage"), Is.True);
            Assert.That(languages.KnowsLanguage(target, "ReptilianLanguage"), Is.True);
            Assert.That(objectives.GetProgress(goal, sireMind), Is.EqualTo(0.25f));

            mobs.ChangeMobState(sire, MobState.Dead);
            Assert.That(vampire.BoundMinds, Is.Empty);
            Assert.That(objectives.GetProgress(goal, sireMind), Is.Zero);

            mobs.ChangeMobState(sire, MobState.Alive);
            Assert.That(Bind(), Is.True);
            Assert.That(objectives.GetProgress(goal, sireMind), Is.EqualTo(0.25f));

            server.System<SharedSubdermalImplantSystem>().AddImplant(target, "MindShieldImplant");
            Assert.That(vampire.BoundMinds, Is.Empty);
            Assert.That(objectives.GetProgress(goal, sireMind), Is.Zero);
            Assert.That(Bind(), Is.True);
            Assert.That(entities.HasComponent<MindShieldComponent>(target), Is.False);
            Assert.That(objectives.GetProgress(goal, sireMind), Is.EqualTo(0.25f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EmbracingThrallsFreesBloodBondSlots()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var sire = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(sire);
            var choose = new VampireChooseClanMessage("Tremere") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) choose, broadcast: true);

            var minds = server.System<SharedMindSystem>();
            var targets = new EntityUid[10];
            var targetMinds = new EntityUid[targets.Length];
            for (var i = 0; i < targets.Length; i++)
            {
                targets[i] = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.5f, 0)));
                targetMinds[i] = minds.CreateMind(null, $"Donor {i}");
                minds.TransferTo(targetMinds[i], targets[i]);
            }

            void CompleteRite(EntityUid target, VampireRite rite, EntityUid caster)
            {
                var now = server.ResolveDependency<IGameTiming>().CurTime;
                var member = entities.GetComponent<VampireComponent>(caster);
                member.Blood = member.Profile.Capacity;
                member.LastFedTarget = target;
                member.BindingExpires = now + TimeSpan.FromSeconds(90);
                var ev = new VampireRiteDoAfterEvent { Rite = rite };
                ev.DoAfter = new FinishedDoAfter(0, new DoAfterArgs(entities, caster, TimeSpan.Zero, ev, caster, target: target), now);
                entities.EventBus.RaiseLocalEvent(caster, (object) ev, broadcast: true);
            }

            foreach (var target in targets.Take(6))
                CompleteRite(target, VampireRite.Bind, sire);
            Assert.That(vampire.BoundMinds, Has.Count.EqualTo(5));
            Assert.That(entities.HasComponent<VampireThrallComponent>(targets[5]), Is.False);

            var firstMind = entities.GetComponent<MindComponent>(targetMinds[0]);
            var thrallRole = entities.GetComponent<MindRoleComponent>(firstMind.MindRoleContainer.ContainedEntities.Single());
            Assert.That(thrallRole.RoleType?.Id, Is.EqualTo("TeamAntagonist"));

            CompleteRite(targets[0], VampireRite.Embrace, sire);
            var fledglingRole = entities.GetComponent<MindRoleComponent>(firstMind.MindRoleContainer.ContainedEntities.Single());
            Assert.That(fledglingRole.RoleType?.Id, Is.EqualTo("TeamAntagonist"));
            var fledgling = entities.GetComponent<VampireComponent>(targets[0]);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            var recovery = now + TimeSpan.FromSeconds(600);
            Assert.That(vampire.EmbraceRecoveryUntil, Is.EqualTo(recovery));
            Assert.That(fledgling.EmbraceRecoveryUntil, Is.EqualTo(recovery));
            var status = server.System<StatusEffectsSystem>();
            foreach (var member in new[] { sire, targets[0] })
            {
                Assert.That(status.TryGetTime(member, "StatusEffectVampireEmbraceRecovery", out var regen), Is.True);
                Assert.That(regen.EndEffectTime, Is.EqualTo(recovery));
            }

            CompleteRite(targets[5], VampireRite.Bind, sire);
            vampire.EmbraceRecoveryUntil = now;
            CompleteRite(targets[5], VampireRite.Embrace, sire);
            Assert.That(vampire.BoundMinds, Has.Count.EqualTo(6));
            Assert.That(vampire.EmbracedMinds, Is.EquivalentTo(new[] { targetMinds[0], targetMinds[5] }));
            Assert.That(entities.HasComponent<VampireThrallComponent>(targets[0]), Is.False);
            Assert.That(entities.HasComponent<VampireThrallComponent>(targets[5]), Is.False);

            Assert.That(fledgling.Learned.ContainsKey("VampireRiteBind"), Is.True);
            vampire.Insight = fledgling.Insight = 100;
            vampire.Learned.Add("VampireEruption", null);
            var primordial = new VampireLearnMessage("VampireMassHysteria") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) primordial, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireMassHysteria"), Is.False);

            foreach (var target in targets.Skip(6))
                CompleteRite(target, VampireRite.Bind, targets[0]);
            Assert.That(fledgling.BoundMinds, Has.Count.EqualTo(4));
            entities.EventBus.RaiseLocalEvent(sire, (object) primordial, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireMassHysteria"), Is.True);

            var otherFollower = entities.GetComponent<VampireComponent>(targets[5]);
            foreach (var target in new[] { 1, 2 })
            {
                entities.GetComponent<VampireThrallComponent>(targets[target]).Sire = targets[5];
                otherFollower.BoundMinds.Add(targetMinds[target]);
            }
            vampire.Insight = 100;
            var tithe = new VampireLearnMessage("VampireBloodTithe") { Actor = sire };
            entities.EventBus.RaiseLocalEvent(sire, (object) tithe, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireBloodTithe"), Is.False);

            entities.GetComponent<VampireThrallComponent>(targets[1]).Sire = sire;
            otherFollower.BoundMinds.Remove(targetMinds[1]);
            entities.EventBus.RaiseLocalEvent(sire, (object) tithe, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireBloodTithe"), Is.True);

            var ordinary = new VampireLearnMessage("VampireEruption") { Actor = targets[0] };
            entities.EventBus.RaiseLocalEvent(targets[0], (object) ordinary, broadcast: true);
            Assert.That(fledgling.Learned.ContainsKey("VampireEruption"), Is.True);
            var followerPrimordial = new VampireLearnMessage("VampireMassHysteria") { Actor = targets[0] };
            entities.EventBus.RaiseLocalEvent(targets[0], (object) followerPrimordial, broadcast: true);
            Assert.That(fledgling.Learned.ContainsKey("VampireMassHysteria"), Is.False);

            var outsider = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0, 0.6f)));
            var hysteria = new VampireSelfInvocationEvent
            {
                Performer = sire,
                Spell = new VampireInvocation { Effect = VampireEffect.MassHysteria, Range = 8, Seconds = 4, Magnitude = 30, Blood = 25 },
            };
            entities.EventBus.RaiseLocalEvent(sire, (object) hysteria, broadcast: true);
            Assert.That(hysteria.Handled, Is.True);
            Assert.That(status.TryGetStatusEffect(outsider, "StatusEffectParacusia", out _), Is.True);
            Assert.That(status.TryGetStatusEffect(targets[6], "StatusEffectParacusia", out _), Is.False);

            var learnEmbrace = new VampireLearnMessage("VampireRiteEmbrace") { Actor = targets[0] };
            entities.EventBus.RaiseLocalEvent(targets[0], (object) learnEmbrace, broadcast: true);
            Assert.That(fledgling.Learned.ContainsKey("VampireRiteEmbrace"), Is.True);
            var mobs = server.System<MobStateSystem>();
            var invalid = new VampireRiteActionEvent { Performer = sire, Target = outsider, Rite = VampireRite.Embrace };
            entities.EventBus.RaiseLocalEvent(sire, (object) invalid, broadcast: true);
            Assert.That(invalid.Handled, Is.False);
            Assert.That(mobs.IsAlive(sire), Is.True);

            var mindless = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0, -0.5f)));
            CompleteRite(mindless, VampireRite.Bind, sire);
            Assert.That(vampire.BoundBodies, Does.Contain(mindless));

            void AssertReleased(int target)
            {
                Assert.That(entities.HasComponent<VampireThrallComponent>(targets[target]), Is.False);
                Assert.That(entities.HasComponent<VampireThrallIconComponent>(targets[target]), Is.False);
                var mind = entities.GetComponent<MindComponent>(targetMinds[target]);
                Assert.That(mind.Objectives.Any(objective => entities.HasComponent<VampireLoyaltyObjectiveComponent>(objective)), Is.False);
                Assert.That(mind.MindRoleContainer.ContainedEntities.Any(role =>
                    entities.GetComponent<MetaDataComponent>(role).EntityPrototype?.ID == "MindRoleVampireThrall"), Is.False);
            }

            var premature = new VampireRiteActionEvent { Performer = sire, Target = targets[1], Rite = VampireRite.Embrace };
            entities.EventBus.RaiseLocalEvent(sire, (object) premature, broadcast: true);
            Assert.That(premature.Handled, Is.True);
            Assert.That(mobs.IsDead(sire), Is.True);
            Assert.That(mobs.IsAlive(targets[0]), Is.True);
            AssertReleased(1);
            Assert.That(entities.HasComponent<VampireThrallComponent>(mindless), Is.False);
            Assert.That(vampire.BoundBodies, Is.Empty);
            Assert.That(entities.HasComponent<VampireThrallComponent>(targets[2]), Is.True);
            Assert.That(entities.HasComponent<VampireThrallComponent>(targets[6]), Is.True);

            var fledglingAttempt = new VampireRiteActionEvent
                { Performer = targets[0], Target = targets[6], Rite = VampireRite.Embrace };
            entities.EventBus.RaiseLocalEvent(targets[0], (object) fledglingAttempt, broadcast: true);
            Assert.That(fledglingAttempt.Handled, Is.True);
            Assert.That(mobs.IsDead(targets[0]), Is.True);
            AssertReleased(6);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClanWarDrawsThreeVolunteersAndReservesTheirChoices()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var players = await server.AddDummySessions(4);
        ProtoId<AntagPrototype> preference = "Vampire";
        ProtoId<AntagMenuPrototype> menu = "Default";
        ProtoId<AntagCategoryPrototype> category = "Other";
        await pair.RunTicksSync(5);
        foreach (var player in players.Take(3))
            await pair.SetAntagPreference(preference, true, player.UserId);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.ProtoMan.Index(preference).SetPreference, Is.True);
            Assert.That(server.ProtoMan.Index(menu).Categories, Does.Contain(category));
            Assert.That(server.ProtoMan.Index(category).Antags, Does.Contain(preference));
            var maps = server.System<SharedMapSystem>();
            var tiles = server.ResolveDependency<ITileDefinitionManager>();
            var layout = new List<(Vector2i, Tile)>();
            for (var x = 1; x <= 8; x++)
            {
                var tile = x >= 5 ? "FloorTechMaint" : "Plating";
                layout.Add((new Vector2i(x, 0), new Tile(tiles[tile].TileId)));
            }
            maps.SetTiles(map.Grid, layout);

            var config = new StationConfig { StationPrototype = "TestStation", StationComponentOverrides = new() };
            var station = server.System<StationSystem>().InitializeNewStation(config, [map.Grid.Owner]);
            var minds = server.System<MindSystem>();
            for (var i = 0; i < players.Length; i++)
            {
                var position = maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, new Vector2i(i, 0));
                var body = entities.SpawnAtPosition("MobHuman", position);
                minds.ControlMob(players[i].UserId, body);
                Assert.That(entities.GetComponent<SatiationComponent>(body).Has(new("Hunger")), Is.True);
            }

            var ticker = server.System<GameTicker>();
            var antags = server.System<AntagSelectionSystem>();

            var cancelled = ticker.AddGameRule("VampireClanWar", station);
            var incomplete = entities.GetComponent<AntagSelectionComponent>(cancelled);
            var ipc = entities.SpawnAtPosition("MobIPC", map.GridCoords);
            Assert.That(antags.IsEntityValid(ipc, incomplete.Definitions[0]), Is.False);
            Assert.That(server.System<VampireRuleSystem>().CanAssignAdminVampire(ipc), Is.False);
            entities.DeleteEntity(ipc);
            antags.ChooseAntags((cancelled, incomplete), [players[0], players[1], players[3]]);
            antags.AssignPreSelectedSessions((cancelled, incomplete));
            Assert.That(entities.HasComponent<EndedGameRuleComponent>(cancelled), Is.True);
            Assert.That(incomplete.AssignedSessions, Is.Empty);

            var rule = ticker.AddGameRule("VampireClanWar", station);
            var selection = entities.GetComponent<AntagSelectionComponent>(rule);
            antags.ChooseAntags((rule, selection), players);
            antags.AssignPreSelectedSessions((rule, selection));

            var war = entities.GetComponent<VampireRuleComponent>(rule);
            Assert.That(selection.AssignedSessions, Is.EquivalentTo(players.Take(3)));
            Assert.That(entities.HasComponent<VampireComponent>(players[3].AttachedEntity), Is.False);
            Assert.That(war.Participants, Has.Count.EqualTo(3));
            var elders = war.Participants.ToArray();
            foreach (var elder in elders)
            {
                Assert.That(entities.GetComponent<VampireComponent>(elder).PowerMultiplier, Is.EqualTo(1f));
                var needs = entities.GetComponent<SatiationComponent>(elder);
                Assert.That(needs.Has(new("Hunger")), Is.False);
                Assert.That(needs.Has(new("Thirst")), Is.False);
            }
            Assert.That(elders.Select(member => entities.GetComponent<VampireComponent>(member).Coffin).Distinct().Count(),
                Is.EqualTo(3));

            var first = new VampireChooseClanMessage("Nosferatu") { Actor = elders[0] };
            entities.EventBus.RaiseLocalEvent(elders[0], (object) first, broadcast: true);
            var conflict = new VampireChooseClanMessage("Nosferatu") { Actor = elders[1] };
            entities.EventBus.RaiseLocalEvent(elders[1], (object) conflict, broadcast: true);
            Assert.That(entities.GetComponent<VampireComponent>(elders[1]).Profile, Is.Null);

            var second = new VampireChooseClanMessage("Brujah") { Actor = elders[1] };
            entities.EventBus.RaiseLocalEvent(elders[1], (object) second, broadcast: true);
            var third = new VampireChooseClanMessage("Tremere") { Actor = elders[2] };
            entities.EventBus.RaiseLocalEvent(elders[2], (object) third, broadcast: true);
            Assert.That(war.Elders, Has.Count.EqualTo(3));
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task AdminVerbAssignsVampireToTheSelectedCharacter(bool hasId)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitPost(() => server.CfgMan.SetCVar(CCVars.ConsoleLoginLocal, false));
        var sessions = await server.AddDummySessions(3);
        var admin = server.ResolveDependency<IAdminManager>();
        await server.WaitPost(() => admin.PromoteHost(sessions[0]));
        await PoolManager.WaitUntil(server, () => admin.GetAdminData(sessions[0]) != null, maxTicks: 180);

        await server.WaitAssertion(() =>
        {
            var minds = server.System<MindSystem>();
            var bodies = sessions.Select(session =>
            {
                var body = entities.SpawnAtPosition("MobHuman", map.GridCoords);
                minds.ControlMob(session.UserId, body);
                return body;
            }).ToArray();

            var adminBody = bodies[0];
            var target = bodies[1];
            var bystander = bodies[2];
            var originalName = entities.GetComponent<MetaDataComponent>(target).EntityName;
            var inventory = server.System<InventorySystem>();
            var oldId = EntityUid.Invalid;
            if (hasId)
            {
                oldId = entities.SpawnAtPosition("CaptainIDCard", map.GridCoords);
                Assert.That(inventory.TryEquip(target, oldId, "id", silent: true, force: true), Is.True);
            }

            var verbs = server.System<SharedVerbSystem>();
            var text = Loc.GetString("admin-verb-text-make-vampire");
            Assert.That(verbs.GetLocalVerbs(target, bystander, typeof(Verb)).Any(verb => verb.Text == text), Is.False);
            var action = verbs.GetLocalVerbs(target, adminBody, typeof(Verb)).Single(verb => verb.Text == text);
            verbs.ExecuteVerb(action, adminBody, target);

            Assert.That(sessions[1].AttachedEntity, Is.EqualTo(target));
            Assert.That(entities.GetComponent<MetaDataComponent>(target).EntityName, Is.EqualTo(originalName));
            Assert.That(inventory.TryGetSlotEntity(target, "id", out var equippedId), Is.True);
            if (hasId)
                Assert.That(equippedId, Is.EqualTo(oldId));
            else
                Assert.That(entities.GetComponent<MetaDataComponent>(equippedId.Value).EntityPrototype?.ID, Is.EqualTo("PassengerIDCard"));
            Assert.That(entities.HasComponent<VampireComponent>(adminBody), Is.False);
            Assert.That(entities.HasComponent<VampireComponent>(bystander), Is.False);
            var vampire = entities.GetComponent<VampireComponent>(target);
            Assert.That(vampire.MidroundElder, Is.True);
            Assert.That(vampire.Codex, Is.Not.Null);
            Assert.That(vampire.Coffin, Is.Not.Null);
            Assert.That(entities.GetComponent<VampireHavenComponent>(vampire.Coffin.Value).Master, Is.EqualTo(target));
            Assert.That(minds.TryGetMind(target, out _, out var mind), Is.True);
            Assert.That(mind.MindRoleContainer.ContainedEntities.Select(role =>
                entities.GetComponent<MetaDataComponent>(role).EntityPrototype?.ID), Does.Contain("MindRoleVampire"));
            Assert.That(mind.Objectives.Select(objective =>
                entities.GetComponent<MetaDataComponent>(objective).EntityPrototype?.ID), Does.Contain("VampireCoffinObjective"));
            Assert.That(verbs.GetLocalVerbs(target, adminBody, typeof(Verb)).Any(verb => verb.Text == text), Is.False);

            entities.EventBus.RaiseLocalEvent(target, (object) new VampireChooseClanMessage("Tremere")
            {
                Actor = target,
            }, broadcast: true);
            Assert.That(vampire.Profile, Is.Not.Null);
            Assert.That(vampire.Feed, Is.Not.Null);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VampireSpawnLocationsShareOneRaffle()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Dirty = true,
            DummyTicker = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var players = await server.AddDummySessions(2);
        var preferences = server.ResolveDependency<IServerPreferencesManager>();
        await server.WaitPost(() =>
        {
            foreach (var player in players)
                server.PlayerMan.JoinGame(player);
        });
        await PoolManager.WaitUntil(server, () => players.All(preferences.HavePreferencesLoaded), maxTicks: 120);
        foreach (var player in players)
            await pair.SetAntagPreference("Vampire", false, player.UserId);

        EntityUid rule = default;
        var locations = new Dictionary<ICommonSession, EntityCoordinates>();
        await server.WaitAssertion(() =>
        {
            server.ResolveDependency<IConfigurationManager>().SetCVar(CCVars.GhostQuickLottery, true);
            var maps = server.System<SharedMapSystem>();
            var tiles = server.ResolveDependency<ITileDefinitionManager>();
            var maintenance = new Tile(tiles["FloorTechMaint"].TileId);
            var plating = new Tile(tiles["Plating"].TileId);
            maps.SetTiles(map.Grid,
            [
                (Vector2i.Zero, plating),
                (new Vector2i(1, 0), plating),
                (new Vector2i(2, 0), maintenance),
                (new Vector2i(3, 0), plating),
                (new Vector2i(4, 0), maintenance),
                (new Vector2i(5, 0), plating),
                (new Vector2i(6, 0), maintenance),
                (new Vector2i(7, 0), plating),
                (new Vector2i(8, 0), maintenance),
                (new Vector2i(128, 128), plating),
            ]);
            var config = new StationConfig { StationPrototype = "TestStation", StationComponentOverrides = new() };
            var station = server.System<StationSystem>().InitializeNewStation(config, [map.Grid.Owner]);
            entities.EnsureComponent<StationEventEligibleComponent>(station);
            var ticker = server.System<GameTicker>();
            rule = ticker.AddGameRule("VampireSpawn", station);
            Assert.That(ticker.StartGameRule(rule), Is.True);

            var ghostRoles = server.System<GhostRoleSystem>();
            var points = entities.GetComponent<VampireRuleComponent>(rule).SpawnPoints;
            Assert.That(points.Keys, Is.EquivalentTo(new[] { 1, 2, 3 }));
            var options = points.ToDictionary(entry => entry.Key, entry => entities.GetComponent<GhostRoleComponent>(entry.Value).Identifier);
            for (var index = 0; index < players.Length; index++)
            {
                var player = players[index];
                var location = index + 2;
                server.PlayerMan.SetAttachedEntity(player, entities.SpawnAtPosition("MobObserver", map.GridCoords));
                locations.Add(player, entities.GetComponent<TransformComponent>(points[location]).Coordinates);
                ghostRoles.Request(player, options[location]);
            }

            ghostRoles.Request(players[0], options[1]);
            ghostRoles.Request(players[0], options[2]);
            ghostRoles.LeaveRaffle(players[0], options[1]);

            foreach (var player in players)
            {
                var entries = ghostRoles.GetGhostRolesInfo(player).Where(info => info.SpawnGroup == entities.GetNetEntity(rule)).ToArray();
                Assert.That(entries, Has.Length.EqualTo(3));
                Assert.That(entries.Select(info => info.RafflePlayerCount), Is.All.EqualTo(2u));
                Assert.That(entries.Select(info => info.RaffleEndTime).Distinct().Count(), Is.EqualTo(1));
                Assert.That(entries.Single(info => info.Kind == GhostRoleKind.RaffleJoined).SpawnLocation,
                    Is.EqualTo(player == players[0] ? 2 : 3));
            }
        });

        await pair.RunTicksSync(server.ResolveDependency<IGameTiming>().TickRate * 2);
        await server.WaitAssertion(() =>
        {
            var winner = players.Single(player => entities.HasComponent<VampireComponent>(player.AttachedEntity));
            var vampireRule = entities.GetComponent<VampireRuleComponent>(rule);
            Assert.That(vampireRule.SpawnPoints, Is.Empty);
            Assert.That(vampireRule.Coffin, Is.Not.Null);
            Assert.That(entities.GetComponent<TransformComponent>(vampireRule.Coffin.Value).Coordinates, Is.EqualTo(locations[winner]));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GhostClaimsCoffinInMaintenanceAndEmerges()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Dirty = true,
            DummyTicker = false,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.Sessions.Single();
        await pair.SetAntagPreference("Vampire", false, session.UserId);
        var preferences = server.ResolveDependency<IServerPreferencesManager>();
        await server.WaitPost(() =>
        {
            var profile = (HumanoidCharacterProfile) preferences.GetPreferences(session.UserId).SelectedCharacter;
            preferences.SetProfile(session.UserId, 0, profile.WithSpecies("IPC")).Wait();
        });
        var coffin = EntityUid.Invalid;
        var body = EntityUid.Invalid;
        var donor = EntityUid.Invalid;
        var donorMind = EntityUid.Invalid;
        var bloodBeforeRite = 0f;
        var slashBeforeRest = 0;
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;

        await server.WaitAssertion(() =>
        {
            var tiles = server.ResolveDependency<ITileDefinitionManager>();
            var maintenance = new Tile(tiles["FloorTechMaint"].TileId);
            var plating = new Tile(tiles["Plating"].TileId);
            var maps = server.System<SharedMapSystem>();
            var alternate = new Vector2i(2, 0);
            var blocked = new Vector2i(4, 0);
            var secondChoice = new Vector2i(6, 0);
            var thirdChoice = new Vector2i(8, 0);
            maps.SetTiles(map.Grid, [
                (Vector2i.Zero, maintenance),
                (new Vector2i(1, 0), plating),
                (alternate, maintenance),
                (new Vector2i(3, 0), plating),
                (blocked, maintenance),
                (new Vector2i(5, 0), plating),
                (secondChoice, maintenance),
                (new Vector2i(7, 0), plating),
                (thirdChoice, maintenance),
                (new Vector2i(128, 128), plating),
            ]);
            var primaryTile = maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, Vector2i.Zero);
            var alternateTile = maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, alternate);
            var secondTile = maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, secondChoice);
            var thirdTile = maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, thirdChoice);
            var table = entities.SpawnAtPosition("Table", alternateTile);
            var secondTable = entities.SpawnAtPosition("Table", secondTile);
            var thirdTable = entities.SpawnAtPosition("Table", thirdTile);
            entities.SpawnAtPosition("CrateGenericSteel", maps.GridTileToLocal(map.Grid.Owner, map.Grid.Comp, blocked));
            var config = new StationConfig { StationPrototype = "TestStation", StationComponentOverrides = new() };
            var station = server.System<StationSystem>().InitializeNewStation(config, [map.Grid.Owner]);
            entities.EnsureComponent<StationEventEligibleComponent>(station);
            var ticker = server.System<GameTicker>();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var randomEvents = server.System<EventManagerSystem>()
                .AvailableEvents(playerCountOverride: 100, currentTimeOverride: TimeSpan.FromHours(1));
            Assert.That(randomEvents.Keys.Any(prototype => prototype.ID == "VampireSpawn"), Is.False);

            var blocker = entities.SpawnAtPosition("Table", primaryTile);
            var cancelled = ticker.AddGameRule("VampireSpawn", station);
            Assert.That(ticker.StartGameRule(cancelled), Is.False);
            Assert.That(ticker.AllPreviousGameRules.Select(entry => entry.Item2), Does.Contain("VampireSpawn (Cancelled)"));
            entities.DeleteEntity(blocker);

            var rule = ticker.AddGameRule("VampireSpawn", station);
            var component = entities.GetComponent<VampireRuleComponent>(rule);
            Assert.That(component.SpawnPoints, Is.Empty);

            var primaryCrate = entities.SpawnAtPosition("CrateGenericSteel", primaryTile);
            entities.DeleteEntity(table);
            entities.DeleteEntity(secondTable);
            entities.DeleteEntity(thirdTable);
            var ghostRoles = server.System<GhostRoleSystem>();
            var rolesBefore = ghostRoles.GetGhostRoleCount();
            Assert.That(ticker.StartGameRule(rule), Is.True);
            Assert.That(ticker.IsGameRuleActive(rule), Is.True);

            Assert.That(component.Coffin, Is.Null);
            Assert.That(component.SpawnPoints, Has.Count.EqualTo(3));
            Assert.That(component.SpawnPoints.Values.Select(uid => entities.GetComponent<TransformComponent>(uid).Coordinates),
                Is.EquivalentTo(new[] { alternateTile, secondTile, thirdTile }));
            var markerIds = component.SpawnPoints.Values.Select(uid => entities.GetComponent<GhostRoleComponent>(uid).Identifier).ToArray();
            var locationOptions = ghostRoles.GetGhostRolesInfo(null).Where(info => info.SpawnGroup == entities.GetNetEntity(rule)).ToArray();
            Assert.That(locationOptions.Select(info => info.Identifier), Is.EquivalentTo(markerIds));
            Assert.That(locationOptions.Select(info => info.SpawnLocation), Is.EquivalentTo(new[] { 1, 2, 3 }));
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(rolesBefore + 1));
            var playerOptions = ghostRoles.GetGhostRolesInfo(session).Where(info => info.SpawnGroup == entities.GetNetEntity(rule)).ToArray();
            Assert.That(playerOptions.Select(info => info.Identifier), Is.EquivalentTo(markerIds));
            Assert.That(playerOptions.Select(info => info.Kind), Is.All.EqualTo(GhostRoleKind.RaffleReady));

            var observer = entities.SpawnAtPosition("MobObserver", map.GridCoords);
            if (session.AttachedEntity is { } initialCrewBody)
                server.System<MetaDataSystem>().SetEntityPaused(initialCrewBody, true);
            server.PlayerMan.SetAttachedEntity(session, observer);

            var unavailable = component.SpawnPoints.Values.Single(uid => entities.GetComponent<TransformComponent>(uid).Coordinates == secondTile);
            var staleId = entities.GetComponent<GhostRoleComponent>(unavailable).Identifier;
            entities.SpawnAtPosition("CrateGenericSteel", secondTile);
            entities.DeleteEntity(primaryCrate);
            Assert.That(ghostRoles.Takeover(session, staleId), Is.False);
            Assert.That(session.AttachedEntity, Is.EqualTo(observer));
            Assert.That(component.Coffin, Is.Null);
            Assert.That(component.SpawnPoints.Values.Select(uid => entities.GetComponent<TransformComponent>(uid).Coordinates),
                Is.EquivalentTo(new[] { alternateTile, primaryTile, thirdTile }));

            var selected = component.SpawnPoints.Values.Single(uid => entities.GetComponent<TransformComponent>(uid).Coordinates == alternateTile);
            var selectedId = entities.GetComponent<GhostRoleComponent>(selected).Identifier;
            var unchosen = component.SpawnPoints.Values.Where(uid => uid != selected)
                .Select(uid => entities.GetComponent<GhostRoleComponent>(uid).Identifier).ToArray();
            Assert.That(ghostRoles.Takeover(session, selectedId), Is.True);
            Assert.That(component.SpawnPoints, Is.Empty);
            Assert.That(ghostRoles.GetGhostRolesInfo(null).Select(info => info.Identifier).Intersect(unchosen), Is.Empty);
            coffin = component.Coffin.GetValueOrDefault();
            Assert.That(entities.HasComponent<EntityStorageComponent>(coffin), Is.True);
            Assert.That(entities.GetComponent<TransformComponent>(coffin).Coordinates, Is.EqualTo(alternateTile));
            body = session.AttachedEntity.GetValueOrDefault();

            Assert.That(server.System<InventorySystem>().TryGetSlotEntity(body, "id", out var equippedId), Is.True);
            var characterName = entities.GetComponent<MetaDataComponent>(body).EntityName;
            Assert.That(entities.GetComponent<MetaDataComponent>(equippedId.Value).EntityPrototype?.ID, Is.EqualTo("PassengerIDCard"));
            Assert.That(entities.GetComponent<IdCardComponent>(equippedId.Value).FullName, Is.EqualTo(characterName));
            Assert.That(entities.GetComponent<StationRecordKeyStorageComponent>(equippedId.Value).Key?.OriginStation, Is.EqualTo(station));
            var manifest = server.System<CrewManifestSystem>().GetCrewManifest(station).entries;
            Assert.That(manifest, Is.Not.Null);
            var entry = manifest.Entries.Single(item => item.Name == characterName);
            Assert.That(entry.JobPrototype, Is.EqualTo("Passenger"));
            Assert.That(server.System<InventorySystem>().TryGetSlotEntity(body, "ears", out var headset), Is.True);
            Assert.That(entities.GetComponent<MetaDataComponent>(headset.Value).EntityPrototype?.ID, Is.EqualTo("ClothingHeadsetGrey"));
            var inventory = server.System<InventorySystem>();
            Assert.That(inventory.TryGetSlotEntity(body, "jumpsuit", out var jumpsuit), Is.True);
            Assert.That(inventory.TryGetSlotEntity(body, "shoes", out var shoes), Is.True);
            var outfit = (entities.GetComponent<MetaDataComponent>(jumpsuit.Value).EntityPrototype?.ID,
                entities.GetComponent<MetaDataComponent>(shoes.Value).EntityPrototype?.ID);
            Assert.That(outfit, Is.AnyOf(
                ("ClothingUniformJumpsuitColorGrey", "ClothingShoesBootsCoolRed"),
                ("ClothingUniformJumpsuitColorBlack", "ClothingShoesBootsLaceup"),
                ("ClothingUniformJumpskirtVictorianBlack", "ClothingShoesBootsLaceup")));
            var assistantId = entities.SpawnAtPosition("PassengerIDCard", map.GridCoords);
            var access = server.System<SharedAccessSystem>();
            var expectedAccess = access.TryGetTags(assistantId).ToHashSet();
            expectedAccess.Add(new ProtoId<AccessLevelPrototype>("Maintenance"));
            Assert.That(access.TryGetTags(equippedId.Value), Is.EquivalentTo(expectedAccess));
            entities.DeleteEntity(assistantId);

            var vampire = entities.GetComponent<VampireComponent>(body);
            Assert.That(vampire.Coffin, Is.EqualTo(coffin));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(body).Species.Id, Is.EqualTo("Human"));
            Assert.That(vampire.Profile, Is.Null);
            Assert.That(entities.GetComponent<MetaDataComponent>(body).EntityName,
                Does.Match("^(Аларик|Кассиан|Люциан|Северин|Лилит|Серафина|Элеонора|Изольда) "));
            Assert.That(server.System<SharedEntityStorageSystem>().TryOpenStorage(body, coffin, silent: true), Is.False);
            Assert.That(entities.GetComponent<EntityStorageComponent>(coffin).OpenOnMove, Is.False);
            Assert.That(vampire.PowerMultiplier, Is.EqualTo(1.5f));
            Assert.That(vampire.Blood, Is.EqualTo(53));
            Assert.That(entities.GetComponent<PryingComponent>(body).SpeedModifier, Is.EqualTo(2f));
            var minds = server.System<SharedMindSystem>();
            Assert.That(minds.TryGetMind(body, out _, out var mind), Is.True);
            Assert.That(mind.Objectives.Select(uid => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID),
                Is.EquivalentTo(new[]
                {
                    "VampireStationTakeoverObjective", "VampireCommandTakeoverObjective",
                    "VampireMasqueradeObjective", "VampireCoffinObjective", "VampireSurviveObjective",
                }));
            Assert.That(entities.HasComponent<RespiratorImmunityComponent>(body), Is.True);
            Assert.That(vampire.Learned, Is.Empty);
            Assert.That(entities.GetComponent<VampireHavenComponent>(coffin).Master, Is.EqualTo(body));
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
            entities.GetComponent<EntityStorageComponent>(coffin).Air.Clear();
            Assert.That(entities.GetComponent<BarotraumaComponent>(body).HasImmunity, Is.True);
        });

        await pair.RunTicksSync(tickRate * 2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            Assert.That(entities.GetComponent<BarotraumaComponent>(body).TakingDamage, Is.False);
            var choose = new VampireChooseClanMessage("Nosferatu") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) choose, broadcast: true);
            Assert.That(vampire.Clan, Is.EqualTo(VampireClan.Nosferatu));
            Assert.That(vampire.BloodCapacity, Is.EqualTo(98));
            Assert.That(vampire.Feed.HasValue, Is.True);
            var appearance = entities.GetComponent<HumanoidAppearanceComponent>(body);
            Assert.That(appearance.CustomBaseLayers[HumanoidVisualLayers.Head].Id?.Id, Is.EqualTo("MobVampireNosferatuHead"));
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.Eyes));
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.Special));
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.HeadTop));
            server.System<SharedHumanoidAppearanceSystem>().SetLayersVisibility((body, appearance),
                [HumanoidVisualLayers.Hair], visible: true);
            server.System<RejuvenateSystem>().PerformRejuvenate(body);
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.Hair));
            var alerts = server.System<AlertsSystem>();
            Assert.That(alerts.TryGetAlertState(body, new AlertKey(VampireVitalsComponent.ReserveAlert, null), out _), Is.True);
            Assert.That(alerts.TryGetAlertState(body, new AlertKey(VampireVitalsComponent.StudyAlert, null), out _), Is.True);

            var learn = new VampireLearnMessage("VampireObfuscate") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) learn, broadcast: true);
            Assert.That(vampire.Learned, Has.Count.EqualTo(1));
            Assert.That(vampire.Learned.ContainsKey("VampireRiteBind"), Is.True);
            Assert.That(entities.GetComponent<VampireActionComponent>(
                vampire.Learned["VampireRiteBind"].GetValueOrDefault()).BloodCost, Is.EqualTo(6));
        });

        await pair.RunTicksSync(tickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<EntityStorageComponent>(coffin).Open, Is.True);
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
            Assert.That(entities.GetComponent<VampireAwakeningComponent>(body).Stage, Is.EqualTo(VampireAwakeningStage.Lid));
            var organ = entities.EntityQuery<AudioComponent>().Single(audio =>
                audio.FileName == "/Audio/_DeadSpace/Vampire/awakening_organ.ogg");
            Assert.That(organ.Global, Is.True);
            Assert.That(organ.IncludedEntities, Is.EquivalentTo(new[] { body }));
            Assert.That(server.System<SharedAppearanceSystem>().TryGetData(coffin, VampireHavenVisuals.AwakeningShadow, out bool shadow), Is.True);
            Assert.That(shadow, Is.True);
            Assert.That(server.System<ActionBlockerSystem>().CanMove(body), Is.False);
        });

        await pair.RunTicksSync(tickRate);
        await server.WaitAssertion(() =>
        {
            var awakening = entities.GetComponent<VampireAwakeningComponent>(body);
            Assert.That(awakening.Stage, Is.EqualTo(VampireAwakeningStage.Eyes));
            Assert.That(awakening.Eyes.HasValue, Is.True);
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
            Assert.That(entities.GetComponent<BarotraumaComponent>(body).HasImmunity, Is.True);
        });

        await pair.RunTicksSync(tickRate * 3 / 4);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireAwakeningComponent>(body).Stage, Is.EqualTo(VampireAwakeningStage.Fog));
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
        });

        await pair.RunTicksSync(tickRate / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireAwakeningComponent>(body).Stage, Is.EqualTo(VampireAwakeningStage.Bats));
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
        });

        await pair.RunTicksSync(tickRate * 2 + tickRate / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireAwakeningComponent>(body).Stage, Is.EqualTo(VampireAwakeningStage.Spoken));
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.Not.EqualTo(coffin));
            Assert.That(server.System<SharedAppearanceSystem>().TryGetData(coffin, VampireHavenVisuals.AwakeningShadow, out bool shadow), Is.True);
            Assert.That(shadow, Is.False);
            Assert.That(entities.GetComponent<BarotraumaComponent>(body).HasImmunity, Is.False);
            Assert.That(server.System<ActionBlockerSystem>().CanMove(body), Is.False);
        });

        await pair.RunTicksSync(tickRate * 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<VampireAwakeningComponent>(body), Is.False);
            Assert.That(server.System<ActionBlockerSystem>().CanMove(body), Is.True);
            var position = entities.GetComponent<TransformComponent>(body).Coordinates;
            var languages = server.System<LanguageSystem>();
            languages.AddKnowLanguage(body, "MothLanguage");
            var summon = new VampireWorldInvocationEvent
            {
                Performer = body,
                Target = position.Offset(new Vector2(0.65f, 0)),
                Spell = new VampireInvocation { Effect = VampireEffect.Familiar, Range = 5 },
            };
            entities.EventBus.RaiseLocalEvent(body, (object) summon, broadcast: true);
            Assert.That(summon.Handled, Is.True);
            var familiar = entities.GetComponent<VampireComponent>(body).Familiar.Value;
            Assert.That(languages.KnowsLanguage(familiar, "GeneralLanguage"), Is.True);
            Assert.That(languages.KnowsLanguage(familiar, "MothLanguage"), Is.True);
            Assert.That(entities.GetComponent<LanguageComponent>(familiar).CantSpeakLanguages.Contains("MothLanguage"), Is.True);
            Assert.That(entities.GetComponent<LanguageComponent>(body).CantSpeakLanguages.Contains("MothLanguage"), Is.False);
            var ghostRoles = server.System<GhostRoleSystem>();
            Assert.That(entities.HasComponent<HTNComponent>(familiar), Is.False);
            Assert.That(ghostRoles.GhostRoles.Any(role => role.Owner == familiar), Is.True);

            var pilot = new VampireFamiliarControlEvent { Performer = body };
            entities.EventBus.RaiseLocalEvent(body, (object) pilot, broadcast: true);
            Assert.That(pilot.Handled, Is.True);
            Assert.That(session.AttachedEntity, Is.EqualTo(familiar));
            Assert.That(ghostRoles.GhostRoles.Any(role => role.Owner == familiar), Is.False);

            var release = new VampireFamiliarControlEvent { Performer = familiar };
            entities.EventBus.RaiseLocalEvent(familiar, (object) release, broadcast: true);
            Assert.That(release.Handled, Is.True);
            Assert.That(session.AttachedEntity, Is.EqualTo(body));
            Assert.That(ghostRoles.GhostRoles.Any(role => role.Owner == familiar), Is.True);
            entities.DeleteEntity(familiar);

            donor = entities.SpawnAtPosition("MobHuman", position.Offset(new Vector2(0.4f, 0)));
            var minds = server.System<SharedMindSystem>();
            donorMind = minds.CreateMind(null, "Blood donor");
            minds.TransferTo(donorMind, donor);
            server.System<JobSystem>().MindAddJob(donorMind, "Clown");
            server.System<DamageableSystem>().TryChangeDamage(body,
                new DamageSpecifier { DamageDict = { ["Slash"] = 10 } }, ignoreResistances: true);
            var feed = new VampireFeedActionEvent { Performer = body, Target = donor };
            entities.EventBus.RaiseLocalEvent(body, (object) feed, broadcast: true);
            Assert.That(feed.Handled, Is.True);
        });

        var afterSecondSip = tickRate * 4 + tickRate / 4;
        await pair.RunTicksSync(afterSecondSip);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<VampireComponent>(body).HumanBloodDrunk.Int(), Is.EqualTo(27));
            Assert.That(entities.GetComponent<DamageableComponent>(body).Damage.DamageDict["Slash"].Int(), Is.LessThan(10));
            Assert.That(entities.GetComponent<VampireComponent>(body).Insight, Is.InRange(1, 27));
        });

        await pair.RunTicksSync(tickRate * 9 - afterSecondSip);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            var vitals = entities.GetComponent<VampireVitalsComponent>(body);
            Assert.That(vampire.Insight, Is.EqualTo(27));
            Assert.That(vampire.Honk, Is.True);
            Assert.That(vampire.HumanBloodDrunk.Int(), Is.EqualTo(54));
            var bloodstream = entities.GetComponent<BloodstreamComponent>(donor);
            Assert.That(server.System<SharedSolutionContainerSystem>().TryGetSolution(donor,
                bloodstream.BloodSolutionName, out _, out var blood), Is.True);
            Assert.That(blood.Volume, Is.LessThan(bloodstream.BloodReferenceSolution.Volume));
            Assert.That(vitals.Insight, Is.EqualTo(vampire.Insight));
            Assert.That(vitals.Blood, Is.EqualTo(vampire.Blood));
            Assert.That(vitals.Blood, Is.GreaterThan(35));

            var locked = new VampireLearnMessage("VampireShadowStep") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) locked, broadcast: true);
            Assert.That(vampire.Learned, Has.Count.EqualTo(1));

            var learn = new VampireLearnMessage("VampireObfuscate") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) learn, broadcast: true);
            entities.EventBus.RaiseLocalEvent(body, (object) learn, broadcast: true);
            Assert.That(vampire.Learned, Has.Count.EqualTo(2));
            Assert.That(entities.GetComponent<VampireActionComponent>(vampire.Learned["VampireObfuscate"].Value).BloodCost,
                Is.EqualTo(7.5f));
            Assert.That(vampire.Insight, Is.EqualTo(16));
            Assert.That(vitals.Insight, Is.EqualTo(16));
            var upgrade = new VampireLearnMessage("VampireObfuscateRank") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) upgrade, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireObfuscateRank"), Is.False);

            var feed = new VampireFeedActionEvent { Performer = body, Target = donor };
            entities.EventBus.RaiseLocalEvent(body, (object) feed, broadcast: true);
            Assert.That(feed.Handled, Is.True);
        });

        await pair.RunTicksSync(tickRate * 9);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            Assert.That(vampire.Insight, Is.EqualTo(30));
            var position = entities.GetComponent<TransformComponent>(body).Coordinates;
            var ipc = entities.SpawnAtPosition("MobIPC", position.Offset(new Vector2(-1, 0)));
            var borg = entities.SpawnAtPosition("BorgChassisGeneric", position.Offset(new Vector2(0, -1)));
            var hunt = new VampireSelfInvocationEvent
            {
                Performer = body,
                Spell = new VampireInvocation { Effect = VampireEffect.Hunt, Range = 14 },
            };
            entities.EventBus.RaiseLocalEvent(body, (object) hunt, broadcast: true);
            Assert.That(hunt.Handled, Is.True);
            var vision = entities.GetComponent<VampireHuntComponent>(body);
            Assert.That(vision.Range, Is.EqualTo(21f));
            Assert.That(vision.Expires - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(TimeSpan.FromSeconds(15)));
            var signatures = vision.Hearts;
            Assert.That(signatures.ContainsKey(entities.GetNetEntity(donor)), Is.True);
            Assert.That(signatures.ContainsKey(entities.GetNetEntity(ipc)), Is.False);
            Assert.That(signatures.ContainsKey(entities.GetNetEntity(borg)), Is.False);

            var originalAction = vampire.Learned["VampireObfuscate"];
            var upgrade = new VampireLearnMessage("VampireObfuscateRank") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) upgrade, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireObfuscateRank"), Is.True);
            Assert.That(vampire.Learned["VampireObfuscateRank"], Is.Null);
            Assert.That(vampire.Learned["VampireObfuscate"], Is.EqualTo(originalAction));

            var bind = new VampireRiteActionEvent { Performer = body, Target = donor, Rite = VampireRite.Bind };
            bloodBeforeRite = vampire.Blood;
            entities.EventBus.RaiseLocalEvent(body, (object) bind, broadcast: true);
            Assert.That(bind.Handled, Is.True);
        });

        await pair.RunTicksSync(tickRate * 7);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            var thrall = entities.GetComponent<VampireThrallComponent>(donor);
            Assert.That(thrall.Sire, Is.EqualTo(body));
            Assert.That(thrall.Mind, Is.EqualTo(donorMind));
            Assert.That(vampire.BoundMinds, Does.Contain(donorMind));
            var minds = server.System<SharedMindSystem>();
            Assert.That(minds.TryGetMind(body, out var mindId, out var mind), Is.True);
            var objectives = server.System<Content.Server.Objectives.ObjectivesSystem>();
            var stationGoal = mind.Objectives.Single(uid => entities.TryGetComponent<VampireTakeoverObjectiveComponent>(uid, out var goal) && !goal.Command);
            var commandGoal = mind.Objectives.Single(uid => entities.TryGetComponent<VampireTakeoverObjectiveComponent>(uid, out var goal) && goal.Command);
            Assert.That(objectives.GetProgress(stationGoal, (mindId, mind)), Is.EqualTo(0.25f));
            Assert.That(objectives.GetProgress(commandGoal, (mindId, mind)), Is.Zero);
            entities.EnsureComponent<Content.Server.Revolutionary.Components.CommandStaffComponent>(donor);
            Assert.That(objectives.GetProgress(stationGoal, (mindId, mind)), Is.Zero);
            Assert.That(objectives.GetProgress(commandGoal, (mindId, mind)), Is.EqualTo(0.25f));
            Assert.That(vampire.Blood, Is.EqualTo(bloodBeforeRite - 6));
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            var embrace = new VampireRiteDoAfterEvent { Rite = VampireRite.Embrace };
            embrace.DoAfter = new FinishedDoAfter(0,
                new DoAfterArgs(entities, body, TimeSpan.Zero, embrace, body, target: donor), now);
            entities.EventBus.RaiseLocalEvent(body, (object) embrace, broadcast: true);
            Assert.That(embrace.Handled, Is.True);
            Assert.That(entities.HasComponent<VampireThrallComponent>(donor), Is.False);
            Assert.That(entities.GetComponent<VampireComponent>(donor).Fledgling, Is.True);
            Assert.That(objectives.GetProgress(commandGoal, (mindId, mind)), Is.EqualTo(0.25f));
            server.System<MobStateSystem>().ChangeMobState(donor, Content.Shared.Mobs.MobState.Dead);
            Assert.That(objectives.GetProgress(commandGoal, (mindId, mind)), Is.Zero);
        });

        await pair.RunTicksSync(tickRate * 9);
        EntityUid pack = default;
        var packCount = 0;
        var reserveBeforePack = 0f;
        var insightBeforePack = 0;
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<VampireHuntComponent>(body), Is.False);
            var vampire = entities.GetComponent<VampireComponent>(body);
            var position = entities.GetComponent<TransformComponent>(body).Coordinates;
            pack = entities.SpawnAtPosition("Bloodpack", position.Offset(new Vector2(0.4f, 0)));
            var stacks = server.System<SharedStackSystem>();
            packCount = stacks.GetCount(pack);
            reserveBeforePack = vampire.Blood;
            insightBeforePack = vampire.Insight;
            var feed = new VampireFeedActionEvent { Performer = body, Target = pack };
            entities.EventBus.RaiseLocalEvent(body, (object) feed, broadcast: true);
            Assert.That(feed.Handled, Is.True);
            Assert.That(stacks.GetCount(pack), Is.EqualTo(packCount));
            Assert.That(vampire.Blood, Is.EqualTo(reserveBeforePack));
        });

        await pair.RunTicksSync(tickRate + 2);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            var position = entities.GetComponent<TransformComponent>(body).Coordinates;
            Assert.That(server.System<SharedStackSystem>().GetCount(pack), Is.EqualTo(packCount - 1));
            Assert.That(vampire.Blood, Is.EqualTo(Math.Min(reserveBeforePack + 4, vampire.BloodCapacity)));
            Assert.That(vampire.Insight, Is.EqualTo(insightBeforePack));
            entities.DeleteEntity(pack);

            var gazeTarget = entities.SpawnAtPosition("MobHuman", position.Offset(new Vector2(1f, 0)));
            var glasses = entities.SpawnAtPosition("ClothingEyesGlassesSecurity", position);
            var inventory = server.System<InventorySystem>();
            Assert.That(inventory.TryEquip(gazeTarget, glasses, "eyes", force: true), Is.True);
            var gaze = new VampireTargetInvocationEvent
            {
                Performer = body,
                Target = gazeTarget,
                Spell = new VampireInvocation { Effect = VampireEffect.Mesmerize, Range = 4, Seconds = 5 },
            };
            entities.EnsureComponent<MindShieldComponent>(gazeTarget);
            entities.EventBus.RaiseLocalEvent(body, (object) gaze, broadcast: true);
            Assert.That(gaze.Handled, Is.False);
            entities.RemoveComponent<MindShieldComponent>(gazeTarget);
            entities.EventBus.RaiseLocalEvent(body, (object) gaze, broadcast: true);
            Assert.That(gaze.Handled, Is.True);

            entities.DeleteEntity(donor);
            var coffinStorage = server.System<SharedEntityStorageSystem>();
            var transform = server.System<SharedTransformSystem>();
            var originalPosition = entities.GetComponent<TransformComponent>(body).Coordinates;
            transform.SetCoordinates(body, originalPosition.Offset(new Vector2(1.05f, 0)));
            coffinStorage.CloseStorage(coffin);
            var disguise = new VampireSelfInvocationEvent
            {
                Performer = body,
                Spell = new VampireInvocation { Effect = VampireEffect.Camouflage, Blood = 5 },
            };
            var corpse = entities.SpawnAtPosition("MobHuman", originalPosition.Offset(new Vector2(3f, 0)));
            server.System<MobStateSystem>().ChangeMobState(corpse, Content.Shared.Mobs.MobState.Dead);
            Assert.That(coffinStorage.Insert(corpse, coffin), Is.True);
            var reserve = vampire.Blood;
            entities.EventBus.RaiseLocalEvent(body, (object) disguise, broadcast: true);
            Assert.That(disguise.Handled, Is.False);
            Assert.That(vampire.Blood, Is.EqualTo(reserve));
            Assert.That(coffinStorage.Remove(corpse, coffin), Is.True);

            entities.EventBus.RaiseLocalEvent(body, (object) disguise, broadcast: true);
            Assert.That(disguise.Handled, Is.True);
            Assert.That(coffinStorage.Insert(corpse, coffin), Is.True);
            Assert.That(entities.GetComponent<VampireHavenComponent>(coffin).Disguised, Is.False);
            Assert.That(entities.GetComponent<MetaDataComponent>(coffin).VisibilityMask, Is.EqualTo((ushort) VisibilityFlags.Normal));

            entities.DeleteEntity(corpse);
            disguise.Handled = false;
            entities.EventBus.RaiseLocalEvent(body, (object) disguise, broadcast: true);
            Assert.That(disguise.Handled, Is.True);
            Assert.That(entities.GetComponent<VampireHavenComponent>(coffin).Disguised, Is.True);
            Assert.That(entities.GetComponent<MetaDataComponent>(coffin).VisibilityMask,
                Does.Not.EqualTo((ushort) VisibilityFlags.Normal));
            coffinStorage.ToggleOpen(body, coffin);
            Assert.That(coffinStorage.IsOpen(coffin), Is.True);
            Assert.That(entities.GetComponent<VampireHavenComponent>(coffin).Disguised, Is.False);
            Assert.That(entities.GetComponent<MetaDataComponent>(coffin).VisibilityMask, Is.EqualTo((ushort) VisibilityFlags.Normal));
            coffinStorage.ToggleOpen(body, coffin);
            Assert.That(coffinStorage.IsOpen(coffin), Is.False);
            coffinStorage.ToggleOpen(body, coffin);
            Assert.That(coffinStorage.IsOpen(coffin), Is.True);
            transform.SetCoordinates(body, originalPosition);

            server.System<DamageableSystem>().TryChangeDamage(body,
                new DamageSpecifier { DamageDict = { ["Slash"] = 10 } }, ignoreResistances: true);
            slashBeforeRest = entities.GetComponent<DamageableComponent>(body).Damage.DamageDict["Slash"].Int();
            var verbs = new GetVerbsEvent<Verb>(body, coffin, null, null, true, true, true, []);
            entities.EventBus.RaiseLocalEvent(coffin, verbs);
            verbs.Verbs.Single(verb => verb.Text == Loc.GetString("vampire-haven-rest")).Act();
            var storage = entities.GetComponent<EntityStorageComponent>(coffin);
            storage.Air.Clear();
            Assert.That(entities.HasComponent<SleepingComponent>(body), Is.True);
        });

        await pair.RunTicksSync(tickRate * 3);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            Assert.That(entities.HasComponent<SleepingComponent>(body), Is.True);
            Assert.That(vampire.RestEnds, Is.Not.Null);
            Assert.That(entities.GetComponent<TransformComponent>(body).ParentUid, Is.EqualTo(coffin));
            Assert.That(entities.GetComponent<BarotraumaComponent>(body).TakingDamage, Is.False);
            Assert.That(entities.GetComponent<DamageableComponent>(body).Damage.DamageDict["Slash"].Int(),
                Is.LessThan(slashBeforeRest), $"Next recovery pulse: {vampire.RestPulse}, now: {server.ResolveDependency<IGameTiming>().CurTime}");
            var damage = server.System<DamageableSystem>();
            var bodyDamage = entities.GetComponent<DamageableComponent>(body);
            var before = bodyDamage.TotalDamage;
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            server.System<ReactiveSystem>().DoEntityReaction(body, new Solution("Holywater", 5), ReactionMethod.Touch);
            Assert.That(bodyDamage.TotalDamage, Is.EqualTo(before));
            Assert.That(vampire.HolyWaterUntil - now, Is.EqualTo(TimeSpan.FromSeconds(40)));
            Assert.That(vampire.HolyBlurUntil - now, Is.EqualTo(TimeSpan.FromSeconds(2)));
            Assert.That(server.System<StatusEffectsSystem>().TryGetStatusEffect(body, "VampireHolyWaterSlowStatus", out _), Is.True);
            Assert.That(damage.TryChangeDamage(body, new DamageSpecifier { DamageDict = { ["Holy"] = 2 } }), Is.True);
            Assert.That(bodyDamage.Damage.DamageDict["Holy"].Float(), Is.GreaterThan(0));

            var coffinDamage = entities.GetComponent<DamageableComponent>(coffin);
            damage.TryChangeDamage(coffin, new DamageSpecifier { DamageDict = { ["Blunt"] = 300 } });
            damage.TryChangeDamage(coffin, new DamageSpecifier { DamageDict = { ["Heat"] = 300 } });
            Assert.That(coffinDamage.TotalDamage.Int(), Is.Zero);
            damage.TryChangeDamage(coffin, new DamageSpecifier { DamageDict = { ["Holy"] = 80 } });
            Assert.That(coffinDamage.TotalDamage.Int(), Is.EqualTo(80));

            server.System<SharedEntityStorageSystem>().OpenStorage(coffin);
            vampire.Blood = 0;
            var bloodPack = entities.SpawnAtPosition("Bloodpack", entities.GetComponent<TransformComponent>(body).Coordinates);
            var blocked = new VampireFeedActionEvent { Performer = body, Target = bloodPack };
            entities.EventBus.RaiseLocalEvent(body, (object) blocked, broadcast: true);
            Assert.That(blocked.Handled, Is.False);
        });

        await pair.RunTicksSync(tickRate * 3);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            var applied = entities.GetComponent<DamageableComponent>(body).Damage.DamageDict;
            Assert.That(vampire.HolyBlurUntil, Is.Null);
            Assert.That(applied["Holy"].Float(), Is.LessThan(2));
            Assert.That(applied["Bloodloss"].Float(), Is.GreaterThanOrEqualTo(1));
            Assert.That(server.System<StatusEffectsSystem>().TryGetStatusEffect(body, "VampireStarvationStatus", out _), Is.True);

            server.System<DamageableSystem>().TryChangeDamage(coffin,
                new DamageSpecifier { DamageDict = { ["Holy"] = 220 } });
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            var vampire = entities.GetComponent<VampireComponent>(body);
            Assert.That(vampire.Coffin, Is.Null);
            var minds = server.System<SharedMindSystem>();
            Assert.That(minds.TryGetMind(body, out var mindId, out var mind), Is.True);
            var goal = mind.Objectives.Single(uid => entities.HasComponent<VampireCoffinObjectiveComponent>(uid));
            var objectives = server.System<Content.Server.Objectives.ObjectivesSystem>();
            Assert.That(objectives.GetInfo(goal, mindId, mind)?.Progress, Is.Zero);

            vampire.Insight = 100;
            var learn = new VampireLearnMessage("VampireCamouflage") { Actor = body };
            entities.EventBus.RaiseLocalEvent(body, (object) learn, broadcast: true);
            Assert.That(vampire.Learned.ContainsKey("VampireCamouflage"), Is.False);
        });

        await pair.CleanReturnAsync();
    }
}
