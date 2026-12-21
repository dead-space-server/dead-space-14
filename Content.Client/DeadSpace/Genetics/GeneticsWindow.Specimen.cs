// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Map;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    [Dependency] private IEntityManager _previewEntities = default!;
    private EntityUid? _specimenDoll;
    private GeneticSpecimen? _previewSpecimen;

    private bool _showSecond;

    private void BindEvidence()
    {
        EvidenceToggle.OnToggled += _ => SelectEvidence(_showSecond);
        EvidenceA.OnPressed += _ => SelectEvidence(false);
        EvidenceB.OnPressed += _ => SelectEvidence(true);
        EvidenceProject.OnPressed += _ => Send(GeneticsAction.ProjectSample, dose: _showSecond ? 2 : 1);
        EvidenceStop.OnPressed += _ => Send(GeneticsAction.ProjectSample);
        EvidencePrint.OnPressed += _ => Send(GeneticsAction.CompareSamples);
        EvidenceClear.OnPressed += _ => Send(GeneticsAction.ClearSamples);
        EvidenceSeparate.OnPressed += _ => Send(GeneticsAction.SeparateSamples);
    }

    private void SelectEvidence(bool second)
    {
        _showSecond = second;
        if (_state != null)
            DrawEvidence(_state);
    }

    private void DrawEvidence(GeneticsState state)
    {
        EvidenceToggle.Visible = !_covert && state.Forensics != null;
        EvidencePanel.Visible = EvidenceFooter.Visible = EvidenceToggle.Visible && EvidenceToggle.Pressed;
        if (state.Forensics is not { } info)
        {
            ShowSpecimen(_covert ? null : state.BloodReport);
            return;
        }

        if (!EvidencePanel.Visible)
        {
            ShowSpecimen(null);
            return;
        }

        _showSecond &= info.Second != null;
        var current = _showSecond ? info.Second : info.First;
        EvidenceA.Disabled = !_showSecond;
        EvidenceB.Disabled = _showSecond || info.Second == null;
        EvidenceCaption.Text = Loc.GetString(_showSecond ? "genetics-evidence-view-b" : "genetics-evidence-view-a");
        EvidenceProject.Text = Loc.GetString(_showSecond ? "genetics-evidence-show-b" : "genetics-evidence-show-a");
        EvidenceProject.Disabled = !info.Online || current?.Species == null || info.Projection == (_showSecond ? 2 : 1);
        EvidenceStop.Visible = info.Projection != 0;
        EvidenceClear.Disabled = info.First == null;
        EvidenceSeparate.Disabled = info.First != null;
        EvidencePrint.Disabled = info.Second == null;
        var guide = Loc.GetString(info.First == null ? "genetics-evidence-guide" : "genetics-evidence-next");
        if (!info.Online)
            guide += "\n" + Loc.GetString(info.Connected ? "genetics-evidence-power" : "genetics-evidence-link");
        else if (info.Projection != 0)
            guide += "\n" + Loc.GetString(info.Projection == 1 ? "genetics-evidence-live-a" : "genetics-evidence-live-b");
        EvidenceGuide.SetMessage(guide);
        DrawAlignment(_showSecond ? info.SecondAlignment : info.FirstAlignment, current);
        ShowSpecimen(current);
        EvidenceDetail.Visible = current != null;
        if (current is { } image)
            EvidenceDetail.SetMessage(GeneticComparison.Details(image));
        EvidenceComparison.Visible = info.Second != null;
        if (info.First is { } a && info.Second is { } b)
            EvidenceComparison.SetMessage(GeneticComparison.Describe(a, b, info.SameSource));
    }

    private void ShowSpecimen(GeneticSpecimen? value)
    {
        if (_previewSpecimen == value)
            return;

        ClearSpecimen();
        _previewSpecimen = value;
        if (value is not { Species: { } id } specimen || !_prototypes.TryIndex<SpeciesPrototype>(id, out var species))
            return;

        var uid = _previewEntities.Spawn(species.DollPrototype, MapCoordinates.Nullspace);
        _specimenDoll = uid;
        if (!_previewEntities.System<GeneticReconstructionSystem>().ApplySpecimen(uid, specimen))
        {
            ClearSpecimen();
            return;
        }
        SpecimenView.SetEntity(uid);
        SpecimenNotes.Text = Loc.GetString("genetics-forensics-notes", ("species", Loc.GetString(species.Name)),
            ("genes", specimen.Acquired), ("edited", specimen.Edited ? "+" : "-"), ("foreign", specimen.Foreign ? "+" : "-"));
        SpecimenRow.Visible = true;
    }

    private void ClearSpecimen()
    {
        SpecimenRow.Visible = false;
        SpecimenView.SetEntity(null);
        if (_specimenDoll is { } uid && _previewEntities.EntityExists(uid))
            _previewEntities.DeleteEntity(uid);
        _specimenDoll = null;
        _previewSpecimen = null;
    }

    protected override void ExitedTree()
    {
        ClearSpecimen();
        base.ExitedTree();
    }
}
