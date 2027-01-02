// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoWikiCatalog;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiWindow
{
    internal static Texture? ItemIcon(string id, out Color tint)
    {
        tint = Color.White;
        if (!IoCManager.Resolve<IPrototypeManager>().TryIndex<EntityPrototype>(id, out var item) ||
            !item.Components.TryGetValue("Sprite", out var entry) || entry.Component is not SpriteComponent sprite)
            return null;
        tint = sprite.Color;
        if (sprite.Icon is { } icon)
            return icon.Default;
        return IoCManager.Resolve<IEntitySystemManager>().TryGetEntitySystem<SpriteSystem>(out var sprites)
            ? sprites.GetPrototypeIcon(id).Default
            : null;
    }

    private static Control PartIcon(Part part, int size)
    {
        var texture = ItemIcon(part.Type.Item, out var tint);
        if (texture == null)
            return new Symbol("parts", Gold, size);
        return new TextureRect
        {
            Texture = texture,
            Modulate = tint,
            SetSize = new Vector2(size),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            MouseFilter = MouseFilterMode.Ignore,
            VerticalAlignment = VAlignment.Center,
        };
    }

    private void Note(string label, string text, Color accent, bool highlight = false)
    {
        if (text.Length == 0)
            return;
        var col = Column(5);
        if (highlight)
        {
            col.Margin = new Thickness(14, 11);
            Surface(_body, col, Color.FromHex("#102d32")).PanelOverride =
                Border(Color.FromHex("#102d32"), accent, new Thickness(3, 0, 0, 0));
        }
        else
            _body.AddChild(col);
        col.AddChild(Line(L(label), accent, _bold));
        Paragraph(col, text, Light);
    }

    private void ComponentPage(Page page, Part part)
    {
        var description = page.Body.Split('\n', 2);
        Note("purpose", description[0], Accent, true);
        Note("usage", description.ElementAtOrDefault(1) ?? "", Sky);
        var pins = string.Join("   ", part.Type.Pins.Select(pin => pin.Name));
        Note("connection", pins, Gold);
        if (part.Installed.Length > 0)
            Note("installed", string.Join("\n", part.Installed), Gold);
        Note("commands", part.Commands.Replace("   ", "\n"), Violet);
        Note("fields", part.Fields.Replace(" ", "   "), Sky);
        Code(page.Source, "");
        if (part.Details.Length > 0)
            Note("details", string.Join("\n", part.Details), Soft);
    }

    private void FunctionPage(Page page)
    {
        var description = page.Body.Split('\n', 3);
        Note("purpose", description[0], Accent, true);
        if (page.Signature.Length > 36)
            Note("syntax", page.Signature.Replace("   ", "\n"), Violet);
        Note("arguments", description.ElementAtOrDefault(1) ?? "", Sky);
        if (description.Length > 2)
            Note("limits-note", description[2], Gold);
        Code(page.Source, "", page.Family == "gamequeries");
    }

    private void Preview(string layout)
    {
        if (!GizmoLayout.TryParse(layout, out var panel, out _, true))
            return;
        var block = Column(8);
        block.Margin = new Thickness(14, 10, 14, 14);
        Surface(_body, block, Nav, Edge);
        var bar = Row(block, 8);
        bar.AddChild(Line(L("preview"), Accent, _bold, true));
        if (panel.Elements.Any(w => w.Kind is "map" or "portrait" or "slot") &&
            !IoCManager.Resolve<IEntitySystemManager>().TryGetEntitySystem<SharedTransformSystem>(out _))
        {
            Paragraph(block, L("world-preview"), Soft);
            return;
        }
        var values = GizmoHubWindow.SampleValues(panel);
        var pane = new GizmoWidgetPane
        {
            ReturnMeasure = true, MaxHeight = 240, VerticalExpand = false, HScrollEnabled = false,
        };
        if (panel.Elements.Any(w => w.Kind is "map" or "portrait") &&
            IoCManager.Resolve<IPlayerManager>().LocalEntity is { } viewer)
        {
            pane.Device = viewer;
            values["$self"] = IoCManager.Resolve<IEntityManager>().GetNetEntity(viewer).ToString();
        }
        foreach (var element in panel.Elements)
        {
            if (element.Kind == "sprite" && ItemIcon(element.Source, out _) is { } texture)
                pane.PreviewIcon = (element.Source, texture);
            if (element.Kind == "ledger")
                values["$ledger"] = L("example-ledger");
            if (element.Binding != "")
            {
                values[element.Binding] = element.Binding switch
                {
                    "pulse" => "76",
                    "oxygen" => "21%",
                    "pressure" => "101",
                    "count" => "7",
                    "status" => "OK",
                    "temp" => "22",
                    "tint" => "#60E5CB",
                    _ => values.GetValueOrDefault(element.Binding, ""),
                };
            }
        }
        var page = panel.FirstPage;
        void DrawPage() => pane.Display(new GizmoPanelView(layout, page, values, false, 0), panel);
        if (panel.Pages.Count > 1)
        {
            var pages = panel.Pages.ToArray();
            var menu = new OptionButton();
            for (var i = 0; i < pages.Length; i++)
                menu.AddItem(pages[i], i);
            menu.SelectId(Math.Max(0, Array.IndexOf(pages, page)));
            menu.OnItemSelected += e =>
            {
                menu.SelectId(e.Id);
                page = pages[e.Id];
                DrawPage();
            };
            bar.AddChild(menu);
        }
        if (values.Count > 0)
            bar.AddChild(Line(Loc.GetString("gizmo-hub-samples"), Soft, _small));
        DrawPage();
        block.AddChild(pane);
    }
}
