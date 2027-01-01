// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Diagnostics.CodeAnalysis;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Preferences.Loadouts.Effects;
using Robust.Shared.Player;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.NewYear;

[Serializable, NetSerializable]
public enum NewYearGlobeVisuals : byte
{
    Snow
}

public sealed partial class NewYearGlobeLoadoutEffect : LoadoutEffect
{
    public const string Tracker = "NewYear2027";

    public override bool Validate(HumanoidCharacterProfile profile, RoleLoadout loadout, ICommonSession? session,
        IDependencyCollection collection, [NotNullWhen(false)] out FormattedMessage? reason)
    {
        if (session != null && collection.Resolve<ISharedPlaytimeManager>().GetPlayTimes(session)
                .TryGetValue(Tracker, out var time) && time > TimeSpan.Zero)
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString("new-year-globe-locked"));
        return false;
    }
}
