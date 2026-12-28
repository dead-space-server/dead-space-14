// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.StatusIcon;
using Content.IntegrationTests.Tests.Movement;
using Content.Server.DeadSpace.Vampire;
using Content.Shared.Actions;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.StatusIcon;
using Content.Shared.Stealth.Components;
using Content.Shared.StepTrigger.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

public sealed class VampireHavenMovementTest : MovementTest
{
    protected override string PlayerPrototype => "MobDwarf";

    [Test]
    public async Task ObfuscateProtectsBareFeetOnlyWhileCloaked()
    {
        await SpawnTarget("ShardGlass");
        var shard = STarget.Value;
        await Server.WaitAssertion(() =>
        {
            var vampire = SEntMan.EnsureComponent<VampireComponent>(SPlayer);
            Assert.That(Server.System<VampireSystem>().TrySetAdminClan((SPlayer, vampire), VampireClan.Nosferatu, out _), Is.True);
            Assert.That(SEntMan.HasComponent<ProtectedFromStepTriggersComponent>(SPlayer), Is.False);
            vampire.Blood = 8;
            var cast = new VampireObfuscateActionEvent { Performer = SPlayer };
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, (object) cast, broadcast: true);
            Assert.That(cast.Handled, Is.True);
            Assert.That(vampire.Blood, Is.EqualTo(0.5f));
        });

        await RunTicks(5);
        await Move(DirectionFlag.East, 0.45f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(shard), Is.True);
            Assert.That(Delta(), Is.LessThan(0f));
            Assert.That(SEntMan.GetComponent<DamageableComponent>(SPlayer).Damage.DamageDict["Piercing"].Float(), Is.Zero);
            Assert.That(SEntMan.HasComponent<StealthComponent>(SPlayer), Is.True);
            SEntMan.GetComponent<VampireComponent>(SPlayer).UncloakAt = Server.ResolveDependency<IGameTiming>().CurTime;
        });

        await RunTicks(5);
        await Move(DirectionFlag.West, 0.45f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<StealthComponent>(SPlayer), Is.False);
            Assert.That(SEntMan.HasComponent<ProtectedFromStepTriggersComponent>(SPlayer), Is.False);
            Assert.That(SEntMan.EntityExists(shard), Is.False);
            Assert.That(SEntMan.GetComponent<DamageableComponent>(SPlayer).Damage.DamageDict["Piercing"].Float(), Is.Positive);
        });
    }

    [Test]
    public async Task OnlyOtherVampiresOfTheSameBloodlineGetIcons()
    {
        await SpawnTarget("MobHuman");
        var other = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            SEntMan.EnsureComponent<VampireComponent>(SPlayer);
            var ally = SEntMan.EnsureComponent<VampireComponent>(STarget.Value);
            ally.ClanFounder = SPlayer;
            other = SEntMan.SpawnAtPosition("MobHuman", ToServer(PlayerCoords).Offset(-Vector2.UnitX));
            SEntMan.EnsureComponent<VampireComponent>(other);
        });
        await RunTicks(10);
        await Client.WaitAssertion(() =>
        {
            var icons = Client.System<StatusIconSystem>();
            bool ShowsIcon(EntityUid uid) => icons.GetStatusIcons(uid).OfType<FactionIconPrototype>()
                .Any(icon => icon.ID == "VampireClanFaction");
            Assert.That(ShowsIcon(CTarget.Value), Is.True);
            Assert.That(ShowsIcon(CPlayer), Is.False);
            Assert.That(ShowsIcon(ToClient(other)), Is.False);
        });
    }

    [TestCase(0f, false)]
    [TestCase(0.55f, false)]
    [TestCase(0f, true)]
    public async Task HiddenSarcophagusTripsOnlyNonOwners(float offset, bool ownsCoffin)
    {
        var position = ToServer(TargetCoords).Offset(new Vector2(0, -offset));
        var coordinates = SEntMan.GetNetCoordinates(position);
        await SetTile(Plating, coordinates, MapData.Grid);
        await SpawnTarget("VampirePersonalCoffin", coordinates);
        var coffin = STarget.Value;
        await Server.WaitAssertion(() =>
        {
            var owner = ownsCoffin ? SPlayer : SEntMan.SpawnAtPosition("MobHuman", position.Offset(new Vector2(1.25f, 0)));
            var vampire = SEntMan.EnsureComponent<VampireComponent>(owner);
            vampire.Coffin = coffin;
            var haven = SEntMan.GetComponent<VampireHavenComponent>(coffin);
            haven.Master = owner;
            var vampires = Server.System<VampireSystem>();
            Assert.That(vampires.TrySetAdminClan((owner, vampire), VampireClan.Tremere, out _), Is.True);
            vampires.AddAdminBlood((owner, vampire), 100);

            var actions = Server.System<SharedActionsSystem>();
            var action = actions.AddAction(owner, (EntProtoId) "ActionVampireCamouflage").Value;
            actions.PerformAction(owner, actions.GetAction(action).Value, predicted: false);
            Assert.That(haven.Disguised, Is.True);
        });

        await RunTicks(30);
        await Move(DirectionFlag.East, 0.45f);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<KnockedDownComponent>(SPlayer), Is.EqualTo(!ownsCoffin));
            Assert.That(SEntMan.GetComponent<VampireHavenComponent>(coffin).Disguised, Is.EqualTo(ownsCoffin));
            Assert.That(SEntMan.GetComponent<EntityStorageComponent>(coffin).Open, Is.EqualTo(!ownsCoffin));
            if (ownsCoffin)
                Assert.That(Delta(), Is.LessThan(0f), "The owner passed through the sarcophagus");
        });
    }
}
