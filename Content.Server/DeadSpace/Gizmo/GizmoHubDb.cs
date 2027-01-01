// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Data.Common;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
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
    private DbTransaction? _transaction;
    private const string Columns = """
        SELECT r.id,r.title,r.description,r.author,r.owner_id,r.published,r.revision,r.files,
          (SELECT COUNT(*) FROM gizmo_hub_like l WHERE l.repo=r.id) AS score,
          (SELECT COUNT(*) FROM gizmo_hub_like f WHERE f.repo=r.id AND f.voter=@me) AS liked, r.kinds,
          (SELECT COUNT(*) FROM gizmo_hub_issue i WHERE i.repo=r.id AND i.state='open') AS issues
        """;

    private DbCommand Query(string sql, params (string Name, object Value)[] parameters)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = _transaction;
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
        var values = new List<(string, object)> { ("pattern", "%" + search + "%"), ("skip", (long) request.Page * PageSize) };
        if (request.Kind != "")
            values.Add(("kind", "%," + request.Kind + ",%"));
        var cards = new List<GizmoHubCard>();
        await using (var query = Query(Columns + " FROM gizmo_hub r WHERE " + filter +
            " AND (r.search_key LIKE @pattern ESCAPE '!' OR EXISTS (SELECT 1 FROM gizmo_hub_version v " +
            "WHERE v.repo=r.id AND v.head=1 AND v.name_key LIKE @pattern ESCAPE '!')) ORDER BY " +
            order + "r.updated DESC, r.id LIMIT 8 OFFSET @skip", values.ToArray()))
        await using (var rows = await query.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
                cards.Add(Card(rows));
        }
        var result = new GizmoHubResult(request.Action) { Cards = cards.Take(PageSize).ToArray(), More = cards.Count > PageSize };
        if (cards.Count > 0)
            await Inspect(result, cards[0]);
        return result;
    }

    private async Task<GizmoHubCard?> Load(string id)
    {
        await using var q = Query(Columns + " FROM gizmo_hub r WHERE r.id=@id AND (r.published=1 OR r.owner_id=@me)", ("id", id));
        await using var rows = await q.ExecuteReaderAsync();
        return await rows.ReadAsync() ? Card(rows) : null;
    }

    private async Task<GizmoHubContent?> ReadFile(string id, string kind, string name, int revision)
    {
        await using var q = Query("""
            SELECT c.body,v.revision FROM gizmo_hub_version v
            JOIN gizmo_hub_content c ON c.id=v.content_id
            JOIN gizmo_hub r ON r.id=v.repo
            WHERE v.repo=@id AND v.kind=@kind AND v.name=@name AND (r.published=1 OR r.owner_id=@me)
              AND ((@rev=0 AND v.head=1) OR v.revision=@rev)
            """, ("id", id), ("kind", kind), ("name", name), ("rev", revision));
        await using var rows = await q.ExecuteReaderAsync();
        if (!await rows.ReadAsync())
            return null;
        var item = JsonSerializer.Deserialize<GizmoHubContent>(rows.GetString(0), Encoding)!;
        item.Revision = rows.GetInt32(1);
        return item;
    }

    private async Task Inspect(GizmoHubResult result, GizmoHubCard card)
    {
        if (card.Files == 0)
            return;
        const int fileSize = GizmoHubRequest.FilesPerPage;
        const int historySize = GizmoHubRequest.RevisionsPerPage;
        var page = request.Action is "open" or "preview" or "remove" ? request.Page : 0;
        result.FilePage = Math.Min(page, (card.Files - 1) / fileSize);
        var files = new List<GizmoHubFile>();
        await using (var q = Query("""
            SELECT v.kind,v.name,v.revision,v.size FROM gizmo_hub_version v JOIN gizmo_hub r ON v.repo=r.id
            WHERE v.repo=@id AND v.head=1 AND (r.published=1 OR r.owner_id=@me)
            ORDER BY v.revision DESC,v.kind,v.name LIMIT @limit OFFSET @skip
            """, ("id", card.Id), ("limit", fileSize + 1), ("skip", result.FilePage * fileSize)))
        await using (var rows = await q.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
                files.Add(new(rows.GetString(0), rows.GetString(1), rows.GetInt32(2), rows.GetInt32(3)));
        }
        if (files.Count == 0)
            return;
        result.MoreFiles = files.Count > fileSize;
        if (result.MoreFiles)
            files.RemoveAt(fileSize);
        var exact = request.Action is "preview" or "commit" or "feature";
        var selected = files.Find(f => f.Kind == request.Kind && (!exact || f.Name == request.Name));
        if (selected == null && request.Kind != "" && (exact || result.FilePage == 0 && result.MoreFiles))
        {
            await using var q = Query("""
                SELECT v.name,v.revision,v.size FROM gizmo_hub_version v JOIN gizmo_hub r ON v.repo=r.id
                WHERE v.repo=@id AND v.kind=@kind AND v.head=1 AND (r.published=1 OR r.owner_id=@me)
                  AND (@name='' OR v.name=@name) ORDER BY v.revision DESC,v.name LIMIT 1
                """, ("id", card.Id), ("kind", request.Kind), ("name", exact ? request.Name : ""));
            await using var rows = await q.ExecuteReaderAsync();
            if (await rows.ReadAsync())
            {
                selected = new(request.Kind, rows.GetString(0), rows.GetInt32(1), rows.GetInt32(2));
                files.Add(selected);
            }
        }
        if (selected == null && exact)
            return;
        selected ??= files.Find(f => f.Kind is "board" or "scheme") ?? files.Find(f => f.Kind == "ui") ?? files[0];
        result.Files = files.ToArray();
        var history = new List<GizmoHubFile>();
        var historyPage = request.Action == "preview" && request.Revision != selected.Revision
            ? request.HistoryPage : 0;
        await using (var q = Query("""
            SELECT v.revision,v.size FROM gizmo_hub_version v JOIN gizmo_hub r ON v.repo=r.id
            WHERE v.repo=@id AND v.kind=@kind AND v.name=@name AND (r.published=1 OR r.owner_id=@me)
            ORDER BY v.revision DESC LIMIT @limit OFFSET @skip
            """, ("id", card.Id), ("kind", selected.Kind), ("name", selected.Name),
            ("limit", historySize + 1), ("skip", (long) historyPage * historySize)))
        await using (var rows = await q.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
                history.Add(new(selected.Kind, selected.Name, rows.GetInt32(0), rows.GetInt32(1)));
        }
        if (history.Count == 0)
            return;
        result.MoreHistory = history.Count > historySize;
        result.HistoryPage = historyPage;
        result.History = history.Take(historySize).ToArray();
        var version = result.History.FirstOrDefault(f => exact && f.Revision == request.Revision) ?? history[0];
        var entry = await ReadFile(card.Id, version.Kind, version.Name, version.Revision);
        if (entry == null)
            return;
        result.Item = entry.Info();
        result.Text = entry.Text;
        result.Panel = entry.Panel;
        result.Blocks = entry.Blocks;
        result.Layout = entry.Layout;
    }

    private async Task AddVersion(string id, GizmoHubContent file)
    {
        var content = Guid.NewGuid().ToString("N");
        await using var payload = Query("INSERT INTO gizmo_hub_content (id,body) VALUES (@doc,@body)",
            ("doc", content), ("body", JsonSerializer.Serialize(file, Encoding)));
        await payload.ExecuteNonQueryAsync();
        await using var old = Query("""
            UPDATE gizmo_hub_version SET head=0 WHERE repo=@id AND kind=@kind AND name=@name AND head=1
            """, ("id", id), ("kind", file.Kind), ("name", file.Name));
        await old.ExecuteNonQueryAsync();
        await using var add = Query("""
            INSERT INTO gizmo_hub_version (repo,kind,name,name_key,revision,size,content_id,head)
            VALUES (@id,@kind,@name,@key,@rev,@size,@doc,1)
            """, ("id", id), ("kind", file.Kind), ("name", file.Name), ("key", file.Name.ToLowerInvariant()),
            ("rev", file.Revision), ("size", file.Info().Size), ("doc", content));
        await add.ExecuteNonQueryAsync();
    }

    private async Task<string?> Insert(string title, string description, GizmoHubCard? source = null)
    {
        var id = Guid.NewGuid().ToString("N");
        await using var create = Query("""
            INSERT INTO gizmo_hub (id,owner_id,author,title,title_key,description,search_key,kinds,revision,updated,files)
            VALUES (@id,@me,@author,@title,@key,@description,@search,@kinds,1,@stamp,@files)
            ON CONFLICT DO NOTHING
            """, ("id", id), ("author", author), ("title", title), ("key", title.ToLowerInvariant()),
            ("description", description), ("search", (title + " " + author + " " + description).ToLowerInvariant()),
            ("kinds", source?.Kinds ?? ",,"), ("stamp", DateTime.UtcNow.Ticks), ("files", source?.Files ?? 0));
        return await create.ExecuteNonQueryAsync() == 1 ? id : null;
    }

    private async Task RefreshFiles(string id)
    {
        var kinds = new List<string>();
        var count = 0;
        await using (var q = Query("SELECT kind,COUNT(*) FROM gizmo_hub_version WHERE repo=@id AND head=1 GROUP BY kind", ("id", id)))
        await using (var rows = await q.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
            {
                kinds.Add(rows.GetString(0));
                count += checked((int) rows.GetInt64(1));
            }
        }
        await using var update = Query("UPDATE gizmo_hub SET files=@files,kinds=@kinds WHERE id=@id AND owner_id=@me",
            ("id", id), ("files", count), ("kinds", "," + string.Join(",", kinds) + ","));
        await update.ExecuteNonQueryAsync();
    }

    private async Task<string> ImportArchive(GizmoHubContent archive)
    {
        await using var transaction = await db.BeginTransactionAsync();
        _transaction = transaction;
        try
        {
            var pending = new List<GizmoHubContent>();
            foreach (var item in archive.Changes)
            {
                var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(item, Encoding)));
                await using var receipt = Query("""
                    INSERT INTO gizmo_hub_import (owner_id,digest) VALUES (@me,@digest)
                    ON CONFLICT (owner_id,digest) DO NOTHING
                    """, ("digest", digest));
                if (await receipt.ExecuteNonQueryAsync() == 1)
                    pending.Add(item);
            }
            if (pending.Count == 0)
                return "";

            var id = await Insert(archive.Name, "") ??
                     await Insert(archive.Name + "_" + Guid.NewGuid().ToString("N")[..8], "");
            if (id == null)
                return "import-retry";
            foreach (var item in pending)
                await AddVersion(id, item);
            await RefreshFiles(id);
            await transaction.CommitAsync();
            return "imported";
        }
        finally
        {
            _transaction = null;
        }
    }

    private async Task<bool> Write(string sql, params (string, object)[] args)
    {
        await using var cmd = Query(sql + " WHERE id=@id AND owner_id=@me AND revision=@rev",
            [..args, ("id", request.Repo), ("rev", request.Version)]);
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    private async Task Packages(GizmoHubResult result)
    {
        const int pageSize = 3;
        var after = request.Action == "libs" ? request.Remote : "";
        await using var q = Query("""
            SELECT body FROM gizmo_hub_nugget WHERE owner_id=@me AND name>@after
            ORDER BY name LIMIT @limit
            """, ("after", after), ("limit", pageSize + 1));
        await using var rows = await q.ExecuteReaderAsync();
        var page = new List<GizmoNugget>();
        while (await rows.ReadAsync())
        {
            if (page.Count == pageSize)
            {
                result.MorePackages = true;
                break;
            }
            page.Add(JsonSerializer.Deserialize<GizmoNugget>(rows.GetString(0), Encoding)!);
        }
        result.Packages = page.ToArray();
        result.AppendPackages = after.Length != 0;
    }

    private async Task<GizmoHubResult> Install(GizmoNugget? package)
    {
        if (package == null)
        {
            await using var remove = Query("DELETE FROM gizmo_hub_nugget WHERE owner_id=@me AND name=@name", ("name", request.Name));
            if (await remove.ExecuteNonQueryAsync() == 0)
                return new(request.Action, "missing");
        }
        else
        {
            await using var save = Query("""
                INSERT INTO gizmo_hub_nugget (owner_id,name,body) VALUES (@me,@name,@body)
                ON CONFLICT (owner_id,name) DO UPDATE SET body=excluded.body
                WHERE @replace=1 OR gizmo_hub_nugget.body=excluded.body
                """, ("name", package.Name), ("body", JsonSerializer.Serialize(package, Encoding)),
                ("replace", request.Replace ? 1 : 0));
            if (await save.ExecuteNonQueryAsync() != 1)
                return new(request.Action, "conflict");
        }
        return new(request.Action);
    }

    private async Task LoadImports(string id, GizmoHubContent entry, GizmoHubContent draft)
    {
        if (entry.Kind is not ("board" or "code") || !GizmoLibrary.HasImports(entry.Text))
            return;
        var sources = new Dictionary<string, string>();
        while (true)
        {
            string? missing = null;
            GizmoLibrary.Resolve(entry.Text, key =>
            {
                if (sources.TryGetValue(key, out var text))
                    return text;
                missing ??= key;
                return "";
            }, out _, out _);
            if (missing == null || !GizmoOs.ValidName(missing) ||
                await ReadFile(id, "code", missing, 0) is not { } library)
                return;
            sources.Add(missing, library.Text);
            draft.Libraries.Add(library);
        }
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

    private async Task<GizmoHubResult> Curate(GizmoHubCard card, bool authorized)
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
        var id = Guid.NewGuid().ToString("N");
        await using var insert = Query("""
            INSERT INTO gizmo_hub (id,owner_id,author,title,title_key,description,search_key,kinds,published,revision,updated,files)
            SELECT @newid, 'featured:' || r.owner_id || '/' || r.id, r.author, r.title, @key, r.description,
              r.search_key, @kinds, 1, @revision, @stamp, 1
            FROM gizmo_hub r WHERE r.id=@id AND r.published=1 AND r.revision=@rev AND r.owner_id NOT LIKE 'featured:%'
            ON CONFLICT DO NOTHING
            """, ("newid", id), ("key", request.Kind + "/" + request.Name), ("id", card.Id),
            ("rev", card.Version), ("revision", request.Revision), ("kinds", "," + request.Kind + ","), ("stamp", DateTime.UtcNow.Ticks));
        if (await insert.ExecuteNonQueryAsync() != 1)
            return new(action, "duplicate");
        await using var copy = Query("""
            INSERT INTO gizmo_hub_version (repo,kind,name,name_key,revision,size,content_id,head)
            SELECT @target,kind,name,name_key,revision,size,content_id,1 FROM gizmo_hub_version
            WHERE repo=@source AND kind=@kind AND name=@name AND revision=@rev
            """, ("target", id), ("source", card.Id), ("kind", request.Kind), ("name", request.Name), ("rev", request.Revision));
        if (await copy.ExecuteNonQueryAsync() != 1)
            return new(action, "missing");
        var result = new GizmoHubResult(action) { Cards = [card] };
        await Inspect(result, card);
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
                SELECT r.id, (SELECT COALESCE(MAX(number),0)+1 FROM gizmo_hub_issue WHERE repo=r.id),
                  @me,@author,@title,@body,'open',1 FROM gizmo_hub r
                WHERE r.id=@id AND (r.published=1 OR r.owner_id=@me)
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
            """, ("id", id), ("size", size + 1), ("skip", action == "report" ? 0L : (long) size * request.Page));
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            issues.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetInt32(5)));
        return new(action) { Cards = [card], Issues = issues.Take(size).ToArray(), More = issues.Count > size };
    }

    public async Task<GizmoHubResult> Execute(GizmoHubContent? draft)
    {
        var notice = "";
        if (request.Action == "mine" && draft is { Changes.Count: > 0 })
        {
            try
            {
                notice = await ImportArchive(draft);
            }
            catch (DbException)
            {
                notice = "import-retry";
            }
        }
        var mutation = request.Action is "new" or "fork" or "commit" or "push" or "remove" or "feature";
        await using var tx = mutation ? await db.BeginTransactionAsync() : null;
        _transaction = tx;
        var result = await ExecuteRepository(draft);
        if (tx != null)
        {
            if (result.Error != "")
                return result;
            await tx.CommitAsync();
            _transaction = null;
        }
        result.ImportNotice = notice;
        if (result.Error == "" && (request.Sync || request.Action is "libs" or "use" or "take" or "fetch" or "pull" or "drop"))
            await Packages(result);
        return result;
    }

    private async Task<GizmoHubResult> ExecuteRepository(GizmoHubContent? draft)
    {
        var action = request.Action;
        GizmoHubResult Error(string key) => new(action, key);
        if (action is "mine" or "liked" or "feed" or "top" or "featured")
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
            var created = await Insert(request.Name, request.Description);
            if (created == null)
                return Error("quota");
            id = created;
        }
        var card = await Load(id);
        if (card == null)
            return Error("missing");
        if (action is "feature" or "unfeature")
            return await Curate(card, draft?.CanCurate == true);
        if (action is "take" or "fork" or "preview" or "pull" && request.Version != card.Version)
            return Error("stale");
        if (action is "take" or "pull" or "fetch")
        {
            if (request.Revision == 0 && action != "fetch")
                return Error("missing");
            var entry = await ReadFile(id, request.Kind, request.Name, request.Revision);
            if (entry == null)
                return Error("missing");
            if (action is "pull" or "fetch" && entry.Kind == "lib")
                return await Install(new GizmoNugget(entry.Name, entry.Revision, id, card.Author, card.Title, entry.Text));
            if (draft != null)
            {
                draft.Costumes = entry.Costumes;
                await LoadImports(id, entry, draft);
            }
            return new GizmoHubResult(action)
            {
                Item = entry.Info(), Text = entry.Text, Panel = entry.Panel, Blocks = entry.Blocks, Layout = entry.Layout, Cards = [card],
            };
        }
        if (action == "fork")
        {
            var created = await Insert(request.Name, request.Description, card);
            if (created == null)
                return Error("quota");
            await using var copy = Query("""
                INSERT INTO gizmo_hub_version (repo,kind,name,name_key,revision,size,content_id,head)
                SELECT @target,v.kind,v.name,v.name_key,1,v.size,v.content_id,1
                FROM gizmo_hub_version v JOIN gizmo_hub r ON r.id=v.repo
                WHERE v.repo=@source AND v.head=1 AND r.revision=@rev AND (r.published=1 OR r.owner_id=@me)
                """, ("target", created), ("source", id), ("rev", card.Version));
            if (await copy.ExecuteNonQueryAsync() != card.Files)
                return Error("stale");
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
                if (action == "publish" && card.Files == 0)
                    return Error("empty");
                if (!await Write("UPDATE gizmo_hub SET published=@flag,revision=revision+1,updated=@stamp",
                        ("flag", action == "publish" ? 1 : 0), ("stamp", DateTime.UtcNow.Ticks)))
                    return Error("stale");
            }
            else if (action is "commit" or "remove" or "push")
            {
                if (action != "remove" && draft == null)
                    return Error("invalid");
                if (!await Write("UPDATE gizmo_hub SET revision=revision+1,updated=@stamp", ("stamp", DateTime.UtcNow.Ticks)))
                    return Error("stale");
                if (action == "remove")
                {
                    await using var remove = Query("DELETE FROM gizmo_hub_version WHERE repo=@id AND kind=@kind AND name=@name",
                        ("id", id), ("kind", request.Kind), ("name", request.Name));
                    if (await remove.ExecuteNonQueryAsync() == 0)
                        return Error("missing");
                }
                else
                {
                    if (action == "commit")
                    {
                        draft!.Name = request.Name;
                        draft.Kind = request.Kind;
                    }
                    List<GizmoHubContent> changes = action == "push" ? draft!.Changes : [draft!];
                    if (changes.Count is < 1 or > GizmoHubRequest.PushBatch ||
                        changes.DistinctBy(x => (x.Kind, x.Name)).Count() != changes.Count)
                        return Error("invalid");
                    foreach (var file in changes)
                    {
                        file.Revision = checked(card.Version + 1);
                        await AddVersion(id, file);
                    }
                }
                await RefreshFiles(id);
            }
            else
                return Error("denied");
        }
        if (action is not ("open" or "new" or "preview" or "use"))
        {
            card = await Load(id);
            if (card == null)
                return Error("missing");
        }
        var result = new GizmoHubResult(action) { Cards = [card] };
        await Inspect(result, card);
        return action == "preview" && result.Item == null ? Error("missing") : result;
    }
}
