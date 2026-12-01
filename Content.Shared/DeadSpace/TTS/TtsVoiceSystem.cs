// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Content.Shared.Corvax.TTS;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.TTS;

public sealed partial class TtsVoiceSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _configuration = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<TTSComponent, ComponentInit>(OnInit);
    }

    private void OnInit(EntityUid uid, TTSComponent component, ComponentInit args)
    {
        component.ResolveVoicePrototypeId = ResolveVoicePrototypeId;
    }

    private string? ResolveVoicePrototypeId(TTSComponent component)
    {
        var provider = _configuration.GetCVar(TTSProviderCVars.Provider);
        return TTSVoices.Resolve(_prototypes, provider, TTSVoices.GetVoice(component, provider))?.ID;
    }
}
