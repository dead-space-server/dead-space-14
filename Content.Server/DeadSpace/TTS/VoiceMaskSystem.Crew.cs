// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.Corvax.TTS;
using Content.Shared.DeadSpace.TTS;

namespace Content.Server.VoiceMask;

[RegisterComponent]
public sealed partial class StationVoiceListComponent : Component
{
    public readonly Dictionary<uint, (string Name, Dictionary<string, string> Voices)> Entries = new();
}

public sealed partial class VoiceMaskSystem
{
    [Dependency] private StationSystem _voiceStation = default!;
    [Dependency] private CrewManifestSystem _voiceManifest = default!;

    private void InitializeCrewVoices()
    {
        SubscribeLocalEvent<AfterGeneralRecordCreatedEvent>(OnVoiceRecord);
        SubscribeLocalEvent<RecordRemovedEvent>(OnVoiceRecordRemoved);
    }

    private void OnVoiceRecord(AfterGeneralRecordCreatedEvent args)
    {
        if (args.Profile == null)
            return;

        var voices = TTSVoices.Providers.ToDictionary(provider => provider, provider => args.Profile.GetVoice(provider, _proto));
        EnsureComp<StationVoiceListComponent>(args.Key.OriginStation).Entries[args.Key.Id] = (args.Record.Name, voices);
    }

    private void OnVoiceRecordRemoved(RecordRemovedEvent args)
    {
        if (TryComp<StationVoiceListComponent>(args.Key.OriginStation, out var crew))
            crew.Entries.Remove(args.Key.Id);
    }

    private Dictionary<string, string> CrewVoices(EntityUid mask)
    {
        var result = new Dictionary<string, string>();
        if (_voiceStation.GetOwningStation(mask) is not { } station ||
            !TryComp<StationVoiceListComponent>(station, out var crew) ||
            _voiceManifest.GetCrewManifest(station).entries is not { } manifest)
            return result;

        var provider = _cfgManager.GetCVar(TTSProviderCVars.Provider);
        var visible = manifest.Entries.Select(entry => entry.Name).ToHashSet();
        foreach (var (name, voices) in crew.Entries.Values)
        {
            if (visible.Contains(name) && voices.TryGetValue(provider, out var id) &&
                _proto.TryIndex<TTSVoicePrototype>(id, out var voice) && voice.Provider == provider && voice.RoundStart)
                result.TryAdd(name, id);
        }

        return result;
    }
}
