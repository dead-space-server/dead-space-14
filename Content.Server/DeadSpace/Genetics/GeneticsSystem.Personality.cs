// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Changeling;
using Content.Shared.Body.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Mind;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    internal void RefreshVoices(AbsorbedVoiceComponent voice)
    {
        if (voice.Console is { } lab && TryComp<GeneticsWorkbenchComponent>(lab, out var workbench))
            Refresh((lab, workbench));
        else if (voice.Captor.IsValid() && TryComp<MindComponent>(voice.Captor, out var mind) && mind.OwnedEntity is { } host)
            RefreshChamber(host);
    }

    private Entity<AbsorbedVoiceComponent>? BufferedVoice(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (lab.Comp.BufferedVoice is { } id && TryComp<AbsorbedVoiceComponent>(id, out var voice) &&
            voice.Console == lab.Owner && EntityManager.System<AbsorbedVoiceSystem>().OwnsVoice(id, voice))
            return (id, voice);
        return null;
    }

    private IEnumerable<Entity<AbsorbedVoiceComponent>> Captives(EntityUid donor)
    {
        var voices = EntityManager.System<AbsorbedVoiceSystem>();
        var query = EntityQueryEnumerator<AbsorbedVoiceComponent>();
        while (query.MoveNext(out var proxy, out var voice))
        {
            if (voices.Host(proxy, voice, allowDead: true) == donor)
                yield return (proxy, voice);
        }
    }

    private int MorphogenicAddress(EntityUid donor)
    {
        return ReadMorphogenicLocus(donor) is { } gene
            ? Array.FindIndex(PulseLayout(donor, false), locus => locus.Trait?.ID == gene)
            : -1;
    }

    private int VoiceLocus(Entity<GeneticsWorkbenchComponent> lab, EntityUid donor)
    {
        if (lab.Comp.Public.Isolated is not { } gene || ReadMorphogenicLocus(donor) != gene)
            return -1;

        return Array.FindIndex(PulseLayout(donor, false), locus => locus.Trait?.ID == gene);
    }

    private GeneticsVoiceInfo? ReadVoices(Entity<GeneticsWorkbenchComponent> lab, EntityUid? donor)
    {
        if (BufferedVoice(lab) is { } buffered)
            return new GeneticsVoiceInfo(-1, [buffered.Comp.Number], buffered.Comp.Printer != null);

        if (donor is not { } host)
            return null;

        var address = VoiceLocus(lab, host);
        if (address < 0)
            return null;

        var numbers = Captives(host).Select(item => item.Comp.Number).Order().ToArray();
        return numbers.Length > 0 ? new GeneticsVoiceInfo(address, numbers, false) : null;
    }

    private Entity<AbsorbedVoiceComponent>? FindVoice(Entity<GeneticsWorkbenchComponent> lab, EntityUid donor, GeneticsMessage pulse)
    {
        if (pulse.UiKey is not GeneticsUiKey.Laboratory || !pulse.Resonance || !pulse.Reverse ||
            pulse.Focus != GeneticsBeamMode.Focused || pulse.Digit != 0 || pulse.Strength != 1 ||
            lab.Comp.ResonanceCharges <= 0 || BufferedVoice(lab) != null ||
            pulse.Segment < 0 || VoiceLocus(lab, donor) != pulse.Segment)
            return null;

        foreach (var voice in Captives(donor))
        {
            if (voice.Comp.Number == pulse.Dose)
                return voice;
        }

        return null;
    }

    private string ExtractVoice(Entity<GeneticsWorkbenchComponent> lab, EntityUid donor, GeneticsMessage pulse)
    {
        if (FindVoice(lab, donor, pulse) is not { } voice)
            return "genetics-voice-missing";

        var shot = ApplyBeam(lab, pulse, 0);
        lab.Comp.ResonanceCharges--;
        lab.Comp.Public.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, false, shot.Hit, shot.Contacts);
        if (shot.OffCenter)
            return "genetics-voice-missed";

        lab.Comp.BufferedVoice = voice.Owner;
        EntityManager.System<AbsorbedVoiceSystem>().Extract(voice.Owner, voice.Comp, lab.Owner);
        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(pulse.Actor)} extracted mind {ToPrettyString(voice.Comp.Victim)} from {ToPrettyString(donor)}");
        return "genetics-voice-buffered";
    }

    internal string GrowVoiceBrain(Entity<GeneticsWorkbenchComponent> lab, EntityUid user)
    {
        if (BufferedVoice(lab) is not { } voice || voice.Comp.Printer != null)
            return "genetics-voice-missing";

        var order = new TissueOrder(voice.Comp.Brain, null, "", Content.Shared.Body.Part.BodyPartType.Other,
            Guid.NewGuid(), "", "", "", Color.White, Voice: voice.Owner);
        if (_incubator.Reserve(lab, GeneticsIncubatorInfo.BrainCost, order) is { } issue)
            return issue;

        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(user)} ordered a new brain for {ToPrettyString(voice.Comp.Victim)}");
        return "genetics-voice-growing";
    }

    private void FinishVoiceBrain(EntityUid brain, EntityUid proxy)
    {
        if (!TryComp<AbsorbedVoiceComponent>(proxy, out var voice) || voice.Console == null ||
            !HasComp<BrainComponent>(brain) || !EntityManager.System<AbsorbedVoiceSystem>().OwnsVoice(proxy, voice))
        {
            QueueDel(brain);
            return;
        }

        var mind = Comp<MindComponent>(voice.Victim);
        if (!string.IsNullOrWhiteSpace(mind.CharacterName))
            _meta.SetEntityName(brain, Loc.GetString("genetics-voice-brain", ("name", mind.CharacterName)));
        _cranialMind.TransferTo(voice.Victim, brain, mind: mind);
        _logs.Add(LogType.Action, LogImpact.High, $"Transferred {ToPrettyString(voice.Victim)} to {ToPrettyString(brain)}");
    }
}
