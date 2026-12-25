// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Interaction.Events;
using Content.Shared.Storage.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Movement.Events;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private ChatSystem _vampireChat = default!;
    [Dependency] private SharedAudioSystem _vampireAudio = default!;
    [Dependency] private ActionBlockerSystem _vampireBlocker = default!;

    private static readonly EntProtoId AwakeEyes = "VampireCoffinEyes";
    private static readonly EntProtoId GraveFog = "VampireCoffinFog";
    private static readonly EntProtoId WakeFx = "VampireFxWake";
    private static readonly EntProtoId ImpactFx = "VampireFxImpact";
    private static readonly EntProtoId RiteFx = "VampireFxRite";
    private static readonly EntProtoId ShadowFx = "VampireFxShadow";
    private static readonly EntProtoId VitalFx = "VampireFxVital";
    private static readonly EntProtoId ChainsFx = "VampireFxChain";
    private static readonly EntProtoId BloodbreakFx = "VampireFxBloodbreak";
    private static readonly EntProtoId StringsFx = "VampireFxStrings";
    private static readonly EntProtoId RebirthFx = "VampireFxRebirth";
    private static readonly EntProtoId OmenFx = "VampireFxOmen";
    private static readonly EntProtoId TendrilsFx = "VampireFxTendrils";

    private static readonly SoundSpecifier WakeSound = new SoundPathSpecifier("/Audio/Magic/rumble.ogg");
    private static readonly SoundSpecifier AwakeningOrgan = new SoundPathSpecifier("/Audio/_DeadSpace/Vampire/awakening_organ.ogg");
    private static readonly SoundSpecifier CoffinLidSound = new SoundPathSpecifier("/Audio/Effects/stonedoor_openclose.ogg");
    private static readonly SoundSpecifier EyeSound = new SoundPathSpecifier("/Audio/Voice/Misc/lowHiss1.ogg");
    private static readonly SoundSpecifier FogSound = new SoundPathSpecifier("/Audio/Ambience/Objects/gas_hiss.ogg");
    private static readonly SoundSpecifier BatSound = new SoundPathSpecifier("/Audio/Animals/mouse_squeak.ogg");
    private static readonly SoundSpecifier RiseSound = new SoundPathSpecifier("/Audio/_DeadSpace/Lavaland/Bubblegum/exit_blood.ogg");
    private static readonly SoundSpecifier ImpactSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");
    private static readonly SoundSpecifier RiteSound = new SoundPathSpecifier("/Audio/Magic/staff_animation.ogg");
    private static readonly SoundSpecifier ShadowSound = new SoundPathSpecifier("/Audio/Magic/Eldritch/voidblink.ogg");
    private static readonly SoundSpecifier CurtainSound = new SoundPathSpecifier("/Audio/Effects/teleport_departure.ogg");
    private static readonly SoundSpecifier VitalSound = new SoundPathSpecifier("/Audio/Magic/staff_healing.ogg");
    private static readonly SoundSpecifier SiphonSound = new SoundPathSpecifier("/Audio/Effects/Fluids/blood2.ogg");
    private static readonly SoundSpecifier OmenSound = new SoundPathSpecifier("/Audio/Magic/ethereal_enter.ogg");
    private static readonly SoundSpecifier DrySound = new SoundPathSpecifier("/Audio/Magic/knock.ogg");

    private void InitializePresentation()
    {
        SubscribeLocalEvent<VampireAwakeningComponent, UpdateCanMoveEvent>(OnAwakeningMove);
        SubscribeLocalEvent<VampireAwakeningComponent, InteractionAttemptEvent>(OnAwakeningInteract);
        SubscribeLocalEvent<VampireAwakeningComponent, UseAttemptEvent>(OnAwakeningUse);
        SubscribeLocalEvent<VampireAwakeningComponent, AttackAttemptEvent>(OnAwakeningAttack);
        SubscribeLocalEvent<VampireAwakeningComponent, ComponentShutdown>(OnAwakeningShutdown);
    }

    private static void OnAwakeningMove(Entity<VampireAwakeningComponent> vampire, ref UpdateCanMoveEvent args)
    {
        args.Cancel();
    }

    private static void OnAwakeningInteract(Entity<VampireAwakeningComponent> vampire, ref InteractionAttemptEvent args) =>
        args.Cancelled = true;

    private static void OnAwakeningUse(Entity<VampireAwakeningComponent> vampire, ref UseAttemptEvent args) =>
        args.Cancel();

    private static void OnAwakeningAttack(Entity<VampireAwakeningComponent> vampire, ref AttackAttemptEvent args) =>
        args.Cancel();

    private void OnAwakeningShutdown(Entity<VampireAwakeningComponent> vampire, ref ComponentShutdown args)
    {
        if (vampire.Comp.Eyes is { } eyes)
            QueueDel(eyes);
        if (!TerminatingOrDeleted(vampire.Comp.Coffin))
            _havenAppearance.SetData(vampire.Comp.Coffin, VampireHavenVisuals.AwakeningShadow, false);
    }

    private void PlayMagic(VampireEffect effect, EntityCoordinates position)
    {
        var (sprite, sound, volume) = effect switch
        {
            VampireEffect.Damage or VampireEffect.Drain or VampireEffect.Bloodquake or VampireEffect.Eruption => (BloodbreakFx, SiphonSound, -7f),
            VampireEffect.Puppet or VampireEffect.Lure or VampireEffect.FamiliarPuppet or VampireEffect.Mesmerize or VampireEffect.MassHysteria => (StringsFx, RiteSound, -12f),
            VampireEffect.BloodBond => (RiteFx, SiphonSound, -10f),
            VampireEffect.Tendrils => (TendrilsFx, SiphonSound, -10f),
            VampireEffect.BloodTithe => (BloodbreakFx, SiphonSound, -8f),
            VampireEffect.ScarletSynod => (ChainsFx, RiteSound, -9f),
            VampireEffect.BloodMarch => (RiteFx, RiseSound, -10f),
            VampireEffect.BlindNight => (ShadowFx, ShadowSound, -9f),
            VampireEffect.EternalDarkness => (ShadowFx, ShadowSound, -9f),
            VampireEffect.Rebirth or VampireEffect.DeepMend => (RebirthFx, VitalSound, -8f),
            VampireEffect.Heal or VampireEffect.Sanguine or VampireEffect.Rouse or VampireEffect.Soothe
                => (VitalFx, VitalSound, -11f),
            VampireEffect.Veil => (ShadowFx, CurtainSound, 3f),
            VampireEffect.Cloak or VampireEffect.BatForm or VampireEffect.BloodForm or VampireEffect.Blackout or VampireEffect.Blink or VampireEffect.Recall or VampireEffect.Silence or VampireEffect.StolenWhisper
                => (ShadowFx, ShadowSound, -16f),
            VampireEffect.Repel or VampireEffect.Daze or VampireEffect.DarkTrip or VampireEffect.Dash or VampireEffect.Haste
                => (ImpactFx, ImpactSound, -7f),
            VampireEffect.Command or VampireEffect.Pull or VampireEffect.ShadowSnare
                => (ChainsFx, RiteSound, -10f),
            VampireEffect.Glyph or VampireEffect.Mark or VampireEffect.Slow or VampireEffect.SigilReturn or VampireEffect.BloodDetonation
                => (RiteFx, RiteSound, -10f),
            VampireEffect.LivingRam or VampireEffect.BloodChallenge => (ImpactFx, ImpactSound, -8f),
            VampireEffect.DreadFlight or VampireEffect.VeiledReflex => (ShadowFx, ShadowSound, -11f),
            _ => (OmenFx, OmenSound, -12f),
        };

        SpawnAtPosition(sprite, position);
        _vampireAudio.PlayPvs(sound, position, AudioParams.Default.WithVolume(volume));
    }

    private void PlayDryCast(EntityUid vampire) =>
        _vampireAudio.PlayGlobal(DrySound, vampire, AudioParams.Default.WithVolume(-22f));

    private void PlayStudy(EntityUid vampire) =>
        _vampireAudio.PlayGlobal(OmenSound, vampire, AudioParams.Default.WithVolume(-15f));

    private void PrepareAwakening(EntityUid coffin) =>
        _vampireAudio.PlayPvs(WakeSound, coffin, AudioParams.Default.WithVolume(-11f));

    private void StartAwakening(EntityUid vampire, EntityUid coffin)
    {
        if (Transform(vampire).ParentUid != coffin || !_mobs.IsAlive(vampire) ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) || storage.Open)
            return;

        var awakening = EnsureComp<VampireAwakeningComponent>(vampire);
        awakening.Start = _timing.CurTime;
        awakening.Coffin = coffin;
        Dirty(vampire, awakening);
        _vampireBlocker.UpdateCanMove(vampire);

        _havenAppearance.SetData(coffin, VampireHavenVisuals.AwakeningShadow, true);
        _storage.OpenStorage(coffin, storage, retain: vampire);
        _vampireAudio.PlayPvs(CoffinLidSound, coffin);
        _vampireAudio.PlayGlobal(AwakeningOrgan, vampire, AudioParams.Default.WithVolume(-7f));
    }

    private void AdvanceAwakening(Entity<VampireAwakeningComponent> vampire)
    {
        var scene = vampire.Comp;
        var coffin = scene.Coffin;
        if (TerminatingOrDeleted(coffin) || !_mobs.IsAlive(vampire) ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) || !storage.Open ||
            (scene.Stage < VampireAwakeningStage.Rise && Transform(vampire).ParentUid != coffin))
        {
            EndAwakening(vampire);
            return;
        }

        var seconds = (_timing.CurTime - scene.Start).TotalSeconds;
        var centre = Transform(coffin).Coordinates;
        var opening = centre.Offset(new Vector2(0, -VampireAwakeningComponent.OpeningDrop));
        switch (scene.Stage)
        {
            case VampireAwakeningStage.Lid when seconds >= VampireAwakeningComponent.EyesAt:
                scene.Eyes = SpawnAttachedTo(AwakeEyes, new EntityCoordinates(coffin, Vector2.Zero));
                _vampireAudio.PlayPvs(EyeSound, coffin, AudioParams.Default.WithVolume(-12f));
                scene.Stage = VampireAwakeningStage.Eyes;
                break;
            case VampireAwakeningStage.Eyes when seconds >= VampireAwakeningComponent.FogAt:
                SpillGraveFog(coffin, opening, 9, 0f);
                _vampireAudio.PlayPvs(FogSound, coffin, AudioParams.Default.WithVolume(-10f));
                scene.Stage = VampireAwakeningStage.Fog;
                break;
            case VampireAwakeningStage.Fog when seconds >= VampireAwakeningComponent.BatsAt:
                SpillGraveFog(coffin, opening, 6, 25f);
                ScatterBats(opening, 12, 15f, 0.05f);
                _vampireAudio.PlayPvs(BatSound, coffin, AudioParams.Default.WithVolume(-13f).WithPitchScale(1.35f));
                scene.Stage = VampireAwakeningStage.Bats;
                break;
            case VampireAwakeningStage.Bats when seconds >= VampireAwakeningComponent.RiseAt:
                if (scene.Eyes is { } eyes)
                {
                    QueueDel(eyes);
                    scene.Eyes = null;
                }
                _havenAppearance.SetData(coffin, VampireHavenVisuals.AwakeningShadow, false);
                _storage.Remove(vampire, coffin, storage);
                SpawnAtPosition(WakeFx, opening);
                _vampireAudio.PlayPvs(RiseSound, opening);
                scene.Stage = VampireAwakeningStage.Rise;
                break;
            case VampireAwakeningStage.Rise when seconds >= VampireAwakeningComponent.LineAt:
                if (TryComp<VampireComponent>(vampire, out var role))
                {
                    var line = role.Clan switch
                    {
                        VampireClan.Nosferatu => "vampire-awakening-nosferatu",
                        VampireClan.Brujah => "vampire-awakening-brujah",
                        _ => "vampire-awakening-tremere",
                    };
                    _vampireChat.TrySendInGameICMessage(vampire, Loc.GetString(line), InGameICChatType.Speak,
                        ChatTransmitRange.Normal, checkRadioPrefix: false, ignoreActionBlocker: true);
                }
                scene.Stage = VampireAwakeningStage.Spoken;
                break;
            case VampireAwakeningStage.Spoken when seconds >= VampireAwakeningComponent.Duration:
                EndAwakening(vampire);
                break;
        }
    }

    private void SpillGraveFog(EntityUid coffin, EntityCoordinates opening, int count, float angleOffset)
    {
        for (var i = 0; i < count; i++)
        {
            var direction = Angle.FromDegrees(i * 360f / count + angleOffset).ToVec();
            if (!_interaction.InRangeUnobstructed(coffin, opening.Offset(direction), range: 1.2f))
                continue;

            var rim = new Vector2(direction.X * 0.29f, direction.Y * 0.12f);
            var cloud = SpawnAtPosition(GraveFog, opening.Offset(rim));
            Comp<VampireFlightEffectComponent>(cloud).Velocity = direction * (0.28f + i % 3 * 0.15f);
        }
    }

    private void EndAwakening(Entity<VampireAwakeningComponent> vampire)
    {
        var coffin = vampire.Comp.Coffin;
        if (!TerminatingOrDeleted(coffin) && Transform(vampire).ParentUid == coffin)
            _storage.Remove(vampire, coffin);

        RemComp<VampireAwakeningComponent>(vampire);
        _vampireBlocker.UpdateCanMove(vampire);
    }
}
