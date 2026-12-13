// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.IntegrationTests.Tests.Movement;
using Content.Server.DeadSpace.Vampire;
using Content.Shared.Actions;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Storage.Components;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

public sealed class VampireHavenMovementTest : MovementTest
{
    protected override string PlayerPrototype => "MobDwarf";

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
