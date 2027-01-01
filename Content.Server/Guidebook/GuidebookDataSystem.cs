using System.Reflection;
using Content.Shared.Guidebook;
using Robust.Server.Player; // DS14
using Robust.Shared.Enums; // DS14
using Robust.Shared.Network; // DS14
using Robust.Shared.Player; // DS14
using Robust.Shared.Prototypes;
using Robust.Shared.Timing; // DS14
using Robust.Shared.Utility;

namespace Content.Server.Guidebook;

/// <summary>
/// Server system for identifying component fields/properties to extract values from entity prototypes.
/// Extracted data is sent to clients when they connect or when prototypes are reloaded.
/// </summary>
public sealed partial class GuidebookDataSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IGameTiming _timing = default!; // DS14
    [Dependency] private IPlayerManager _playerManager = default!; // DS14

    private static readonly TimeSpan RequestCooldown = TimeSpan.FromSeconds(2); // DS14

    private readonly Dictionary<string, List<MemberInfo>> _tagged = [];
    private readonly Dictionary<NetUserId, TimeSpan> _lastRequest = new(); // DS14
    private GuidebookData _cachedData = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<RequestGuidebookDataEvent>(OnRequestRules);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged; // DS14

        // Build initial cache
        GatherData(ref _cachedData);
    }

    // DS14-start
    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
            _lastRequest.Remove(e.Session.UserId);
    }
    // DS14-end

    private void OnRequestRules(RequestGuidebookDataEvent ev, EntitySessionEventArgs args)
    {
        // DS14-start
        var now = _timing.CurTime;
        if (_lastRequest.TryGetValue(args.SenderSession.UserId, out var last) && now - last < RequestCooldown)
            return;

        _lastRequest[args.SenderSession.UserId] = now;
        // DS14-end

        // Send cached data to requesting client
        var sendEv = new UpdateGuidebookDataEvent(_cachedData);
        RaiseNetworkEvent(sendEv, args.SenderSession);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        // We only care about entity prototypes
        if (!args.WasModified<EntityPrototype>())
            return;

        // The entity prototypes changed! Clear our cache and regather data
        RebuildDataCache();

        // Send new data to all clients
        var ev = new UpdateGuidebookDataEvent(_cachedData);
        RaiseNetworkEvent(ev);
    }

    private void GatherData(ref GuidebookData cache)
    {
        // Just for debug metrics
        var memberCount = 0;
        var prototypeCount = 0;

        if (_tagged.Count == 0)
        {
            // Scan component registrations to find members tagged for extraction
            foreach (var registration in EntityManager.ComponentFactory.GetAllRegistrations())
            {
                foreach (var member in registration.Type.GetMembers())
                {
                    if (member.HasCustomAttribute<GuidebookDataAttribute>())
                    {
                        // Note this component-member pair for later
                        _tagged.GetOrNew(registration.Name).Add(member);
                        memberCount++;
                    }
                }
            }
        }

        // Scan entity prototypes for the component-member pairs we noted
        var entityPrototypes = _protoMan.EnumeratePrototypes<EntityPrototype>();
        foreach (var prototype in entityPrototypes)
        {
            foreach (var (component, entry) in prototype.Components)
            {
                if (!_tagged.TryGetValue(component, out var members))
                    continue;

                prototypeCount++;

                foreach (var member in members)
                {
                    // It's dumb that we can't just do member.GetValue, but we can't, so
                    var value = member switch
                    {
                        FieldInfo field => field.GetValue(entry.Component),
                        PropertyInfo property => property.GetValue(entry.Component),
                        _ => throw new NotImplementedException("Unsupported member type")
                    };
                    // Add it into the data cache
                    cache.AddData(prototype.ID, component, member.Name, value);
                }
            }
        }

        Log.Debug($"Collected {cache.Count} Guidebook Protodata value(s) - {prototypeCount} matched prototype(s), {_tagged.Count} component(s), {memberCount} member(s)");
    }

    /// <summary>
    /// Clears the cached data, then regathers it.
    /// </summary>
    private void RebuildDataCache()
    {
        _cachedData.Clear();
        GatherData(ref _cachedData);
    }
}
