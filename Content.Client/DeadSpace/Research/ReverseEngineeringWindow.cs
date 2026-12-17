// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.DeadSpace.Research;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Research;

public sealed class ReverseEngineeringWindow : FancyWindow
{
    private readonly RichTextLabel _item = new();
    private readonly RichTextLabel _status = new();
    private readonly ConfirmButton _study;
    private readonly ConfirmButton _dismantle;

    public event Action<bool>? OnStart;
    public event Action? OnServer;

    public ReverseEngineeringWindow()
    {
        Title = Loc.GetString("reverse-engineering-window-title");
        SetSize = new Vector2(420, 260);
        MinSize = new Vector2(360, 240);

        var hint = new RichTextLabel { VerticalExpand = true, VerticalAlignment = VAlignment.Bottom };
        hint.SetMessage(Loc.GetString("reverse-engineering-window-hint"));
        _study = new ConfirmButton { Text = Loc.GetString("reverse-engineering-window-study"), HorizontalExpand = true };
        _study.OnPressed += _ => OnStart?.Invoke(false);
        _dismantle = new ConfirmButton { Text = Loc.GetString("reverse-engineering-window-dismantle"), HorizontalExpand = true };
        _dismantle.OnPressed += _ => OnStart?.Invoke(true);
        var server = new Button { Text = Loc.GetString("research-printer-server") };
        server.OnPressed += _ => OnServer?.Invoke();

        var buttons = new BoxContainer { SeparationOverride = 6 };
        buttons.AddChild(_study);
        buttons.AddChild(_dismantle);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(8),
            SeparationOverride = 6,
        };
        root.AddChild(_item);
        root.AddChild(_status);
        root.AddChild(hint);
        root.AddChild(buttons);
        root.AddChild(server);
        ContentsContainer.AddChild(root);
    }

    public void Update(ReverseEngineeringBuiState state)
    {
        _item.SetMessage(state.Item == null
            ? Loc.GetString("reverse-engineering-window-empty")
            : Loc.GetString("reverse-engineering-window-item", ("item", state.Item)));

        var status = state switch
        {
            { Item: null } => null,
            { Processing: true } => "reverse-engineering-window-processing",
            { CanStudy: true } => "reverse-engineering-window-new",
            { Studied: true } => "reverse-engineering-window-known",
            _ => "reverse-engineering-window-unknown",
        };
        _status.SetMessage(status == null ? string.Empty : Loc.GetString(status));
        _study.Disabled = state.Processing || !state.CanStudy;
        _dismantle.Disabled = state.Processing || !state.CanDismantle;
    }
}
