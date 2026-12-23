// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Alert.Components;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireVitalsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<VampireVitalsComponent, GetGenericAlertCounterAmountEvent>(OnCounter);
    }

    private void OnCounter(Entity<VampireVitalsComponent> vampire, ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Alert.ID == VampireVitalsComponent.ReserveAlert.Id)
        {
            var whole = (int) vampire.Comp.Blood;
            args.Amount = whole;
            var half = vampire.Comp.Blood > whole;
            var view = args.SpriteView;
            _sprites.LayerSetVisible(view, "bloodDecimal", half);
            _sprites.LayerSetVisible(view, "bloodHalf", half);
            if (half)
            {
                var offset = whole < 10 ? 5 : 8;
                _sprites.LayerSetOffset(view, "bloodDecimal", new Vector2(offset - 2, -7) / EyeManager.PixelsPerMeter);
                _sprites.LayerSetOffset(view, "bloodHalf", new Vector2(offset + 14, 0) / EyeManager.PixelsPerMeter);
            }
        }
        else if (args.Alert.ID == VampireVitalsComponent.StudyAlert.Id)
            args.Amount = vampire.Comp.Insight;
    }
}
