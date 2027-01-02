// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.Anomaly;
using Content.Shared.DeadSpace.Anomaly;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Anomaly;

/// <summary>Меню сосуда: комбинация частиц и последствие, которое ей приписывают.</summary>
public sealed class AnomalyVesselWindow : FancyWindow
{
    private const int UnknownId = -1;

    private readonly List<AnomalyParticle> _slots = new();
    private readonly ParticleComboControl _combo = new();
    private readonly OptionButton _effect = new();
    private Dictionary<AnomalousParticleType, AnomalyParticleEffect> _matches = new();
    private readonly RichTextLabel _noAnomaly;
    private readonly Label _progress;
    private readonly BoxContainer _editor;
    private readonly ConfirmButton _extract;

    public event Action<AnomalousParticleType, AnomalyParticleEffect?>? OnMatch;
    public event Action? OnExtract;
    public event Action? OnServer;

    public AnomalyVesselWindow()
    {
        Title = Loc.GetString("anomaly-vessel-window-title");
        SetSize = new Vector2(460, 480);
        MinSize = new Vector2(400, 440);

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

        _combo.OnParticle += particle =>
        {
            AnomalyParticles.Add(_slots, particle);
            UpdateCombo();
        };
        _combo.OnReset += () =>
        {
            _slots.Clear();
            UpdateCombo();
        };

        _effect.AddItem(Loc.GetString("anomaly-vessel-window-unknown"), UnknownId);
        foreach (var effect in AnomalyParticles.Effects)
        {
            _effect.AddItem(Loc.GetString(AnomalyParticles.GetLocKey(effect)), (int) effect);
        }

        _effect.OnItemSelected += args =>
        {
            if (!AnomalyParticles.TryGetType(_slots, out var type))
                return;

            _effect.SelectId(args.Id);
            OnMatch?.Invoke(type, args.Id == UnknownId ? null : (AnomalyParticleEffect) args.Id);
        };

        _editor = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalExpand = true,
            SeparationOverride = 10,
        };
        _editor.AddChild(_combo);
        _editor.AddChild(_effect);
        root.AddChild(_editor);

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

    private void UpdateCombo()
    {
        _combo.SetSlots(_slots);
        var complete = AnomalyParticles.TryGetType(_slots, out var type);
        _effect.Disabled = !complete;
        _effect.SelectId(complete && _matches.TryGetValue(type, out var effect) ? (int) effect : UnknownId);
    }

    public void SetState(bool hasAnomaly, Dictionary<AnomalousParticleType, AnomalyParticleEffect> matches)
    {
        _noAnomaly.Visible = !hasAnomaly;
        _editor.Visible = hasAnomaly;
        _progress.Visible = hasAnomaly;
        _extract.Disabled = !hasAnomaly;
        _progress.Text = Loc.GetString("anomaly-vessel-window-progress", ("count", matches.Count), ("total", AnomalyParticles.Types.Length));

        _matches = matches;
        if (!hasAnomaly)
            _slots.Clear();

        UpdateCombo();
    }
}
