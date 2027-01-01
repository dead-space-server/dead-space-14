using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.DeadSpace.CCCCVars;
using Robust.Shared.Asynchronous;
using Robust.Shared.Collections;
using Robust.Shared.Configuration;
using Robust.Shared.Exceptions;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Players.PlayTimeTracking;

public delegate void CalcPlayTimeTrackersCallback(ICommonSession player, HashSet<string> trackers);

/// <summary>
/// Tracks play time for players, across all roles.
/// </summary>
/// <remarks>
/// <para>
/// Play time is tracked in distinct "trackers" (defined in <see cref="PlayTimeTrackerPrototype"/>).
/// Most jobs correspond to one such tracker, but there are also more trackers like <c>"Overall"</c> which tracks cumulative playtime across all roles.
/// </para>
/// <para>
/// To actually figure out what trackers are active, <see cref="CalcTrackers"/> is invoked in a "refresh".
/// The next time the trackers are refreshed, these trackers all get the time since the last refresh added.
/// Refreshes are triggered by <see cref="QueueRefreshTrackers"/>, and should be raised through events such as players' roles changing.
/// </para>
/// <para>
/// Because the calculation system does not persistently keep ticking timers,
/// APIs like <see cref="GetPlayTimeForTracker"/> will not see live-updating information.
/// A light-weight form of refresh is a "flush" through <see cref="FlushTracker"/>.
/// This will not cause active trackers to be re-calculated like a refresh,
/// but it will ensure stored play time info is up to date.
/// </para>
/// <para>
/// Trackers are auto-saved to DB on a cvar-configured interval. This interval is independent of refreshes,
/// but does do a flush to get the latest info.
/// Some things like round restarts and player disconnects cause immediate saving of one or all sessions.
/// </para>
/// <para>
/// Tracker data is loaded from the database when the client connects as part of <see cref="UserDbDataManager"/>.
/// </para>
/// <para>
/// Timing logic in this manager is ran **out** of simulation.
/// This means that we use real time, not simulation time, for timing everything here.
/// </para>
/// <para>
/// Operations like refreshing and sending play time info to clients are deferred until the next frame (note: not tick).
/// </para>
/// </remarks>
public sealed partial class PlayTimeTrackingManager : ISharedPlaytimeManager, IPostInjectInit
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ITaskManager _task = default!;
    [Dependency] private IRuntimeLog _runtimeLog = default!;
    [Dependency] private UserDbDataManager _userDb = default!;

    private ISawmill _sawmill = default!;

    // List of players that need some kind of update (refresh timers or resend).
    private ValueList<ICommonSession> _playersDirty;

    // DB auto-saving logic.
    private TimeSpan _saveInterval;
    private TimeSpan _lastSave;
    private static float _play_time_multiplier = 1f;

    // List of pending DB save operations.
    // We must block server shutdown on these to avoid losing data.
    private readonly List<Task> _pendingSaveTasks = new();
    private readonly object _pendingUserSaveTasksLock = new();
    private readonly Dictionary<NetUserId, HashSet<PendingUserSave>> _pendingUserSaveTasks = new();
    private readonly ConcurrentDictionary<NetUserId, SemaphoreSlim> _saveLocks = new();

    private readonly Dictionary<ICommonSession, PlayTimeData> _playTimeData = new();

    public event CalcPlayTimeTrackersCallback? CalcTrackers;

    public event Action<ICommonSession>? SessionPlayTimeUpdated;

    public void Initialize()
    {
        _sawmill = Logger.GetSawmill("play_time");

        _net.RegisterNetMessage<MsgPlayTime>();

        _cfg.OnValueChanged(CCVars.PlayTimeSaveInterval, f => _saveInterval = TimeSpan.FromSeconds(f), true);

        _cfg.OnValueChanged(CCCCVars.PlayTimeMultiplier, multiplier_num => _play_time_multiplier = multiplier_num, true);
    }

    public void Shutdown()
    {
        Save();

        _task.BlockWaitOnTask(Task.WhenAll(_pendingSaveTasks));
    }

    public void Update()
    {
        // NOTE: This is run **out** of simulation. This is intentional.

        UpdateDirtyPlayers();

        if (_timing.RealTime < _lastSave + _saveInterval)
            return;

        Save();
    }

    private void UpdateDirtyPlayers()
    {
        if (_playersDirty.Count == 0)
            return;

        var time = _timing.RealTime;

        foreach (var player in _playersDirty)
        {
            if (!_playTimeData.TryGetValue(player, out var data))
                continue;

            DebugTools.Assert(data.IsDirty);

            if (data.NeedRefreshTackers)
            {
                RefreshSingleTracker(player, data, time);
            }

            if (data.NeedSendTimers)
            {
                SendPlayTimes(player);
                data.NeedSendTimers = false;
            }

            data.IsDirty = false;
        }

        _playersDirty.Clear();
    }

    private void RefreshSingleTracker(ICommonSession dirty, PlayTimeData data, TimeSpan time)
    {
        DebugTools.Assert(data.Initialized);

        FlushSingleTracker(data, time);

        data.NeedRefreshTackers = false;

        data.ActiveTrackers.Clear();

        // Fetch new trackers.
        // Inside try catch to avoid state corruption from bad callback code.
        try
        {
            CalcTrackers?.Invoke(dirty, data.ActiveTrackers);
        }
        catch (Exception e)
        {
            _runtimeLog.LogException(e, "PlayTime CalcTrackers");
            data.ActiveTrackers.Clear();
        }
    }

    /// <summary>
    /// Flush all trackers for all players.
    /// </summary>
    /// <seealso cref="FlushTracker"/>
    public void FlushAllTrackers()
    {
        var time = _timing.RealTime;

        foreach (var data in _playTimeData.Values)
        {
            FlushSingleTracker(data, time);
        }
    }

    /// <summary>
    /// Flush time tracker information for a player,
    /// so APIs like <see cref="GetPlayTimeForTracker"/> return up-to-date info.
    /// </summary>
    /// <seealso cref="FlushAllTrackers"/>
    public void FlushTracker(ICommonSession player)
    {
        var time = _timing.RealTime;
        var data = _playTimeData[player];

        FlushSingleTracker(data, time);
    }

    private static void FlushSingleTracker(PlayTimeData data, TimeSpan time)
    {
        var delta = time - data.LastUpdate;
        data.LastUpdate = time;

        // Flush active trackers into semi-permanent storage.
        foreach (var active in data.ActiveTrackers)
        {
            AddTimeToTracker(data, active, delta);
        }
    }

    public IReadOnlyDictionary<string, TimeSpan> GetPlayTimes(ICommonSession session)
    {
        return GetTrackerTimes(session);
    }

    private void SendPlayTimes(ICommonSession pSession)
    {
        var roles = GetTrackerTimes(pSession);

        var msg = new MsgPlayTime
        {
            Trackers = roles
        };

        _net.ServerSendMessage(msg, pSession.Channel);
        SessionPlayTimeUpdated?.Invoke(pSession);
    }

    /// <summary>
    /// Save all modified time trackers for all players to the database.
    /// </summary>
    public async void Save()
    {
        FlushAllTrackers();

        _lastSave = _timing.RealTime;

        TrackPending(DoSaveAsync());
    }

    /// <summary>
    /// Save all modified time trackers for a player to the database.
    /// </summary>
    public async void SaveSession(ICommonSession session)
    {
        // This causes all trackers to refresh, ah well.
        FlushAllTrackers();

        TrackPending(DoSaveSessionAsync(session));
    }

    /// <summary>
    /// Track a database save task to make sure we block server shutdown on it.
    /// </summary>
    private async void TrackPending(Task task)
    {
        _pendingSaveTasks.Add(task);

        try
        {
            await task;
        }
        catch (Exception e)
        {
            _sawmill.Error("Playtime save task failed after retries: {Exception}", e);
        }
        finally
        {
            _pendingSaveTasks.Remove(task);
        }
    }

    private async Task DoSaveAsync()
    {
        var savedTrackers = new List<(NetUserId User, PlayTimeData Data, string Tracker, TimeSpan Time)>();

        foreach (var (player, data) in _playTimeData)
        {
            foreach (var tracker in data.DbTrackersDirty)
            {
                var time = data.TrackerTimes[tracker];
                savedTrackers.Add((player.UserId, data, tracker, time));
            }
        }

        if (savedTrackers.Count == 0)
            return;

        var users = savedTrackers.Select(update => update.User).Distinct().ToArray();
        var pendingSave = RegisterPendingUserSaveTasks(users);
        List<SemaphoreSlim>? saveLocks = null;
        Exception? saveError = null;
        var savedCount = 0;

        // NOTE: we do replace updates here, not incremental additions.
        // This means that if you're playing on two servers at the same time, they'll step on each other's feet.
        // This is considered fine.
        try
        {
            saveLocks = await AcquirePlayTimeSaveLocksAsync(users);
            var currentUpdates = savedTrackers
                .Where(update => update.Data.TrackerTimes.GetValueOrDefault(update.Tracker) == update.Time)
                .ToArray();

            if (currentUpdates.Length == 0)
                return;

            var log = currentUpdates
                .Select(update => new PlayTimeUpdate(update.User, update.Tracker, update.Time))
                .ToArray();

            await UpdatePlayTimesWithRetry(log);
            savedCount = log.Length;
            foreach (var (_, data, tracker, savedValue) in currentUpdates)
            {
                if (data.TrackerTimes.GetValueOrDefault(tracker) == savedValue)
                {
                    data.DbTrackersDirty.Remove(tracker);
                }
            }
        }
        catch (Exception e)
        {
            saveError = e;
            throw;
        }
        finally
        {
            if (saveLocks != null)
                ReleasePlayTimeSaveLocks(saveLocks);

            CompletePendingUserSaveTasks(users, pendingSave, saveError);
        }

        _sawmill.Debug($"Saved {savedCount} trackers");
    }

    private async Task DoSaveSessionAsync(ICommonSession session)
    {
        var log = new List<PlayTimeUpdate>();

        var data = _playTimeData[session];

        foreach (var tracker in data.DbTrackersDirty)
        {
            log.Add(new PlayTimeUpdate(session.UserId, tracker, data.TrackerTimes[tracker]));
        }

        if (log.Count == 0)
            return;

        var savedValues = log.ToDictionary(update => update.Tracker, update => update.Time);
        var pendingSave = RegisterPendingUserSaveTasks([session.UserId]);
        List<SemaphoreSlim>? saveLocks = null;
        Exception? saveError = null;

        // NOTE: we do replace updates here, not incremental additions.
        // This means that if you're playing on two servers at the same time, they'll step on each other's feet.
        // This is considered fine.
        try
        {
            saveLocks = await AcquirePlayTimeSaveLocksAsync([session.UserId]);
            log = log
                .Where(update => data.TrackerTimes.GetValueOrDefault(update.Tracker) == update.Time)
                .ToList();

            if (log.Count == 0)
                return;

            await UpdatePlayTimesWithRetry(log);
            foreach (var tracker in data.DbTrackersDirty.ToArray())
            {
                if (savedValues.TryGetValue(tracker, out var savedValue) &&
                    data.TrackerTimes.GetValueOrDefault(tracker) == savedValue)
                {
                    data.DbTrackersDirty.Remove(tracker);
                }
            }
        }
        catch (Exception e)
        {
            saveError = e;
            throw;
        }
        finally
        {
            if (saveLocks != null)
                ReleasePlayTimeSaveLocks(saveLocks);

            CompletePendingUserSaveTasks([session.UserId], pendingSave, saveError);
        }

        _sawmill.Debug($"Saved {log.Count} trackers for {session.Name}");
    }

    private async Task UpdatePlayTimesWithRetry(IReadOnlyCollection<PlayTimeUpdate> updates)
    {
        const int maxAttempts = 3;
        var retryDelay = TimeSpan.FromMilliseconds(250);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _db.UpdatePlayTimes(updates);
                return;
            }
            catch (Exception e) when (attempt < maxAttempts)
            {
                _sawmill.Warning("Playtime save failed on attempt {Attempt}/{MaxAttempts}; retrying in {Delay}ms. Error: {Error}",
                    attempt,
                    maxAttempts,
                    retryDelay.TotalMilliseconds,
                    e.Message);

                await Task.Delay(retryDelay);
                retryDelay *= 2;
            }
        }
    }

    private async Task<List<SemaphoreSlim>> AcquirePlayTimeSaveLocksAsync(IEnumerable<NetUserId> users)
    {
        var locks = new List<SemaphoreSlim>();

        try
        {
            foreach (var user in users.Distinct().OrderBy(user => user.UserId))
            {
                var userLock = _saveLocks.GetOrAdd(user, _ => new SemaphoreSlim(1, 1));
                await userLock.WaitAsync();
                locks.Add(userLock);
            }

            return locks;
        }
        catch
        {
            ReleasePlayTimeSaveLocks(locks);
            throw;
        }
    }

    private static void ReleasePlayTimeSaveLocks(List<SemaphoreSlim> locks)
    {
        foreach (var userLock in locks)
        {
            userLock.Release();
        }
    }

    public Task WaitPendingSaves(NetUserId userId, CancellationToken cancel)
    {
        Task[] pendingSaves;
        lock (_pendingUserSaveTasksLock)
        {
            if (!_pendingUserSaveTasks.TryGetValue(userId, out var saves) || saves.Count == 0)
                return Task.CompletedTask;

            pendingSaves = saves.Select(save => save.Task).ToArray();
        }

        return Task.WhenAll(pendingSaves).WaitAsync(cancel);
    }

    private PendingUserSave RegisterPendingUserSaveTasks(IEnumerable<NetUserId> users)
    {
        var pendingSave = new PendingUserSave();

        lock (_pendingUserSaveTasksLock)
        {
            foreach (var user in users)
            {
                ref var saves = ref CollectionsMarshal.GetValueRefOrAddDefault(_pendingUserSaveTasks, user, out _);
                saves ??= [];
                saves.Add(pendingSave);
            }
        }

        return pendingSave;
    }

    private void CompletePendingUserSaveTasks(IEnumerable<NetUserId> users, PendingUserSave pendingSave, Exception? error)
    {
        lock (_pendingUserSaveTasksLock)
        {
            foreach (var user in users)
            {
                if (!_pendingUserSaveTasks.TryGetValue(user, out var saves))
                    continue;

                saves.Remove(pendingSave);
                if (saves.Count == 0)
                    _pendingUserSaveTasks.Remove(user);
            }
        }

        pendingSave.Complete(error);
    }

    private sealed partial class PendingUserSave
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Task => _completion.Task;

        public void Complete(Exception? error)
        {
            if (error == null)
                _completion.TrySetResult();
            else
                _completion.TrySetException(error);
        }
    }

    public async Task LoadData(ICommonSession session, CancellationToken cancel)
    {
        //DS-14 start
        var grantGlobe = _cfg.GetCVar(CCVars.HolidaysEnabled) &&
                         DeadSpace.NewYear.NewYearSeason.GlobeAvailable(DateTimeOffset.UtcNow);
        //DS-14 end
        var data = new PlayTimeData();
        _playTimeData.Add(session, data);

        var playTimes = await _db.GetPlayTimes(session.UserId, cancel);
        cancel.ThrowIfCancellationRequested();

        foreach (var timer in playTimes)
        {
            data.TrackerTimes.Add(timer.Tracker, timer.TimeSpent);
        }

        //DS-14 start
        const string souvenir = Content.Shared.DeadSpace.NewYear.NewYearGlobeLoadoutEffect.Tracker;
        if (grantGlobe && !data.TrackerTimes.ContainsKey(souvenir))
        {
            data.TrackerTimes[souvenir] = TimeSpan.FromSeconds(1);
            data.DbTrackersDirty.Add(souvenir);
        }
        //DS-14 end
        data.Initialized = true;

        QueueRefreshTrackers(session);
        QueueSendTimers(session);
    }

    public void ClientDisconnected(ICommonSession session)
    {
        SaveSession(session);

        _playTimeData.Remove(session);
    }

    public void AddTimeToTracker(ICommonSession id, string tracker, TimeSpan time)
    {
        if (!_playTimeData.TryGetValue(id, out var data) || !data.Initialized)
            throw new InvalidOperationException("Play time info is not yet loaded for this player!");

        AddTimeToTracker(data, tracker, time);
    }

    private static void AddTimeToTracker(PlayTimeData data, string tracker, TimeSpan time)
    {
        ref var timer = ref CollectionsMarshal.GetValueRefOrAddDefault(data.TrackerTimes, tracker, out _);
        timer += time * _play_time_multiplier;

        data.DbTrackersDirty.Add(tracker);
    }

    public void AddTimeToOverallPlaytime(ICommonSession id, TimeSpan time)
    {
        AddTimeToTracker(id, PlayTimeTrackingShared.TrackerOverall, time);
    }

    public void SetTrackerTimes(ICommonSession id, IReadOnlyDictionary<string, TimeSpan> times)
    {
        if (!_playTimeData.TryGetValue(id, out var data) || !data.Initialized)
            throw new InvalidOperationException("Play time info is not yet loaded for this player!");

        FlushSingleTracker(data, _timing.RealTime);

        foreach (var (tracker, time) in times)
        {
            data.TrackerTimes[tracker] = time;
            data.DbTrackersDirty.Add(tracker);
        }

        QueueSendTimers(id);
    }

    public TimeSpan GetOverallPlaytime(ICommonSession id)
    {
        return GetPlayTimeForTracker(id, PlayTimeTrackingShared.TrackerOverall);
    }

    public bool TryGetTrackerTimes(ICommonSession id, [NotNullWhen(true)] out Dictionary<string, TimeSpan>? time)
    {
        time = null;

        if (!_playTimeData.TryGetValue(id, out var data) || !data.Initialized)
        {
            return false;
        }

        time = data.TrackerTimes;
        return true;
    }

    public bool TryGetTrackerTime(ICommonSession id, string tracker, [NotNullWhen(true)] out TimeSpan? time)
    {
        time = null;
        if (!TryGetTrackerTimes(id, out var times))
            return false;

        if (!times.TryGetValue(tracker, out var t))
            return false;

        time = t;
        return true;
    }

    public Dictionary<string, TimeSpan> GetTrackerTimes(ICommonSession id)
    {
        if (!_playTimeData.TryGetValue(id, out var data) || !data.Initialized)
            throw new InvalidOperationException("Play time info is not yet loaded for this player!");

        return data.TrackerTimes;
    }

    public TimeSpan GetPlayTimeForTracker(ICommonSession id, string tracker)
    {
        if (!_playTimeData.TryGetValue(id, out var data) || !data.Initialized)
            throw new InvalidOperationException("Play time info is not yet loaded for this player!");

        return data.TrackerTimes.GetValueOrDefault(tracker);
    }

    /// <summary>
    /// Queue for play time trackers to be refreshed on a player, in case the set of active trackers may have changed.
    /// </summary>
    public void QueueRefreshTrackers(ICommonSession player)
    {
        if (DirtyPlayer(player) is { } data)
            data.NeedRefreshTackers = true;
    }

    /// <summary>
    /// Queue for play time information to be sent to a client, for showing in UIs etc.
    /// </summary>
    public void QueueSendTimers(ICommonSession player)
    {
        if (DirtyPlayer(player) is { } data)
            data.NeedSendTimers = true;
    }

    private PlayTimeData? DirtyPlayer(ICommonSession player)
    {
        if (!_playTimeData.TryGetValue(player, out var data) || !data.Initialized)
            return null;

        if (!data.IsDirty)
        {
            data.IsDirty = true;
            _playersDirty.Add(player);
        }

        return data;
    }

    /// <summary>
    /// Play time info for a particular player.
    /// </summary>
    private sealed partial class PlayTimeData
    {
        // Queued update flags
        public bool IsDirty;
        public bool NeedRefreshTackers;
        public bool NeedSendTimers;

        // Active tracking info
        public readonly HashSet<string> ActiveTrackers = new();
        public TimeSpan LastUpdate;

        // Stored tracked time info.

        /// <summary>
        /// Have we finished retrieving our data from the DB?
        /// </summary>
        public bool Initialized;

        public readonly Dictionary<string, TimeSpan> TrackerTimes = new();

        /// <summary>
        /// Set of trackers which are different from their DB values and need to be saved to DB.
        /// </summary>
        public readonly HashSet<string> DbTrackersDirty = new();
    }

    void IPostInjectInit.PostInject()
    {
        _userDb.AddOnLoadPlayer(LoadData);
        _userDb.AddOnPlayerDisconnect(ClientDisconnected);
    }
}
