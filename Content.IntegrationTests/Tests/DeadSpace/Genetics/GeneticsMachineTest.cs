// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.IntegrationTests.Tests.Interaction;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticsMachineTest : InteractionTest
{
    [TestCase("GeneticsWorkbench", 3)]
    [TestCase("GeneticsConsole", 2)]
    [TestCase("GeneticsPlantStation", 3)]
    [TestCase("GeneticsReconstructor", 2)]
    public async Task MachineBuildsFromItsBoardAndReturnsAllParts(string prototype, int manipulators)
    {
        var board = prototype + "MachineCircuitboard";
        await StartConstruction("MachineFrame");
        await Interact((Steel, 5), Wrench, Cable, board);
        AssertPrototype("MachineFrame");
        for (var i = 0; i < manipulators; i++)
            await InteractUsing(Manipulator1);
        await Interact((Glass, 2), (Cable, 2), Screw);
        AssertPrototype(prototype);
        await Interact(Screw, Pry);
        AssertPrototype("MachineFrame");
        await Interact(Pry, Cut, Wrench, Screw);
        AssertDeleted();
        await AssertEntityLookup((Steel, 5), (Cable, 3), (Glass, 2), (Manipulator1, manipulators), (board, 1));
    }
}
