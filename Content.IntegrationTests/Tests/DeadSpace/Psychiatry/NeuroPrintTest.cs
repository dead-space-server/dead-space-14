// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.Psychiatry;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Paper;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class NeuroPrintTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    private async Task<(NetEntity Scope, EntityUid Patient)> Connect(string prototype, string device)
    {
        var scope = await PlaceInHands(device);
        var scanner = SEntMan.GetEntity(scope);
        EntityUid patient = default;
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            patient = SEntMan.SpawnAtPosition(prototype, where);
            if (prototype == "MobHuman")
            {
                var mesh = SEntMan.SpawnAtPosition("ClothingHeadNeuroMesh", where);
                Assert.That(Server.System<InventorySystem>().TryEquip(patient, mesh, "head", silent: true), Is.True);
            }

            SEntMan.EventBus.RaiseLocalEvent(scanner, new AfterInteractEvent(SPlayer, scanner, patient, where, true));
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Key, SPlayer), Is.True);
        });
        return (scope, patient);
    }

    [TestCase("MobHuman", "HandheldEncephalograph")]
    [TestCase("MobIPC", "HandheldOscilloscope")]
    public async Task SteadyReadingsKeepHistoryWithoutReplacingUiState(string prototype, string device)
    {
        await AddAtmosphere();
        var (scope, patient) = await Connect(prototype, device);
        var scanner = SEntMan.GetEntity(scope);
        EncephalographBoundUserInterfaceState Read()
        {
            Assert.That(SUiSys.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var state), Is.True);
            return state;
        }

        EncephalographBoundUserInterfaceState initial = null;
        await Server.WaitAssertion(() => initial = Read());
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Read(), Is.SameAs(initial));
            var readings = SEntMan.GetComponent<EncephalographComponent>(scanner).Readings;
            Assert.That(readings.Count, Is.GreaterThan(2));
            Assert.That(readings.Last().Time, Is.GreaterThan(readings.Peek().Time));
            SEntMan.GetComponent<EncephalographSubjectComponent>(patient).OperatorSpeech++;
        });

        await RunSeconds(0.25f);
        await Server.WaitAssertion(() =>
        {
            var marked = Read();
            Assert.That(marked.OperatorSpeech, Is.EqualTo(initial.OperatorSpeech + 1));
            Assert.That(marked.Activity, Is.EqualTo(initial.Activity));
            var pulse = new PsychiatryBrainActivityEvent(PsychiatryBrainRegion.Memory);
            SEntMan.EventBus.RaiseLocalEvent(patient, ref pulse);
        });
        await RunSeconds(0.25f);
        await Server.WaitAssertion(() => Assert.That(Read().Activity[PsychiatryBrainRegion.Memory], Is.Positive));
        await RunSeconds(1.7f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Read().Activity[PsychiatryBrainRegion.Memory], Is.Zero);
            SUiSys.CloseUi(scanner, EncephalographUiKey.Key, SPlayer);
        });
    }

    [TestCase("MobHuman", "HandheldEncephalograph", "PaperPrintedMedical")]
    [TestCase("MobIPC", "HandheldOscilloscope", "PaperPrintedScience")]
    public async Task PrintCurrentPatient(string prototype, string device, string paper)
    {
        var (scope, patient) = await Connect(prototype, device);
        var scanner = SEntMan.GetEntity(scope);
        await Server.WaitAssertion(() =>
        {
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(patient);
            subject.Activity[PsychiatryBrainRegion.Memory] = 1f;
        });
        await RunTicks(12);
        var target = SEntMan.GetNetEntity(patient);
        await SendBui(EncephalographUiKey.Key, new PrintEncephalographMessage(SEntMan.GetNetEntity(SPlayer)), scope);
        await Server.WaitAssertion(() =>
        {
            var equipment = SEntMan.GetComponent<EncephalographComponent>(scanner);
            Assert.That(equipment.NextPrint, Is.EqualTo(TimeSpan.Zero));
            Assert.That(equipment.Readings.Count, Is.GreaterThan(1));
        });
        await SendBui(EncephalographUiKey.Key, new PrintEncephalographMessage(target), scope);
        await Server.WaitAssertion(() =>
        {
            var equipment = SEntMan.GetComponent<EncephalographComponent>(scanner);
            var first = equipment.NextPrint;
            Assert.That(first, Is.GreaterThan(TimeSpan.Zero));
            var hands = Server.System<SharedHandsSystem>();
            var sheet = hands.EnumerateHeld(SPlayer).Single(item => SEntMan.HasComponent<PaperComponent>(item));
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(sheet).EntityPrototype.ID, Is.EqualTo(paper));
            var text = SEntMan.GetComponent<PaperComponent>(sheet).Content;
            Assert.That(text, Does.Contain("14/14"));
            Assert.That(text, Does.Contain("%"));
            Assert.That(text, Does.Not.Contain("neuro-print-"));
            SEntMan.EventBus.RaiseLocalEvent(scanner,
                new PrintEncephalographMessage(target) { Actor = SPlayer, UiKey = EncephalographUiKey.Key });
            Assert.That(equipment.NextPrint, Is.EqualTo(first));
            SUiSys.CloseUi(scanner, EncephalographUiKey.Key, SPlayer);
            Assert.That(equipment.Readings, Is.Empty);
        });
    }

    [Test]
    public async Task PeaksRespectWindowAndCoverage()
    {
        await Server.WaitAssertion(() =>
        {
            var scanner = new EncephalographComponent();
            var target = SEntMan.GetNetEntity(SPlayer);
            EncephalographBoundUserInterfaceState Sample(float level, int coverage = 1) =>
                new(target, new() { [PsychiatryBrainRegion.Vision] = level }, false) { Coverage = coverage };
            var system = Server.System<EncephalographSystem>();
            var low = Sample(0.13f);
            EncephalographSystem.Record(scanner, Sample(0.99f), TimeSpan.Zero);
            EncephalographSystem.Record(scanner, Sample(0.76f), TimeSpan.FromSeconds(7));
            EncephalographSystem.Record(scanner, low, TimeSpan.FromSeconds(17));
            var report = system.Report(scanner, low, "Test", TimeSpan.FromSeconds(17));
            Assert.That(report, Does.Not.Contain("99%"));
            Assert.That(report, Does.Contain("76%"));
            Assert.That(report, Does.Contain("13%"));
            var other = Sample(0.11f, 4);
            EncephalographSystem.Record(scanner, other, TimeSpan.FromSeconds(18));
            Assert.That(scanner.Readings.Count, Is.EqualTo(1));
            Assert.That(system.Report(scanner, other, "Test", TimeSpan.FromSeconds(18)), Does.Not.Contain("76%"));
        });
    }
}
