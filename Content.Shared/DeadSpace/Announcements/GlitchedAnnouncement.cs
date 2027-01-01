// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Text;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Announcements;

/// <summary>
/// Tells the client that an announcement it has just been sent will break up on its screen and turn into another one.
/// </summary>
[Serializable, NetSerializable]
public sealed class GlitchedAnnouncementEvent(string sender, string from, string to, TimeSpan delay, TimeSpan duration)
    : EntityEventArgs
{
    public readonly string Sender = sender;
    public readonly string From = from;
    public readonly string To = to;

    /// <summary>How long the first text stays whole.</summary>
    public readonly TimeSpan Delay = delay;

    public readonly TimeSpan Duration = duration;
}

public static class GlitchText
{
    private const string Noise = "#%&@$?!/<>*=+~ЖЪЩЫЭФ01";

    /// <summary>
    /// One frame of a text turning into another: every letter breaks at its own moment, flickers and settles.
    /// </summary>
    /// <param name="progress">0 is the first text, 1 is the second.</param>
    /// <param name="frame">Changes the noise, but not the order in which letters break.</param>
    public static string Mix(string from, string to, float progress, int frame)
    {
        if (progress <= 0f)
            return from;

        if (progress >= 1f)
            return to;

        var length = (int) MathF.Round(MathHelper.Lerp(from.Length, to.Length, progress));
        var result = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            var breaks = Hash(i, 0) * 0.55f;
            var settles = breaks + 0.15f + Hash(i, 1) * 0.3f;

            if (progress >= settles && i < to.Length)
                result.Append(to[i]);
            else if (progress < breaks && i < from.Length)
                result.Append(from[i]);
            else if (i < to.Length && to[i] == ' ')
                result.Append(' '); // Spaces stay, or the line could not be wrapped.
            else
                result.Append(Noise[(int) (Hash(i, frame + 2) * Noise.Length)]);
        }

        return result.ToString();
    }

    /// <summary>A number from 0 to 1 (never 1) that is the same for the same arguments.</summary>
    private static float Hash(int a, int b)
    {
        unchecked
        {
            var hash = (uint) a * 374761393u + (uint) b * 668265263u;
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            return ((hash ^ (hash >> 16)) & 0xFFFF) / 65536f;
        }
    }
}
