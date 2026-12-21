// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Changeling;

internal static class ChangelingTestReserve
{
    internal static void SetReserve(IEntityManager em, EntityUid body, float value)
        => em.System<SatiationSystem>().SetValue((body, em.GetComponent<SatiationComponent>(body)), ChangelingSkills.BiomassType, value);

    internal static float Reserve(IEntityManager em, EntityUid body) => ChangelingSkills.Reserve(em, body);
}
