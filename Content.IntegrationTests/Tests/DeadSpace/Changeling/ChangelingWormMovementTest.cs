// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.IntegrationTests.Tests.Movement;
using Content.Shared.Doors.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.Changeling;

public sealed class ChangelingWormMovementTest : MovementTest
{
    protected override string PlayerPrototype => "MobChangelingWorm";

    [TestCase(false)]
    [TestCase(true)]
    public async Task WormCrawlsUnderClosedAirlockUnlessWelded(bool welded)
    {
        await SpawnTarget("Airlock");
        var airlock = STarget.Value;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<DoorComponent>(airlock).State, Is.EqualTo(DoorState.Closed));
            Server.System<WeldableSystem>().SetWeldedState(airlock, welded);
        });

        await RunTicks(10);
        await Move(DirectionFlag.East, 0.85f);

        await Server.WaitAssertion(() =>
        {
            var expectedState = welded ? DoorState.Welded : DoorState.Closed;
            Assert.That(SEntMan.GetComponent<DoorComponent>(airlock).State, Is.EqualTo(expectedState));
            if (welded)
                Assert.That(Delta(), Is.GreaterThan(0.3f));
            else
                Assert.That(Delta(), Is.LessThan(-0.5f));
        });
    }
}
