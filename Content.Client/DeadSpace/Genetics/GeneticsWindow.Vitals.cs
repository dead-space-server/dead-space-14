// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Mobs;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    private void DrawVitals(GeneticsVitals? vitals)
    {
        PatientVitalsPanel.Visible = PatientConditionLabel.Visible = vitals != null;
        PatientDiagram.HasPatient = vitals != null;
        PatientMonitorEmpty.Visible = vitals == null;
        if (vitals is not { } data)
            return;

        var (status, color) = data.State switch
        {
            MobState.Alive => ("genetics-vitals-status-healthy", GenomeSpliceControl.Scan),
            MobState.PreCritical => ("genetics-vitals-status-precritical", GenomeSpliceControl.Amber),
            MobState.Critical => ("genetics-vitals-status-critical", GenomeTraceControl.Red),
            MobState.Dead => ("genetics-vitals-status-dead", GenomeTraceControl.Red),
            _ => ("health-analyzer-window-entity-unknown-text", GenomeSpliceControl.Steel),
        };
        PatientConditionLabel.Text = PatientMonitorState.Text = Loc.GetString(status);
        PatientConditionLabel.FontColorOverride = PatientMonitorState.FontColorOverride = color;
        PatientDiagram.Signal = data.State == MobState.Alive ? GenomeConsoleSkin.MonitorBlue : color;
        var health = data.Health is { } current && data.MaxHealth is { } maximum && maximum > 0f
            ? Math.Clamp(current / maximum, 0f, 1f)
            : (float?) null;
        PatientHealthLabel.Text = Loc.GetString("genetics-vitals-health",
            ("amount", health is { } fraction ? $"{fraction * 100f:0.#}%" : "-"));
        PatientHealthLabel.FontColorOverride = color;
        PatientHealthBar.Visible = health != null;
        PatientHealthBar.Value = health ?? 0f;
        if (PatientHealthBar.ForegroundStyleBoxOverride is StyleBoxFlat fill)
            fill.BackgroundColor = color;
        PatientRadiationLabel.Text = Loc.GetString("genetics-vitals-radiation", ("amount", FormatVital(data.Radiation)));
        PatientBloodLabel.Text = Loc.GetString(data.Bleeding ? "genetics-vitals-bleeding" : "genetics-vitals-blood",
            ("amount", data.Blood is { } blood ? $"{blood:0.#}%" : "-"));
        PatientBloodLabel.Visible = data.Blood != null;
        PatientBloodLabel.FontColorOverride = data.Bleeding ? GenomeTraceControl.Red : GenomeTraceControl.Ink;
        PatientBloodBar.Visible = data.Blood != null;
        PatientBloodBar.Value = Math.Clamp((data.Blood ?? 0f) / 100f, 0f, 1f);
        if (PatientBloodBar.ForegroundStyleBoxOverride is StyleBoxFlat bloodFill)
            bloodFill.BackgroundColor = data.Bleeding ? GenomeTraceControl.Red : GenomeConsoleSkin.MonitorBlue;
        PatientCellularLabel.Text = Loc.GetString("genetics-vitals-cellular", ("amount", FormatVital(data.Cellular)));
        PatientBrainLabel.Text = Loc.GetString("genetics-vitals-brain", ("amount", FormatVital(data.Brain)));

        PatientResonanceLabel.Visible = data.Phase != GeneticsResonancePhase.None;
        PatientResonanceLabel.Text = data.Phase switch
        {
            GeneticsResonancePhase.Exposure => Loc.GetString("genetics-resonance-exposure"),
            GeneticsResonancePhase.Aggression => Loc.GetString("genetics-resonance-aggression"),
            GeneticsResonancePhase.Conversion => Loc.GetString("genetics-resonance-conversion", ("seconds", data.ConversionSeconds)),
            GeneticsResonancePhase.Necromorph => Loc.GetString("genetics-resonance-necromorph"),
            _ => string.Empty,
        };
    }

    private static string FormatVital(float? value) => value?.ToString("0.##") ?? "-";

    private void DrawTolerance(GeneticsState state)
    {
        var load = state.Load + state.Strain;
        var excess = load - state.Tolerance;
        LoadLabel.FontColorOverride = excess > 0 ? GenomeTraceControl.Red : GenomeTraceControl.Ink;
        PatientLoadLabel.Text = LoadLabel.Text;
        PatientLoadLabel.FontColorOverride = LoadLabel.FontColorOverride;
        PatientLoadBar.Visible = state.Tolerance > 0;
        PatientLoadBar.Value = state.Tolerance > 0 ? Math.Clamp((float) load / state.Tolerance, 0f, 1f) : 0f;
        if (PatientLoadBar.ForegroundStyleBoxOverride is StyleBoxFlat loadFill)
            loadFill.BackgroundColor = excess > 0 ? GenomeTraceControl.Red : GenomeConsoleSkin.MonitorBlue;
        PatientToleranceLabel.Visible = state.Patient != null && (state.BufferSeconds > 0 || excess > 0 || state.OverloadSeconds > 0);
        if (state.OverloadSeconds > 0)
        {
            PatientToleranceLabel.Text = Loc.GetString("genetics-vitals-overload-converting", ("seconds", state.OverloadSeconds));
            return;
        }

        var timer = TimeSpan.FromSeconds(state.BufferSeconds).ToString(@"mm\:ss");
        PatientToleranceLabel.Text = state.BufferSeconds > 0 && excess > 0
            ? $"{Loc.GetString("genetics-vitals-buffer", ("timer", timer))}  ·  {Loc.GetString("genetics-vitals-overload", ("excess", excess))}"
            : state.BufferSeconds > 0
                ? Loc.GetString("genetics-vitals-buffer", ("timer", timer))
                : Loc.GetString("genetics-vitals-overload", ("excess", excess));
    }
}
