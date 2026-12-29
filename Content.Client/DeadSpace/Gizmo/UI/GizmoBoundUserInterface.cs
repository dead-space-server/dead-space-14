// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Gizmo.UI;

public abstract class GizmoBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private BaseWindow? _active;

    protected sealed override void Open()
    {
        base.Open();
        if (_active?.Parent == null && EntMan.HasComponent<UserInterfaceComponent>(Owner))
            OpenWindow();
    }

    protected abstract void OpenWindow();

    protected T CreateGizmoWindow<T>() where T : BaseWindow, new()
    {
        var window = this.CreateDisposableControl<T>();
        _active = window;
        window.OnClose += Close;
        EntMan.System<GizmoWindowSystem>().Show(Owner, UiKey, window);
        return window;
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing && _active is { } window)
            {
                _active = null;
                window.OnClose -= Close;
                window.Close();
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}

public sealed partial class GizmoWindowSystem : EntitySystem
{
    private readonly Dictionary<EntityUid, Dictionary<Enum, Vector2>> _positions = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<UserInterfaceComponent, ComponentRemove>((uid, _, _) => _positions.Remove(uid));
    }

    internal void Show(EntityUid owner, Enum key, BaseWindow window)
    {
        var positions = _positions.GetOrNew(owner);
        window.OnClose += () => positions[key] = window.Position;
        if (positions.TryGetValue(key, out var position))
            window.Open(position);
        else
            window.OpenCentered();
    }
}
