// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Linq;
using Content.Client.DeadSpace.Psychiatry;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.Body.Neurology;
using Content.Server.DeadSpace.Psychiatry;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class PictureRecallTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task FolderContainsSixteenLooseCards()
    {
        await Server.WaitAssertion(() =>
        {
            var folder = SEntMan.SpawnAtPosition("MemoryCardSet", SEntMan.GetCoordinates(PlayerCoords));
            var items = SEntMan.GetComponent<StorageComponent>(folder).StoredItems.Keys;
            var pictures = items.Select(item => (int) SEntMan.GetComponent<MemoryCardComponent>(item).Picture);
            Assert.That(pictures, Is.EquivalentTo(Enumerable.Range(0, 16)));
            Assert.That(PictureRecall.Pictures.Distinct().Count(), Is.EqualTo(16));
            Assert.That(items.Select(item => SEntMan.GetComponent<MetaDataComponent>(item).EntityName).Distinct().Count(), Is.EqualTo(1));
        });

        var card = await PlaceInHands("MemoryCard16");
        await UseInHand();
        await RunTicks(15);
        Assert.That(TryGetBui(MemoryCardUiKey.Key, out var ui, card), Is.True);
        Assert.That(((PictureRecallBoundUserInterface) ui).Window.Displayed, Is.EqualTo(15));
        await CloseBui(MemoryCardUiKey.Key, card);
    }

    [TestCase(0, false)]
    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public async Task RecallFollowsThePatientAndTheCorrectSide(int errors, bool right)
    {
        await AddAtmosphere();
        EntityUid scanner = default;
        var index = -1;
        EntityUid card = default;
        byte picture = 0;
        byte shown = 0;
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var doctor = SEntMan.SpawnAtPosition("MobHuman", where);
            scanner = SEntMan.SpawnAtPosition("HandheldEncephalograph", where);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(doctor, scanner), Is.True);
            var mesh = SEntMan.SpawnAtPosition("ClothingHeadNeuroMesh", where);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, mesh, "head", force: true), Is.True);
            var brain = SEntMan.System<NeurologySystem>().Tissue(SPlayer);
            index = Array.IndexOf(brain.Functions, BrainFunction.Memory) + (right ? BrainMap.Half : 0);
            if (errors > 0)
            {
                var illness = SEntMan.EnsureComponent<SchizophreniaComponent>(SPlayer);
                illness.Foci = BrainMap.Bit(index);
                SEntMan.System<PsychiatrySystem>().ApplyNew(SPlayer,
                    errors == 1 ? SchizophreniaStage.Simple : SchizophreniaStage.Acute, true, "test");
            }

            SEntMan.EventBus.RaiseLocalEvent(scanner, new AfterInteractEvent(doctor, scanner, SPlayer, where, true));
            var psych = SEntMan.System<PsychiatrySystem>();
            var perception = psych.CardPerception(SPlayer);
            var ids = Enumerable.Range(0, 16).Select(i => (byte) i).ToArray();
            Assert.That(ids.Select(perception.Show), Is.EquivalentTo(ids));
            Assert.That(ids.Count(i => perception.Show(i) != i), Is.EqualTo(errors * 4));
            picture = ids.FirstOrDefault(i => perception.Show(i) != i);
            shown = perception.Show(picture);
            card = SEntMan.SpawnAtPosition($"MemoryCard{picture + 1}", where);
            InteractSys.InteractionActivate(doctor, card);
            Assert.That(SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer).MemoryPeakUntil, Is.EqualTo(TimeSpan.Zero));
            Assert.That(psych.CardPerception(doctor).Show(picture), Is.EqualTo(picture));
            InteractSys.InteractionActivate(SPlayer, card);
            Assert.That(SUiSys.IsUiOpen(card, MemoryCardUiKey.Key, doctor), Is.True);
            Assert.That(SUiSys.IsUiOpen(card, MemoryCardUiKey.Key, SPlayer), Is.True);
        });
        await RunTicks(15);
        var net = SEntMan.GetNetEntity(card);
        Assert.That(TryGetBui(MemoryCardUiKey.Key, out var ui, net), Is.True);
        var window = ((PictureRecallBoundUserInterface) ui).Window;
        await Client.WaitAssertion(() => Assert.That(window.Displayed, Is.EqualTo(shown)));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.TryGetUiState<EncephalographBoundUserInterfaceState>(
                scanner, EncephalographUiKey.Key, out var state), Is.True);
            Assert.That(SEntMan.GetComponent<MemoryCardComponent>(card).Picture, Is.EqualTo(picture));
            if (errors == 0)
                Assert.That(state.Signals[index], Is.LessThan(0.8f));
            else
            {
                Assert.That(state.Signals[index], Is.GreaterThan(0.9f));
                Assert.That(state.Signals[(index + BrainMap.Half) % BrainMap.Count], Is.LessThan(0.8f));
                SEntMan.System<PsychiatrySystem>().ClearIllness(SPlayer, "test");
            }
        });
        await RunTicks(15);
        await Client.WaitAssertion(() => Assert.That(window.Displayed, Is.EqualTo(picture)));
        await CloseBui(MemoryCardUiKey.Key, net);
        await Server.WaitAssertion(() =>
        {
            SUiSys.CloseUi(card, MemoryCardUiKey.Key);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(SPlayer, card), Is.True);
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Memory], Is.GreaterThan(0.4f));
            SUiSys.CloseUi(scanner, EncephalographUiKey.Key);
        });
    }
}
