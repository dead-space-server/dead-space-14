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
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class PositronicSignalTest : InteractionTest
{
    protected override string PlayerPrototype => "MobIPC";

    private async Task UseChip(string suffix)
    {
        await PlaceInHands("AdminPsychiatryChip" + suffix);
        await UseInHand();
        await RunSeconds(0.35f);
    }

    [Test]
    public async Task InkblotsAreInertDuringCyberpsychosis()
    {
        await UseChip("Vision");
        var card = await PlaceInHands("InkblotCardXI");
        await UseInHand();
        await RunTicks(15);
        await Client.WaitAssertion(() =>
        {
            var client = CEntMan.System<PsychiatryClientSystem>();
            Assert.That(client.LocalVisualResponse(false), Is.EqualTo(VisualResponse.Still));
            Assert.That(client.LocalVisualResponse(true), Is.EqualTo(VisualResponse.Fright));
        });
        await SendBui(InkblotUiKey.Key, new InkblotSpeechRequest(123), card);
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(SPlayer).NextInkblotSpeech, Is.EqualTo(TimeSpan.Zero)));
        await CloseBui(InkblotUiKey.Key, card);
        await UseChip("Clear");
        await Client.WaitAssertion(() =>
            Assert.That(CEntMan.System<PsychiatryClientSystem>().LocalVisualResponse(true), Is.EqualTo(VisualResponse.Still)));
    }

    [Test]
    public async Task OpticalResetFaultUsesProcessorDamage()
    {
        await AddAtmosphere();
        await Server.WaitAssertion(() => SEntMan.System<PsychiatryTreatmentSystem>().DamageOptics(SPlayer));
        await RunSeconds(0.5f);
        await Client.WaitAssertion(() =>
        {
            var loss = CEntMan.GetComponent<NeurologicalComponent>(CPlayer);
            Assert.That(loss.Processor, Is.True);
            Assert.That(loss.Worst(BrainFunction.Vision), Is.EqualTo(2));
            Assert.That(CEntMan.System<PsychiatryClientSystem>().LocalVisualResponse(true), Is.EqualTo(VisualResponse.Drift));
        });
    }

    [TestCase(VisualResponse.Still, 0)]
    [TestCase(VisualResponse.Drift, 1)]
    [TestCase(VisualResponse.Fright, 2)]
    public async Task SignalTravelsThroughServicePort(VisualResponse response, int changedSlots)
    {
        await AddAtmosphere();
        var episode = response == VisualResponse.Fright;
        if (episode)
            await UseChip("Vision");
        else if (response == VisualResponse.Drift)
        {
            await Server.WaitAssertion(() =>
            {
                var neuro = SEntMan.System<NeurologySystem>();
                var brain = neuro.Tissue(SPlayer);
                var index = Array.IndexOf(brain.Functions, BrainFunction.Vision);
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                neuro.Injure(brain, index, 2);
                neuro.Refresh(SPlayer, SEntMan.EnsureComponent<CranialComponent>(SPlayer), brain);
            });
            await RunSeconds(0.5f);
        }

        EntityUid scanner = default;
        EntityUid doctor = default;
        PositronicSignal source = default!;
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            doctor = SEntMan.SpawnAtPosition("MobHuman", where);
            scanner = SEntMan.SpawnAtPosition("HandheldOscilloscope", where);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(doctor, scanner), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(scanner, new AfterInteractEvent(doctor, scanner, SPlayer, where, true));
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            void Send(EntityUid actor) => SEntMan.EventBus.RaiseLocalEvent(scanner,
                new StartSignalMessage { Actor = actor, UiKey = EncephalographUiKey.Key });
            Send(SPlayer);
            Assert.That(subject.Signal, Is.Null);
            Send(doctor);
            Assert.That(subject.Signal, Is.Not.Null);
            source = subject.Signal;
            Send(doctor);
            Assert.That(subject.Signal, Is.SameAs(source));
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Receiver, SPlayer), Is.True);
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Receiver, doctor), Is.False);
            Assert.That(SUiSys.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var state), Is.True);
            Assert.That(state.Direct, Is.True);
            Assert.That(state.Signal, Is.SameAs(source));
            Assert.That(state.CanTransmit, Is.False);
        });

        await RunSeconds(0.75f);
        var net = SEntMan.GetNetEntity(scanner);
        Assert.That(TryGetBui(EncephalographUiKey.Receiver, out var ui, net), Is.True);
        var trace = ((PositronicReceiverBoundUserInterface) ui).Trace;
        for (var i = 0; i < PositronicSignal.Count; i++)
        {
            var slot = i;
            await Client.WaitAssertion(() => trace.Advance(slot + 0.3f));
            await RunSeconds(PositronicSignal.Interval);
        }

        await Client.WaitAssertion(() =>
        {
            var received = trace.Pulses.ToArray();
            Assert.That(received.Length, Is.EqualTo(6));
            var changed = 0;
            for (var slot = 0; slot < received.Length; slot++)
            {
                Assert.That(received[slot], Is.EqualTo(source.Read(slot, response)));
                if (received[slot] == source.Pulses[slot])
                    continue;
                if (response == VisualResponse.Drift)
                {
                    Assert.That(source.Pulses[slot], Is.AnyOf(SignalPulse.Short, SignalPulse.Long));
                    Assert.That(received[slot], Is.AnyOf(SignalPulse.Short, SignalPulse.Long));
                }
                changed++;
            }
            Assert.That(changed, Is.EqualTo(changedSlots));
        });
        await Server.WaitAssertion(() =>
        {
            var subject = SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer);
            Assert.That(subject.NextPulse, Is.EqualTo(6));
            Assert.That(System.Numerics.BitOperations.PopCount((uint) subject.Reactions), Is.EqualTo(changedSlots));
            Assert.That(subject.PatientSpeech, Is.Zero);
            if (episode)
                SUiSys.CloseUi(scanner, EncephalographUiKey.Key, doctor);
        });
        await RunSeconds(episode ? 0.5f : 10f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Receiver), Is.False);
            if (!episode)
            {
                Assert.That(SEntMan.GetComponent<EncephalographSubjectComponent>(SPlayer).Signal, Is.Null);
                SUiSys.CloseUi(scanner, EncephalographUiKey.Key, doctor);
            }
        });
    }

    [Test]
    public async Task ExaminerLosesTheLinkWhenThePatientLeaves()
    {
        EntityUid patient = default;
        var scope = await PlaceInHands("HandheldOscilloscope");
        var scanner = SEntMan.GetEntity(scope);
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            patient = SEntMan.SpawnAtPosition("MobIPC", where);
            SEntMan.EventBus.RaiseLocalEvent(scanner, new AfterInteractEvent(SPlayer, scanner, patient, where, true));
        });
        await RunTicks(15);
        await SendBui(EncephalographUiKey.Key, new StartSignalMessage(), scope);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Receiver, patient), Is.True);
            var where = SEntMan.GetCoordinates(PlayerCoords);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(patient, where.Offset(new System.Numerics.Vector2(8f, 0f)));
        });
        await RunTicks(15);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Key), Is.False);
            Assert.That(SUiSys.IsUiOpen(scanner, EncephalographUiKey.Receiver), Is.False);
            Assert.That(SEntMan.HasComponent<EncephalographSubjectComponent>(patient), Is.False);
        });
    }

    [Test]
    public async Task DistortionIsSampledOncePerPulse()
    {
        await Client.WaitAssertion(() =>
        {
            var trace = new SignalTrace();
            var signal = new PositronicSignal(default, TimeSpan.Zero,
                [SignalPulse.Short, SignalPulse.Long, SignalPulse.Double, SignalPulse.Short, SignalPulse.Long, SignalPulse.Double], 1, 4, SignalPulse.Gap, SignalPulse.Triple);
            var calls = 0;
            trace.Reaction = _ => calls++;
            trace.Perception = () => VisualResponse.Drift;
            trace.Read(signal);
            trace.Advance(2f);
            trace.Perception = () => VisualResponse.Still;
            trace.Advance(1f);
            trace.Advance(6f);
            Assert.That(trace.Pulses[1], Is.EqualTo(SignalPulse.Short));
            Assert.That(trace.Pulses[4], Is.EqualTo(SignalPulse.Long));
            Assert.That(calls, Is.EqualTo(1));
        });
    }
}
