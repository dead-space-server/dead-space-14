// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Client.DeadSpace.Barks;
using Content.Shared.DeadSpace.Barks;
using Content.Shared.Preferences;

namespace Content.Client.Lobby.UI;

/// <summary>
/// The character's babble: which voice, how high and how fast, with a button to hear it.
/// </summary>
public sealed partial class HumanoidProfileEditor
{
    private List<BarkVoicePrototype> _barkVoices = new();

    /// <summary>
    /// The id of the "no voice" entry, after the ids of the voices.
    /// </summary>
    private int BarkOffId => _barkVoices.Count;

    private void InitializeBarks()
    {
        _barkVoices = _prototypeManager.EnumeratePrototypes<BarkVoicePrototype>()
            .Where(voice => voice.RoundStart)
            .OrderBy(voice => Loc.GetString(voice.Name))
            .ToList();

        BarkVoiceButton.AddItem(Loc.GetString("humanoid-profile-editor-bark-off"), BarkOffId);
        for (var i = 0; i < _barkVoices.Count; i++)
        {
            BarkVoiceButton.AddItem(Loc.GetString(_barkVoices[i].Name), i);
        }

        BarkVoiceButton.OnItemSelected += args =>
        {
            BarkVoiceButton.SelectId(args.Id);
            SetBark(voice: args.Id == BarkOffId ? BarkSettings.Off : _barkVoices[args.Id].ID);
            UpdateBarkControls();
        };

        BarkPitchSlider.MinValue = BarkSettings.MinPitch;
        BarkPitchSlider.MaxValue = BarkSettings.MaxPitch;
        BarkPitchSlider.OnValueChanged += slider => SetBark(pitch: slider.Value);

        BarkSpeedSlider.MinValue = BarkSettings.MinSpeed;
        BarkSpeedSlider.MaxValue = BarkSettings.MaxSpeed;
        BarkSpeedSlider.OnValueChanged += slider => SetBark(speed: slider.Value);

        BarkPlayButton.OnPressed += _ => PreviewBark();
    }

    private void UpdateBarkControls()
    {
        if (Profile is null)
            return;

        var voice = CurrentBarkVoice(Profile);
        var off = voice == BarkSettings.Off;
        BarkVoiceButton.TrySelectId(off ? BarkOffId : _barkVoices.FindIndex(proto => proto.ID == voice));
        BarkPitchSlider.SetValueWithoutEvent(BarkSettings.ClampPitch(Profile.BarkPitch));
        BarkSpeedSlider.SetValueWithoutEvent(BarkSettings.ClampSpeed(Profile.BarkSpeed));

        BarkVoiceButton.Disabled = _readOnly;
        BarkPitchSlider.Disabled = _readOnly || off;
        BarkSpeedSlider.Disabled = _readOnly || off;
        BarkPlayButton.Disabled = off || _barkVoices.Count == 0;
    }

    /// <summary>
    /// The profile's voice, <see cref="BarkSettings.Off"/>, or the default for the character's sex when it has none yet.
    /// </summary>
    private string CurrentBarkVoice(HumanoidCharacterProfile profile)
    {
        return profile.BarkVoice == BarkSettings.Off || _prototypeManager.HasIndex<BarkVoicePrototype>(profile.BarkVoice)
            ? profile.BarkVoice
            : BarkSettings.DefaultVoice(profile.Sex);
    }

    private void SetBark(string? voice = null, float? pitch = null, float? speed = null)
    {
        if (_readOnly || Profile is null)
            return;

        Profile = Profile.WithBark(
            voice ?? CurrentBarkVoice(Profile),
            BarkSettings.ClampPitch(pitch ?? Profile.BarkPitch),
            BarkSettings.ClampSpeed(speed ?? Profile.BarkSpeed));
        SetDirty();
    }

    private void PreviewBark()
    {
        if (Profile is null || CurrentBarkVoice(Profile) == BarkSettings.Off)
            return;

        _entManager.System<BarkSystem>().Preview(CurrentBarkVoice(Profile), Profile.BarkPitch, Profile.BarkSpeed);
    }
}
