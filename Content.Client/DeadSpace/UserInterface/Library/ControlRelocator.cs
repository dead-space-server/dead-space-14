// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.UserInterface.Library;

/// <summary>
/// Lets a hologram layout borrow the controls of a stock window: <see cref="Move"/> puts a control into a slot of the
/// layout, <see cref="Restore"/> puts every one back where it was, with its layout settings. The window's own code keeps
/// working with the same controls, so a new design needs no changes to it.
/// </summary>
public sealed class ControlRelocator
{
    private readonly List<Moved> _moved = [];

    public void Move(Control control, Control slot, Action<Control>? setup = null)
    {
        if (control.Parent is not { } parent)
            return;

        _moved.Add(new Moved(
            control,
            parent,
            control.GetPositionInParent(),
            control.HorizontalAlignment,
            control.HorizontalExpand,
            control.VerticalExpand,
            control.MinSize));

        control.Orphan();
        slot.AddChild(control);
        setup?.Invoke(control);
    }

    public void Restore()
    {
        // Back in reverse order, so every recorded index is valid again.
        for (var i = _moved.Count - 1; i >= 0; i--)
        {
            var moved = _moved[i];
            var control = moved.Control;
            control.Orphan();
            moved.Parent.AddChild(control);
            control.SetPositionInParent(Math.Min(moved.Index, moved.Parent.ChildCount - 1));
            control.HorizontalAlignment = moved.HorizontalAlignment;
            control.HorizontalExpand = moved.HorizontalExpand;
            control.VerticalExpand = moved.VerticalExpand;
            control.MinSize = moved.MinSize;
        }

        _moved.Clear();
    }

    private readonly record struct Moved(
        Control Control,
        Control Parent,
        int Index,
        Control.HAlignment HorizontalAlignment,
        bool HorizontalExpand,
        bool VerticalExpand,
        Vector2 MinSize);
}
