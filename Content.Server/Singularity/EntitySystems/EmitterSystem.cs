using System.Numerics;
using System.Threading;
using Content.Server.Administration.Logs;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Projectiles;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Anomaly; // DS14
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Projectiles;
using Content.Shared.Singularity.Components;
using Content.Shared.Singularity.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Random;
using Robust.Shared.Utility;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Server.Singularity.EntitySystems
{
    public sealed partial class EmitterSystem : SharedEmitterSystem
    {
        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private IAdminLogManager _adminLogger = default!;
        [Dependency] private SharedAppearanceSystem _appearance = default!;
        [Dependency] private SharedPopupSystem _popup = default!;
        [Dependency] private ProjectileSystem _projectile = default!;
        [Dependency] private GunSystem _gun = default!;
        // DS14-start: readonly dependency for the pre-v288 engine.
        [Dependency] private PowerStateSystem _powerState = default!;
        [Dependency] private Content.Server.DeadSpace.Anchoring.UnanchorEffectSystem _unanchorEffect = default!; // DS14
        [Dependency] private ParticleComboSystem _particleCombo = default!; // DS14
        // DS14-end

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<EmitterComponent, PowerConsumerReceivedChanged>(ReceivedChanged);
            SubscribeLocalEvent<EmitterComponent, PowerChangedEvent>(OnApcChanged);
            SubscribeLocalEvent<EmitterComponent, ActivateInWorldEvent>(OnActivate);
            SubscribeLocalEvent<EmitterComponent, AnchorStateChangedEvent>(OnAnchorStateChanged);
            SubscribeLocalEvent<EmitterComponent, SignalReceivedEvent>(OnSignalReceived);
            // DS14-start
            Subs.BuiEvents<EmitterComponent>(ParticleComboUiKey.Key,
                subs => subs.Event<ParticleComboToggleMessage>(OnComboToggle));
            // DS14-end
        }

        // DS14-start: у М.А.К.А.К. взаимодействие открывает окно, выключатель находится в нём
        private void OnComboToggle(Entity<EmitterComponent> ent, ref ParticleComboToggleMessage args)
        {
            Toggle(ent, ent.Comp, args.Actor);
        }
        // DS14-end

        private void OnAnchorStateChanged(EntityUid uid, EmitterComponent component, ref AnchorStateChangedEvent args)
        {
            if (args.Anchored)
                return;

            _unanchorEffect.Defer(uid, component, () => SwitchOff(uid, component)); // DS14: a grid split only moves it
        }

        private void OnActivate(EntityUid uid, EmitterComponent component, ActivateInWorldEvent args)
        {
            // DS14-start
            if (args.Handled || !args.Complex || HasComp<ParticleComboComponent>(uid))
                return;

            args.Handled = Toggle(uid, component, args.User);
        }

        private bool Toggle(EntityUid uid, EmitterComponent component, EntityUid user)
        {
            // DS14-end
            if (TryComp(uid, out LockComponent? lockComp) && lockComp.Locked)
            {
                _popup.PopupEntity(Loc.GetString("comp-emitter-access-locked",
                    ("target", uid)), uid, user); // DS14
                return false; // DS14
            }

            var isOn = _powerState.GetWorkingState(uid);
            if (TryComp(uid, out PhysicsComponent? phys) && phys.BodyType == BodyType.Static)
            {
                if (!isOn)
                {
                    SwitchOn(uid, component);
                    _popup.PopupEntity(Loc.GetString("comp-emitter-turned-on",
                        ("target", uid)), uid, user); // DS14
                }
                else
                {
                    SwitchOff(uid, component);
                    _popup.PopupEntity(Loc.GetString("comp-emitter-turned-off",
                        ("target", uid)), uid, user); // DS14
                }

                var stateText = isOn ? "on" : "off";
                _adminLogger.Add(LogType.FieldGeneration,
                    isOn ? LogImpact.Medium : LogImpact.High,
                    $"{ToPrettyString(user):player} toggled {ToPrettyString(uid):emitter} to {stateText}"); // DS14
                return true; // DS14
            }
            else
            {
                _popup.PopupEntity(Loc.GetString("comp-emitter-not-anchored",
                    ("target", uid)), uid, user); // DS14
                return false; // DS14
            }
        }

        private void ReceivedChanged(
            EntityUid uid,
            EmitterComponent component,
            ref PowerConsumerReceivedChanged args)
        {
            if (!_powerState.GetWorkingState(uid))
                return;

            if (args.ReceivedPower < args.DrawRate)
            {
                PowerOff(uid, component);
            }
            else
            {
                PowerOn(uid, component);
            }
        }

        private void OnApcChanged(EntityUid uid, EmitterComponent component, ref PowerChangedEvent args)
        {
            if (!_powerState.GetWorkingState(uid))
                return;

            if (!args.Powered)
            {
                PowerOff(uid, component);
            }
            else
            {
                PowerOn(uid, component);
            }
        }

        public void SwitchOff(EntityUid uid, EmitterComponent component)
        {
            _powerState.SetWorkingState(uid, false);
            PowerOff(uid, component);
            UpdateAppearance(uid, component);
        }

        public void SwitchOn(EntityUid uid, EmitterComponent component)
        {
            _powerState.SetWorkingState(uid, true);
            if (TryComp<ApcPowerReceiverComponent>(uid, out var apcReceiver))
            {
                if (apcReceiver.Powered)
                    PowerOn(uid, component);
            }
            // Do not directly PowerOn().
            // OnReceivedPowerChanged will get fired due to DrawRate change which will turn it on.
            UpdateAppearance(uid, component);
        }

        public void PowerOff(EntityUid uid, EmitterComponent component)
        {
            if (!component.IsPowered)
            {
                return;
            }

            component.IsPowered = false;

            // Must be set while emitter powered.
            DebugTools.AssertNotNull(component.TimerCancel);
            component.TimerCancel?.Cancel();

            UpdateAppearance(uid, component);
        }

        public void PowerOn(EntityUid uid, EmitterComponent component)
        {
            if (component.IsPowered)
            {
                return;
            }

            component.IsPowered = true;

            component.FireShotCounter = 0;
            component.TimerCancel = new CancellationTokenSource();

            Timer.Spawn(component.FireBurstDelayMax, () => ShotTimerCallback(uid, component), component.TimerCancel.Token);

            UpdateAppearance(uid, component);
        }

        private void ShotTimerCallback(EntityUid uid, EmitterComponent component)
        {
            if (component.Deleted)
                return;

            // Any power-off condition should result in the timer for this method being cancelled
            // and thus not firing
            DebugTools.Assert(component.IsPowered);

            Fire(uid, component);

            TimeSpan delay;
            if (component.FireShotCounter < component.FireBurstSize)
            {
                component.FireShotCounter += 1;
                delay = component.FireInterval;
            }
            else
            {
                component.FireShotCounter = 0;
                var diff = component.FireBurstDelayMax - component.FireBurstDelayMin;
                // TIL you can do TimeSpan * double.
                delay = component.FireBurstDelayMin + _random.NextFloat() * diff;
            }

            // Must be set while emitter powered.
            DebugTools.AssertNotNull(component.TimerCancel);
            Timer.Spawn(delay, () => ShotTimerCallback(uid, component), component.TimerCancel!.Token);
        }

        private void Fire(EntityUid uid, EmitterComponent component)
        {
            if (!TryComp<GunComponent>(uid, out var gunComponent))
                return;

            // DS14-start
            if (TryComp<ParticleComboComponent>(uid, out var combo) && !combo.Complete)
                return;
            // DS14-end

            var xform = Transform(uid);
            var ent = Spawn(component.BoltType, xform.Coordinates);
            // DS14-start: emitter bolt can be hitscan; keep projectile setup for alternate bolt types.
            if (TryComp<ProjectileComponent>(ent, out var proj))
                _projectile.SetShooter(ent, proj, uid);
            // DS14-end

            var targetPos = new EntityCoordinates(uid, new Vector2(0, -1));

            _gun.Shoot((uid, gunComponent), ent, xform.Coordinates, targetPos, out _);
        }

        private void UpdateAppearance(EntityUid uid, EmitterComponent component)
        {
            EmitterVisualState state;
            if (component.IsPowered)
            {
                state = EmitterVisualState.On;
            }
            else if (_powerState.GetWorkingState(uid))
            {
                state = EmitterVisualState.Underpowered;
            }
            else
            {
                state = EmitterVisualState.Off;
            }
            _appearance.SetData(uid, EmitterVisuals.VisualState, state);
        }

        private void OnSignalReceived(EntityUid uid, EmitterComponent component, ref SignalReceivedEvent args)
        {
            // must anchor the emitter for signals to work
            if (TryComp<PhysicsComponent>(uid, out var phys) && phys.BodyType != BodyType.Static)
                return;

            if (args.Port == component.OffPort)
            {
                SwitchOff(uid, component);
            }
            else if (args.Port == component.OnPort)
            {
                SwitchOn(uid, component);
            }
            else if (args.Port == component.TogglePort)
            {
                if (_powerState.GetWorkingState(uid))
                {
                    SwitchOff(uid, component);
                }
                else
                {
                    SwitchOn(uid, component);
                }
            }
            else if (component.SetTypePorts.TryGetValue(args.Port, out var boltType))
            {
                component.BoltType = boltType;
                _particleCombo.SetFromProjectile(uid, boltType); // DS14
            }
        }
    }
}
