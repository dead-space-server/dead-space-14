// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Genetics;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    private void BindRegulation()
    {
        BindSelection(RegGene, SelectCircuit);
        BindSelection(RegDriver, DrawCircuit);
        BindSelection(RegDuration, DrawCircuit);
        RegHide.OnToggled += _ => DrawCircuit();
        for (byte i = 1; i <= 3; i++)
            RegDuration.AddItem(Loc.GetString("genetics-reg-seconds", ("time", (GeneCircuit.Default with { Decay = i }).ActivatedSeconds)), i);
        RegScan.OnPressed += _ => Send(GeneticsAction.ExamineRegulation);
        RegApply.OnPressed += _ =>
        {
            if (_state is not { } state || (uint) RegGene.SelectedId >= state.Switches.Length || RegApply.Disabled)
                return;
            var driver = (GeneDriver) RegDriver.SelectedId;
            Command?.Invoke(new GeneticsMessage(state.Revision, GeneticsAction.SetRegulation,
                state.Switches[RegGene.SelectedId].Gene, dose: RegDuration.Disabled ? 0 : RegDuration.SelectedId,
                driver: driver, hidden: !RegHide.Disabled && RegHide.Pressed));
        };
    }

    private void UpdateRegulation(GeneticsState? before, GeneticsState state)
    {
        RegulationPanel.Visible = !_covert && state.Drivers.Length > 0;
        if (!RegulationPanel.Visible)
            return;
        RegEditor.Visible = state.Switches.Length != 0;
        RegScan.Disabled = state.Inspected;
        if (!RegEditor.Visible)
        {
            RegHint.SetMessage(Loc.GetString("genetics-reg-empty"));
            return;
        }

        if (before != null && before.Specimen == state.Specimen &&
            before.Switches.SequenceEqual(state.Switches) && before.Drivers.SequenceEqual(state.Drivers))
            return;

        var old = before != null && before.Specimen == state.Specimen &&
            (uint) RegGene.SelectedId < before.Switches.Length ? before.Switches[RegGene.SelectedId].Gene : null;
        RegGene.Clear();
        for (var i = 0; i < state.Switches.Length; i++)
        {
            var entry = state.Switches[i];
            var status = entry.Hidden ? "hidden" : entry.Expressed ? "on" : "off";
            RegGene.AddItem(TraitName(entry.Gene) + " · " + Loc.GetString("genetics-reg-" + status), i);
        }
        RegGene.SelectId(Math.Max(0, Array.FindIndex(state.Switches, item => item.Gene == old)));
        RegDriver.Clear();
        foreach (var driver in Enum.GetValues<GeneDriver>())
            RegDriver.AddItem(Loc.GetString($"genetics-driver-{driver}"), (int) driver);
        SelectCircuit();
    }

    private void SelectCircuit()
    {
        if (_state is not { } state || (uint) RegGene.SelectedId >= state.Switches.Length)
            return;
        var current = state.Switches[RegGene.SelectedId];
        RegDriver.SelectId((int) current.Driver);
        RegDuration.SelectId(current.Decay == 0 ? 2 : current.Decay);
        RegHide.Pressed = current.Hidden;
        DrawCircuit();
    }

    private void DrawCircuit()
    {
        if (_state is not { } state || (uint) RegGene.SelectedId >= state.Switches.Length)
            return;
        var old = state.Switches[RegGene.SelectedId];
        var driver = (GeneDriver) RegDriver.SelectedId;
        var timed = driver is not (GeneDriver.Continuous or GeneDriver.Manual);
        RegDuration.Disabled = RegHide.Disabled = !timed;
        RegDuration.Visible = timed;
        if (!timed)
            RegHide.Pressed = false;
        var found = state.Drivers.Contains(driver);
        RegApply.Disabled = !found || old.Driver == driver && old.Decay == (timed ? RegDuration.SelectedId : 0) &&
            old.Hidden == RegHide.Pressed;
        var text = !found && GeneticRegulation.Source(driver) is { } source
            ? Loc.GetString("genetics-reg-locked", ("gene", TraitName(source)))
            : Loc.GetString(RegHide.Pressed ? "genetics-reg-conceal" : timed ? "genetics-reg-timed" : "genetics-reg-default");
        RegHint.SetMessage(text);
    }
}
