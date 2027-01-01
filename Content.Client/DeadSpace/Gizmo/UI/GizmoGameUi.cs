// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.UserInterface.Fragments;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoGameUi : UIFragment
{
    private GizmoGameBoard? _board;
    private Control? _root;
    private string _loaded = "\0";

    public override Control GetUIFragmentRoot()
    {
        return _root!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _board = new GizmoGameBoard();
        _root = _board.WithCampaignControls();
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not GizmoGameUiState game || _board == null || game.Source == _loaded)
            return;

        _loaded = game.Source;
        _board.Play(game.Source);
    }
}
