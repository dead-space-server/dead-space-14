// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Corvax.TTS;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.TTS;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IComponentFactory _componentFactory = default!;

    private V ReadSpeech(Device ent, string part, string field) => field switch
    {
        "voices" => new V(string.Join(",", GizmoPartPrototype.VoicePresets.Keys)),
        "whisper" or "mute" => Setting(ent, part, field),
        "ready" => Flag(_timing.CurTime >= ent.Comp.NextSpeak && _timing.CurTime >= ent.Comp.NextVoice),
        _ => new V(Setting(ent, part, "voice").Text ?? "female"),
    };

    private void WithVoice(Device ent, string part, string text, Action speak)
    {
        var preset = Setting(ent, part, "voice").Text ?? "female";
        if (_timing.CurTime < ent.Comp.NextVoice || text.Length > _config.GetCVar(GizmoCVars.TtsMaxChars) ||
            Setting(ent, part, "mute").Truthy ||
            !ent.Comp.Net.LinkedToProcessor(ent.Comp.Parts[part]) ||
            !GizmoPartPrototype.VoicePresets.TryGetValue(preset, out var id) ||
            !_proto.TryIndex(id, out var source) ||
            !source.TryComp<TTSComponent>(out var profile, _componentFactory) ||
            TTSVoices.GetVoice(profile, _config.GetCVar(TTSProviderCVars.Provider)) is not { } voice)
        {
            speak();
            return;
        }

        if (!TryComp<TTSComponent>(ent, out var speech))
        {
            speech = EnsureComp<TTSComponent>(ent);
            ent.Comp.AddedSpeech = true;
        }

        ent.Comp.NextVoice = _timing.CurTime + TimeSpan.FromSeconds(Math.Max(0, _config.GetCVar(GizmoCVars.TtsCooldown)));
        var previous = speech.VoiceOverride;
        try
        {
            speech.VoiceOverride = voice;
            speak();
        }
        finally
        {
            speech.VoiceOverride = previous;
        }
    }
}
