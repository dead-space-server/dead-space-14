// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Text;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Paper;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class EncephalographSystem
{
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    private static readonly EntProtoId MedicalSheet = "PaperPrintedMedical";
    private static readonly EntProtoId ScienceSheet = "PaperPrintedScience";
    private static readonly SoundSpecifier Printer = new SoundCollectionSpecifier("PrinterPrint");
    private const int WindowSeconds = EncephalographBoundUserInterfaceState.WindowSeconds;
    private const int IntervalSeconds = 2;

    internal static void Record(EncephalographComponent device, EncephalographBoundUserInterfaceState state, TimeSpan now)
    {
        var readings = device.Readings;
        if (readings.TryPeek(out var start) &&
            (start.Sample.Target != state.Target || start.Sample.Coverage != state.Coverage ||
             start.Sample.Direct != state.Direct || start.Sample.Mesh != state.Mesh || start.Sample.Shape != state.Shape))
            readings.Clear();

        var cutoff = now - TimeSpan.FromSeconds(WindowSeconds);
        while (readings.TryPeek(out var first) && (first.Time <= cutoff || readings.Count >= WindowSeconds * 10 + 1))
            readings.Dequeue();
        readings.Enqueue((now, state));
    }

    private void OnPrint(EntityUid scanner, EncephalographComponent device, PrintEncephalographMessage message)
    {
        var actor = message.Actor;
        if (message.UiKey is not EncephalographUiKey.Key ||
            !_ui.IsUiOpen(scanner, EncephalographUiKey.Key, actor) ||
            device.ScanTarget is not { } target || TerminatingOrDeleted(target) ||
            message.Target != GetNetEntity(target) || !_xform.InRange(actor, scanner, 2f) ||
            !_xform.InRange(scanner, target, ScanRange) ||
            !TryComp<EncephalographSubjectComponent>(target, out var subject) ||
            !subject.Scanners.Contains(scanner) || ConnectionError(target, device) != null ||
            !_ui.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var state) ||
            state.Target != message.Target || state.Coverage == 0 || state.Positronic != device.Oscilloscope)
            return;

        var now = _timing.CurTime;
        if (device.NextPrint > now)
        {
            _popup.PopupEntity(Loc.GetString("neuro-print-busy"), scanner, actor);
            return;
        }

        var current = new EncephalographBoundUserInterfaceState(state.Target, new(subject.Activity), false);
        Sample(target, current);
        if (current.Coverage != state.Coverage || current.Direct != state.Direct || current.Mesh != state.Mesh ||
            current.Shape != state.Shape)
            return;

        var name = FormattedMessage.EscapeText(Identity.Name(target, EntityManager, actor));
        var text = Report(device, state, name, now);
        device.NextPrint = now + TimeSpan.FromSeconds(5);
        var sheet = Spawn(state.Positronic ? ScienceSheet : MedicalSheet, _xform.GetMapCoordinates(actor));
        _paper.SetContent(sheet, text);
        _hands.PickupOrDrop(actor, sheet);
        _audio.PlayPvs(Printer, scanner);
    }

    internal string Report(EncephalographComponent device, EncephalographBoundUserInterfaceState state,
        string name, TimeSpan now)
    {
        var cpu = state.Positronic;
        var title = Loc.GetString(cpu ? "neuro-print-scope" : "neuro-print-eeg");
        var mode = state.Direct ? Loc.GetString("neuro-port") : state.Mesh ? Loc.GetString("neuro-mode-mesh") :
            Loc.GetString(cpu ? "neuro-clips" : "neuro-leads", ("count", state.Contacts.Length));
        var meter = cpu ? state.Direct ? "neuro-digital" : "neuro-heat-clips" : "neuro-pressure-short";
        var seconds = device.Readings.TryPeek(out var first)
            ? Math.Clamp((int) Math.Ceiling((now - first.Time).TotalSeconds), 1, WindowSeconds) : 1;
        var text = new StringBuilder();
        text.AppendLine($"[bold]{title}[/bold]");
        text.AppendLine(Loc.GetString(cpu ? "neuro-print-unit" : "neuro-print-subject", ("name", name)));
        text.AppendLine($"{mode} · {Loc.GetString("neuro-coverage")} {BitOperations.PopCount((uint) state.Coverage)}/{BrainMap.Count}");
        text.AppendLine($"{Loc.GetString(meter)} {(cpu ? state.Heat : state.Pressure)}/100");
        text.AppendLine();
        text.AppendLine(Loc.GetString("neuro-print-window", ("seconds", seconds)));
        text.AppendLine();
        var bins = new int[WindowSeconds / IntervalSeconds];
        foreach (var region in Enum.GetValues<PsychiatryBrainRegion>())
        {
            var label = Loc.GetString((cpu ? "neuro-cpu-" : "psychiatry-brain-") + region.ToString().ToLowerInvariant());
            if (!state.Activity.TryGetValue(region, out var level))
            {
                text.AppendLine(Loc.GetString("neuro-print-off", ("channel", label)));
                continue;
            }

            Array.Fill(bins, -1);
            var peak = Percent(level);
            foreach (var (time, sample) in device.Readings)
            {
                var age = (now - time).TotalSeconds;
                if (age < 0 || age >= WindowSeconds || !sample.Activity.TryGetValue(region, out var value))
                    continue;

                var slot = bins.Length - 1 - (int) (age / IntervalSeconds);
                bins[slot] = Math.Max(bins[slot], Percent(value));
                peak = Math.Max(peak, bins[slot]);
            }
            text.AppendLine(Loc.GetString("neuro-print-level", ("channel", label), ("now", Percent(level)), ("peak", peak)));
            var firstBin = Array.FindIndex(bins, value => value >= 0);
            if (firstBin < 0)
                firstBin = bins.Length;
            for (var n = firstBin; n < bins.Length; n++)
            {
                if (n != firstBin)
                    text.Append(" · ");
                text.Append(bins[n] < 0 ? "—" : $"{bins[n]}%");
            }
            text.AppendLine();
        }
        text.AppendLine();
        text.Append(Loc.GetString("neuro-print-note"));
        return text.ToString();
    }

    private static int Percent(float level) => (int) MathF.Round(Math.Clamp(level, 0f, 1f) * 100f);
}
