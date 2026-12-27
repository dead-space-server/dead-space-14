// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.DeadSpace.Anomaly;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Anomaly;

/// <summary>Окно М.А.К.А.К. и М.А.Р.Т.Ы.Х.: какой комбинацией стрелять.</summary>
public sealed class ParticleComboWindow : FancyWindow
{
    private readonly ParticleComboControl _combo = new();
    private readonly Label _status = new() { HorizontalAlignment = HAlignment.Center };
    private readonly Button _toggle = new() { Text = Loc.GetString("particle-combo-toggle"), Visible = false };

    public event Action<AnomalyParticle>? OnParticle;
    public event Action? OnReset;
    public event Action? OnToggle;

    public ParticleComboWindow()
    {
        MinSize = new Vector2(400, 320);
        Resizable = false;

        _combo.OnParticle += particle => OnParticle?.Invoke(particle);
        _combo.OnReset += () => OnReset?.Invoke();
        _toggle.OnPressed += _ => OnToggle?.Invoke();

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(12),
            SeparationOverride = 10,
        };
        root.AddChild(_combo);
        root.AddChild(_status);
        root.AddChild(_toggle);
        ContentsContainer.AddChild(root);
    }

    public void Configure(bool omega, bool toggle)
    {
        _combo.ShowOmega = omega;
        _toggle.Visible = toggle;
    }

    public void SetSlots(IReadOnlyList<AnomalyParticle> slots)
    {
        _combo.SetSlots(slots);
        _status.Text = Loc.GetString(slots.Count == AnomalyParticles.ComboSize
            ? "particle-combo-ready"
            : "particle-combo-incomplete");
    }
}
