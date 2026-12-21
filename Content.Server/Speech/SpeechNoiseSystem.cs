using Content.Server.DeadSpace.Barks; // DS14-barks
using Content.Shared.Chat;
using Content.Shared.Clothing.Components; // DS14
using Content.Shared.DeadSpace.GasMaskDispatch.Components; // DS14
using Content.Shared.Inventory; // DS14
using Content.Shared.Speech;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player; // DS14-barks
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Speech
{
    public sealed partial class SpeechSoundSystem : EntitySystem
    {
        [Dependency] private IGameTiming _gameTiming = default!;
        [Dependency] private IPrototypeManager _protoManager = default!;
        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private SharedAudioSystem _audio = default!;
        [Dependency] private BarkSystem _bark = default!; // DS14-barks
        [Dependency] private InventorySystem _inventory = default!; // DS14

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<SpeechComponent, EntitySpokeEvent>(OnEntitySpoke);
        }

        public SoundSpecifier? GetSpeechSound(Entity<SpeechComponent> ent, string message)
        {
            if (ent.Comp.SpeechSounds == null)
                return null;

            // Play speech sound
            SoundSpecifier? contextSound;
            var prototype = _protoManager.Index<SpeechSoundsPrototype>(GetMaskSpeechSounds(ent) ?? ent.Comp.SpeechSounds); // DS14: gas mask voice

            // Different sounds for ask/exclaim based on last character
            contextSound = message[^1] switch
            {
                '?' => prototype.AskSound,
                '!' => prototype.ExclaimSound,
                _ => prototype.SaySound
            };

            // Use exclaim sound if most characters are uppercase.
            int uppercaseCount = 0;
            for (int i = 0; i < message.Length; i++)
            {
                if (char.IsUpper(message[i]))
                    uppercaseCount++;
            }
            if (uppercaseCount > (message.Length / 2))
            {
                contextSound = prototype.ExclaimSound;
            }

            var scale = (float) _random.NextGaussian(1, prototype.Variation);
            contextSound.Params = ent.Comp.AudioParams.WithPitchScale(scale);
            return contextSound;
        }

        // DS14-start: the radio hiss of security gas masks.
        private ProtoId<SpeechSoundsPrototype>? GetMaskSpeechSounds(EntityUid uid)
        {
            if (!_inventory.TryGetSlotEntity(uid, "mask", out var mask) ||
                !TryComp<GasMaskDispatchComponent>(mask, out var dispatch) ||
                TryComp<MaskComponent>(mask, out var toggle) && toggle.IsToggled)
            {
                return null;
            }

            return dispatch.SpeechSounds;
        }
        // DS14-end

        private void OnEntitySpoke(EntityUid uid, SpeechComponent component, EntitySpokeEvent args)
        {
            if (component.SpeechSounds == null)
                return;

            var currentTime = _gameTiming.CurTime;
            var cooldown = TimeSpan.FromSeconds(component.SoundCooldownTime);

            // Ensure more than the cooldown time has passed since last speaking
            if (currentTime - component.LastTimeSoundPlayed < cooldown)
                return;

            var sound = GetSpeechSound((uid, component), args.Message);
            component.LastTimeSoundPlayed = currentTime;

            // DS14-barks-start: those who hear the babble do not also get the one speech sound.
            // The hiss of a gas mask is heard by everyone.
            if (_bark.Barks(uid) && GetMaskSpeechSounds(uid) == null)
            {
                _audio.PlayEntity(sound, Filter.Pvs(uid).RemoveWhere(_bark.HearsBarks), uid, true);
                return;
            }
            // DS14-barks-end

            _audio.PlayPvs(sound, uid);
        }
    }
}
