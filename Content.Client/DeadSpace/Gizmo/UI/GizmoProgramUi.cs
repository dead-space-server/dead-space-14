// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoProgramUi : UIFragment
{
    private BoxContainer? _apps;
    private BoundUserInterface? _pda;

    public override Control GetUIFragmentRoot() => _apps!;

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _pda = userInterface;
        _apps = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };
        UpdateState(new GizmoProgramState(new()));
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (_apps == null || state is not GizmoProgramState list)
            return;
        _apps.RemoveAllChildren();
        _apps.AddChild(new Label { Text = Loc.GetString("gizmo-pda-title"), FontColorOverride = GizmoChrome.Mint });
        if (list.Apps.Count == 0)
            _apps.AddChild(new Label { Text = Loc.GetString("gizmo-pda-empty") });
        foreach (var (id, name) in list.Apps)
            Add(name, id);
        Add(Loc.GetString("gizmo-pda-refresh"), null);
    }

    private void Add(string name, NetEntity? id)
    {
        var key = new Button { Text = name, HorizontalExpand = true };
        key.OnPressed += _ => _pda?.SendMessage(new CartridgeUiMessage(new GizmoProgramMessage(id)));
        _apps?.AddChild(key);
    }
}
