// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoMapWindow
{
    internal Action<GizmoHubRequest>? HubSend;
    private GizmoHubWindow? _libraryWindow;
    internal void CloseLibrary() => _libraryWindow?.Close();
    internal void ReceiveHub(GizmoHubResult result) => _libraryWindow?.Receive(result);

    private void MapLibrary()
    {
        if (HubSend == null || Pending)
            return;
        CloseLibrary();
        _libraryWindow = new GizmoHubWindow("map", "", HubSend,
            _ => new GizmoHubRequest("commit") { Text = CurrentSource },
            result =>
            {
                var old = CurrentSource;
                if (result.Item?.Kind != "map" || result.Text.Length > TextLimit || !LoadDraft(result.Text))
                    return false;
                Remember(old);
                return true;
            });
        _libraryWindow.OnClose += () => _libraryWindow = null;
        _libraryWindow.OpenCentered();
        _libraryWindow.Start();
    }
}
