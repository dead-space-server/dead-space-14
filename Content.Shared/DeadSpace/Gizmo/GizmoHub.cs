// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[Serializable, NetSerializable]
public sealed class GizmoHubRequest(string action) : BoundUserInterfaceMessage
{
    public readonly string Action = action;
    public GizmoHubChange[] Changes = [];
    public string Remote = "";
    public string Author = "";
    public bool Replace;
    public bool Sync;
    public string Repo = "";
    public string Name = "";
    public string Description = "";
    public string Kind = "";
    public string Text = "";
    public const int MaxDescription = 800;
    public const int IssuePage = 8;
    public const int FilesPerPage = 24;
    public const int RevisionsPerPage = 20;
    public const int PushBatch = 12;
    public int HistoryPage;
    public int Number;
    public string State = "";
    public int Page;
    public int Version;
    public int Revision;
    public int Token;
    public GizmoBoardLayout? Layout;
}

[Serializable, NetSerializable]
public sealed record GizmoHubCard(string Id, string Title, string Description, string Author, bool Mine,
    bool Shared, int Likes, bool Liked, int Version, int Files, string Kinds = "", int OpenIssues = 0, bool Featured = false, bool CanResolve = false);

[Serializable, NetSerializable]
public sealed record GizmoHubIssue(int Number, string Title, string Body, string Author, string State, int Version);

[Serializable, NetSerializable]
public sealed record GizmoHubFile(string Kind, string Name, int Revision, int Size);

[Serializable, NetSerializable]
public sealed record GizmoHubChange(string Name, string Kind, string Text);

[Serializable, NetSerializable]
public sealed record GizmoNugget(string Name, int Revision, string Repo, string Author, string Title, string Text);

[Serializable, NetSerializable]
public sealed record GizmoStationPoint(string Label, float X, float Y);

[Serializable, NetSerializable]
public sealed class GizmoHubResult(string action, string error = "") : BoundUserInterfaceMessage
{
    public readonly string Action = action;
    public GizmoNugget[]? Packages;
    public bool AppendPackages;
    public bool MorePackages;
    public Dictionary<string, string>? Imports;
    public readonly string Error = error;
    public int RequiredScienceHours;
    public string ImportNotice = "";
    public int Token;
    public string[] Stations = [];
    public GizmoStationPoint[] Points = [];
    public string Station = "";
    public string Map = "";
    public bool Curator;
    public bool More;
    public GizmoHubIssue[] Issues = [];
    public GizmoHubCard[] Cards = [];
    public GizmoHubFile[] Files = [];
    public int FilePage;
    public bool MoreFiles;
    public GizmoHubFile[] History = [];
    public int HistoryPage;
    public bool MoreHistory;
    public GizmoHubFile? Item;
    public string Text = "";
    public string Panel = "";
    public string Blocks = "";
    public GizmoBoardLayout? Layout;
}
