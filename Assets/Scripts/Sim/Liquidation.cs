using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Thanh lý tài sản khi phá sản: bán lại máy, bàn ghế, xe hàng được 30% giá mua (gồm cả các cấp nâng cấp của máy).
    /// Mỗi lần bán, nhà hàng được dựng lại theo trạng thái mới rồi mở lại bảng này.
    public class Liquidation : ISelectable
    {
        public static readonly Liquidation I = new Liquidation();
        public const double Rate = 0.3;

        GameState S => GameManager.I.S;
        public string Title => Loc.T("liq.title");
        public Zone Zone => Zone.Hall;

        static int Tier(MachineEntry m) => m.slot < Balance.MachinesPerRow ? 1 : 2;

        int CountTier(int tier)
        {
            int n = 0;
            foreach (var m in S.machines) if (Tier(m) == tier) n++;
            return n;
        }

        /// Giá trị thanh lý của một máy: giá mua + các lần nâng tốc độ / sản lượng, × 30%.
        double MachineWorth(MachineEntry m)
        {
            int tier = Tier(m);
            double v = Balance.MachineBuyCost(tier, CountTier(tier), m.slot % Balance.MachinesPerRow);
            for (int l = 1; l < m.level; l++) v += Balance.MachineUpgradeCost(tier, l);
            for (int l = 1; l < m.yieldLevel; l++) v += Balance.YieldUpgradeCost(tier, l);
            return v * Rate;
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.F("liq.info", Mathf.RoundToInt((float)(Rate * 100))),
                icon = Art.Sprite(UIKit.CashIcon),
                value = () => Loc.T("liq.info_hint")
            });

            var machines = new List<MachineEntry>(S.machines);
            machines.Sort((a, b) => a.slot.CompareTo(b.slot));
            foreach (var m in machines)
            {
                var e = m;
                int tier = Tier(e);
                list.Add(new UpgradeOption
                {
                    label = () => Loc.F(tier == 1 ? "liq.machine1" : "liq.machine2", e.slot % Balance.MachinesPerRow + 1),
                    icon = Art.Sprite(IngredientDB.Icon(RecipeDB.Get(e.recipe).output)), // món máy đang làm ra
                    value = () => Loc.F("liq.machine_val", RecipeDB.Get(e.recipe).Name, e.level, e.yieldLevel),
                    cost = () => 0,
                    locked = () => CountTier(tier) <= 1 ? Loc.T("liq.keep_one") : null, // giữ tối thiểu 1 máy mỗi hàng để còn chạy lại
                    buttonText = () => Loc.F("liq.sell", Fmt.Price(MachineWorth(e))),
                    buy = () => Sell(MachineWorth(e), () => S.machines.Remove(e))
                });
            }

            if (S.tableCount > 1)
                list.Add(Row("liq.table", Art.Sprite("Other Assets/TableSet11"), () => S.tableCount,
                    () => Balance.TableCost(S.tableCount - 1) * Rate, () => S.tableCount--));
            if (S.patioTables > 0)
                list.Add(Row("liq.patio", Art.Sprite("Other Assets/TableSet12") ?? Art.Sprite("Other Assets/TableSet11"), () => S.patioTables,
                    () => Balance.PatioTableCost(S.patioTables - 1) * Rate, () => S.patioTables--));
            if (S.truckCount > 1)
                list.Add(Row("liq.truck", Art.Anim("Car01")?.frames[0], () => S.truckCount,
                    () => Balance.TruckHireCost(S.truckCount - 1) * Rate, () => S.truckCount--));

            if (list.Count == 1)
                list.Add(new UpgradeOption { label = () => Loc.T("liq.nothing"), icon = Art.Sprite(UIKit.CloseIcon), value = () => "" });
        }

        UpgradeOption Row(string key, Sprite icon, System.Func<int> count, System.Func<double> worth, System.Action remove) => new UpgradeOption
        {
            label = () => Loc.T(key),
            icon = icon,
            value = () => Loc.F("liq.count", count()),
            cost = () => 0,
            buttonText = () => Loc.F("liq.sell", Fmt.Price(worth())),
            buy = () => Sell(worth(), remove)
        };

        void Sell(double worth, System.Action remove)
        {
            remove();
            S.money += worth; // tiền thanh lý không bị trích trả nợ vay: dùng để gây vốn lại
            AudioManager.Play("pay");
            AccountManager.RebuildWorld(Loc.F("liq.sold", Fmt.Price(worth)), this);
        }
    }
}
