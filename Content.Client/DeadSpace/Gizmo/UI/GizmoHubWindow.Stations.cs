// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    private sealed class Plot(GizmoStationPoint[] points) : Control
    {
        public GizmoStationPoint? Active;
        public Action<GizmoStationPoint>? Select;
        private readonly Dictionary<GizmoStationPoint, Vector2> _dots = new();

        protected override void KeyBindDown(GUIBoundKeyEventArgs args)
        {
            base.KeyBindDown(args);
            if (args.Function != Robust.Shared.Input.EngineKeyFunctions.UIClick || _dots.Count == 0)
                return;
            var hit = _dots.MinBy(p => Vector2.DistanceSquared(p.Value, args.RelativePixelPosition));
            if (Vector2.DistanceSquared(hit.Value, args.RelativePixelPosition) <= 144)
                Select?.Invoke(hit.Key);
        }

        protected override void Draw(DrawingHandleScreen h)
        {
            base.Draw(h);
            _dots.Clear();
            if (points.Length == 0 || PixelSize.X <= 60 || PixelSize.Y <= 60)
                return;
            var low = new Vector2(points.Min(p => p.X), points.Min(p => p.Y));
            var high = new Vector2(points.Max(p => p.X), points.Max(p => p.Y));
            var center = (low + high) / 2;
            var scale = Math.Min((PixelSize.X - 46) / Math.Max(1f, high.X - low.X),
                (PixelSize.Y - 46) / Math.Max(1f, high.Y - low.Y));
            var half = new Vector2(PixelSize.X, PixelSize.Y) / 2;
            Vector2 Screen(float x, float y) => half + (new Vector2(x, y) - center) * new Vector2(scale, -scale);
            var step = Math.Max(1, (int) Math.Ceiling(36 / scale));
            for (var x = (int) MathF.Floor(low.X / step) * step; x <= high.X; x += step)
            {
                var cell = Screen(x, 0).X;
                h.DrawLine(new(cell, 0), new(cell, PixelSize.Y), x == 0 ? Edge : Tile);
            }
            for (var y = (int) MathF.Floor(low.Y / step) * step; y <= high.Y; y += step)
            {
                var cell = Screen(0, y).Y;
                h.DrawLine(new(0, cell), new(PixelSize.X, cell), y == 0 ? Edge : Tile);
            }
            foreach (var point in points)
            {
                var at = Screen(point.X, point.Y);
                _dots[point] = at;
                h.DrawRect(new UIBox2(at - new Vector2(3), at + new Vector2(3)), Green);
            }
            if (Active == null)
                return;
            var p = Screen(Active.X, Active.Y);
            h.DrawLine(new(0, p.Y), new(PixelSize.X, p.Y), Orange.WithAlpha(0.45f));
            h.DrawLine(new(p.X, 0), new(p.X, PixelSize.Y), Orange.WithAlpha(0.45f));
            h.DrawRect(new UIBox2(p - new Vector2(9), p + new Vector2(9)), Orange, false);
            h.DrawRect(new UIBox2(p - new Vector2(4), p + new Vector2(4)), Orange);
        }
    }

    private void Stations(GizmoHubResult result, int page)
    {
        Navigation("stations");
        var maps = new OptionButton { MinWidth = 300 };
        for (var i = 0; i < result.Stations.Length; i++)
            maps.AddItem(result.Stations[i], i);
        maps.SelectId(page);
        maps.OnItemSelected += e => Ask(new("stations") { Page = e.Id });
        _filters.AddChild(maps);
        _filters.AddChild(Line(result.Map + "     /     " + result.Points.Length + " " + L("points"), Soft, true));
        _filters.AddChild(Line(L("slot"), Soft));
        var slot = new OptionButton { MinWidth = 80 };
        for (var i = 1; i <= 16; i++)
            slot.AddItem(i.ToString(), i);
        slot.SelectId(1);
        _filters.AddChild(slot);
        var menu = Column(8);
        menu.SetWidth = 330;
        _main.AddChild(menu);
        var search = new LineEdit { PlaceHolder = L("point-find"), HorizontalExpand = true };
        menu.AddChild(search);
        _list.HorizontalExpand = true;
        Scroll(menu, _list);
        var surface = Column(12);
        Surface(_main, surface, Tile, 16, true);
        var title = Row(surface);
        var place = Line("", Paper, true, _heading);
        var coords = Line("", Orange, false, _bold);
        title.AddChild(place);
        title.AddChild(coords);
        var plot = new Plot(result.Points)
        {
            VerticalExpand = true, HorizontalExpand = true, MouseFilter = MouseFilterMode.Stop, RectClipContent = true,
        };
        Surface(surface, plot, Ink, 0, true);
        var snippet = Row(surface);
        var code = Line("", Green, true, _mono);
        snippet.AddChild(code);
        var copy = Add(snippet, L("copy"), () =>
        {
            IoCManager.Resolve<IClipboardManager>().SetText(code.Text ?? "");
            _status.Text = L("copied");
        }, true);
        void Choose(GizmoStationPoint? p)
        {
            plot.Active = p;
            copy.Disabled = p == null;
            place.Text = p?.Label ?? L("emptylist");
            coords.Text = p == null ? "" : string.Format(CultureInfo.InvariantCulture, "X  {0:0.###}     Y  {1:0.###}", p.X, p.Y);
            code.Text = p == null ? "" : string.Format(CultureInfo.InvariantCulture, "write gps1 \"grid:{0}\" vector({1:0.###}, {2:0.###})", slot.SelectedId, p.X, p.Y);
            _status.Text = L("point-hint");
        }
        slot.OnItemSelected += e => { slot.SelectId(e.Id); Choose(plot.Active); };
        plot.Select = Choose;
        void Filter()
        {
            _list.RemoveAllChildren();
            var query = search.Text.Trim();
            var points = result.Points.Where(p => p.Label.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (var p in points)
            {
                var button = new ContainerButton { HorizontalExpand = true, StyleBoxOverride = new StyleBoxFlat(Tile) };
                var row = Row(button);
                row.Margin = new Thickness(10, 7, 10, 7);
                row.AddChild(Line(p.Label, Paper, true));
                row.AddChild(Line(string.Format(CultureInfo.InvariantCulture, "{0:0.##}  {1:0.##}", p.X, p.Y), Soft, false, _mono));
                button.OnPressed += _ => Choose(p);
                _list.AddChild(button);
            }
            Choose(points.FirstOrDefault());
        }
        search.OnTextChanged += _ => Filter();
        Filter();
    }
}
