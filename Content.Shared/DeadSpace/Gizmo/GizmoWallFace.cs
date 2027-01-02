// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Globalization;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[Serializable, NetSerializable]
public sealed record GizmoWallGrid(int Columns, int Rows, int Group, string[] Tiles, string Data, int Selected);

[Serializable, NetSerializable]
public sealed record GizmoWallFace(
    string Theme, string Background, bool Glow, bool Marquee,
    string Heading, string HeadingColor, string Value, string ValueColor, string Detail,
    string Icon, int Percent, bool Chart, int Width, int Height, GizmoFigure[]? Figures = null, GizmoArcadeFrame? Arcade = null, GizmoWallGrid? Grid = null,
    NetEntity? Camera = null)
{
    public static GizmoWallFace? Read(GizmoLayout layout, string page, Func<string, string> read, NetEntity? camera = null)
    {
        if (!layout.PublicWall || layout.Mode != "shared")
            return null;

        var heading = "";
        var topColor = "";
        var value = "";
        var color = "";
        var detail = "";
        var icon = "";
        var percent = -1;
        var chart = false;
        var dynamicValue = false;
        var screen = layout.Root.Children.Count == 1 ? layout.Root.Children[0] : null;
        GizmoWidget? active = null;
        var groups = 0;
        void Visit(GizmoWidget item, bool topLevel = false)
        {
            if (item.Page != "" && item.Page != page || item.Input ||
                item.Kind == "when" && read(item.Binding) != item.Match)
                return;
            if (topLevel)
            {
                active = item;
                groups++;
            }
            switch (item.Kind)
            {
                case "icon" when icon == "":
                    icon = item.Caption;
                    break;
                case "meter" or "progress" or "chart" when percent < 0:
                    var number = item.Binding == "" ? "" : read(item.Binding);
                    if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var level) &&
                        double.IsFinite(level))
                    {
                        percent = (int) Math.Round(Math.Clamp(level / item.Max, 0, 1) * 100);
                        chart = item.Kind == "chart";
                    }
                    break;
                case "heading" or "text" or "readout" or "lamp":
                    var bound = item.Binding != "";
                    var text = bound ? item.Reading(read(item.Binding)) : item.Caption;
                    if (text.Length == 0 || !GizmoLayout.PlainText(text))
                        return;
                    if (text.Length > 48)
                        text = text[..48];
                    if (heading == "" && (item.Kind == "heading" || !bound))
                    {
                        heading = text;
                        topColor = item.Color;
                    }
                    else if (value == "" || bound && !dynamicValue)
                    {
                        value = text;
                        color = item.Color;
                        dynamicValue = bound;
                        detail = "";
                    }
                    else if (detail == "" && (!dynamicValue || bound))
                        detail = text;
                    break;
            }
            foreach (var child in item.Children)
                Visit(child, item == screen);
        }

        Visit(layout.Root);
        if (camera != null)
            return new GizmoWallFace(layout.Theme, layout.Background, true, false, "", "", "", "", "", "", -1, false,
                layout.Width, layout.Height, Camera: camera);
        if (value == "" && percent >= 0)
            value = percent.ToString(CultureInfo.InvariantCulture) + "%";
        if (heading == "" && value == "" && icon == "")
            return null;
        var background = layout.Background;
        if (background == "" && groups == 1 && active is
            { Kind: "when", Children: [{ Kind: "column", Background: var fill }] })
        {
            background = fill switch
            {
                "green" => "lit-green",
                "red" => "lit-red",
                "gold" => "lit-gold",
                "blue" => "lit-blue",
                _ => fill,
            };
        }
        return new GizmoWallFace(layout.Theme, background, layout.Glow, layout.Marquee, heading,
            topColor, value, color, detail, icon, percent, chart, layout.Width, layout.Height);
    }

    public static GizmoWallFace Game(GizmoMatchView frame, int width, int height)
    {
        var figures = frame.Figures.Length <= 12 ? frame.Figures : frame.Figures[..12];
        return new GizmoWallFace("arcade", "", true, false, "", "", frame.Score.ToString(CultureInfo.InvariantCulture),
            frame.Over ? frame.Won ? "green" : "red" : "white", "", "", -1, false, width, height, figures, frame.Arcade);
    }

    public bool Matches(GizmoWallFace? other)
    {
        if (Figures == null || other?.Figures == null)
            return Equals(other);
        return (this with { Figures = other.Figures }) == other && Figures.AsSpan().SequenceEqual(other.Figures);
    }
}
