// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.UserInterface;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoWikiCatalog;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiWindow
{
    private void Scheme(GizmoBoardLayout layout)
    {
        var board = GizmoHubWindow.Circuit(layout);
        board.HorizontalExpand = true;
        board.SetHeight = 238;
        var panel = Column(6);
        panel.Margin = new Thickness(12, 10);
        Surface(_body, panel, Nav, Edge);
        var header = Row(panel, 12);
        header.AddChild(Line(L("schematic"), Light, _bold, true));
        header.AddChild(Line(Loc.GetString("gizmo-hub-parts") + " " + layout.Parts.Count, Soft));
        header.AddChild(Line(L("copper") + " " + board.CopperUsed, Gold));
        var row = Row(panel, 12);
        row.AddChild(board);
        if (board.Net is not { } net)
            return;
        var legend = Column(5);
        legend.HorizontalExpand = false;
        legend.SetWidth = 222;
        legend.VerticalAlignment = VAlignment.Center;
        row.AddChild(legend);
        legend.AddChild(Line(L("highlight"), Soft, _bold));
        var keys = new Dictionary<int, LinkButton>();
        var twoLayers = layout.Traces.Any(t => t.Layer == 1);
        string LabelFor(GizmoPinRef pin) => layout.Parts[pin.Part].Name + "." + net.Protos[pin.Part]!.Pins[pin.Pin].Name;
        foreach (var id in net.PinNet.Values.Distinct().OrderBy(net.NetKind))
        {
            var pins = net.PinsInNet(id).ToArray();
            if (pins.Length < 2)
                continue;
            var (color, label) = net.NetKind(id) switch
            {
                GizmoPinKind.Positive => (Color.FromHex("#f08e73"), L("positive")),
                GizmoPinKind.Negative => (Sky, L(twoLayers ? "back-layer" : "negative")),
                _ => (Gold, string.Join(" ↔ ", pins.Select(LabelFor))),
            };
            var key = Key(legend, () =>
            {
                board.FocusNet = board.FocusNet == id ? -1 : id;
                board.ActiveLayer = twoLayers && board.FocusNet >= 0 && net.NetKind(id) == GizmoPinKind.Negative
                    ? (byte) 1 : (byte) 0;
                foreach (var (number, button) in keys)
                {
                    button.Active = number == board.FocusNet;
                    button.Refresh();
                }
            }, Tile, true);
            keys.Add(id, key);
            key.ToolTip = string.Join("\n", pins.Select(LabelFor));
            var text = Line(label, color, _mono, true);
            text.Margin = new Thickness(8, 7);
            key.AddChild(text);
        }
    }
}
