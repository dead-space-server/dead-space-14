// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chat;
using Content.Shared.DeadSpace.Barks;
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Barks;

/// <summary>
/// Gives spawned characters the voice from their profile, and tells everyone within earshot when one of them talks.
/// The listeners' clients do the babbling.
/// </summary>
public sealed partial class BarkSystem : EntitySystem
{
    /// <summary>
    /// How far a whisper's babble carries.
    /// </summary>
    private const float WhisperRange = SharedChatSystem.WhisperMuffledRange / 2f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private INetConfigurationManager _netCfg = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, BarkCVars.Enabled, value => _enabled = value, true);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawned);
        SubscribeLocalEvent<BarkComponent, EntitySpokeEvent>(OnSpoke);
    }

    /// <summary>
    /// Whether this entity's speech is babbled, for those who hear babble, instead of making the usual speech sound.
    /// </summary>
    public bool Barks(EntityUid uid) => _enabled && HasComp<BarkComponent>(uid);

    /// <summary>
    /// Whether the player wants to hear babble rather than the single speech sound.
    /// </summary>
    public bool HearsBarks(ICommonSession session) => _netCfg.GetClientCVar(session.Channel, BarkCVars.Hear);

    public void ApplyProfile(EntityUid uid, HumanoidCharacterProfile profile)
    {
        if (profile.BarkVoice == BarkSettings.Off)
        {
            RemComp<BarkComponent>(uid);
            return;
        }

        var bark = EnsureComp<BarkComponent>(uid);
        bark.Voice = _prototypes.HasIndex<BarkVoicePrototype>(profile.BarkVoice)
            ? profile.BarkVoice
            : BarkSettings.DefaultVoice(profile.Sex);
        bark.Pitch = BarkSettings.ClampPitch(profile.BarkPitch);
        bark.Speed = BarkSettings.ClampSpeed(profile.BarkSpeed);
    }

    private void OnPlayerSpawned(PlayerSpawnCompleteEvent args)
    {
        ApplyProfile(args.Mob, args.Profile);
    }

    private void OnSpoke(Entity<BarkComponent> ent, ref EntitySpokeEvent args)
    {
        if (!_enabled || string.IsNullOrWhiteSpace(args.Message))
            return;

        var whisper = args.ObfuscatedMessage != null;
        var (syllables, tone) = BarkSettings.Shape(args.Message);
        var ev = new BarkSpokeEvent(GetNetEntity(ent), ent.Comp.Voice, ent.Comp.Pitch, ent.Comp.Speed,
            (byte) syllables, tone, whisper);

        var range = whisper ? WhisperRange : SharedChatSystem.VoiceRange;
        var listeners = Filter.Empty()
            .AddInRange(_transform.GetMapCoordinates(ent), range)
            .RemoveWhere(session => !HearsBarks(session));
        RaiseNetworkEvent(ev, listeners);
    }
}
