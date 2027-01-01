// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using Content.Shared.NPC.Systems;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

public sealed class CircleObeliskClickTest : InteractionTest
{
    [Test]
    public async Task ClickOpensTheObelisk()
    {
        await SpawnTarget("StructureCircleObelisk");
        await Interact();
        Assert.That(IsUiOpen(CircleObeliskUiKey.Key), Is.False, "The obelisk answered a stranger.");

        await Server.WaitPost(() => SEntMan.System<NpcFactionSystem>().AddFaction(SPlayer, "Necromorfs"));
        await Interact();
        Assert.That(IsUiOpen(CircleObeliskUiKey.Key), Is.True);
    }
}
