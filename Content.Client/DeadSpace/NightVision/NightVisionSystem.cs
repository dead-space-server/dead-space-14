using Robust.Client.Graphics;
using Robust.Client.Player;
using Content.Shared.GameTicking;
using Robust.Shared.Player;
using Content.Shared.DeadSpace.NightVision;
using Content.Shared.DeadSpace.Changeling;
using Content.Client.DeadSpace.Components.NightVision;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;
using Robust.Client.Audio;

namespace Content.Client.DeadSpace.NightVision;

public sealed partial class NightVisionSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] ILightManager _lightManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;
    private NightVisionOverlay _overlay = default!;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NightVisionComponent, ComponentInit>(OnNightVisionInit);
        SubscribeLocalEvent<NightVisionComponent, ComponentShutdown>(OnNightVisionShutdown);

        SubscribeLocalEvent<NightVisionComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<NightVisionComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        SubscribeNetworkEvent<RoundRestartCleanupEvent>(RoundRestartCleanup);
        SubscribeLocalEvent<NightVisionComponent, ComponentHandleState>(OnHandleState);
        SubscribeLocalEvent<NightVisionComponent, ToggleNightVisionActionEvent>(OnToggleNightVision);

        _overlay = new();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var player = _player.LocalEntity;
        var remote = TryComp<EyeComponent>(player, out var eye) && eye.Target is { } target &&
            HasComp<ChangelingEyeMarkerComponent>(target) &&
            TryComp<ChangelingVitalsComponent>(player, out var vitals) && vitals.Eye == GetNetEntity(target);
        if (_overlay.ShadowEye != remote)
        {
            _overlay.ShadowEye = remote;
            if (remote && !_overlayMan.HasOverlay<NightVisionOverlay>())
                _overlayMan.AddOverlay(_overlay);
            else if (!remote && !HasComp<NightVisionComponent>(player))
                RemNightVision();
        }

        if (remote)
        {
            _lightManager.DrawLighting = false;
            return;
        }

        if (TryComp<NightVisionComponent>(player, out var component))
        {
            // Свет выключен, если ПНВ активно и анимация (если есть) — завершена
            _lightManager.DrawLighting = !_overlay.IsRunning();

            if (_overlay.SoundBeenPlayed()
                && component.IsNightVision
                && !Exists(component.SoundEntity)
                && _overlay.GetTransitionProgress() >= 1f)
            {
                component.SoundEntity = _audio.PlayLocal(component.ActivateSound, player.Value, player)?.Entity;
                _overlay.SetSoundBeenPlayed(false);
            }
        }
    }

    private void OnToggleNightVision(EntityUid uid, NightVisionComponent component, ref ToggleNightVisionActionEvent args)
    {
        if (args.Handled || component.IsToggled)
            return;

        args.Handled = true;

        // DS14: the lavaland deep night keeps it off - not even switched on here for a moment.
        if (!component.IsNightVision && HasComp<Content.Shared.DeadSpace.Lavaland.LavalandLightBlockedComponent>(uid))
            return;

        component.ClientLastToggleTick = _timing.CurTick.Value;
        component.IsToggled = true;

        ToggleNightVision(uid, component, !component.IsNightVision);
    }

    private void ToggleNightVision(EntityUid uid, NightVisionComponent component, bool active)
    {
        if (_player.LocalEntity != uid)
            return;

        component.IsNightVision = active;

        if (!component.IsNightVision)
            _overlay.SetSoundBeenPlayed(true);
    }

    private void OnHandleState(EntityUid uid, NightVisionComponent component, ref ComponentHandleState args)
    {
        if (args.Current is not NightVisionComponentState state)
            return;

        component.Color = state.Color;
        component.ActivateSound = state.ActivateSound;
        component.ServerLastToggleTick = state.LastToggleTick;
        component.Duration = state.Duration;
        component.Desaturation = state.Desaturation;
        if (component.ClientLastToggleTick > component.ServerLastToggleTick)
            return;

        component.IsToggled = false;
        if (component.IsNightVision == state.IsNightVision)
            return;

        ToggleNightVision(uid, component, state.IsNightVision);
        component.ClientLastToggleTick = component.ServerLastToggleTick;
    }

    private void OnPlayerAttached(EntityUid uid, NightVisionComponent component, LocalPlayerAttachedEvent args)
    {
        AddNightVision(component);
    }

    private void OnPlayerDetached(EntityUid uid, NightVisionComponent component, LocalPlayerDetachedEvent args)
    {
        RemNightVision();
    }

    private void OnNightVisionInit(EntityUid uid, NightVisionComponent component, ComponentInit args)
    {
        if (_player.LocalEntity != uid)
            return;

        AddNightVision(component);
    }

    private void OnNightVisionShutdown(EntityUid uid, NightVisionComponent component, ComponentShutdown args)
    {
        if (_player.LocalEntity == uid)
            RemNightVision();
    }

    private void RemNightVision()
    {
        _overlay.Reset();
        _overlayMan.RemoveOverlay(_overlay);
        _lightManager.DrawLighting = true;
    }

    private void AddNightVision(NightVisionComponent component)
    {
        if (!component.Animation)
            _overlay.SetTransitionProgress(1f);

        if (!_overlayMan.HasOverlay<NightVisionOverlay>())
            _overlayMan.AddOverlay(_overlay);
    }

    private void RoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        RemNightVision();
    }
}
