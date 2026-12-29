// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class EncephalographSystem
{
    [Dependency] private PsychiatrySystem _psychiatry = default!;
    [Dependency] private IRobustRandom _random = default!;

    private void OnStartSignal(EntityUid scanner, EncephalographComponent device, StartSignalMessage message)
    {
        if (message.UiKey is not EncephalographUiKey.Key ||
            !device.Oscilloscope || device.ScanTarget is not { } target ||
            !_ui.IsUiOpen(scanner, EncephalographUiKey.Key, message.Actor) ||
            !_ui.HasUi(scanner, EncephalographUiKey.Receiver) ||
            !TryComp<EncephalographSubjectComponent>(target, out var subject) ||
            !subject.Scanners.Contains(scanner) || subject.Signal != null || _timing.CurTime < subject.NextSignal ||
            !CanReceive(target, subject) || !BrainCovered(target) ||
            _neurology.Tissue(target)?.Shape != BrainShape.Processor ||
            !_xform.InRange(scanner, target, ScanRange))
            return;

        if (!_ui.TryOpenUi(scanner, EncephalographUiKey.Receiver, target))
            return;

        const int kinds = (int) SignalPulse.Triple + 1;
        SignalPulse AnyPulse() => (SignalPulse) _random.Next(kinds);
        SignalPulse Other(SignalPulse pulse) =>
            (SignalPulse) (((int) pulse + _random.Next(1, kinds)) % kinds);

        SignalPulse[] pulses = [SignalPulse.Short, SignalPulse.Long, SignalPulse.Double, AnyPulse(), AnyPulse(), AnyPulse()];
        _random.Shuffle(pulses);
        var first = _random.Next(PositronicSignal.Count);
        while (pulses[first] is not (SignalPulse.Short or SignalPulse.Long))
            first = (first + 1) % PositronicSignal.Count;
        var second = (first + _random.Next(1, PositronicSignal.Count)) % PositronicSignal.Count;
        var signal = new PositronicSignal(GetNetEntity(target), _timing.CurTime + TimeSpan.FromSeconds(0.5),
            pulses, first, second, Other(pulses[first]), Other(pulses[second]));
        subject.NextSignal = signal.Start + PositronicSignal.Duration;
        subject.Signal = signal;
        subject.SignalSource = scanner;
        subject.NextPulse = 0;
        subject.Reactions = 0;
        _ui.SetUiState(scanner, EncephalographUiKey.Receiver, signal);
        Push(target, subject);
    }

    private bool CanReceive(EntityUid patient, EncephalographSubjectComponent subject)
    {
        return _mobState.IsAlive(patient) && _psychiatry.IsPositronic(patient) &&
               !subject.Scanners.Any(scanner => _ui.IsUiOpen(scanner, EncephalographUiKey.Key, patient));
    }

    private void UpdateSignal(EntityUid patient, EncephalographSubjectComponent subject)
    {
        if (subject.Signal is not { } signal || subject.SignalSource is not { } scanner)
            return;

        var now = _timing.CurTime;
        if (now >= signal.Start + PositronicSignal.Duration ||
            TerminatingOrDeleted(scanner) || !CanReceive(patient, subject) || !BrainCovered(patient) ||
            !_ui.IsUiOpen(scanner, EncephalographUiKey.Receiver, patient))
        {
            StopSignal(patient, subject);
            return;
        }

        if (subject.NextPulse >= PositronicSignal.Count || signal.Position(now) < subject.NextPulse)
            return;

        subject.NextPulse++;
        Pulse(patient, PsychiatryBrainRegion.Vision, 0.42f);
        Pulse(patient, PsychiatryBrainRegion.Memory, 0.3f);
    }

    private void OnSignalReaction(EntityUid scanner, EncephalographComponent device, SignalReactionMessage message)
    {
        var patient = message.Actor;
        var slot = message.Slot;
        if (message.UiKey is not EncephalographUiKey.Receiver ||
            device.ScanTarget != patient || !device.Oscilloscope ||
            !_ui.IsUiOpen(scanner, EncephalographUiKey.Receiver, patient) ||
            !TryComp<EncephalographSubjectComponent>(patient, out var subject) ||
            subject.SignalSource != scanner || subject.Signal is not { } signal ||
            slot is < 0 or >= PositronicSignal.Count || (subject.Reactions & (1 << slot)) != 0 ||
            signal.Position(_timing.CurTime) - slot is < -0.2f or > 1.5f)
            return;

        var response = _psychiatry.GetVisualResponse(patient, true);
        if (signal.Read(slot, response) == signal.Pulses[slot])
            return;

        subject.Reactions |= 1 << slot;
        Pulse(patient, PsychiatryBrainRegion.Vision, response == VisualResponse.Drift ? 0.68f : 1f);
        Pulse(patient, PsychiatryBrainRegion.Memory, 0.74f);
        if (response == VisualResponse.Fright)
            Pulse(patient, PsychiatryBrainRegion.Fear, 0.72f);
    }

    private void StopSignal(EntityUid patient, EncephalographSubjectComponent subject)
    {
        if (subject.SignalSource is not { } scanner)
            return;

        subject.SignalSource = null;
        subject.Signal = null;
        subject.NextUiPush = TimeSpan.Zero;
        if (TerminatingOrDeleted(scanner))
            return;

        _ui.SetUiState(scanner, EncephalographUiKey.Receiver, null);
        _ui.CloseUi(scanner, EncephalographUiKey.Receiver, patient);
    }
}
