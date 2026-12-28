// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Numerics;
using Content.Client.DeadSpace.Body.Neurology;
using Content.Client.DeadSpace.Psychiatry;
using Content.Client.Weapons.Melee;
using Content.Client.Weapons.Ranged.Systems;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Atmos.Components;
using Content.Server.DeadSpace.Psychiatry;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Doors.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class PursuitTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task PursuerBelongsToOneIllnessAndRepeatsAtRandomIntervals()
    {
        await Client.WaitAssertion(() =>
        {
            var timing = Client.ResolveDependency<IGameTiming>();
            var random = Client.ResolveDependency<IRobustRandom>();
            var prototypes = Client.ResolveDependency<IPrototypeManager>();
            var transform = CEntMan.System<SharedTransformSystem>();
            var now = (float) timing.CurTime.TotalSeconds;
            var illness = new SchizophreniaComponent { Stage = SchizophreniaStage.Simple };
            var roster = new HashSet<string>();
            var intervals = new HashSet<int>();
            for (var seed = 1; seed <= 12; seed++)
            {
                illness.Seed = seed;
                var seen = new HashSet<string>();
                foreach (var stage in new[] { SchizophreniaStage.Simple, SchizophreniaStage.Acute })
                {
                    illness.Stage = stage;
                    var overlay = new PsychiatryScareOverlay(CEntMan, transform, timing, random, prototypes)
                    {
                        AllowPursuit = true,
                    };
                    var elapsed = 0;
                    var previous = 0;
                    var attacks = 0;
                    overlay.Pursue = (subject, attacker) =>
                    {
                        Assert.That(subject, Is.EqualTo(CPlayer));
                        Assert.That(attacker.AttackRange, Is.Positive);
                        seen.Add(attacker.ID);
                        if (attacks == 0)
                            Assert.That(elapsed, Is.InRange(30, 120));
                        else
                        {
                            Assert.That(elapsed - previous, Is.InRange(60, 240));
                            intervals.Add(elapsed - previous);
                        }
                        previous = elapsed;
                        attacks++;
                        return true;
                    };
                    for (; elapsed <= 1200; elapsed++)
                    {
                        overlay.Configure(CPlayer, illness);
                        overlay.Schedule(CPlayer, now + elapsed);
                    }
                    overlay.Dispose();
                    Assert.That(attacks, Is.GreaterThanOrEqualTo(5));
                }
                Assert.That(seen, Has.Count.EqualTo(1));
                roster.UnionWith(seen);
            }
            Assert.That(roster, Is.EquivalentTo(new[]
            {
                "PsychiatryScareNuclearOperative", "PsychiatryScareSpaceNinja", "PsychiatryScareChangeling",
            }));
            Assert.That(intervals.Count, Is.GreaterThan(2));
        });
    }

    [Test]
    public void ProcessorFaultsAffectTheWholeImage()
    {
        var loss = new NeurologicalComponent { Processor = true };
        Assert.That(ProcessorVisionOverlay.Severity(loss, false), Is.Zero);
        for (byte severity = 1; severity <= 3; severity++)
        {
            var left = (int) BrainFunction.Vision;
            var right = left + BrainMap.Half;
            loss.Loss[left] = severity;
            Assert.That(ProcessorVisionOverlay.Severity(loss, false), Is.EqualTo(severity));
            loss.Loss[left] = 0;
            loss.Loss[right] = severity;
            Assert.That(ProcessorVisionOverlay.Severity(loss, false), Is.EqualTo(severity));
            loss.Loss[right] = 0;
        }
        loss.Processor = false;
        Assert.That(ProcessorVisionOverlay.Severity(loss, true), Is.Zero);
    }

    [TestCase("PsychiatryScareSpaceNinja", false)]
    [TestCase("PsychiatryScareChangeling", false)]
    [TestCase("PsychiatryScareNuclearOperative", false)]
    [TestCase("PsychiatryScareSpaceNinja", true)]
    [TestCase("PsychiatryScareNuclearOperative", false, true)]
    [TestCase("PsychiatryScareSpaceNinja", false, false, true)]
    public async Task PrivateAttackLeavesDoorAndBodyUntouched(string prototype, bool defend, bool disconnect = false, bool emptyGun = false)
    {
        await AddAtmosphere();
        if (emptyGun)
            await PlaceInHands("WeaponPistolFlintlockEmpty");
        EntityUid door = default;
        await Server.WaitAssertion(() =>
        {
            SEntMan.RemoveComponent<BarotraumaComponent>(SPlayer);
            var prior = new DamageSpecifier();
            prior.DamageDict["Blunt"] = 5;
            SEntMan.System<DamageableSystem>().TryChangeDamage(SPlayer, prior);
            var tile = new Tile(TileMan[Plating].TileId);
            var origin = SEntMan.GetCoordinates(PlayerCoords);
            for (var i = 1; i < 8; i++)
                MapSystem.SetTile(MapData.Grid, origin.Offset(new Vector2(i, 0)), tile);
            door = SEntMan.SpawnAtPosition("Airlock", origin.Offset(new Vector2(3, 0)));
            SCombatMode.SetInCombatMode(SPlayer, true);
            SEntMan.System<PsychiatrySystem>().ApplyNew(SPlayer, SchizophreniaStage.Acute, true, "test");
        });
        await RunSeconds(0.6f);
        var clientDoor = ToClient(door);
        var body = SEntMan.GetComponent<DamageableComponent>(SPlayer);
        var damageBefore = body.TotalDamage;
        var bruteBefore = body.DamagePerGroup["Brute"];
        Assert.That(bruteBefore.Float(), Is.GreaterThan(0f));
        await Client.WaitAssertion(() =>
        {
            var psych = CEntMan.System<PsychiatryClientSystem>();
            var illness = CEntMan.GetComponent<SchizophreniaComponent>(CPlayer);
            var scare = Client.ResolveDependency<IPrototypeManager>().Index<PsychiatryScarePrototype>(prototype);
            var sprite = CEntMan.GetComponent<SpriteComponent>(CPlayer);
            var rotation = sprite.Rotation;
            var transform = CEntMan.System<SharedTransformSystem>();
            var where = transform.GetMapCoordinates(CPlayer);
            var doorway = transform.GetMapCoordinates(clientDoor).Position;
            illness.Stage = SchizophreniaStage.Latent;
            Assert.That(psych.StartPursuit(CPlayer, scare), Is.False);
            illness.Stage = SchizophreniaStage.Simple;
            Assert.That(illness.VisualEpisode, Is.False);
            Assert.That(psych.CanPursue(CPlayer, illness), Is.True);
            illness.Relieved = true;
            Assert.That(psych.StartPursuit(CPlayer, scare), Is.False);
            illness.Relieved = false;
            if (!defend)
                illness.Stage = SchizophreniaStage.Acute;
            Assert.That(psych.StartPursuit(CPlayer, scare), Is.True);
            Assert.That(psych.StartPursuit(CPlayer, scare), Is.False);
            var opened = false;
            var crossed = false;
            var struck = false;
            var attempted = false;
            var withdrew = false;
            var farthest = 0f;
            for (var i = 0; i < 420 && psych.AttackerPosition != null; i++)
            {
                psych.UpdatePursuit(CPlayer, illness, 1f / 30f);
                opened |= psych.DoorIllusion;
                Assert.That(CEntMan.GetComponent<DoorComponent>(clientDoor).State, Is.EqualTo(DoorState.Closed));
                if (psych.AttackerPosition is not { } attacker)
                    continue;
                var distance = Vector2.Distance(attacker, where.Position);
                if (psych.ApparentInjury > 0f && !psych.ApparentCritical)
                    Assert.That(Vector2.Distance(attacker, doorway), Is.GreaterThanOrEqualTo(1f));
                if (psych.ApparentCritical)
                {
                    withdrew = true;
                    farthest = Math.Max(farthest, distance);
                }
                if (distance < 3f)
                    crossed = true;
                if (emptyGun && !attempted && distance < 1.15f)
                {
                    var guns = CEntMan.System<GunSystem>();
                    Assert.That(guns.TryGetGun(CPlayer, out var gun), Is.True);
                    Assert.That(guns.GetAmmoCount(gun.Owner), Is.Zero);
                    var key = gun.Comp.UseKey ? EngineKeyFunctions.Use : EngineKeyFunctions.UseSecondary;
                    Assert.That(psych.TryStrikePursuer(new MapCoordinates(attacker, where.MapId), key), Is.False);
                    Assert.That(psych.AttackerPosition, Is.Not.Null);
                    attempted = true;
                }
                if (disconnect && psych.ApparentInjury > 0f)
                    break;
                if (defend && distance < 1.15f)
                {
                    var aim = new MapCoordinates(attacker, where.MapId);
                    Assert.That(CEntMan.System<MeleeWeaponSystem>().TryGetWeapon(CPlayer, out _, out var melee), Is.True);
                    var ready = melee.NextAttack;
                    melee.NextAttack = TimeSpan.MaxValue;
                    Assert.That(psych.TryStrikePursuer(aim, EngineKeyFunctions.Use), Is.False);
                    Assert.That(psych.AttackerPosition, Is.Not.Null);
                    melee.NextAttack = ready;
                    struck = psych.TryStrikePursuer(aim, EngineKeyFunctions.Use);
                }
            }
            Assert.That(attempted, Is.EqualTo(emptyGun));
            Assert.That(opened, Is.True);
            Assert.That(crossed, Is.True);
            if (disconnect)
            {
                Assert.That(psych.ApparentInjury, Is.GreaterThan(0f));
                Assert.That(psych.AttackerPosition, Is.Not.Null);
                return;
            }
            Assert.That(struck, Is.EqualTo(defend));
            Assert.That(psych.AttackerPosition, Is.Null);
            Assert.That(psych.ApparentCritical, Is.EqualTo(!defend));
            Assert.That(withdrew, Is.EqualTo(!defend));
            if (!defend)
                Assert.That(farthest, Is.GreaterThan(1.2f));
            Assert.That(CEntMan.GetComponent<MobStateComponent>(CPlayer).CurrentState, Is.EqualTo(MobState.Alive));
            var health = new AlertKey("HumanHealth", "Health");
            var alerts = new Dictionary<AlertKey, AlertState> { [health] = new() { Type = "HumanHealth", Severity = 1 } };
            var display = psych.LocalAlerts(alerts);
            Assert.That(display[health].Type.ToString(), Is.EqualTo(defend ? "HumanHealth" : "HumanCrit"));
            Assert.That(alerts[health].Type.ToString(), Is.EqualTo("HumanHealth"));
            if (!defend)
                Assert.That(sprite.Rotation, Is.Not.EqualTo(rotation));
            psych.UpdatePursuit(CPlayer, illness, 3.1f);
            if (!defend)
            {
                Assert.That(psych.ApparentCritical, Is.True);
                Assert.That(sprite.Rotation, Is.Not.EqualTo(rotation));
            }
            psych.UpdatePursuit(CPlayer, illness, 3.1f);
            Assert.That(sprite.Rotation, Is.EqualTo(rotation));
            Assert.That(psych.ApparentInjury, Is.Zero);
            Assert.That(psych.LocalAlerts(alerts), Is.SameAs(alerts));
            Assert.That(psych.LocalAlerts(alerts)[health].Severity, Is.EqualTo(1));
        });
        Assert.That(SEntMan.GetComponent<DamageableComponent>(SPlayer).TotalDamage, Is.EqualTo(damageBefore));
        if (disconnect)
        {
            var net = Client.ResolveDependency<IClientNetManager>();
            await Client.WaitPost(() => net.ClientDisconnect("Disconnect during local fire"));
            await Pair.RunTicksSync(20);
            Assert.That(net.IsConnected, Is.False);
            return;
        }
        await RunTicks(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<MobStateComponent>(SPlayer).CurrentState, Is.EqualTo(MobState.Alive));
            var damage = SEntMan.GetComponent<DamageableComponent>(SPlayer);
            Assert.That(damage.DamagePerGroup["Brute"], Is.EqualTo(bruteBefore));
            Assert.That(SEntMan.GetComponent<DoorComponent>(door).State, Is.EqualTo(DoorState.Closed));
        });
    }
}
