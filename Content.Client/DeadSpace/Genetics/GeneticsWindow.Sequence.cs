// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    private readonly GenomeDeckButton[] _sequenceDigits = new GenomeDeckButton[8];
    private readonly GenomeDeckButton[] _beamStrength = new GenomeDeckButton[4];
    private GenomeDeckButton _scattered = default!;
    private GenomeDeckButton _focused = default!;
    private GenomeDeckButton _pulseReverse = default!;
    private GenomeDeckButton _pulseForward = default!;
    private GenomeDeckButton _resumeScanning = default!;
    private int _address = -1;
    private int _bank;
    private int _digit;
    private int _strength = 1;
    private GeneticsBeamMode _focus = GeneticsBeamMode.Focused;
    private bool _openedEditor;
    private bool _resonance;
    private (Guid Request, int Revision, int Address, bool Resonance)? _pendingPulse;

    private void InitializeSequenceEditor()
    {
        SelectionRoute.Connect(GenomeSplicer, SegmentReadout, Views);
        SelectionRoute.Arrived += () =>
        {
            EditorReveal.Expanded = true;
            BeamPreview.Reveal();
        };
        BeamPreview.ContactsReached += FlashSequenceDigits;
        GenomeSplicer.SegmentSelected += address =>
        {
            Views.CurrentTab = DnaTab;
            SelectSegment(address);
        };
        EarlierBank.OnPressed += _ => ChangeBank(-1);
        LaterBank.OnPressed += _ => ChangeBank(1);
        var glyphFont = GeneticsTerminalTheme.PixelFont(22);
        for (var index = 0; index < _sequenceDigits.Length; index++)
        {
            var digit = index;
            var button = new GenomeDeckButton(GenomeConsoleSkin.MonitorBlue, digit + 1, glyphFont)
            {
                MinHeight = 45,
                HorizontalExpand = true,
                ToggleMode = true,
            };
            button.OnPressed += _ =>
            {
                _digit = digit;
                DrawSequenceEditor();
            };
            _sequenceDigits[index] = button;
            SequenceDigits.AddChild(button);
        }

        for (var index = 0; index < 4; index++)
        {
            var level = index + 1;
            _beamStrength[index] = AddControl(BeamStrength, (1 << index).ToString(), GenomeSpliceControl.Copper, () => _strength = level);
        }

        _scattered = AddControl(BeamFocus, Loc.GetString("genetics-beam-wide"), GenomeConsoleSkin.MonitorBlue,
            () => _focus = GeneticsBeamMode.Scattered);
        _focused = AddControl(BeamFocus, Loc.GetString("genetics-beam-tight"), GenomeConsoleSkin.MonitorBlue,
            () => _focus = GeneticsBeamMode.Focused);
        _pulseReverse = AddCommand("genetics-pulse-reverse", GenomeSpliceControl.Copper, () => FirePulse(true), actuator: true);
        _pulseForward = AddCommand("genetics-pulse-forward", GenomeSpliceControl.Amber, () => FirePulse(false), actuator: true);
        _resumeScanning = AddCommand("genetics-sequence-resume", GenomeSpliceControl.Steel, () => SelectSegment(-1));
        _resumeScanning.Margin = new Thickness(5, 0, 0, 0);
        ResonanceButton.OnPressed += _ =>
        {
            _resonance = ResonanceButton.Pressed;
            DrawSequenceEditor();
        };
        DrawSequenceEditor();
    }

    private GenomeDeckButton AddControl(BoxContainer row, string label, Color accent, Action choose)
    {
        var option = new GenomeDeckButton(accent)
        {
            Text = label,
            HorizontalExpand = true,
            MinHeight = 32,
            ToggleMode = true,
        };
        option.OnPressed += _ =>
        {
            choose();
            DrawSequenceEditor();
        };
        row.AddChild(option);
        return option;
    }

    private GenomeDeckButton AddCommand(LocId text, Color accent, Action act, bool actuator = false)
    {
        var button = new GenomeDeckButton(accent, actuator: actuator)
        {
            Text = Loc.GetString(text),
            HorizontalExpand = true,
            MinHeight = 40,
        };
        button.OnPressed += _ => act();
        SequenceCommands.AddChild(button);
        return button;
    }

    private void SelectSegment(int address)
    {
        ClearSequenceFeedback();
        _address = address;
        _digit = 0;
        DrawSequenceEditor();
    }

    private void ChangeBank(int direction)
    {
        _bank += direction;
        SelectSegment(-1);
    }

    private void FirePulse(bool reverse)
    {
        if (_state is not { } state || _pulseForward.Disabled)
            return;

        ClearSequenceFeedback();
        var request = Guid.NewGuid();
        _pendingPulse = (request, state.Revision, _address, _resonance);
        BeamPreview.StartAim(GeneticsPulseRules.AimSeconds(_focus));
        Send(GeneticsAction.PulseSegment, segment: _address, digit: _digit, strength: _strength, focus: _focus,
            reverse: reverse, resonance: _resonance, pulseRequest: request);
        DrawSequenceEditor();
    }

    private void UpdateSequenceDraft(GeneticsState? before, GeneticsState state)
    {
        var sameGenome = before != null && before.Barcode == state.Barcode &&
                         before.SequenceLayoutTag == state.SequenceLayoutTag &&
                         (before.Specimen != null && state.Specimen != null ||
                          state.Plant is { } plant && before.Plant?.Packet == plant.Packet);
        if (!sameGenome || state.Segments.Length == 0)
        {
            _resonance = false;
            _bank = 0;
            _pendingPulse = null;
            BeamPreview.StopAim();
            SelectSegment(-1);
            return;
        }

        if (_pendingPulse is not { } pending || state.Revision == pending.Revision ||
            state.Pulse is { Aiming: true } aim && aim.Request == pending.Request)
            return;

        _pendingPulse = null;
        BeamPreview.StopAim();
        if (state.Pulse is not { Aiming: false, Hit: >= 0 } shot || shot.Request != pending.Request ||
            _address != pending.Address)
            return;

        var scattered = (shot.Contacts & ~(1 << shot.Hit)) != 0;
        var color = scattered || shot.Hit != _digit || pending.Resonance ? GenomeTraceControl.Red : GenomeSpliceControl.Amber;
        BeamPreview.Emit(shot.Hit, shot.Contacts, color);
        GenomeSplicer.Flash();
    }

    private void FlashSequenceDigits(int contacts, Color color)
    {
        for (var index = 0; index < _sequenceDigits.Length; index++)
        {
            if ((contacts & (1 << index)) != 0)
                _sequenceDigits[index].FlashResult(color);
        }
    }

    private void ClearSequenceFeedback()
    {
        BeamPreview.ClearResult();
        foreach (var button in _sequenceDigits)
            button.ClearResult();
    }

    private void DrawSequenceEditor()
    {
        var state = _state;
        var plant = state?.Plant;
        var locked = plant is { ActiveLine: > 0 };
        var count = state?.Segments.Length ?? 0;
        var current = state?.Segments.ElementAtOrDefault(_address);
        var selected = current != null;
        var online = count > 0;
        var busy = _pendingPulse != null || state?.Pulse is { Aiming: true };
        var heat = state?.PulseHeat ?? 0;
        var charges = state?.ResonanceCharges ?? 0;
        var canResonate = state?.CanResonate == true && charges > 0;
        if (!canResonate)
            _resonance = false;

        var firstOpening = selected && Views.CurrentTab == DnaTab && !_openedEditor;
        if (firstOpening)
        {
            _openedEditor = true;
            SelectionRoute.Select(_address);
        }
        else if (!selected || BeamPreview.Segment != _address || Views.CurrentTab != DnaTab)
        {
            SelectionRoute.Select(-1);
            EditorReveal.ShowImmediately(selected);
            BeamPreview.FinishReveal();
        }
        DrawPlantProbe(plant, busy, selected);
        SequenceIdleLabel.Visible = SequenceBackdrop.Visible = !selected && !PlantPanel.Visible;

        SequenceBackdrop.Online = online;
        SequenceIdleLabel.Text = Loc.GetString(locked ? "genetics-seed-locked" :
            plant != null ? "genetics-sequence-search-help" :
            state?.Botanical == true ? "crop-insert" :
            state?.Patient == null ? "genetics-anatomy-awaiting" :
            online ? "genetics-sequence-search-help" : "genetics-anatomy-unavailable");
        ResonanceButton.Visible = !_covert && plant == null && state?.Botanical != true;
        var line = plant?.KnownLines.ElementAtOrDefault(_address) ?? 0;
        SequenceHeading.Text = Loc.GetString(plant == null ? "genetics-pulse-sequence" :
            line > 0 ? $"genetics-crop-{line}" : "genetics-seed-unknown");
        CropRequirement.Visible = false;
        SequenceHeading.ToolTip = plant != null ? SequenceHeading.Text : null;
        if (plant?.Survey is { } survey && line > 0 && !locked)
        {
            var text = Loc.GetString($"crop-effect-{line}") + "\n" +
                Loc.GetString(survey.Qualifies(line) ? "crop-qualified" : "genetics-seed-requirements") +
                "  " + survey.Requirements(line);
            SequenceHeading.ToolTip = text;
            CropRequirement.SetMessage(text);
            CropRequirement.Visible = !SeedPanel.Visible;
        }
        ResonanceButton.Disabled = !selected || busy || !canResonate;
        ResonanceButton.Pressed = _resonance;
        ResonanceButton.Text = Loc.GetString("genetics-resonance-button", ("count", charges));
        ResonanceButton.ToolTip = Loc.GetString(charges > 0 ? "genetics-resonance-ready" : "genetics-resonance-empty");
        var firstAddress = _bank * GenomeSpliceControl.BankSize;
        GenomeSplicer.Online = online;
        GenomeSplicer.VoiceAddress = state?.VoiceAddress ?? -1;
        GenomeSplicer.FirstAddress = firstAddress;
        GenomeSplicer.SegmentCount = Math.Clamp(count - firstAddress, 0, GenomeSpliceControl.BankSize);
        GenomeSplicer.LockedAddress = _address;
        GenomeSplicer.Writing = busy;
        BeamPreview.SetSegment(selected ? _address : -1, firstOpening);
        BeamPreview.Digit = _digit;
        BeamPreview.Strength = _strength;
        BeamPreview.Focus = _focus;
        BeamPreview.Heat = heat;
        BeamPreview.Resonance = _resonance;
        BeamPreview.Writing = busy;
        EarlierBank.Disabled = !online || busy || firstAddress == 0;
        LaterBank.Disabled = !online || busy || firstAddress + GenomeSpliceControl.BankSize >= count;
        BankLabel.Text = online
            ? Loc.GetString("genetics-sequence-bank", ("first", $"{firstAddress:X2}"),
                ("last", $"{Math.Min(count - 1, firstAddress + GenomeSpliceControl.BankSize - 1):X2}"))
            : "-";

        if (online && state?.VoiceAddress is >= 0 and var voice)
        {
            BankLabel.Text += $"  {voice:X2}";
            BankLabel.FontColorOverride = GenomeTraceControl.Red;
            BankLabel.ToolTip = Loc.GetString("genetics-captive-address", ("address", $"{voice:X2}"));
        }
        else
        {
            BankLabel.FontColorOverride = null;
            BankLabel.ToolTip = null;
        }

        SegmentLabel.Text = selected ? Loc.GetString("genetics-sequence-lock", ("address", $"{_address:X2}")) :
            Loc.GetString("genetics-sequence-search");
        SegmentLabel.FontColorOverride = selected ? GenomeConsoleSkin.MonitorBlue :
            online ? GenomeSpliceControl.Scan : GenomeConsoleSkin.Metal;
        SegmentReadout.Accent = SegmentLabel.FontColorOverride ?? GenomeConsoleSkin.Edge;
        _resumeScanning.Disabled = !selected || busy;
        _pulseForward.Disabled = _pulseReverse.Disabled = !selected || busy || locked;
        for (var index = 0; index < _sequenceDigits.Length; index++)
        {
            var button = _sequenceDigits[index];
            button.Text = selected ? current![index].ToString() : "·";
            button.Disabled = !selected || busy;
            button.Pressed = selected && _digit == index;
        }

        for (var index = 0; index < 4; index++)
        {
            _beamStrength[index].Text = GeneticsPulseRules.Step(index + 1, _resonance).ToString();
            _beamStrength[index].Pressed = index + 1 == _strength;
            _beamStrength[index].Disabled = !selected || busy;
        }

        _scattered.Pressed = _focus == GeneticsBeamMode.Scattered;
        _focused.Pressed = _focus == GeneticsBeamMode.Focused;
        _scattered.Disabled = _focused.Disabled = !selected || busy;

        var deviation = GeneticsPulseRules.DeviationChance(heat, _focus);
        if ((state?.Upgrades & 4) == 4)
            deviation /= 2;
        var damage = _resonance ? GeneticsPulseRules.Cellular(_strength, _focus) : GeneticsPulseRules.Radiation(_strength, _focus);
        BeamReadout.Accent = busy ? GenomeSpliceControl.Amber : _resonance ? GenomeTraceControl.Red : GenomeConsoleSkin.Metal;
        if (plant != null)
        {
            SequenceNotice.SetMessage(Loc.GetString(locked ? "genetics-seed-locked" :
                busy ? "genetics-pulse-aiming-heat" : "genetics-seed-aim",
                ("time", GeneticsPulseRules.AimSeconds(_focus).ToString("0.##")), ("heat", heat),
                ("deviation", deviation)), busy ? BeamReadout.Accent : GenomeTraceControl.Ink);
            return;
        }

        SequenceNotice.SetMessage(Loc.GetString(state?.Patient == null ? "genetics-anatomy-awaiting" :
            !online ? "genetics-anatomy-unavailable" :
            !selected ? "genetics-sequence-search-help" :
            busy ? "genetics-pulse-aiming-heat" :
            deviation > 0 ? "genetics-pulse-spread" : "genetics-pulse-precise",
            ("step", GeneticsPulseRules.Step(_strength, _resonance)),
            ("time", GeneticsPulseRules.AimSeconds(_focus).ToString("0.##")), ("damage", damage.ToString("0.##")),
            ("type", Loc.GetString(_resonance ? "genetics-pulse-cellular-damage" : "genetics-pulse-radiation-damage")),
            ("heat", heat), ("miss", deviation / 2), ("scatter", deviation - deviation / 2)),
            _resonance || busy ? BeamReadout.Accent : GenomeTraceControl.Ink);
    }
}
