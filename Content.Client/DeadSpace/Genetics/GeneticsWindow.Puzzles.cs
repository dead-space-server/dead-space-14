// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    private int[] _plantLines = [];
    private readonly PlantStrandDisplay[] _probeFaces = new PlantStrandDisplay[3];
    private readonly GenomeDeckButton[] _probeOptions = new GenomeDeckButton[3];
    private PlantProbe? _lastProbe;

    private void BindPuzzles()
    {
        TopLeft.OnPressed += _ => ShiftFragment(0, true);
        TopRight.OnPressed += _ => ShiftFragment(0, false);
        BottomLeft.OnPressed += _ => ShiftFragment(1, true);
        BottomRight.OnPressed += _ => ShiftFragment(1, false);
        CheckAlignment.OnPressed += _ => Send(GeneticsAction.CheckAlignment, dose: _showSecond ? 2 : 1);
        for (var i = 0; i < _probeOptions.Length; i++)
        {
            var choice = i;
            var button = new GenomeDeckButton(GenomeConsoleSkin.MonitorBlue) { HorizontalExpand = true, MinHeight = 46 };
            var face = new PlantStrandDisplay { Choice = true, HorizontalExpand = true, VerticalExpand = true };
            button.AddChild(face);
            button.OnMouseEntered += _ => PlantStrand.Preview = button.Disabled ? string.Empty : face.Strand;
            button.OnMouseExited += _ => PlantStrand.Preview = string.Empty;
            button.OnPressed += _ =>
            {
                if (_state?.Plant?.Probe is { } current)
                    Send(GeneticsAction.PairPlantFragment, segment: current.Address, digit: choice);
            };
            _probeOptions[i] = button;
            _probeFaces[i] = face;
            ProbeOptions.AddChild(button);
        }
    }

    private void ShiftFragment(int row, bool left) =>
        Send(GeneticsAction.AlignFragment, dose: _showSecond ? 2 : 1, segment: row, reverse: left);

    private void DrawAlignment(FragmentAlignment? alignment, GeneticSpecimen? image)
    {
        AlignmentHint.Visible = alignment != null;
        AlignmentPanel.Visible = CheckRow.Visible = alignment != null &&
            image is { Refined: false, Quality: > FragmentAlignment.ExhaustedQuality };
        if (alignment is not { } board || image is not { } sample)
            return;

        if (!AlignmentPanel.Visible)
        {
            AlignmentHint.SetMessage(Loc.GetString(sample.Refined ? "genetics-align-finished" : "genetics-align-exhausted"));
            return;
        }

        var busy = _pendingPulse != null || _state?.Pulse is { Aiming: true };
        FragmentRows.Alignment = board;
        TopLeft.Disabled = TopRight.Disabled = BottomLeft.Disabled = BottomRight.Disabled = busy;
        CheckAlignment.Disabled = busy || board.Failed;
        AlignmentHint.SetMessage(Loc.GetString(board.Failed ? "genetics-align-failed" :
            sample.Quality < 100 ? "genetics-align-damaged" : "genetics-align-fresh"));
        AlignmentCost.SetMessage(Loc.GetString("genetics-align-risk", ("current", sample.Quality),
            ("next", FragmentAlignment.Degrade(sample.Quality))));
    }

    private void DrawPlantProbe(PlantGenomeInfo? plant, bool busy, bool selected)
    {
        PlantPanel.Visible = !_covert && !selected && plant is { ActiveLine: 0 } candidate &&
                             (candidate.Probe != null || candidate.KnownLines.Any(line => line > 0));
        if (!PlantPanel.Visible || plant is not { } seed)
            return;

        ProbePanel.Visible = seed.Probe != null;
        if (_lastProbe != seed.Probe)
        {
            _lastProbe = seed.Probe;
            PlantStrand.Preview = string.Empty;
        }
        if (seed.Probe is { } probe)
        {
            ProbeCount.Text = Loc.GetString("genetics-probe-count", ("address", $"{probe.Address:X2}"),
                ("n", probe.Number), ("max", PlantProbe.Limit));
            ProbeHint.SetMessage(Loc.GetString("genetics-probe-help"));
            PlantStrand.Strand = probe.Strand;
            PlantStrand.Mismatch = probe.Mismatch;
            MismatchHint.Visible = probe.Mismatch >= 0;
            if (probe.Mismatch >= 0)
            {
                var value = probe.Strand[probe.Mismatch];
                MismatchHint.SetMessage(Loc.GetString("genetics-probe-mismatch", ("position", probe.Mismatch + 1),
                    ("top", value.ToString()), ("bottom", PlantProbe.Partner(value).ToString())));
            }
            for (var i = 0; i < _probeOptions.Length; i++)
            {
                var face = _probeFaces[i];
                face.Strand = probe.Fragment(i);
                face.Rejected = (probe.Rejected & (1 << i)) != 0;
                _probeOptions[i].Disabled = busy || face.Rejected;
                _probeOptions[i].ToolTip = face.Strand;
            }
        }
        else
        {
            ProbeCount.Text = string.Empty;
            ProbeHint.SetMessage(Loc.GetString("genetics-probe-choose"));
        }

        if (!_plantLines.SequenceEqual(seed.KnownLines))
        {
            _plantLines = seed.KnownLines.ToArray();
            PlantResults.RemoveAllChildren();
            for (var i = 0; i < _plantLines.Length; i++)
            {
                if (_plantLines[i] == 0)
                    continue;
                var address = i;
                var name = Loc.GetString($"genetics-crop-{_plantLines[i]}");
                var button = new GenomeDeckButton(GenomeSpliceControl.Scan)
                {
                    Text = $"{address:X2}   {name}",
                    ToolTip = seed.Survey?.Requirements(_plantLines[i]) ?? name,
                    HorizontalExpand = true,
                    MinHeight = 32,
                    TextAlign = Label.AlignMode.Left,
                };
                button.OnPressed += _ =>
                {
                    _bank = address / GenomeSpliceControl.BankSize;
                    _strength = 4;
                    _focus = GeneticsBeamMode.Focused;
                    SelectSegment(address);
                };
                PlantResults.AddChild(button);
            }
        }

        foreach (var child in PlantResults.Children)
        {
            if (child is GenomeDeckButton button)
                button.Disabled = busy;
        }
    }
}
