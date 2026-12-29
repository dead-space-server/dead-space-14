// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GizmoTerminalComponent : Component
{
    [DataField]
    public bool ArcadeOnly;

    public int CartridgeEpoch;

    [DataField]
    public string BoardSlot = "gizmo_board";

    [DataField]
    public string DiskSlot = "gizmo_disk";

    [DataField]
    public string GameSlot = "gizmo_game";

    [DataField, AutoNetworkedField]
    public bool PanelOpen;

    [DataField]
    public ProtoId<ToolQualityPrototype> PanelTool = "Screwing";

    [DataField]
    public float PanelDelay = 3f;

    public const int BoardLimit = 8000;
    public const int BoardLines = 500;

    [DataField]
    public int MaxSource = BoardLimit;

    public const int MaxBlockText = 25000;

    [DataField]
    public int MaxBlocks = MaxBlockText;

    [DataField]
    public SoundSpecifier UploadSound = new SoundPathSpecifier("/Audio/Machines/terminal_insert_disc.ogg");

    [DataField]
    public SoundSpecifier ErrorSound = new SoundPathSpecifier("/Audio/Machines/buzz-sigh.ogg");

    public int BoardEpoch;
    public (int Epoch, GizmoTerminalView View, string Blocks, int Page, int Top, int Left)? Draft;
    public EntityUid? Operator;
    public GizmoTerminalView? View;
    public TimeSpan NextView;
    public TimeSpan NextUpload;

    public bool CombatUnlocked;
    public NetUserId? LastUnlockedBy;

    public bool RestoreSafety()
    {
        if (!PanelOpen || !CombatUnlocked)
            return false;

        CombatUnlocked = false;
        return true;
    }

    [DataField]
    public bool Booted;

    [DataField]
    public int LoadEpoch;

    [DataField]
    public (bool Active, string Board, string Layout, string? Original)? PanelDraft;
    public string LoadedName = "";

    [DataField]
    public bool LoadedGame;

    public List<GizmoOsFile> Files = new();
}

[DataDefinition]
public sealed partial class GizmoOsFile
{
    [DataField]
    public string Name = "";

    [DataField]
    public string Source = "";

    [DataField]
    public bool Game;
}

[Serializable, NetSerializable]
public enum GizmoTerminalUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum GizmoTerminalLink : byte
{
    Ok,
    Cold,
    Short,
    Unpowered,
    Missing,
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalPartInfo
{
    public readonly string Name;
    public readonly string Part;
    public readonly GizmoPartRole Role;
    public readonly GizmoTerminalLink Link;
    public readonly bool Harmful;

    public bool Linked => Link is GizmoTerminalLink.Ok or GizmoTerminalLink.Cold;

    public GizmoTerminalPartInfo(string name, string part, GizmoPartRole role, bool linked, bool harmful)
        : this(name, part, role, linked ? GizmoTerminalLink.Ok : GizmoTerminalLink.Missing, harmful)
    {
    }

    public GizmoTerminalPartInfo(string name, string part, GizmoPartRole role, GizmoTerminalLink link, bool harmful)
    {
        Name = name;
        Part = part;
        Role = role;
        Link = link;
        Harmful = harmful;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalBoundUserInterfaceState : BoundUserInterfaceState
{
    public NetEntity? Operator;
    public bool Sharing;
    public GizmoTerminalView? View;
    public string? Interface;
    public int BoardEpoch;
    public readonly bool HasBoard;
    public readonly GizmoBoardStage Stage;
    public readonly List<GizmoTerminalPartInfo> Parts;
    public readonly string Source;
    public readonly string Blocks;
    public readonly List<string> Errors;
    public readonly bool PanelOpen;
    public readonly bool Hacked;
    public readonly bool HasDisk;
    public readonly GizmoDiskKind DiskKind;
    public readonly bool Short;
    public int CartridgeEpoch;
    public readonly bool HasGame;
    public readonly string GameSource;
    public readonly bool Booted;
    public readonly List<string> Files;
    public readonly List<string> Log;
    public readonly int LoadEpoch;
    public readonly string LoadedName;
    public readonly string LoadedSource;
    public readonly bool LoadedGame;

    public GizmoTerminalBoundUserInterfaceState(bool hasBoard, GizmoBoardStage stage, List<GizmoTerminalPartInfo> parts,
        string source, string blocks, List<string> errors, bool panelOpen, bool hacked, bool hasDisk, GizmoDiskKind diskKind, bool shorted,
        bool hasGame, string gameSource, bool booted, List<string> files, List<string> log,
        int loadEpoch, string loadedName, string loadedSource, bool loadedGame)
    {
        HasBoard = hasBoard;
        Stage = stage;
        Parts = parts;
        Source = source;
        Blocks = blocks;
        Errors = errors;
        PanelOpen = panelOpen;
        Hacked = hacked;
        HasDisk = hasDisk;
        DiskKind = diskKind;
        Short = shorted;
        HasGame = hasGame;
        GameSource = gameSource;
        Booted = booted;
        Files = files;
        Log = log;
        LoadEpoch = loadEpoch;
        LoadedName = loadedName;
        LoadedSource = loadedSource;
        LoadedGame = loadedGame;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalUploadMessage : BoundUserInterfaceMessage
{
    public readonly string Source;
    public readonly string Blocks;

    public string? Layout;
    public bool CheckOnly;
    public bool ClearLayout;
    public GizmoTerminalUploadMessage(string source, string blocks)
    {
        Source = source;
        Blocks = blocks;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalWriteDiskMessage : BoundUserInterfaceMessage
{
    public readonly GizmoDiskKind Kind;

    public GizmoTerminalWriteDiskMessage(GizmoDiskKind kind)
    {
        Kind = kind;
    }
}

[Serializable, NetSerializable]
public enum GizmoTerminalEject : byte
{
    Board,
    Disk,
    Game,
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalWriteGameMessage : BoundUserInterfaceMessage
{
    public readonly string Source;

    public int CartridgeEpoch = -1;
    public bool Overwrite;

    public GizmoTerminalWriteGameMessage(string source)
    {
        Source = source;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoOsCommandMessage : BoundUserInterfaceMessage
{
    public readonly string Line;

    public GizmoOsCommandMessage(string line)
    {
        Line = line;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoOsSaveResult(bool success, string message) : BoundUserInterfaceMessage
{
    public readonly bool Success = success;
    public readonly string Message = message;
}

[Serializable, NetSerializable]
public sealed class GizmoOsSaveMessage : BoundUserInterfaceMessage
{
    public readonly string Name;
    public readonly string Source;
    public readonly bool Game;

    public GizmoOsSaveMessage(string name, string source, bool game)
    {
        Name = name;
        Source = source;
        Game = game;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoTerminalEjectMessage : BoundUserInterfaceMessage
{
    public readonly GizmoTerminalEject What;

    public GizmoTerminalEjectMessage(GizmoTerminalEject what)
    {
        What = what;
    }
}

[Serializable, NetSerializable]
public sealed record GizmoTerminalView(int Page, string Text, string Prompt, int Row, int Column, bool Game, string File, bool Empty);

[Serializable, NetSerializable]
public sealed class GizmoTerminalViewMessage(GizmoTerminalView view) : BoundUserInterfaceMessage
{
    public readonly GizmoTerminalView View = view;
}
[Serializable, NetSerializable]
public sealed class GizmoCameraFeedMessage(NetEntity? camera) : BoundUserInterfaceMessage
{
    public readonly NetEntity? Camera = camera;
}
