// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.Throwing;

public sealed partial class ThrowingSystem
{
    public bool PushFrom(EntityUid source, EntityUid target, float distance)
    {
        var delta = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(source);
        if (delta.LengthSquared() < 0.01f)
            return false;

        if (distance < 0)
            distance = Math.Max(distance, 0.1f - delta.Length());
        TryThrow(target, Vector2.Normalize(delta) * distance, 5f, compensateFriction: true,
            recoil: false, doSpin: false);
        return true;
    }
}
