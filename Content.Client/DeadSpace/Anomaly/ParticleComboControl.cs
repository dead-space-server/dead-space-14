// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Anomaly;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Anomaly;

/// <summary>Набор комбинации: сверху частицы, под ними три слота и сброс. Общий для излучателей и сосуда.</summary>
public sealed class ParticleComboControl : BoxContainer
{
    private const float SlotSize = 64f;
    private static readonly Color ParticleColor = Color.FromHex("#6a4fa8");
    private static readonly Color ParticleHoverColor = Color.FromHex("#8468c6");
    private static readonly Color SlotColor = Color.FromHex("#3a3a40");
    private static readonly Color EmptyColor = Color.FromHex("#77777f");

    private readonly Font _font;
    private readonly Label[] _slots = new Label[AnomalyParticles.ComboSize];
    private readonly ContainerButton _omega;
    private readonly Button _reset;

    public event Action<AnomalyParticle>? OnParticle;
    public event Action? OnReset;

    /// <summary>Показывать ли омегу. Она есть только у модернизированного оружия.</summary>
    public bool ShowOmega
    {
        set => _omega.Visible = value;
    }

    public ParticleComboControl()
    {
        _font = new VectorFont(
            IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), 24);
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 10;

        var particles = new BoxContainer { HorizontalAlignment = HAlignment.Center, SeparationOverride = 6 };
        foreach (var particle in AnomalyParticles.Basic)
        {
            particles.AddChild(MakeParticle(particle));
        }

        _omega = MakeParticle(AnomalyParticle.Omega);
        _omega.Visible = false;
        particles.AddChild(_omega);
        AddChild(particles);

        var slots = new BoxContainer { HorizontalAlignment = HAlignment.Center, SeparationOverride = 6 };
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i] = MakeSymbol();
            var slot = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat { BackgroundColor = SlotColor },
                MinSize = new Vector2(SlotSize, SlotSize),
            };
            slot.AddChild(_slots[i]);
            slots.AddChild(slot);
        }

        AddChild(slots);

        _reset = new Button { Text = Loc.GetString("particle-combo-reset"), HorizontalAlignment = HAlignment.Center };
        _reset.OnPressed += _ => OnReset?.Invoke();
        AddChild(_reset);

        SetSlots(Array.Empty<AnomalyParticle>());
    }

    public void SetSlots(IReadOnlyList<AnomalyParticle> particles)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            var filled = i < particles.Count;
            _slots[i].Text = filled ? AnomalyParticles.GetName(particles[i]) : "·";
            _slots[i].FontColorOverride = filled ? Color.White : EmptyColor;
        }

        _reset.Disabled = particles.Count == 0;
    }

    private ContainerButton MakeParticle(AnomalyParticle particle)
    {
        var style = new StyleBoxFlat { BackgroundColor = ParticleColor };
        var button = new ContainerButton
        {
            StyleBoxOverride = style,
            MinSize = new Vector2(SlotSize, SlotSize),
        };
        var symbol = MakeSymbol();
        symbol.Text = AnomalyParticles.GetName(particle);
        button.AddChild(symbol);
        button.OnMouseEntered += _ => style.BackgroundColor = ParticleHoverColor;
        button.OnMouseExited += _ => style.BackgroundColor = ParticleColor;
        button.OnPressed += _ => OnParticle?.Invoke(particle);
        return button;
    }

    private Label MakeSymbol()
    {
        return new Label
        {
            FontOverride = _font,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
    }
}
