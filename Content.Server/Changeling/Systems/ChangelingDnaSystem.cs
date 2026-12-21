using Content.Shared.Changeling.Components;
using Content.Shared.Fluids;

namespace Content.Server.Changeling.Systems;

/// <summary>
/// Handles the server-side spill effect after devouring.
/// </summary>
public sealed partial class ChangelingDnaSystem : EntitySystem
{
    [Dependency] private SharedPuddleSystem _puddle = default!; // DS14

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChangelingDevouredEvent>(OnDevoured); // DS14
    }

    private void OnDevoured(ref ChangelingDevouredEvent args)
    {
        // DS14-start
        if (!TryComp<ChangelingDevourComponent>(args.Changeling, out var devour))
            return;

        if (devour.DevourSpill is { } devourSpill)
            _puddle.TrySpillAt(args.Devoured, devourSpill.Clone(), out _, false);
        // DS14-end
    }
}
