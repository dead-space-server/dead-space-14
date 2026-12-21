using Content.Client.Stylesheets.Palette;
using Content.Client.UserInterface.Controls;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.DeadSpace.Changeling; //DS-14
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client.Changeling.UI;

[UsedImplicitly]
public sealed partial class ChangelingTransformBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;
    private static readonly Color SelectedOptionBackground = Palettes.Green.Element.WithAlpha(128);
    private static readonly Color DisabledOptionBackground = Palettes.Slate.Element.WithAlpha(128);
    private static readonly Color SelectedOptionHoverBackground = Palettes.Green.HoveredElement.WithAlpha(128);
    private static readonly Color DisabledOptionHoverBackground = Palettes.Slate.HoveredElement.WithAlpha(128);

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        Update();
        _menu.OpenOverMouseScreenPosition();
    }

    public override void Update()
    {
        if (_menu == null)
            return;

        if (!EntMan.TryGetComponent<ChangelingIdentityComponent>(Owner, out var lingIdentity))
            return;

        var manualDrop = true;

        if (EntMan.TryGetComponent<ChangelingTransformComponent>(Owner, out var lingTransform))
            manualDrop = lingTransform.ManualDrop;

        var models = ConvertToButtons(lingIdentity.ConsumedIdentities, lingIdentity.CurrentIdentity, manualDrop);

        _menu.SetButtons(models);
    }

    private IEnumerable<RadialMenuOptionBase> ConvertToButtons(
        IEnumerable<ChangelingIdentityData> identities,
        EntityUid? currentIdentity,
        bool canDrop
    )
    {
        var buttons = new List<RadialMenuOptionBase>();
        var dropButtons = new List<RadialMenuOptionBase>();

        foreach (var identity in identities)
        {
            if (identity.Identity == null)
                continue;

            // Options for selecting identities.
            var option = new RadialMenuActionOption<NetEntity>(SendIdentitySelect, EntMan.GetNetEntity(identity.Identity.Value))
            {
                IconSpecifier = RadialMenuIconSpecifier.With(identity.Identity.Value),
                ToolTip = Loc.GetString("changeling-transform-bui-select-entity", ("entity", identity.Identity)),
                BackgroundColor = (currentIdentity == identity.Identity) ? SelectedOptionBackground : null, // mark as selected
                HoverBackgroundColor = (currentIdentity == identity.Identity) ? SelectedOptionHoverBackground : null,
            };
            //DS-14 start
            if (EntMan.HasComponent<ChangelingEvolutionComponent>(Owner))
            {
                var id = EntMan.GetNetEntity(identity.Identity.Value);
                var modes = new List<RadialMenuOptionBase>
                {
                    new RadialMenuActionOption<NetEntity>(target => SendIdentitySelect(target, false), id)
                    {
                        IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(new("/Textures/_DeadSpace/Changeling/actions.rsi"), "identity_keep_clothing")),
                        ToolTip = Loc.GetString("changeling-transform-bui-without-clothing"),
                    },
                    new RadialMenuActionOption<NetEntity>(target => SendIdentitySelect(target, true), id)
                    {
                        IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(new("/Textures/_DeadSpace/Changeling/actions.rsi"), "identity_copy_clothing")),
                        ToolTip = Loc.GetString("changeling-transform-bui-with-clothing"),
                    },
                };
                buttons.Add(new RadialMenuNestedLayerOption(modes)
                {
                    IconSpecifier = option.IconSpecifier,
                    ToolTip = option.ToolTip,
                });
            }
            else
                buttons.Add(option);
            //DS-14 end

            if (!canDrop)
                continue;

            // Options for dropping identities.
            var dropOption = new RadialMenuActionOption<NetEntity>(SendIdentityDrop, EntMan.GetNetEntity(identity.Identity.Value))
            {
                IconSpecifier = RadialMenuIconSpecifier.With(identity.Identity.Value),
                ToolTip = (currentIdentity == identity.Identity)
                    ? Loc.GetString("changeling-transform-bui-drop-identity-cannot-drop")
                    : Loc.GetString("changeling-transform-bui-drop-identity-entity", ("entity", identity.Identity)),
                BackgroundColor = (currentIdentity == identity.Identity) ? DisabledOptionBackground : null, // cannot drop your current identity
                HoverBackgroundColor = (currentIdentity == identity.Identity) ? DisabledOptionHoverBackground : null,
            };
            dropButtons.Add(dropOption);
        }

        if (canDrop)
        {
            // Menu category for dropping identities.
            var dropMenuButton = new RadialMenuNestedLayerOption(dropButtons)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/delete.svg.192dpi.png"))),
                ToolTip = Loc.GetString("changeling-transform-bui-drop-identity-menu"),
                Order = 0, // DS14 - keep the identity-drop category first.
            };
            buttons.Add(dropMenuButton); // DS14
        }

        //DS-14 start
        if (EntMan.TryGetComponent<ChangelingVitalsComponent>(Owner, out var vitals))
        {
            var reserve = ChangelingSkills.Reserve(EntMan, Owner);
            var timing = IoCManager.Resolve<Robust.Shared.Timing.IGameTiming>();
            foreach (var animal in vitals.Animals)
            {
                buttons.Add(new RadialMenuActionOption<string>(id =>
                {
                    if (timing.CurTime >= animal.ReadyAt && ChangelingSkills.Reserve(EntMan, Owner) >= animal.Cost)
                        SendMessage(new ChangelingGenomeMessage(ChangelingGenomeCommand.Morph, morph: id));
                }, animal.Id)
                {
                    IconSpecifier = RadialMenuIconSpecifier.With(new Robust.Shared.Prototypes.EntProtoId(animal.Id)),
                    ToolTip = Loc.GetString("changeling-genome-morph", ("form", animal.Name), ("cost", animal.Cost)),
                    Overlay = animal.ReadyAt > timing.CurTime
                        ? new Content.Client.DeadSpace.Changeling.ChangelingClock(animal.ReadyAt, true)
                        : null,
                    BackgroundColor = reserve >= animal.Cost && timing.CurTime >= animal.ReadyAt
                        ? SelectedOptionBackground : DisabledOptionBackground,
                });
            }
        }
        //DS-14 end
        return buttons;
    }

    private void SendIdentitySelect(NetEntity identityId)
    {
        SendPredictedMessage(new ChangelingTransformIdentitySelectMessage(identityId));
    }

    //DS-14 start
    private void SendIdentitySelect(NetEntity identityId, bool copyClothing)
    {
        SendPredictedMessage(new ChangelingTransformIdentitySelectMessage(identityId, copyClothing));
    }
    //DS-14 end

    private void SendIdentityDrop(NetEntity identityId)
    {
        SendPredictedMessage(new ChangelingTransformIdentityDropMessage(identityId));
    }
}
