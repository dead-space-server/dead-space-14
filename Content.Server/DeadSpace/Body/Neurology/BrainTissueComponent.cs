// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Body.Neurology;

namespace Content.Server.DeadSpace.Body.Neurology;

[RegisterComponent]
public sealed partial class BrainTissueComponent : Component
{
    public BrainFunction[] Functions = [];
    public BrainShape Shape;
    public string Palette = "";
    public bool Crossed;
    public byte[] Damage = new byte[BrainMap.Count];
    public byte[] Heat = new byte[BrainMap.Count];
    public int Shorts;
    public int EmptySockets;
    public int Hot;
    public int Legs;
    public int Recovery;
}

[RegisterComponent]
public sealed partial class CranialComponent : Component
{
    public byte[] Blood = new byte[BrainMap.Count];
    public byte[] Swelling = new byte[BrainMap.Count];
    public int Bleeding;
    public int Tick;
    public int Critical;
    public int Pressure;
    public int Probe = -1;
    public TimeSpan ProbeUntil;
    public int Total => Blood.Sum(v => (int) v) + Swelling.Sum(v => (int) v);
}
