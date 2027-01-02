// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Anomaly;
using Content.Shared.Singularity.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Anomaly;

[UsedImplicitly]
public sealed class ParticleComboBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ParticleComboWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ParticleComboWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.Configure(EntMan.System<ParticleComboSystem>().HasOmega(Owner), EntMan.HasComponent<EmitterComponent>(Owner));
        _window.OnParticle += particle => SendPredictedMessage(new ParticleComboAddMessage(particle));
        _window.OnReset += () => SendPredictedMessage(new ParticleComboResetMessage());
        _window.OnToggle += () => SendMessage(new ParticleComboToggleMessage());
        Update();
    }

    public override void Update()
    {
        if (EntMan.TryGetComponent<ParticleComboComponent>(Owner, out var combo))
            _window?.SetSlots(combo.Slots);
    }
}
