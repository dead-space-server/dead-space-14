// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration.Managers;
using Content.Server.GameTicking;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.Administration.GameRules;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Administration.GameRules;

public sealed partial class GameRulesServerSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    private readonly Dictionary<(TimeSpan, string), EntityUid> _ruleEntities = new();
    private readonly Dictionary<EntityUid, string> _addedByAdmin = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => ClearRoundData());
        SubscribeNetworkEvent<RequestGameRulesListMessage>(OnRequestGameRulesList);
        SubscribeNetworkEvent<AddGameRuleRequestMessage>(OnAddGameRuleRequest);
    }

    private void OnAddGameRuleRequest(AddGameRuleRequestMessage msg, EntitySessionEventArgs args)
    {
        if (!_adminManager.HasAdminFlag(args.SenderSession, AdminFlags.Admin) ||
            !_adminManager.HasAdminFlag(args.SenderSession, AdminFlags.Fun))
        {
            Log.Warning($"Rejected unauthorized game rule request '{msg.RuleId}' from " +
                        $"{args.SenderSession.Name} ({args.SenderSession.UserId}).");
            return;
        }

        if (!_prototypeManager.TryIndex<EntityPrototype>(msg.RuleId, out var prototype) || prototype.Abstract ||
            !prototype.HasComponent<GameRuleComponent>(EntityManager.ComponentFactory))
            return;

        var entity = _ticker.AddGameRule(msg.RuleId);
        if (!entity.IsValid())
            return;

        _addedByAdmin[entity] = args.SenderSession.Name;
        if (_ticker.RunLevel == GameRunLevel.InRound)
            _ticker.StartGameRule(entity);
    }

    private void OnRequestGameRulesList(RequestGameRulesListMessage msg, EntitySessionEventArgs args)
    {
        if (!_adminManager.HasAdminFlag(args.SenderSession, AdminFlags.Admin))
            return;

        const string pendingSuffix = " (Pending)";
        var allRules = _ticker.AllPreviousGameRules;
        var entries = new List<RuleEntry>();

        if (allRules.Count > 0)
        {
            var sorted = allRules.OrderBy(rule => rule.Item1).ToList();
            foreach (var (time, rule) in sorted)
            {
                var displayRule = rule;
                string? admin = null;
                if (_ruleEntities.TryGetValue((time, rule), out var entity))
                {
                    _addedByAdmin.TryGetValue(entity, out admin);
                    if (rule.EndsWith(pendingSuffix, StringComparison.Ordinal) && HasComp<EndedGameRuleComponent>(entity))
                        displayRule = rule[..^pendingSuffix.Length] + " (Cancelled)";
                }

                entries.Add(new RuleEntry(time, displayRule, admin));
            }
        }

        var roundActive = _ticker.RunLevel == GameRunLevel.InRound;
        var roundDuration = roundActive ? _ticker.RoundDuration() : TimeSpan.Zero;

        var response = new GameRulesListResponseMessage(entries, roundDuration, roundActive);
        RaiseNetworkEvent(response, args.SenderSession);
    }

    public void RegisterRuleEntity(TimeSpan time, string ruleName, EntityUid entity)
    {
        _ruleEntities[(time, ruleName)] = entity;
    }

    public void RecordAdmin(NetEntity entity, string? adminName)
    {
        if (adminName == null)
            return;

        if (!TryGetEntity(entity, out var uid))
            return;

        _addedByAdmin[uid.Value] = adminName;
    }

    private void ClearRoundData()
    {
        _ruleEntities.Clear();
        _addedByAdmin.Clear();
    }
}
