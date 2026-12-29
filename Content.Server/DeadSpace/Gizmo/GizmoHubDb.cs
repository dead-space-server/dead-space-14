// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Data.Common;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Content.Shared.DeadSpace.Gizmo;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public partial interface IServerDbManager
{
    Task<string?> GizmoMapAsync(string map, string digest, string? points = null);
    Task<GizmoHubResult> GizmoHubAsync(Guid user, string author, GizmoHubRequest request, GizmoHubContent? draft = null);
}

public sealed partial class ServerDbManager
{
    public Task<string?> GizmoMapAsync(string map, string digest, string? points = null)
        => RunDbCommand(() => _db.GizmoMapAsync(map, digest, points));

    public Task<GizmoHubResult> GizmoHubAsync(Guid user, string author, GizmoHubRequest request, GizmoHubContent? draft = null)
        => RunDbCommand(() => _db.GizmoHubAsync(user, author, request, draft));
}

public abstract partial class ServerDbBase
{
    public async Task<string?> GizmoMapAsync(string map, string digest, string? points)
    {
        await using var guard = await GetDb();
        var context = guard.DbContext;
        if (points != null)
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO gizmo_hub_maps (map_id,digest,points) VALUES ({map},{digest},{points})
                ON CONFLICT(map_id) DO UPDATE SET digest=excluded.digest,points=excluded.points
                """);
            return points;
        }
        return await context.Database.SqlQuery<string>($"""
            SELECT points AS "Value" FROM gizmo_hub_maps
            WHERE map_id={map} AND digest={digest} AND length(points)<=262144
            """).SingleOrDefaultAsync();
    }

    public async Task<GizmoHubResult> GizmoHubAsync(Guid user, string author, GizmoHubRequest request, GizmoHubContent? draft)
    {
        await using var guard = await GetDb();
        var context = guard.DbContext;
        await context.Database.OpenConnectionAsync();
        try
        {
            return await new GizmoHubStore(context.Database.GetDbConnection(), user.ToString("N"), author, request).Execute(draft);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}

public sealed class GizmoHubContent
{
    [System.Text.Json.Serialization.JsonIgnore] public bool CanCurate;
    public string Name = "";
    public string Kind = "";
    public int Revision;
    public string Text = "";
    public string Panel = "";
    public string Blocks = "";
    public GizmoBoardLayout? Layout;
    public Dictionary<string, string> Costumes = new();
    [System.Text.Json.Serialization.JsonIgnore] public List<GizmoHubContent> Libraries = [];
    [System.Text.Json.Serialization.JsonIgnore] public List<GizmoHubContent> Changes = [];
    public GizmoHubFile Info() => new(Kind, Name, Revision, Text.Length + Panel.Length);
}

internal sealed class GizmoHubStore(DbConnection db, string owner, string author, GizmoHubRequest request)
{
    private static readonly JsonSerializerOptions Encoding = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };
    private const string Collection = "featured:";
    private const int PageSize = 7;
    private const int MaxBody = 1800000;
    private const int MaxFiles = 12;
    private const int History = 4;
    private const string Columns = """
        SELECT r.id,r.title,r.description,r.author,r.owner_id,r.published,r.revision,r.files,
          (SELECT COUNT(*) FROM gizmo_hub_like l WHERE l.repo=r.id) AS score,
          (SELECT COUNT(*) FROM gizmo_hub_like f WHERE f.repo=r.id AND f.voter=@me) AS liked, r.kinds,
          (SELECT COUNT(*) FROM gizmo_hub_issue i WHERE i.repo=r.id AND i.state='open') AS issues
        """;

    private DbCommand Query(string sql, params (string Name, object Value)[] parameters)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandTimeout = 5;
        void Bind(string key, object value)
        {
            var parameter = cmd.CreateParameter();
            parameter.ParameterName = key;
            parameter.Value = value;
            cmd.Parameters.Add(parameter);
        }
        Bind("me", owner);
        foreach (var (name, value) in parameters)
            Bind(name, value);
        return cmd;
    }

    private GizmoHubCard Card(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
        r.GetString(4) == owner, r.GetInt32(5) == 1, (int) r.GetInt64(8), r.GetInt64(9) != 0, r.GetInt32(6), r.GetInt32(7), r.GetString(10), (int) r.GetInt64(11),
        r.GetString(4).StartsWith(Collection, StringComparison.Ordinal),
        r.GetString(4).StartsWith(Collection + owner + "/", StringComparison.Ordinal));

    private async Task<GizmoHubResult> Browse()
    {
        var filter = request.Action switch
        {
            "mine" => "r.owner_id=@me",
            "liked" => "r.published=1 AND EXISTS (SELECT 1 FROM gizmo_hub_like x WHERE x.repo=r.id AND x.voter=@me)",
            "featured" => "r.published=1 AND r.owner_id LIKE 'featured:%'",
            _ => "r.published=1 AND r.owner_id NOT LIKE 'featured:%'",
        };
        var order = request.Action == "top" ? "score DESC, " : "";
        if (request.Kind != "")
            filter += " AND r.kinds LIKE @kind";
        var search = request.Name.ToLowerInvariant().Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
        var values = new List<(string, object)> { ("pattern", "%" + search + "%"), ("skip", request.Page * PageSize) };
        if (request.Kind != "")
            values.Add(("kind", "%," + request.Kind + ",%"));
        var cards = new List<GizmoHubCard>();
        await using (var query = Query(Columns + " FROM gizmo_hub r WHERE " + filter +
            " AND (r.search_key LIKE @pattern ESCAPE '!' OR r.file_names LIKE @pattern ESCAPE '!') ORDER BY " +
            order + "r.updated DESC, r.id LIMIT 8 OFFSET @skip", values.ToArray()))
        await using (var rows = await query.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
                cards.Add(Card(rows));
        }
        var result = new GizmoHubResult(request.Action) { Cards = cards.Take(PageSize).ToArray(), More = cards.Count > PageSize };
        if (cards.Count > 0 && await Load(cards[0].Id) is { } first)
            Inspect(result, first.Items);
        return result;
    }

    private static string Categories(List<GizmoHubContent> items) =>
        "," + string.Join(",", items.Select(i => i.Kind).Distinct()) + ",";

    private static string Names(List<GizmoHubContent> items) =>
        string.Join(" ", items.Select(i => i.Name).Distinct()).ToLowerInvariant();

    private void Inspect(GizmoHubResult result, List<GizmoHubContent> items)
    {
        result.Files = items.Select(i => i.Info()).ToArray();
        var entry = request.Revision > 0 && request.Action is "preview" or "feature"
            ? items.Find(i => i.Kind == request.Kind && i.Name == request.Name && i.Revision == request.Revision)
            : items.Find(i => i.Kind == request.Kind && (request.Action != "commit" || i.Name == request.Name)) ??
              items.Find(i => i.Kind is "board" or "scheme") ?? items.Find(i => i.Kind == "ui") ?? items.FirstOrDefault();
        if (entry == null)
            return;
        result.Item = entry.Info();
        result.Text = entry.Text;
        result.Panel = entry.Panel;
        result.Blocks = entry.Blocks;
        result.Layout = entry.Layout;
    }

    private async Task<(GizmoHubCard Card, List<GizmoHubContent> Items)?> Load(string id)
    {
        await using var query = Query(Columns + ", r.body FROM gizmo_hub r WHERE r.id=@id AND " +
            "(r.published=1 OR r.owner_id=@me) AND length(r.body)<=@limit", ("id", id), ("limit", MaxBody));
        await using var reader = await query.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;
        var items = JsonSerializer.Deserialize<List<GizmoHubContent>>(reader.GetString(12), Encoding);
        if (items is not { Count: <= MaxFiles * History })
            return null;
        return (Card(reader), items);
    }

    private async Task<string?> Insert(List<GizmoHubContent> items)
    {
        var id = Guid.NewGuid().ToString("N");
        var body = JsonSerializer.Serialize(items, Encoding);
        if (body.Length > MaxBody)
            return null;
        await using var create = Query("""
            INSERT INTO gizmo_hub (id,owner_id,slot,author,title,title_key,description,search_key,kinds,file_names,revision,updated,files,body)
            SELECT @id,@me,s.n,@author,@title,@key,@description,@search,@kinds,@names,1,@stamp,@files,@body
            FROM (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3
              UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7
              UNION ALL SELECT 8 UNION ALL SELECT 9 UNION ALL SELECT 10 UNION ALL SELECT 11
              UNION ALL SELECT 12 UNION ALL SELECT 13 UNION ALL SELECT 14 UNION ALL SELECT 15) s
            WHERE NOT EXISTS (SELECT 1 FROM gizmo_hub WHERE owner_id=@me AND slot=s.n)
            ORDER BY s.n LIMIT 1 ON CONFLICT DO NOTHING
            """, ("id", id), ("author", author), ("title", request.Name), ("key", request.Name.ToLowerInvariant()),
            ("description", request.Description), ("search", (request.Name + " " + author + " " + request.Description).ToLowerInvariant()),
            ("kinds", Categories(items)), ("names", Names(items)), ("stamp", DateTime.UtcNow.Ticks), ("files", items.Count), ("body", body));
        return await create.ExecuteNonQueryAsync() == 1 ? id : null;
    }

    private async Task<bool> Write(string sql, params (string, object)[] args)
    {
        await using var cmd = Query(sql + " WHERE id=@id AND owner_id=@me AND revision=@rev",
            [..args, ("id", request.Repo), ("rev", request.Version)]);
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    private async Task<(int Revision, List<GizmoNugget> Items)> Packages()
    {
        await using var q = Query("SELECT revision, body FROM gizmo_hub_packages WHERE owner_id=@me AND length(body)<=200000");
        await using var reader = await q.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return (0, []);
        return (reader.GetInt32(0), JsonSerializer.Deserialize<List<GizmoNugget>>(reader.GetString(1), Encoding) ?? []);
    }

    private async Task<GizmoHubResult> Install(GizmoNugget? package)
    {
        var (version, stored) = await Packages();
        var index = stored.FindIndex(i => i.Name == request.Name);
        if (package == null)
        {
            if (index < 0)
                return new(request.Action, "missing");
            stored.RemoveAt(index);
        }
        else if (index >= 0)
        {
            if (stored[index] != package && !request.Replace)
                return new(request.Action, "conflict");
            stored[index] = package;
        }
        else
            stored.Add(package);
        if (stored.Count > 12 || stored.Sum(i => i.Text.Length) > 24000)
            return new(request.Action, "bagfull");
        var data = JsonSerializer.Serialize(stored, Encoding);
        if (data.Length > 200000)
            return new(request.Action, "bagfull");
        await using var write = version == 0
            ? Query("INSERT INTO gizmo_hub_packages(owner_id,revision,body) VALUES(@me,1,@body) ON CONFLICT DO NOTHING", ("body", data))
            : Query("UPDATE gizmo_hub_packages SET revision=revision+1,body=@body WHERE owner_id=@me AND revision=@rev",
                ("body", data), ("rev", version));
        if (await write.ExecuteNonQueryAsync() != 1)
            return new(request.Action, "stale");
        return new GizmoHubResult(request.Action) { Packages = stored.ToArray() };
    }

    private async Task<string?> FindRepository()
    {
        var filter = request.Author.Length == 0 ? "owner_id=@me" : "author=@author AND owner_id NOT LIKE 'featured:%' AND (published=1 OR owner_id=@me)";
        var values = new List<(string, object)> { ("title", request.Remote.ToLowerInvariant()) };
        if (request.Author.Length != 0)
            values.Add(("author", request.Author));
        await using var q = Query("SELECT id FROM gizmo_hub WHERE title_key=@title AND " + filter + " LIMIT 2", values.ToArray());
        await using var reader = await q.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;
        var id = reader.GetString(0);
        return await reader.ReadAsync() ? null : id;
    }

    private async Task<GizmoHubResult> Curate(GizmoHubCard card, List<GizmoHubContent> items, bool authorized)
    {
        var action = request.Action;
        if (!authorized || !card.Shared || card.Featured != (action == "unfeature"))
            return new(action, "denied");
        if (card.Version != request.Version)
            return new(action, "stale");
        if (action == "unfeature")
        {
            await using var remove = Query("DELETE FROM gizmo_hub WHERE id=@id AND revision=@rev AND owner_id LIKE 'featured:%'",
                ("id", card.Id), ("rev", card.Version));
            return await remove.ExecuteNonQueryAsync() == 1 ? new(action) : new(action, "stale");
        }
        var file = items.Find(i => i.Kind == request.Kind && i.Name == request.Name && i.Revision == request.Revision);
        if (file == null)
            return new(action, "missing");
        var id = Guid.NewGuid().ToString("N");
        List<GizmoHubContent> selected = [file];
        var body = JsonSerializer.Serialize(selected, Encoding);
        if (body.Length > MaxBody)
            return new(action, "full");
        await using var insert = Query("""
            INSERT INTO gizmo_hub (id,owner_id,slot,author,title,title_key,description,search_key,kinds,file_names,published,revision,updated,files,body)
            SELECT @newid, 'featured:' || r.owner_id || '/' || r.id, s.n, r.author, r.title, @key, r.description,
              r.search_key, @kinds, @names, 1, @revision, @stamp, 1, @body
            FROM gizmo_hub r CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3
              UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7
              UNION ALL SELECT 8 UNION ALL SELECT 9 UNION ALL SELECT 10 UNION ALL SELECT 11
              UNION ALL SELECT 12 UNION ALL SELECT 13 UNION ALL SELECT 14 UNION ALL SELECT 15) s
            WHERE r.id=@id AND r.published=1 AND r.revision=@rev AND r.owner_id NOT LIKE 'featured:%'
              AND NOT EXISTS (SELECT 1 FROM gizmo_hub x WHERE x.owner_id='featured:' || r.owner_id || '/' || r.id AND x.slot=s.n)
            ORDER BY s.n LIMIT 1 ON CONFLICT DO NOTHING
            """, ("newid", id), ("key", file.Kind + "/" + file.Name), ("id", card.Id),
            ("rev", card.Version), ("revision", file.Revision), ("kinds", Categories(selected)),
            ("names", Names(selected)), ("body", body), ("stamp", DateTime.UtcNow.Ticks));
        if (await insert.ExecuteNonQueryAsync() != 1)
            return new(action, "duplicate");
        var result = new GizmoHubResult(action) { Cards = [card] };
        Inspect(result, items);
        return result;
    }

    private async Task<GizmoHubResult> Issues()
    {
        var id = request.Repo;
        var action = request.Action;
        if (action == "report")
        {
            await using var insert = Query("""
                INSERT INTO gizmo_hub_issue (repo,number,author_id,author,title,body,state,revision)
                SELECT r.id, (SELECT COUNT(*) FROM gizmo_hub_issue WHERE repo=r.id)+1,
                  @me,@author,@title,@body,'open',1 FROM gizmo_hub r
                WHERE r.id=@id AND (r.published=1 OR r.owner_id=@me)
                  AND (SELECT COUNT(*) FROM gizmo_hub_issue WHERE repo=r.id)<128
                  AND (SELECT COUNT(*) FROM gizmo_hub_issue WHERE repo=r.id AND state='open' AND author_id=@me)<6
                  AND NOT EXISTS (SELECT 1 FROM gizmo_hub_issue WHERE repo=r.id AND author_id=@me
                    AND state='open' AND title=@title AND body=@body)
                ON CONFLICT DO NOTHING
                """, ("id", id), ("author", author), ("title", request.Name), ("body", request.Description));
            if (await insert.ExecuteNonQueryAsync() != 1)
                return new(action, "issue-limit");
        }
        else if (action == "resolve")
        {
            await using var update = Query("""
                UPDATE gizmo_hub_issue SET state=@state,revision=revision+1
                WHERE repo=@id AND number=@number AND revision=@version
                  AND EXISTS (SELECT 1 FROM gizmo_hub WHERE id=@id AND (owner_id=@me OR owner_id LIKE 'featured:' || @me || '/%'))
                """, ("id", id), ("state", request.State), ("number", request.Number), ("version", request.Version));
            if (await update.ExecuteNonQueryAsync() != 1)
                return new(action, "stale");
        }
        GizmoHubCard card;
        await using (var info = Query(Columns + " FROM gizmo_hub r WHERE r.id=@id AND (r.published=1 OR r.owner_id=@me)", ("id", id)))
        await using (var data = await info.ExecuteReaderAsync())
        {
            if (!await data.ReadAsync())
                return new(action, "missing");
            card = Card(data);
        }
        const int size = GizmoHubRequest.IssuePage;
        var issues = new List<GizmoHubIssue>();
        await using var query = Query("""
            SELECT i.number,i.title,i.body,i.author,i.state,i.revision
            FROM gizmo_hub_issue i JOIN gizmo_hub r ON r.id=i.repo
            WHERE i.repo=@id AND (r.published=1 OR r.owner_id=@me)
            ORDER BY i.number DESC LIMIT @size OFFSET @skip
            """, ("id", id), ("size", size + 1), ("skip", action == "report" ? 0 : size * request.Page));
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            issues.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetInt32(5)));
        return new(action) { Cards = [card], Issues = issues.Take(size).ToArray(), More = issues.Count > size };
    }

    public async Task<GizmoHubResult> Execute(GizmoHubContent? draft)
    {
        var result = await ExecuteRepository(draft);
        if (result.Error == "" && result.Packages == null && (request.Sync || request.Action is "libs" or "use" or "take" or "fetch"))
            result.Packages = (await Packages()).Items.ToArray();
        return result;
    }

    private async Task<GizmoHubResult> ExecuteRepository(GizmoHubContent? draft)
    {
        var action = request.Action;
        GizmoHubResult Error(string key) => new(action, key);
        if (action is "mine" or "feed" or "top" or "liked" or "featured")
            return await Browse();

        if (action == "libs")
            return new(action);
        if (action == "drop")
            return await Install(null);
        if (action is "issues" or "report" or "resolve")
            return await Issues();
        var id = request.Repo;
        if (action == "use" || action == "fetch" && request.Remote.Length > 0)
        {
            if (await FindRepository() is not { } found)
                return Error("missing");
            id = found;
        }
        if (action == "new")
        {
            var created = await Insert([]);
            if (created == null)
                return Error("quota");
            id = created;
        }
        var state = await Load(id);
        if (state == null)
            return Error("missing");
        var (card, items) = state.Value;
        if (action is "feature" or "unfeature")
            return await Curate(card, items, draft?.CanCurate == true);
        if (action is "take" or "fork" or "preview" or "pull" && request.Version != card.Version)
            return Error("stale");
        if (action is "take" or "pull" or "fetch")
        {
            var entry = items.Find(i => (action == "fetch" && request.Revision == 0 || i.Revision == request.Revision) &&
                i.Name == request.Name && i.Kind == request.Kind);
            if (entry != null && action is "pull" or "fetch" && entry.Kind == "lib")
                return await Install(new GizmoNugget(entry.Name, entry.Revision, id, card.Author, card.Title, entry.Text));
            if (entry == null)
                return Error("missing");
            if (draft != null)
            {
                draft.Costumes = entry.Costumes;
                draft.Libraries = items.Where(i => i.Kind == "code" && GizmoOs.ValidName(i.Name)).DistinctBy(i => i.Name).ToList();
            }
            return new GizmoHubResult(action)
            {
                Item = entry.Info(), Text = entry.Text, Panel = entry.Panel, Blocks = entry.Blocks, Layout = entry.Layout, Cards = [card],
            };
        }
        if (action == "fork")
        {
            var latest = items.DistinctBy(i => (i.Name, i.Kind)).ToList();
            foreach (var item in latest)
                item.Revision = 1;
            var created = await Insert(latest);
            if (created == null)
                return Error("quota");
            id = created;
        }
        else if (action is "like" or "unlike")
        {
            if (card.Mine || !card.Shared)
                return Error("denied");
            await using var like = Query(action == "like"
                ? "INSERT INTO gizmo_hub_like(repo,voter) SELECT id,@me FROM gizmo_hub WHERE id=@id AND published=1 AND owner_id<>@me ON CONFLICT DO NOTHING"
                : "DELETE FROM gizmo_hub_like WHERE repo=@id AND voter=@me", ("id", id));
            await like.ExecuteNonQueryAsync();
        }
        else if (action is not ("open" or "new" or "preview" or "use"))
        {
            if (!card.Mine)
                return Error("denied");
            if (request.Version != card.Version)
                return Error("stale");
            if (action == "delete")
                return await Write("DELETE FROM gizmo_hub") ? new GizmoHubResult(action) : Error("stale");
            if (action == "describe")
            {
                if (!await Write("UPDATE gizmo_hub SET description=@body,search_key=@search,revision=revision+1,updated=@stamp",
                        ("body", request.Description), ("stamp", DateTime.UtcNow.Ticks),
                        ("search", (card.Title + " " + card.Author + " " + request.Description).ToLowerInvariant())))
                    return Error("stale");
            }
            else if (action is "publish" or "private")
            {
                if (action == "publish" && items.Count == 0)
                    return Error("empty");
                if (!await Write("UPDATE gizmo_hub SET published=@flag,revision=revision+1,updated=@stamp",
                        ("flag", action == "publish" ? 1 : 0), ("stamp", DateTime.UtcNow.Ticks)))
                    return Error("stale");
            }
            else if (action is "commit" or "remove" or "push")
            {
                if (action == "remove")
                {
                    if (items.RemoveAll(i => i.Name == request.Name && i.Kind == request.Kind) == 0)
                        return Error("missing");
                }
                else
                {
                    if (draft == null)
                        return Error("invalid");
                    if (action == "commit")
                    {
                        draft.Name = request.Name;
                        draft.Kind = request.Kind;
                    }
                    List<GizmoHubContent> changes = action == "push" ? draft.Changes : [draft];
                    if (changes.Count is < 1 or > MaxFiles || changes.DistinctBy(x => (x.Kind, x.Name)).Count() != changes.Count)
                        return Error("invalid");
                    foreach (var file in changes)
                    {
                        file.Revision = checked(card.Version + 1);
                        var keep = History - 1;
                        items.RemoveAll(i => i.Name == file.Name && i.Kind == file.Kind && keep-- <= 0);
                        items.Insert(0, file);
                    }
                }
                var total = items.DistinctBy(i => (i.Name, i.Kind)).Count();
                var body = JsonSerializer.Serialize(items, Encoding);
                if (total > MaxFiles || body.Length > MaxBody)
                    return Error("full");
                if (!await Write("UPDATE gizmo_hub SET files=@files,kinds=@kinds,file_names=@names,body=@body,revision=revision+1,updated=@stamp",
                        ("files", total), ("kinds", Categories(items)), ("names", Names(items)), ("body", body), ("stamp", DateTime.UtcNow.Ticks)))
                    return Error("stale");
            }
            else
                return Error("denied");
        }
        if (action is not ("open" or "new" or "preview" or "use"))
        {
            state = await Load(id);
            if (state == null)
                return Error("missing");
            (card, items) = state.Value;
        }
        var result = new GizmoHubResult(action) { Cards = [card] };
        Inspect(result, items);
        return result;
    }
}
