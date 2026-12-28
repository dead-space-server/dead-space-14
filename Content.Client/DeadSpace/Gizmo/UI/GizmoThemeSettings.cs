// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoThemeSettings : BoxContainer
{
    private readonly IConfigurationManager _config = IoCManager.Resolve<IConfigurationManager>();
    private readonly List<Label> _headings = new();
    private readonly List<(GizmoInk Ink, Label Name, Label Value)> _rows = new();
    private readonly List<(int Index, StyleBoxFlat Box)> _presets = new();
    private readonly List<(GizmoInk Ink, int Choice, PanelContainer Button, StyleBoxFlat Box, Label Mark)> _swatches = new();
    private bool _changed;

    public static void Load()
    {
        var config = IoCManager.Resolve<IConfigurationManager>();
        GizmoTermTheme.Restore(config.GetCVar(GizmoCVars.TerminalTheme));
    }

    private void Store()
    {
        _config.SetCVar(GizmoCVars.TerminalTheme, GizmoTermTheme.Save());
        _changed = true;
    }

    public void SaveIfChanged()
    {
        if (!_changed)
            return;

        _config.SaveToFile();
        _changed = false;
    }

    public GizmoThemeSettings(Font font)
    {
        Orientation = LayoutOrientation.Horizontal;
        SeparationOverride = 26;
        Margin = new Thickness(18, 12);
        HorizontalExpand = true;
        var left = new BoxContainer { Orientation = LayoutOrientation.Vertical, MinWidth = 390, SeparationOverride = 6 };
        var right = new BoxContainer { Orientation = LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 6 };
        AddChild(left);
        AddChild(right);
        left.AddChild(Heading("light themes", font));
        left.AddChild(Presets(true, font));
        left.AddChild(Heading("dark themes", font));
        left.AddChild(Presets(false, font));
        left.AddChild(Heading("preview", font));
        left.AddChild(new CodeSample(font));
        right.AddChild(Heading("colors", font));
        Row(right, font, GizmoInk.Background, "background");
        Row(right, font, GizmoInk.Text, "shell / text");
        Row(right, font, GizmoInk.Accent, "interface");
        right.AddChild(Heading("code editor", font));
        Row(right, font, GizmoInk.Code, "plain code");
        Row(right, font, GizmoInk.Keyword, "keywords");
        Row(right, font, GizmoInk.Strings, "strings");
        Row(right, font, GizmoInk.Numbers, "numbers");
        Row(right, font, GizmoInk.Comments, "comments");
        Row(right, font, GizmoInk.Lines, "line numbers");
        Row(right, font, GizmoInk.Errors, "errors");
        right.AddChild(Heading("first swatch = theme default    /    click theme to reset", font));
    }

    private Label Heading(string text, Font font)
    {
        var label = new Label { Text = text, FontOverride = font, Margin = new Thickness(0, 8, 0, 2) };
        _headings.Add(label);
        return label;
    }

    private static PanelContainer Clickable(StyleBoxFlat box, Action click)
    {
        var panel = new PanelContainer { PanelOverride = box, MouseFilter = MouseFilterMode.Stop };
        panel.OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;
            args.Handle();
            click();
        };
        return panel;
    }

    private GridContainer Presets(bool light, Font font)
    {
        var grid = new GridContainer { Columns = 3, HSeparationOverride = 6, VSeparationOverride = 6 };
        for (var i = 0; i < GizmoTermTheme.Presets.Length; i++)
        {
            var preset = GizmoTermTheme.Presets[i];
            if (GizmoTermTheme.Light(preset.Background) != light)
                continue;

            var index = i;
            var box = new StyleBoxFlat(preset.Background) { BorderThickness = new Thickness(1) };
            var button = Clickable(box, () =>
            {
                GizmoTermTheme.ApplyPreset(index);
                Store();
            });
            button.HorizontalExpand = true;
            button.MinSize = new Vector2(120, 34);
            button.AddChild(new Label
            {
                Text = preset.Name,
                FontColorOverride = preset.Text,
                FontOverride = font,
                HorizontalAlignment = HAlignment.Center,
                VerticalAlignment = VAlignment.Center,
            });
            grid.AddChild(button);
            _presets.Add((index, box));
        }
        return grid;
    }

    private void Row(BoxContainer parent, Font font, GizmoInk ink, string name)
    {
        var row = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 5, MinHeight = 32 };
        var title = new Label { Text = name, FontOverride = font, MinWidth = 148, VerticalAlignment = VAlignment.Center };
        row.AddChild(title);
        for (var i = -1; i < GizmoTermTheme.SwatchCount; i++)
        {
            var choice = i;
            var box = new StyleBoxFlat { BorderThickness = new Thickness(1) };
            var button = Clickable(box, () =>
            {
                GizmoTermTheme.Choose(ink, choice);
                Store();
            });
            button.MinSize = new Vector2(25, 26);
            button.VerticalAlignment = VAlignment.Center;
            if (i == -1)
                button.Margin = new Thickness(0, 0, 7, 0);
            var mark = new Label
            {
                Text = "x",
                FontOverride = font,
                HorizontalAlignment = HAlignment.Center,
                VerticalAlignment = VAlignment.Center,
            };
            button.AddChild(mark);
            row.AddChild(button);
            _swatches.Add((ink, i, button, box, mark));
        }

        var value = new Label { FontOverride = font, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VAlignment.Center };
        row.AddChild(value);
        _rows.Add((ink, title, value));
        parent.AddChild(row);
    }

    public void RefreshTheme()
    {
        foreach (var heading in _headings)
            heading.FontColorOverride = GizmoTermTheme.Accent;
        foreach (var (index, box) in _presets)
        {
            var selected = index == GizmoTermTheme.Active;
            box.BorderThickness = new Thickness(selected ? 3 : 1);
            box.BorderColor = selected ? GizmoTermTheme.Presets[index].Accent : GizmoTermTheme.Text.WithAlpha(0.35f);
        }
        foreach (var (ink, name, value) in _rows)
        {
            name.FontColorOverride = GizmoTermTheme.Text;
            var color = GizmoTermTheme.Get(ink);
            value.FontColorOverride = ink == GizmoInk.Background ? GizmoTermTheme.Text : color;
            value.Text = color.ToHexNoAlpha();
        }
        foreach (var (ink, choice, button, box, mark) in _swatches)
        {
            var color = GizmoTermTheme.Swatch(ink, choice);
            box.BackgroundColor = color;
            box.BorderColor = GizmoTermTheme.Text.WithAlpha(0.55f);
            mark.Visible = choice == GizmoTermTheme.Choice(ink);
            mark.FontColorOverride = GizmoTermTheme.Light(color) ? Color.Black : Color.White;
            button.ToolTip = (choice < 0 ? "default  " : "") + color.ToHexNoAlpha();
        }
    }

    private sealed class CodeSample(Font font) : Control
    {
        private static readonly string[] Lines =
        {
            "# airlock indicator",
            "on press button1",
            "  out light1 1",
            "  say speaker1 \"Ready!\"",
            "end",
        };

        protected override Vector2 MeasureOverride(Vector2 availableSize) => new(320, font.GetLineHeight(1f) * 7 + 20);

        protected override void Draw(DrawingHandleScreen handle)
        {
            var height = font.GetLineHeight(1f);
            var advance = height * 0.62f;
            for (var i = 0; i < Lines.Length; i++)
            {
                var y = 6 + i * height;
                if (i == 2)
                    handle.DrawRect(new UIBox2(0, y, PixelSize.X, y + height), GizmoTermTheme.Selection);
                handle.DrawString(font, new Vector2(6, y), (i + 1).ToString(), GizmoTermTheme.Muted);
                GizmoCodeEdit.DrawLine(handle, font, Lines[i], 6 + 3 * advance, y, advance);
            }

            var top = 10 + Lines.Length * height;
            handle.DrawRect(new UIBox2(0, top, PixelSize.X, top + 2 * height + 6), GizmoTermTheme.Wash);
            handle.DrawString(font, new Vector2(6, top + 2), "BOARD  NORMAL  demo", GizmoTermTheme.Accent);
            handle.DrawString(font, new Vector2(6, top + 2 + height), "error preview", GizmoTermTheme.Get(GizmoInk.Errors));
        }
    }
}
