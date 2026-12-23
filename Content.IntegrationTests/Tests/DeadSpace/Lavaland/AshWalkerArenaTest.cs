using System;
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.Lavaland;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Lavaland.Bosses;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Melee;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Lavaland;

[TestFixture]
public sealed class AshWalkerArenaTest : InteractionTest
{
    private static readonly ProtoId<LavalandBossArenaPrototype> WendigoArena = "LavalandWendigoArena";

    protected override string PlayerPrototype => "MobAshWalker";

    [TestCase("MobLavalandHierophant", "HierophantTrophy")]
    [TestCase("MobLavalandAshDrake", "AshDrakeTrophy")]
    [TestCase("MobLavalandBubblegum", "BubblegumTrophy")]
    [TestCase("MobLavalandColossus", "ColossusTrophy")]
    // The wendigo drops one of its unique items: the skull or the blood.
    [TestCase("MobLavalandWendigo", "LavalandWendigoSkull|LavalandWendigoBlood")]
    public async Task HunterCanDamageArenaBossAndDeathAwardsOneTrophy(string bossPrototype, string trophyPrototype)
    {
        await AddGravity();
        await Server.WaitPost(() =>
        {
            var tile = new Tile(TileMan["Plating"].TileId);
            for (var x = -4; x <= 4; x++)
            for (var y = -4; y <= 4; y++)
                MapSystem.SetTile(MapData.Grid, MapData.Grid.Comp, new Vector2i(x, y), tile);
            Transform.SetCoordinates(SPlayer, new EntityCoordinates(MapData.Grid, 0.5f, 0.5f));
            TargetCoords = SEntMan.GetNetCoordinates(new EntityCoordinates(MapData.Grid, 1.5f, 0.5f));
        });
        await SpawnTarget(bossPrototype);
        var weapon = await PlaceInHands("DaggerBloodAshWalker");
        await RunTicks(60);
        await Server.WaitAssertion(() =>
        {
            var boss = STarget!.Value;
            var bossComp = SEntMan.GetComponent<LavalandBossComponent>(boss);
            var arena = SEntMan.AddComponent<LavalandBossArenaComponent>(MapData.Grid);
            arena.Grid = MapData.Grid;
            arena.Map = MapData.MapUid;
            arena.Boss = boss;
            arena.MaxHealth = bossComp.MaxHealth;
            arena.ScaledMaxHealth = bossComp.MaxHealth;
            arena.FightStartDistance = 0.01f;
            bossComp.Arena = MapData.Grid;

            var arenas = Server.System<LavalandBossArenaSystem>();
            Assert.That(arenas.IsCountedParticipant(SPlayer, arena), Is.True);
            var damage = Server.System<DamageableSystem>();
            var hit = new DamageSpecifier { DamageDict = { ["Blunt"] = 10 } };
            Assert.That(damage.TryChangeDamage(boss, hit, out _), Is.False);
            var before = SEntMan.GetComponent<DamageableComponent>(boss).TotalDamage;
            var weaponUid = ToServer(weapon);
            SCombatMode.SetInCombatMode(SPlayer, true);
            Assert.That(Server.System<SharedMeleeWeaponSystem>().AttemptLightAttack(SPlayer, weaponUid,
                SEntMan.GetComponent<MeleeWeaponComponent>(weaponUid), boss), Is.True);
            Assert.That(SEntMan.GetComponent<DamageableComponent>(boss).TotalDamage, Is.GreaterThan(before));
            Assert.That(arena.FightStarted, Is.True);

            Server.System<MobStateSystem>().ChangeMobState(boss, MobState.Dead);
            var duplicateDeath = new MobStateChangedEvent(boss, SEntMan.GetComponent<MobStateComponent>(boss),
                MobState.Alive, MobState.Dead);
            SEntMan.EventBus.RaiseLocalEvent(boss, duplicateDeath);
            Assert.That(bossComp.DeathRewardsSpawned, Is.True);
            Assert.That(arena.Ended, Is.True);
            var trophies = trophyPrototype.Split('|');
            Assert.That(SEntMan.EntityQuery<MetaDataComponent>().Count(meta => meta.EntityPrototype?.ID is { } id && trophies.Contains(id)), Is.EqualTo(1));
        });
        var deadBoss = STarget!.Value;
        await RunTicks(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.Deleted(deadBoss), Is.True));
    }
    /// <summary>The whole way of the wendigo: the snow sweeps in, it comes out of it and goes through its attacks.</summary>
    [Test]
    public async Task WendigoComesOutOfTheSnowAndFights()
    {
        await AddGravity();
        await Server.WaitPost(() =>
        {
            var tile = new Tile(TileMan["Plating"].TileId);
            for (var x = -20; x <= 20; x++)
            for (var y = -20; y <= 20; y++)
                MapSystem.SetTile(MapData.Grid, MapData.Grid.Comp, new Vector2i(x, y), tile);
            Transform.SetCoordinates(SPlayer, new EntityCoordinates(MapData.Grid, 0.5f, -9.5f));
            Server.System<SharedGodmodeSystem>().EnableGodmode(SPlayer);

            var config = ProtoMan.Index(WendigoArena);
            var arena = SEntMan.AddComponent<LavalandBossArenaComponent>(MapData.Grid);
            arena.Grid = MapData.Grid;
            arena.Map = MapData.MapUid;
            arena.Width = arena.Height = 41;
            arena.PendingBoss = config.BossPrototype;
            arena.Intro = config.Intro;
            arena.Participants.Add(ServerSession.UserId);
            Server.System<LavalandBossArenaSystem>().StartFightFor(MapData.Grid);
            Assert.That(arena.IntroEndsAt, Is.Not.Null);
        });

        await RunSeconds(4f);
        await Client.WaitAssertion(() => Assert.That(CEntMan.EntityQuery<MetaDataComponent>()
            .Count(meta => meta.EntityPrototype?.ID == "LavalandIntroSnowCloud"), Is.GreaterThan(20)));

        await RunSeconds(8.5f);
        EntityUid boss = default;
        await Server.WaitAssertion(() =>
        {
            var arena = SEntMan.GetComponent<LavalandBossArenaComponent>(MapData.Grid);
            Assert.That(arena.FightStarted, Is.True);
            boss = arena.Boss;
            var wendigo = SEntMan.GetComponent<LavalandWendigoComponent>(boss);
            wendigo.AttackCooldown = wendigo.ShockwaveCooldown = wendigo.ShockwaveRest = TimeSpan.FromSeconds(0.5);
        });

        // Long enough for it to have used everything it has, calm and then enraged.
        var shockwaves = 0;
        for (var i = 0; i < 40; i++)
        {
            await RunSeconds(1f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.EntityExists(boss), Is.True);
                // There are no walls here: thrown off the floor, the player would leave it without prey.
                Transform.SetCoordinates(SPlayer, new EntityCoordinates(MapData.Grid, 0.5f, -9.5f));
                shockwaves += SEntMan.EntityQuery<LavalandWendigoShockwaveComponent>().Count();
                if (i == 20)
                {
                    var damage = new DamageSpecifier { DamageDict = { ["Blunt"] = 1500 } };
                    Server.System<DamageableSystem>().TryChangeDamage(boss, damage, ignoreResistances: true, origin: SPlayer);
                }
            });
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(shockwaves, Is.GreaterThan(0));
            Assert.That(SEntMan.GetComponent<LavalandWendigoComponent>(boss).Enraged, Is.True);
            Server.System<MobStateSystem>().ChangeMobState(boss, MobState.Dead);
        });
        await RunSeconds(1f);
        Assert.That(SEntMan.EntityQuery<LavalandWendigoShockwaveComponent>().Count(), Is.Zero);
    }
}
