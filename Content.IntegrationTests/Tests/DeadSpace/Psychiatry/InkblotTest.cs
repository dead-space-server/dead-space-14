// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Inventory;
using Content.Shared.DeadSpace.TTS;
using System;
using System.IO;
using System.Linq;
using Content.Client.Corvax.TTS;
using Content.Client.DeadSpace.Psychiatry;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class InkblotTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task FolderHasSixteenDistinctCards()
    {
        await Server.WaitAssertion(() =>
        {
            var folder = SEntMan.SpawnAtPosition("InkblotCardSet", SEntMan.GetCoordinates(PlayerCoords));
            var items = SEntMan.GetComponent<StorageComponent>(folder).StoredItems.Keys;
            var plates = items.Select(item => SEntMan.GetComponent<InkblotCardComponent>(item).Plate);
            Assert.That(plates, Is.EquivalentTo(new[] { "i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x",
                "xi", "xii", "xiii", "xiv", "xv", "xvi" }));
        });
        var card = await PlaceInHands("InkblotCardI");
        await UseInHand();
        await RunTicks(15);
        Assert.That(TryGetBui(InkblotUiKey.Key, out _, card), Is.True);
        await CloseBui(InkblotUiKey.Key, card);
    }

    [Test]
    public async Task TwoViewersCanInspectTheSameCard()
    {
        EntityUid card = default;
        EntityUid patient = default;
        await Server.WaitPost(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            card = SEntMan.SpawnAtPosition("InkblotCardIV", where);
            patient = SEntMan.SpawnAtPosition("MobIPC", where);
            InteractSys.InteractionActivate(SPlayer, card);
            InteractSys.InteractionActivate(patient, card);
        });
        await RunTicks(15);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(card, InkblotUiKey.Key, SPlayer), Is.True);
            Assert.That(SUiSys.IsUiOpen(card, InkblotUiKey.Key, patient), Is.True);
        });
        await CloseBui(InkblotUiKey.Key, SEntMan.GetNetEntity(card));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(card, InkblotUiKey.Key, SPlayer), Is.False);
            Assert.That(SUiSys.IsUiOpen(card, InkblotUiKey.Key, patient), Is.True);
            SUiSys.CloseUi(card, InkblotUiKey.Key, patient);
        });
    }

    [Test]
    public async Task OnlyTheAffectedViewerSeesTheApparition()
    {
        async Task Treat(EntityUid patient, string sample, VisualResponse expected)
        {
            await Server.WaitAssertion(() =>
            {
                var pill = SEntMan.SpawnAtPosition("AdminPsychiatryPill" + sample, SEntMan.GetCoordinates(PlayerCoords));
                Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(patient, pill), Is.True);
                Assert.That(SEntMan.System<SharedInteractionSystem>().UseInHandInteraction(patient, pill), Is.True);
            });
            await RunSeconds(1.5f);
            await Client.WaitAssertion(() =>
                Assert.That(CEntMan.System<PsychiatryClientSystem>().LocalVisualResponse(false), Is.EqualTo(expected), sample));
        }

        EntityUid other = default;
        await Server.WaitPost(() => other = SEntMan.SpawnAtPosition("MobHuman", SEntMan.GetCoordinates(PlayerCoords)));
        await Treat(other, "Vision", VisualResponse.Still);
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(other).VisualEpisode, Is.True));
        await Treat(SPlayer, "Hearing", VisualResponse.Still);
        await Treat(SPlayer, "Vision", VisualResponse.Fright);
        await Treat(SPlayer, "Clear", VisualResponse.Still);
        await Treat(SPlayer, "Fear", VisualResponse.Fright);
        await Treat(SPlayer, "Clear", VisualResponse.Still);
    }

    [Test]
    public async Task PrivateWhisperPlaysOnlyOnTheClient()
    {
        await Client.WaitAssertion(() =>
        {
            using var source = Client.ResolveDependency<IResourceManager>()
                .ContentFileRead("/Audio/_DeadSpace/Items/Handing/paper_pickup.ogg");
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            var oversized = new byte[TtsAudioLimits.MaxAudioBytes + 1];
            Assert.That(new InkblotSpeechMessage(1, 2, oversized).Audio, Is.Null);
            Assert.That(new InkblotSpeechMessage(1, 2, []).Audio, Is.Null);
            Assert.That(CEntMan.System<TTSSystem>().PlayPrivateWhisper(oversized, out var rejected), Is.Null);
            Assert.That(rejected, Is.Zero);
            var voice = CEntMan.System<TTSSystem>().PlayPrivateWhisper(buffer.ToArray(), out var duration);
            Assert.That(duration, Is.Positive);
            Assert.That(voice, Is.Not.Null);
            Assert.That(CEntMan.IsClientSide(voice.Value), Is.True);
            CEntMan.QueueDeleteEntity(voice.Value);
        });
    }

    [Test]
    public async Task PrivateSpeechRequiresAVisualEpisode()
    {
        await PlaceInHands("AdminPsychiatryPillHearing");
        await UseInHand();
        await RunSeconds(1.5f);
        var card = await PlaceInHands("InkblotCardXI");
        await UseInHand();
        await RunTicks(15);
        await SendBui(InkblotUiKey.Key, new InkblotSpeechRequest(123), card);
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(SPlayer).NextInkblotSpeech, Is.EqualTo(TimeSpan.Zero)));
        await CloseBui(InkblotUiKey.Key, card);

        await Server.WaitAssertion(() =>
        {
            var illness = SEntMan.GetComponent<SchizophreniaComponent>(SPlayer);
            illness.Symptoms = BrainMap.Bit((int) BrainFunction.Vision);
            SEntMan.Dirty(SPlayer, illness);
        });
        await UseInHand();
        await RunTicks(15);
        Assert.That(TryGetBui(InkblotUiKey.Key, out var bui, card), Is.True);
        var view = ((InkblotBoundUserInterface) bui).View;
        await Client.WaitAssertion(() =>
        {
            var mode = CEntMan.System<PsychiatryClientSystem>().LocalVisualResponse(false);
            Assert.That(mode, Is.EqualTo(VisualResponse.Fright));
            view.Advance(mode, 5.7f);
        });
        await RunTicks(15);
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(SPlayer).NextInkblotSpeech, Is.GreaterThan(TimeSpan.Zero)));
        await Client.WaitAssertion(() =>
        {
            view.Advance(VisualResponse.Fright, 0.01f);
            Assert.That(view.ShowingSpeech, Is.True);
            view.Advance(VisualResponse.Still, 0);
            Assert.That(view.ShowingSpeech, Is.False);
        });
        await CloseBui(InkblotUiKey.Key, card);
    }

    [Test]
    public async Task HeadsSpeakOnceAndIgnoreLateReplies()
    {
        await Client.WaitAssertion(() =>
        {
            foreach (var plate in new[] { "xi", "xii", "xiii", "xv", "xvi" })
            {
                var view = new InkblotView();
                view.SetPlate(plate);
                var calls = 0;
                var token = 0;
                view.RequestSpeech = id =>
                {
                    token = id;
                    calls++;
                };
                view.Advance(VisualResponse.Still, 10);
                view.Advance(VisualResponse.Drift, 10);
                Assert.That(calls, Is.Zero);
                view.Advance(VisualResponse.Fright, 5.7f);
                view.ReceiveSpeech(new InkblotSpeechMessage(token, 2, null));
                view.Advance(VisualResponse.Fright, 0.05f);
                Assert.That(view.ShowingSpeech, Is.True, plate);
                var first = view.VisibleLetters;
                Assert.That(first, Is.InRange(1, 3));
                view.Advance(VisualResponse.Fright, 1f);
                Assert.That(view.VisibleLetters, Is.GreaterThan(first));
                view.Advance(VisualResponse.Fright, 20f);
                Assert.That(view.VisibleLetters, Is.Zero);
                Assert.That(view.ShowingSpeech, Is.False);
                Assert.That(calls, Is.EqualTo(1));
                view.Advance(VisualResponse.Still, 0);
                view.ReceiveSpeech(new InkblotSpeechMessage(token, 1, null));
                view.Advance(VisualResponse.Fright, 5.7f);
                Assert.That(view.ShowingSpeech, Is.False);
            }
        });
    }

    [Test]
    public async Task EveryShapeReportsItsTransitionOnce()
    {
        await Client.WaitAssertion(() =>
        {
            foreach (var plate in new[] { "i", "ii", "iii", "iv", "v", "vi", "vii", "viii",
                         "ix", "x", "xi", "xii", "xiii", "xiv", "xv", "xvi" })
            {
                var reactions = new System.Collections.Generic.List<InkblotReaction>();
                var view = new InkblotView { Reaction = reactions.Add };
                view.SetPlate(plate);
                view.Advance(VisualResponse.Still, 30f);
                Assert.That(reactions, Is.Empty, plate);
                view.Advance(VisualResponse.Drift, 8f);
                Assert.That(reactions, Is.EqualTo(new[] { InkblotReaction.Motion }), plate);
                reactions.Clear();
                view.Advance(VisualResponse.Fright, 10f);
                view.Advance(VisualResponse.Fright, 30f);
                Assert.That(reactions, Is.EqualTo(new[] { InkblotReaction.Motion, InkblotReaction.Apparition }), plate);
            }
        });
    }

    private bool CardIsOpen(NetEntity card)
    {
        return CEntMan.TryGetEntity(card, out var uid) &&
               CEntMan.TryGetComponent<UserInterfaceComponent>(uid, out var ui) &&
               ui.ClientOpenInterfaces.TryGetValue(InkblotUiKey.Key, out var bui) &&
               bui is InkblotBoundUserInterface { View: not null };
    }

    [TestCase("InkblotCardI", false)]
    [TestCase("InkblotCardXI", true)]
    public async Task EegFollowsThePerceivedImage(string prototype, bool speaks)
    {
        await AddAtmosphere();
        await PlaceInHands("AdminPsychiatryPillVision");
        await UseInHand();
        await RunSeconds(1.5f);
        var card = await PlaceInHands(prototype);
        await UseInHand();
        // A freshly recycled client can lag behind the server, so wait for the window itself.
        for (var i = 0; i < 20 && !CardIsOpen(card); i++)
            await RunTicks(15);
        EntityUid scanner = default;
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var doctor = SEntMan.SpawnAtPosition("MobHuman", where);
            var illness = SEntMan.GetComponent<SchizophreniaComponent>(SPlayer);
            illness.NextUnrealSound = TimeSpan.FromDays(1);
            var mesh = SEntMan.SpawnAtPosition("ClothingHeadNeuroMesh", where);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, mesh, "head", force: true), Is.True);
            scanner = SEntMan.SpawnAtPosition("HandheldEncephalograph", where);
            SEntMan.EventBus.RaiseLocalEvent(scanner, new AfterInteractEvent(doctor, scanner, SPlayer, where, true));
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Key, doctor), Is.True);
        });
        Assert.That(TryGetBui(InkblotUiKey.Key, out var ui, card), Is.True);
        var view = ((InkblotBoundUserInterface) ui).View;
        await Client.WaitPost(() => view.Advance(VisualResponse.Fright, 6f));
        await RunTicks(12);
        await Server.WaitAssertion(() =>
        {
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Vision], Is.Positive);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Fear], Is.EqualTo(1f));
            Assert.That(SUiSys.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var state), Is.True);
            Assert.That(state.Mesh, Is.True);
            Assert.That(state.Signals.Max(), Is.Positive);
            Assert.That(state.Activity[PsychiatryBrainRegion.Vision], Is.Positive);
        });
        await Client.WaitPost(() => view.Advance(VisualResponse.Fright, 0.05f));
        await RunTicks(12);
        await Server.WaitAssertion(() =>
        {
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Hearing] > 0, Is.EqualTo(speaks));
            Assert.That(subject.PatientSpeech, Is.Zero);
            Assert.That(subject.OperatorSpeech, Is.Zero);
        });
        await RunSeconds(2.5f);
        await Server.WaitAssertion(() =>
        {
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Fear], Is.InRange(0.89f, 1f));
            Assert.That(SUiSys.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var state), Is.True);
            Assert.That(state.Activity[PsychiatryBrainRegion.Fear], Is.InRange(0.89f, 1f));
        });
        await CloseBui(InkblotUiKey.Key, card);
        await RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(SPlayer).Inkblots, Is.Empty);
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.Activity[PsychiatryBrainRegion.Fear], Is.LessThan(0.1f));
            SUiSys.CloseUi(scanner, EncephalographUiKey.Key);
        });
    }

    [Test]
    public async Task MotionStopsWhenVisionRecovers()
    {
        await Client.WaitAssertion(() =>
        {
            var view = new InkblotView();
            view.SetPlate("ii");
            int Play(VisualResponse mode)
            {
                var peak = 0;
                for (var i = 0; i < 250; i++)
                {
                    view.Advance(mode, 0.04f);
                    if (peak >= 16)
                        Assert.That(view.Frame, Is.InRange(16, 63));
                    if (mode == VisualResponse.Drift)
                        Assert.That(view.Frame, Is.GreaterThanOrEqualTo(peak));
                    peak = Math.Max(peak, view.Frame);
                }
                if (mode == VisualResponse.Fright)
                    Assert.That(view.Frame, Is.InRange(16, 63));
                else
                    Assert.That(view.Frame, Is.EqualTo(peak));
                return peak;
            }

            Assert.That(Play(VisualResponse.Still), Is.Zero);
            Assert.That(Play(VisualResponse.Drift), Is.EqualTo(5));
            Assert.That(Play(VisualResponse.Fright), Is.EqualTo(63));
            view.Advance(VisualResponse.Still, 0);
            view.Advance(VisualResponse.Fright, 4f);
            Assert.That(view.Frame, Is.Positive);
            view.Advance(VisualResponse.Still, 0);
            Assert.That(view.Frame, Is.Zero);
        });
    }
}
