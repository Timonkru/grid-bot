// ---------------------------------------------------------------
// GridBot.cs - Simple Grid Trading Bot for cTrader
// KruegerAlgorithms | https://kruegeralgorithms.com
// ---------------------------------------------------------------

using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class GridBot : Robot
    {
        // === PARAMETERS ===
        [Parameter("Grid Spacing (Pips)", DefaultValue = 20, MinValue = 1)]
        public double GridSpacing { get; set; }

        [Parameter("Grid Levels (each side)", DefaultValue = 5, MinValue = 1, MaxValue = 20)]
        public int GridLevels { get; set; }

        [Parameter("Volume (Lots)", DefaultValue = 0.01, MinValue = 0.01)]
        public double Volume { get; set; }

        [Parameter("Take Profit (Pips)", DefaultValue = 20, MinValue = 1)]
        public double TakeProfitPips { get; set; }

        [Parameter("Use Stop Loss", DefaultValue = false)]
        public bool UseStopLoss { get; set; }

        [Parameter("Stop Loss (Pips)", DefaultValue = 40, MinValue = 1)]
        public double StopLossPips { get; set; }

        [Parameter("Label", DefaultValue = "GridBot")]
        public string Label { get; set; }

        // === VARIABLES ===
        private double _gridCenter;
        private double _pipSize;

        // === INITIALIZATION ===
        protected override void OnStart()
        {
            _gridCenter = Symbol.Bid;
            _pipSize = Symbol.PipSize;

            Print("=== Grid Bot Started ===");
            Print($"Center: {_gridCenter:F5} | Spacing: {GridSpacing} pips | Levels: {GridLevels}");
            Print($"Volume: {Volume} lots | TP: {TakeProfitPips} pips");

            PlaceGrid();
        }

        // === PLACE INITIAL GRID ===
        private void PlaceGrid()
        {
            var volumeInUnits = Symbol.QuantityToVolumeInUnits(Volume);

            for (int i = 1; i <= GridLevels; i++)
            {
                double distance = i * GridSpacing * _pipSize;

                // Buy Limit below center
                double buyPrice = _gridCenter - distance;
                double? buySL = UseStopLoss ? (double?)(StopLossPips) : null;

                PlaceLimitOrder(TradeType.Buy, Symbol.Name, volumeInUnits,
                    buyPrice, Label, buySL, TakeProfitPips);

                Print($"Buy Limit at {buyPrice:F5}");

                // Sell Limit above center
                double sellPrice = _gridCenter + distance;
                double? sellSL = UseStopLoss ? (double?)(StopLossPips) : null;

                PlaceLimitOrder(TradeType.Sell, Symbol.Name, volumeInUnits,
                    sellPrice, Label, sellSL, TakeProfitPips);

                Print($"Sell Limit at {sellPrice:F5}");
            }

            Print($"Grid placed: {GridLevels * 2} orders around {_gridCenter:F5}");
        }

        // === ON POSITION CLOSED - REPLACE ORDER ===
        protected override void OnPositionClosed(Position position)
        {
            if (position.Label != Label) return;

            var volumeInUnits = Symbol.QuantityToVolumeInUnits(Volume);
            double? sl = UseStopLoss ? (double?)(StopLossPips) : null;

            // Replace the closed position with a new limit order at the same entry
            PlaceLimitOrder(position.TradeType, Symbol.Name, volumeInUnits,
                position.EntryPrice, Label, sl, TakeProfitPips);

            Print($"Replaced {position.TradeType} at {position.EntryPrice:F5} | " +
                  $"P/L: {position.NetProfit:F2} {Account.Asset.Name}");
        }

        // === TICK HANDLER ===
        protected override void OnTick()
        {
            // Display stats
            var positions = Positions.FindAll(Label);
            var orders = PendingOrders.Where(o => o.Label == Label).ToList();

            double totalPnL = positions.Sum(p => p.NetProfit);
            int buyPos = positions.Count(p => p.TradeType == TradeType.Buy);
            int sellPos = positions.Count(p => p.TradeType == TradeType.Sell);

            Chart.DrawStaticText("GridInfo",
                $"Grid Bot | Pos: {positions.Length} (B:{buyPos} S:{sellPos}) | " +
                $"Orders: {orders.Count} | P/L: {totalPnL:F2} {Account.Asset.Name}",
                VerticalAlignment.Top, HorizontalAlignment.Left, Color.White);
        }

        // === CLEANUP ===
        protected override void OnStop()
        {
            // Cancel all pending grid orders
            var orders = PendingOrders.Where(o => o.Label == Label).ToList();
            foreach (var order in orders)
            {
                CancelPendingOrder(order);
            }
            Print($"Grid Bot stopped. Cancelled {orders.Count} pending orders.");
        }
    }
}
