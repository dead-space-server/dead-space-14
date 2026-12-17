using System.Net;
using Content.Client.Hands.Systems;
using Content.Shared.CombatMode;
using Content.Shared.Weapons.Melee.Components;
using Content.Shared.Weapons.Misc;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Input;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Dynamics.Joints;

namespace Content.Client.Weapons.Misc;

public sealed partial class GrapplingGunSystem : SharedGrapplingGunSystem
{
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private InputSystem _input = default!;
    [Dependency] private IInputManager _inputManager = default!; // DS14
    [Dependency] private IPlayerManager _player = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Oh boy another input handler.
        // If someone thinks of a better way to unify this please tell me.
        if (!Timing.IsFirstTimePredicted)
            return;

        var local = _player.LocalEntity;
        var handUid = _hands.GetActiveHandEntity();

        if (!TryComp<GrapplingGunComponent>(handUid, out var grappling))
            return;

        var reelKey = _input.CmdStates.GetState(EngineKeyFunctions.UseSecondary) == BoundKeyState.Down;

        // DS14-start: the hook that pulls its target in also strikes with that button: it reels in only with Alt held
        if (grappling.PullTargetToShooter && HasComp<AltFireMeleeComponent>(handUid))
            reelKey &= _inputManager.IsKeyDown(Keyboard.Key.Alt);
        // DS14-end

        if (!TryComp<CombatModeComponent>(local, out var combatMode) ||
            !combatMode.IsInCombatMode)
        {
            reelKey = false;
        }

        if (grappling.Reeling == reelKey)
            return;

        RaisePredictiveEvent(new RequestGrapplingReelMessage(reelKey));
    }
}
