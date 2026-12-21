// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Hands.Systems;
using Content.Client.Movement.Components;
using Content.Client.Movement.Systems;
using Content.Client.Wieldable;
using Content.Shared.Camera;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.Player;
using Robust.Shared.Serialization.Manager;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticSharpEyeSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private EyeCursorOffsetSystem _cursor = default!;
    [Dependency] private GeneticAdaptationSystem _adaptations = default!;
    [Dependency] private WieldableSystem _wieldable = default!;
    [Dependency] private ISerializationManager _serialization = default!;

    private readonly EyeCursorOffsetComponent _distance = new() { MaxOffset = 1.8f };
    private EyeCursorOffsetComponent? _scope;
    private EntityUid? _aimedItem;

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticSharpEyeComponent, GetEyeOffsetEvent>(OnEyeOffset);
        SubscribeLocalEvent<GeneticDistanceVisionComponent, GetEyeOffsetEvent>(OnDistanceVision);
    }

    private void OnDistanceVision(Entity<GeneticDistanceVisionComponent> ent, ref GetEyeOffsetEvent args)
    {
        if (ent.Owner != _player.LocalEntity || !_wieldable.IsAimInputDown() ||
            _hands.GetActiveItem((ent.Owner, null)) != null || HasComp<EyeCursorOffsetComponent>(ent))
            return;

        if (_cursor.OffsetAfterMouse(ent.Owner, _distance) is { } offset)
            args.Offset += offset;
    }

    private void OnEyeOffset(Entity<GeneticSharpEyeComponent> ent, ref GetEyeOffsetEvent args)
    {
        if (_player.LocalEntity != ent.Owner)
            return;

        if (!_wieldable.IsAimInputDown() || _hands.GetActiveItem((ent.Owner, null)) is not { } held ||
            !_adaptations.CanUseSharpEye(held))
        {
            _aimedItem = null;
            return;
        }

        if (_scope == null || _aimedItem != held)
        {
            if (_adaptations.GetSharpEyeScope<EyeCursorOffsetComponent>() is not { } reference)
                return;

            _scope = _serialization.CreateCopy(reference, notNullableOverride: true);
            _aimedItem = held;
        }

        if (_cursor.OffsetAfterMouse(held, _scope) is { } offset)
            args.Offset += offset;
    }
}
