// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Corvax.TTS;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class PsychiatrySystem
{
    [Dependency] private TTSSystem _speech = default!;
    [Dependency] private SharedUserInterfaceSystem _cardUi = default!;

    private bool CanHearCard(EntityUid card, EntityUid viewer, SchizophreniaComponent illness)
    {
        return !IsPositronic(viewer) && _cfg.GetCVar(CCCCVars.PsychiatryEnabled) &&
               TryComp<SchizophreniaComponent>(viewer, out var current) && current == illness &&
               illness.VisualEpisode &&
               TryComp<MobStateComponent>(viewer, out var state) && state.CurrentState == MobState.Alive &&
               _cardUi.IsUiOpen(card, InkblotUiKey.Key, viewer);
    }

    private void OnInkblotClosed(Entity<InkblotCardComponent> card, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is not InkblotUiKey.Key || !TryComp<SchizophreniaComponent>(args.Actor, out var illness))
            return;

        illness.Inkblots.Remove(card.Owner);
        if (illness.SpeakingCard == card.Owner)
            illness.SpeakingCard = null;
    }

    internal float InkblotFear(EntityUid patient)
    {
        if (!TryComp<SchizophreniaComponent>(patient, out var illness) || illness.Inkblots.Count == 0 ||
            GetVisualResponse(patient, false) != VisualResponse.Fright)
            return 0f;

        var peak = 0f;
        foreach (var (card, exposure) in illness.Inkblots)
        {
            if (_cardUi.IsUiOpen(card, InkblotUiKey.Key, patient))
                peak = Math.Max(peak, exposure.Fear(Timing.CurTime));
        }

        return peak;
    }

    private void OnInkblotReaction(EntityUid card, InkblotCardComponent component, InkblotReactionMessage message)
    {
        var viewer = message.Actor;
        if (message.UiKey is not InkblotUiKey.Key ||
            !_cardUi.IsUiOpen(card, InkblotUiKey.Key, viewer))
            return;

        var response = GetVisualResponse(viewer, false);
        var now = Timing.CurTime;
        if (TryComp<SchizophreniaComponent>(viewer, out var illness))
        {
            if (message.Reaction == InkblotReaction.Ended)
                illness.Inkblots.Remove(card);
            else if (response == VisualResponse.Fright)
            {
                if (message.Reaction == InkblotReaction.Motion)
                    illness.Inkblots.TryAdd(card, new InkblotExposure(now, false));
                else if (message.Reaction == InkblotReaction.Apparition &&
                         (!illness.Inkblots.TryGetValue(card, out var exposure) || !exposure.Revealed))
                    illness.Inkblots[card] = new InkblotExposure(now, true);
            }
        }

        if (!TryComp<EncephalographSubjectComponent>(viewer, out var subject))
            return;

        switch (message.Reaction)
        {
            case InkblotReaction.Motion when response != VisualResponse.Still && now >= subject.NextMotion:
                subject.NextMotion = now + TimeSpan.FromSeconds(1.3);
                Stimulate(PsychiatryBrainRegion.Vision, response == VisualResponse.Drift ? 0.55f : 0.8f);
                break;
            case InkblotReaction.Apparition when response == VisualResponse.Fright && now >= subject.NextApparition:
                subject.NextApparition = now + TimeSpan.FromSeconds(2);
                Stimulate(PsychiatryBrainRegion.Vision, 1f);
                Stimulate(PsychiatryBrainRegion.Fear, 1f);
                break;
            case InkblotReaction.Whisper when response == VisualResponse.Fright && component.Speaks &&
                illness != null && illness.SpeakingCard == card &&
                now < illness.NextInkblotSpeech:
                illness.SpeakingCard = null;
                Stimulate(PsychiatryBrainRegion.Hearing, 0.92f);
                break;
        }

        void Stimulate(PsychiatryBrainRegion region, float strength)
        {
            var ev = new PsychiatryBrainActivityEvent(region, strength);
            RaiseLocalEvent(viewer, ref ev);
        }
    }

    private async void OnInkblotSpeech(EntityUid card, InkblotCardComponent component, InkblotSpeechRequest request)
    {
        var viewer = request.Actor;
        if (!component.Speaks ||
            !TryComp<SchizophreniaComponent>(viewer, out var illness) ||
            Timing.CurTime < illness.NextInkblotSpeech ||
            !TryComp<ActorComponent>(viewer, out var actor) ||
            !CanHearCard(card, viewer, illness))
            return;

        illness.SpeakingCard = null;
        illness.NextInkblotSpeech = Timing.CurTime + TimeSpan.FromSeconds(6);
        var variant = (byte) _random.Next(1, 4);
        var line = Loc.GetString(component.LineKey(variant));
        var voice = component.Plate is "xi" or "xiii" or "xvi" ? Sex.Female : Sex.Male;
        var session = actor.PlayerSession;
        byte[]? audio = null;
        try
        {
            audio = await _speech.SynthesizeWhisper(line, voice);
        }
        catch (Exception e)
        {
            Log.Warning($"Unable to synthesize inkblot speech: {e.Message}");
        }

        if (session.AttachedEntity != viewer || TerminatingOrDeleted(card) || !CanHearCard(card, viewer, illness))
            return;

        illness.SpeakingCard = card;
        _cardUi.ServerSendUiMessage(card, InkblotUiKey.Key,
            new InkblotSpeechMessage(request.Token, variant, audio), viewer);
    }
}
