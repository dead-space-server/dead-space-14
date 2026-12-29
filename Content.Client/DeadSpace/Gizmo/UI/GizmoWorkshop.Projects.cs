// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Arcade;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWorkshop
{
    internal void State(GizmoTerminalBoundUserInterfaceState terminal, bool active)
    {
        _ready = active;
        _inserted = terminal.HasGame;
        _cart = terminal.GameSource;
        _save.Disabled = !active;
        _read.Disabled = !active || !_inserted || _cart.Length == 0;
        _write.Disabled = _eject.Disabled = !active || !_inserted;
        _cartridge.Text = L(!_inserted ? "nocart" : _cart.Length == 0 ? "empty" : "recorded");
        if (_epoch != terminal.CartridgeEpoch)
        {
            _epoch = terminal.CartridgeEpoch;
            _confirm = "";
            if (_writing != "")
                Note(L(_writing == _cart ? "written" : "changed"), _writing != _cart);
            _writing = "";
        }
        if (!active)
        {
            _hub?.Close();
            _packages.Clear();
            Note(L("occupied"), true);
            return;
        }
        if (terminal.Errors.Count != 0)
        {
            _writing = "";
            Note(terminal.Errors[0], true);
        }
    }

    private GizmoHubWindow? _hub;
    private readonly List<GizmoNugget> _packages = [];
    private string Packed(string text) => GizmoLibrary.Pack(text, _packages, true);

    internal void Receive(GizmoHubResult result)
    {
        if (_ready && result.Packages != null)
        {
            if (!result.AppendPackages)
                _packages.Clear();
            _packages.AddRange(result.Packages);
            if (_work.Visible)
                _refresh = 0.1f;
        }
        _hub?.Receive(result);
        _map?.ReceiveHub(result);
    }

    private void OpenHub() => OpenHub(false);

    private void OpenHub(bool learn)
    {
        if (!_ready || _work.Visible && !SyncMap())
            return;
        _hub?.Close();
        _hub = new GizmoHubWindow(_work.Visible ? "pixel" : "", _work.Visible ? _name.Text : "",
            q => Send?.Invoke(q),
            kind =>
            {
                if (!_work.Visible || !SyncMap() || !GizmoProject.Fits(Source))
                    return null;
                var text = kind == "lib" ? GizmoProject.Separate(_stages[_stage]).Body : Source;
                return new GizmoHubRequest("commit") { Text = text };
            },
            result =>
            {
                if (!_ready || result.Item?.Kind is not ("game" or "map") || !GizmoProject.Fits(result.Text))
                    return false;
                Begin(result.Text, result.Item.Name);
                return true;
            });
        _hub.Saved = q =>
        {
            if (q.Kind != "game")
                return;
            _name.Text = q.Name;
            _clean = q.Text;
            Note(L("saved") + "   " + q.Name);
            Meter();
        };
        _hub.OnClose += () => _hub = null;
        _hub.OpenCentered();
        _hub.Start(learn ? "learn" : "");
    }

    private void ReadCart()
    {
        if (!_inserted || _cart == "" || _work.Visible && (!SyncMap() || Source != _clean && !Confirm("discard")))
            return;
        Begin(_cart, "");
    }

    private void Build()
    {
        if (!_ready || !_inserted || !Check() || _cart != "" && !Confirm("rewrite"))
            return;
        _writing = Packed(Source);
        Send?.Invoke(new GizmoTerminalWriteGameMessage(_writing)
        {
            CartridgeEpoch = _epoch,
            Overwrite = _cart != "",
        });
        Note(L("writing"));
    }
}
