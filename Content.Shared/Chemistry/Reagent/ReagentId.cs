using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;
using System.Linq;

namespace Content.Shared.Chemistry.Reagent;

/// <summary>
/// Struct used to uniquely identify a reagent. This is usually just a ReagentPrototype id string, however some reagents
/// contain additional data (e.g., blood could store DNA data).
/// </summary>
[Serializable, NetSerializable]
[DataDefinition]
public partial struct ReagentId : IEquatable<ReagentId>
{
    // TODO rename data field.
    [DataField("ReagentId", required: true)]
    public string Prototype { get; private set; }

    /// <summary>
    /// Any additional data that is unique to this reagent type. E.g., for blood this could be DNA data.
    /// </summary>
    [DataField("data")]
    public List<ReagentData>? Data { get; private set; } = new();

    public ReagentId(string prototype, List<ReagentData>? data)
    {
        Prototype = prototype;
        Data = data ?? new();
    }

    public ReagentId()
    {
        Prototype = default!;
        Data = new();
    }

    public List<ReagentData> EnsureReagentData()
    {
        return (Data != null) ? Data : new List<ReagentData>();
    }

    public bool Equals(ReagentId other)
    {
        if (Prototype != other.Prototype)
            return false;

        //DS-14 start
        if (ReferenceEquals(Data, other.Data))
            return true;

        if (Data == null || other.Data == null || Data.Count != other.Data.Count)
            return false;

        if (Data.Count == 0)
            return true;

        if (Data.Count == 1)
            return EqualityComparer<ReagentData>.Default.Equals(Data[0], other.Data[0]);

        return !Data.Except(other.Data).Any() && !other.Data.Except(Data).Any();
        //DS-14 end
    }

    public bool Equals(string prototype, List<ReagentData>? otherData = null)
    {
        if (Prototype != prototype)
            return false;

        if (Data == null)
            return otherData == null;

        return Data.Equals(otherData);
    }

    public override bool Equals(object? obj)
    {
        return obj is ReagentId other && Equals(other);
    }

    public override int GetHashCode()
    {
        // We need to make sure we take the hash code of Data by value in order
        // for hashed key lookups to work properly
        //DS-14 start
        var hash = 0;
        if (Data != null)
        {
            for (var i = 0; i < Data.Count; i++)
            {
                if (i == 0 || Data.IndexOf(Data[i], 0, i) < 0)
                    hash ^= Data[i].GetHashCode();
            }
        }

        return HashCode.Combine(Prototype, Data?.Count, hash);
        //DS-14 end
    }

    public string ToString(FixedPoint2 quantity)
    {
        return $"{Prototype}:{quantity}";
    }

    public override string ToString()
    {
        return $"{Prototype}";
    }

    public static bool operator ==(ReagentId left, ReagentId right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ReagentId left, ReagentId right)
    {
        return !(left == right);
    }
}
