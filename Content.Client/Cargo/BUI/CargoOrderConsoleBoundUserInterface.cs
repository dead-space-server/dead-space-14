using System.Linq; // DS14
using Content.Shared.Cargo;
using Content.Client.Cargo.UI;
using Content.Shared.Cargo.BUI;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Events;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Labels.Components; // DS14
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controls; // DS14
using Robust.Shared.Utility;
using Robust.Shared.Prototypes;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.Cargo.BUI
{
    public sealed class CargoOrderConsoleBoundUserInterface : BoundUserInterface
    {
        private readonly SharedCargoSystem _cargoSystem;

        [ViewVariables]
        private CargoConsoleMenu? _menu;

        /// <summary>
        /// This is the separate popup window for individual orders.
        /// </summary>
        [ViewVariables]
        private CargoConsoleOrderMenu? _orderMenu;

        [ViewVariables]
        public string? AccountName { get; private set; }

        [ViewVariables]
        public int BankBalance { get; private set; }

        [ViewVariables]
        public int OrderCapacity { get; private set; }

        [ViewVariables]
        public int OrderCount { get; private set; }

        [ViewVariables]
        public bool TradeHijacked { get; private set; } // DS14

        /// <summary>
        /// Currently selected product
        /// </summary>
        [ViewVariables]
        private CargoProductPrototype? _product;

        // DS14-start
        private List<CargoCrateLine> _crateLines = new();
        private readonly List<SpinBox> _crateAmounts = new();
        private int _crateMaxItems;
        // DS14-end

        public CargoOrderConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
            _cargoSystem = EntMan.System<SharedCargoSystem>();
        }

        protected override void Open()
        {
            base.Open();

            var spriteSystem = EntMan.System<SpriteSystem>();
            var dependencies = IoCManager.Instance!;
            _menu = new CargoConsoleMenu(Owner, EntMan, dependencies.Resolve<IPrototypeManager>(), spriteSystem);
            var localPlayer = dependencies.Resolve<IPlayerManager>().LocalEntity;
            var description = new FormattedMessage();

            string orderRequester;

            if (EntMan.EntityExists(localPlayer))
                orderRequester = Identity.Name(localPlayer.Value, EntMan);
            else
                orderRequester = string.Empty;

            _orderMenu = new CargoConsoleOrderMenu();

            _menu.OnClose += Close;

            _menu.OnItemSelected += (row) =>
            {
                if (row == null)
                    return;

                description.Clear();
                description.PushColor(Color.White); // Rich text default color is grey
                if (row.MainButton.ToolTip != null)
                    description.AddText(row.MainButton.ToolTip);

                _orderMenu.Description.SetMessage(description);
                _product = row.Product;
                _orderMenu.ProductName.Text = row.ProductName.Text;
                _orderMenu.PointCost.Text = row.PointCost.Text;
                _orderMenu.Requester.Text = orderRequester;
                _orderMenu.Reason.Text = "";
                _orderMenu.Amount.Value = 1;

                // DS14-start
                ShowCrateLines(new List<CargoCrateLine>(), 0);
                SendMessage(new CargoConsoleCrateContentsRequestMessage(_product?.ID ?? ""));
                // DS14-end

                _orderMenu.OpenCentered();
            };
            _menu.OnOrderApproved += ApproveOrder;
            _menu.OnOrderCanceled += RemoveOrder;
            _orderMenu.SubmitButton.OnPressed += (_) =>
            {
                if (AddOrder())
                {
                    _orderMenu.Close();
                }
            };

            _menu.OnAccountAction += (account, amount) =>
            {
                SendMessage(new CargoConsoleWithdrawFundsMessage(account, amount));
            };

            _menu.OnToggleUnboundedLimit += _ =>
            {
                SendMessage(new CargoConsoleToggleLimitMessage());
            };

            _menu.OpenCentered();
        }

        private void Populate(List<CargoOrderData> orders)
        {
            if (_menu == null)
                return;

            _menu.PopulateProducts();
            _menu.PopulateCategories();
            _menu.PopulateOrders(orders);
            _menu.PopulateAccountActions();
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);

            if (state is not CargoConsoleInterfaceState cState || !EntMan.TryGetComponent<CargoOrderConsoleComponent>(Owner, out var orderConsole))
                return;
            var station = EntMan.GetEntity(cState.Station);

            OrderCapacity = cState.Capacity;
            OrderCount = cState.Count;
            TradeHijacked = cState.TradeHijacked; // DS14
            BankBalance = _cargoSystem.GetBalanceFromAccount(station, orderConsole.Account);

            AccountName = cState.Name;

            if (_menu == null)
                return;

            _menu.ProductCatalogue = cState.Products;
            _menu.TradeHijacked = TradeHijacked; // DS14

            _menu?.UpdateStation(station);
            Populate(cState.Orders);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing)
                return;

            _menu?.Dispose();
            _orderMenu?.Dispose();
        }

        private bool AddOrder()
        {
            // DS14-start
            if (TradeHijacked)
                return false;
            // DS14-end

            var orderAmt = _orderMenu?.Amount.Value ?? 0;
            if (orderAmt < 1 || orderAmt > OrderCapacity)
            {
                return false;
            }

            SendMessage(new CargoConsoleAddOrderMessage(
                _orderMenu?.Requester.Text ?? "",
                _orderMenu?.Reason.Text ?? "",
                _product?.ID ?? "",
                orderAmt,
                ChangedCrateAmounts())); // DS14

            return true;
        }

        // DS14-start
        protected override void ReceiveMessage(BoundUserInterfaceMessage message)
        {
            base.ReceiveMessage(message);

            if (message is CargoConsoleCrateContentsMessage contents && contents.ProductId == _product?.ID)
                ShowCrateLines(contents.Lines, contents.MaxItems);
        }

        private void ShowCrateLines(List<CargoCrateLine> lines, int maxItems)
        {
            if (_orderMenu == null)
                return;

            _crateLines = lines;
            _crateMaxItems = maxItems;
            _crateAmounts.Clear();
            _orderMenu.ContentsList.RemoveAllChildren();
            _orderMenu.ContentsBox.Visible = lines.Count > 0;

            var protoMan = IoCManager.Resolve<IPrototypeManager>();
            var factory = IoCManager.Resolve<IComponentFactory>();
            foreach (var line in lines)
            {
                var name = protoMan.TryIndex(line.Id, out var proto) ? proto.Name : line.Id.Id;
                // Jugs and the like share one name and are told apart by their label.
                if (proto != null && proto.TryGetComponent<LabelComponent>(out var label, factory) && !string.IsNullOrEmpty(label.CurrentLabel))
                    name = Loc.GetString("comp-label-format", ("baseName", name), ("label", Loc.GetString(label.CurrentLabel)));

                var amount = new SpinBox { MinWidth = 120 };
                amount.LineEditControl.MinWidth = 45;
                amount.OverrideValue(line.Amount);
                amount.InitDefaultButtons();
                amount.IsValid = n => n >= 0 && n <= line.Max
                    && (n <= amount.Value || CrateItems() - amount.Value + n <= _crateMaxItems);
                amount.ValueChanged += _ => UpdateCrateCost();
                _crateAmounts.Add(amount);

                _orderMenu.ContentsList.AddChild(new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 6,
                    Children =
                    {
                        amount,
                        new Label
                        {
                            Text = Loc.GetString(line.Max > line.Amount
                                    ? "cargo-console-order-menu-contents-line"
                                    : "cargo-console-order-menu-contents-line-less",
                                ("name", name),
                                ("discount", Math.Round(line.Discount, 1).ToString()),
                                ("extra", line.ExtraPrice.ToString())),
                        },
                    },
                });
            }

            UpdateCrateCost();
        }

        private int CrateItems()
        {
            return _crateAmounts.Sum(a => a.Value);
        }

        private void UpdateCrateCost()
        {
            if (_orderMenu == null || _product == null)
                return;

            var cost = _product.Cost;
            for (var i = 0; i < _crateAmounts.Count; i++)
            {
                cost += _crateLines[i].CostChange(_crateAmounts[i].Value);
                // The room left for one line depends on the others, so their buttons are refreshed too.
                _crateAmounts[i].OverrideValue(_crateAmounts[i].Value);
            }

            var items = CrateItems();
            _orderMenu.ContentsCount.Text = $"{items}/{_crateMaxItems}";
            _orderMenu.PointCost.Text = Loc.GetString("cargo-console-menu-points-amount", ("amount", Math.Max(0, cost).ToString()));
            // Something has to stay in the crate.
            _orderMenu.SubmitButton.Disabled = _crateAmounts.Count > 0 && items == 0;
        }

        private List<int>? ChangedCrateAmounts()
        {
            var amounts = _crateAmounts.Select(a => a.Value).ToList();
            return amounts.SequenceEqual(_crateLines.Select(l => l.Amount)) ? null : amounts;
        }
        // DS14-end

        private void RemoveOrder(CargoOrderData? order)
        {
            if (order == null)
                return;

            SendMessage(new CargoConsoleRemoveOrderMessage(order.OrderId));
        }

        private void ApproveOrder(CargoOrderData? order)
        {
            if (order == null)
                return;

            // DS14-start
            if (TradeHijacked)
                return;
            // DS14-end

            if (OrderCount >= OrderCapacity)
                return;

            SendMessage(new CargoConsoleApproveOrderMessage(order.OrderId));
        }
    }
}
