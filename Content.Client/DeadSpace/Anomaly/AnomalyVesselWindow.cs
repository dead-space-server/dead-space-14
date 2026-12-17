// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.Anomaly;
using Content.Shared.DeadSpace.Anomaly;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Anomaly;

/// <summary>Меню сосуда: двадцать частиц и выпадающий список последствий у каждой.</summary>
public sealed class AnomalyVesselWindow : FancyWindow
{
    private const int UnknownId = -1;

    private readonly Dictionary<AnomalousParticleType, OptionButton> _options = new();
    private readonly RichTextLabel _noAnomaly;
    private readonly Label _progress;
    private readonly ScrollContainer _list;
    private readonly ConfirmButton _extract;

    public event Action<AnomalousParticleType, AnomalyParticleEffect?>? OnMatch;
    public event Action? OnExtract;
    public event Action? OnServer;

    public AnomalyVesselWindow()
    {
        Title = Loc.GetString("anomaly-vessel-window-title");
        SetSize = new Vector2(460, 620);
        MinSize = new Vector2(400, 360);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(8),
            SeparationOverride = 6,
        };
        var hint = new RichTextLabel();
        hint.SetMessage(Loc.GetString("anomaly-vessel-window-hint"));
        root.AddChild(hint);

        _noAnomaly = new RichTextLabel { VerticalExpand = true };
        _noAnomaly.SetMessage(Loc.GetString("anomaly-vessel-window-no-anomaly"));
        root.AddChild(_noAnomaly);

        var rows = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 2 };
        foreach (var type in AnomalyParticles.Types)
        {
            rows.AddChild(MakeRow(type));
        }

        _list = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _list.AddChild(rows);
        root.AddChild(_list);

        _progress = new Label();
        root.AddChild(_progress);

        var server = new Button { Text = Loc.GetString("anomaly-vessel-window-server"), HorizontalExpand = true };
        server.OnPressed += _ => OnServer?.Invoke();
        _extract = new ConfirmButton
        {
            Text = Loc.GetString("anomaly-vessel-window-extract"),
            ConfirmationText = Loc.GetString("anomaly-vessel-window-extract-confirm"),
            HorizontalExpand = true,
        };
        _extract.OnPressed += _ => OnExtract?.Invoke();

        var buttons = new BoxContainer { SeparationOverride = 6 };
        buttons.AddChild(server);
        buttons.AddChild(_extract);
        root.AddChild(buttons);
        ContentsContainer.AddChild(root);

        SetState(false, new());
    }

    private BoxContainer MakeRow(AnomalousParticleType type)
    {
        var option = new OptionButton { MinWidth = 220 };
        option.AddItem(Loc.GetString("anomaly-vessel-window-unknown"), UnknownId);
        foreach (var effect in AnomalyParticles.Effects)
        {
            option.AddItem(Loc.GetString(AnomalyParticles.GetLocKey(effect)), (int) effect);
        }

        option.OnItemSelected += args =>
        {
            option.SelectId(args.Id);
            OnMatch?.Invoke(type, args.Id == UnknownId ? null : (AnomalyParticleEffect) args.Id);
        };
        _options[type] = option;

        var row = new BoxContainer();
        row.AddChild(new Label { Text = Loc.GetString(AnomalyParticles.GetLocKey(type)), HorizontalExpand = true });
        row.AddChild(option);
        return row;
    }

    public void SetState(bool hasAnomaly, Dictionary<AnomalousParticleType, AnomalyParticleEffect> matches)
    {
        _noAnomaly.Visible = !hasAnomaly;
        _list.Visible = hasAnomaly;
        _progress.Visible = hasAnomaly;
        _extract.Disabled = !hasAnomaly;
        _progress.Text = Loc.GetString("anomaly-vessel-window-progress", ("count", matches.Count), ("total", AnomalyParticles.Types.Length));

        foreach (var (type, option) in _options)
        {
            option.SelectId(matches.TryGetValue(type, out var effect) ? (int) effect : UnknownId);
        }
    }
}
