// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Paper.UI;
using Content.Shared.DeadSpace.Research.Components;
using Content.Shared.Paper;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Content.Shared.Paper.PaperComponent;

namespace Content.Client.DeadSpace.Research;

/// <summary>Обычная бумага, в которую над текстом вставлено поле матрицы.</summary>
[UsedImplicitly]
public sealed class ResearchPrintoutBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private PaperWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PaperWindow>();
        _window.OnSaved += OnTextEntered;

        if (EntMan.TryGetComponent<PaperComponent>(Owner, out var paper))
            _window.MaxInputLength = paper.ContentSize;
        if (EntMan.TryGetComponent<PaperVisualsComponent>(Owner, out var visuals))
            _window.InitVisuals(Owner, visuals);

        InjectHex(_window);
    }

    private void InjectHex(PaperWindow window)
    {
        var inputContainer = window.Input.Parent?.Parent;
        var contentBox = inputContainer?.Parent;
        if (inputContainer == null || contentBox == null)
            return;

        if (!EntMan.TryGetComponent<ResearchPrintoutComponent>(Owner, out var comp) || comp.Tech == null)
            return;

        var hex = new HexGridControl
        {
            ReadOnly = true,
            PaperMode = true,
            HorizontalAlignment = Control.HAlignment.Center,
        };
        hex.SetBoard(comp.Board, comp.Placement, comp.Board == null);

        contentBox.AddChild(hex);
        var idx = inputContainer.GetPositionInParent();
        for (var i = 0; i < contentBox.ChildCount; i++)
        {
            if (contentBox.GetChild(i) is RichTextLabel)
            {
                idx = i;
                break;
            }
        }
        hex.SetPositionInParent(idx);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        _window?.Populate((PaperBoundUserInterfaceState) state);
    }

    private void OnTextEntered(string text)
    {
        SendMessage(new PaperInputTextMessage(text));

        if (_window != null)
        {
            _window.Input.TextRope = Rope.Leaf.Empty;
            _window.Input.CursorPosition = new TextEdit.CursorPos(0, TextEdit.LineBreakBias.Top);
        }
    }
}
