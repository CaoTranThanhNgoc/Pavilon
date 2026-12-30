using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Kinh tế có thể lỗ — chi phí lớn dần theo quy mô, tính theo ngày trong game:
    /// • Lương theo ca (Crew), trả gộp vào cuối kỳ lương; tiền nhà, điện, xe, đất Farm trả lúc 0:00 mỗi ngày.
    /// • Giá thùng thô theo hợp đồng với Farm (thường / mua sỉ / giao gấp) và uy tín (trả đúng hạn → giảm giá).
    /// • Tiền âm: có đúng 1 ngày game để bù, không bù được → phá sản. Hết tiền và hết sạch hàng → phá sản ngay.
    /// • Đang nợ: 25% mỗi khoản thu tự trả nợ.
    public static class Economy
    {
        // ----- quy mô: quán càng nổi tiếng thì mặt bằng, lương thị trường càng đắt -----
        public const double ScaleStep = 2.0, PowerStep = 1.5;
        public static double Scale(GameState s) => Math.Pow(ScaleStep, s.milestonesReached);

        // ----- lương một ca 8 tiếng (chưa tính tăng lương) -----
        /// Món càng đắt, quầy càng nâng cấp thì đầu bếp càng cao tay → lương càng cao.
        public static double ChefPay(GameState s, string dish)
        {
            var d = DishDB.Get(dish);
            return 20 + (d == null ? 0 : 1.3 * d.price * Balance.PriceMult(s.GetLevel(dish)));
        }
        public static double WaiterPay(GameState s) => 20 * Scale(s);
        /// Nhân công Farm: lương theo tay nghề, thêm 30% cho mỗi khu làm thêm.
        public static double FarmPay(GameState s, int w) =>
            FarmWorkers.Wage[Mathf.Clamp(w, 0, FarmWorkers.Count - 1)] * 14 * (1 + 0.3 * Math.Max(0, FarmWorkers.ZonesOf(w).Count - 1));

        // ----- chi phí mỗi ngày (chưa kể lương) -----
        /// Tiền thuê nhà: theo số bàn + khu ngoài trời.
        public static double Rent(GameState s) => (16 + 7 * s.tableCount + (s.patioOpen ? 20 : 0) + 10 * s.patioTables) * Scale(s);
        /// Điện cho máy: máy càng nâng cấp càng tốn; cộng xăng + bảo dưỡng xe hàng.
        public static double Power(GameState s)
        {
            double p = 0;
            foreach (var m in s.machines) p += 3 * (1 + 0.12 * (m.level - 1)) * Math.Pow(1.35, m.yieldLevel - 1);
            return (p + 6 * s.truckCount * (1 + 0.08 * (s.truckSpeedLevel - 1))) * Math.Pow(PowerStep, s.milestonesReached);
        }
        /// Farm: thuế đất theo khu đã mở + thức ăn cho vật nuôi.
        public static double FarmLand(GameState s)
        {
            if (!s.farmOwned) return 0;
            double p = 20;
            foreach (var z in s.farmZones)
            {
                if (z < 0 || z >= FarmZones.Count) continue;
                p += 0.015 * FarmZones.UnlockPrice[z];
                if (FarmZones.KindOf(z) == FarmZones.Kind.Animals) p += 0.03 * FarmZones.AnimalPrice[FarmZones.AnimalOf(z)] * FarmZones.Animals(z);
            }
            return p;
        }

        public static double RestDay(GameState s) => Crew.ChefsDay(s) + Crew.WaitersDay(s) + Rent(s) + Power(s);
        public static double FarmDay(GameState s) => Crew.FarmDay(s) + FarmLand(s);
        /// Tổng chi phí vận hành một ngày với quy mô và lịch làm hiện tại.
        public static double DayCost(GameState s) => RestDay(s) + FarmDay(s);

        // ----- hợp đồng thùng thô với Farm -----
        public static readonly double[] ContractPrice = { 1.0, 0.8, 1.3 };      // thường / sỉ / gấp
        public static readonly float[] ContractInterval = { 1f, 1.5f, 0.6f };   // nhịp xe tới (nhân với nhịp gốc)
        public static readonly string[] ContractKeys = { "farm.c_std", "farm.c_bulk", "farm.c_fast" };
        public static readonly string[] ContractShort = { "farm.c_std_s", "farm.c_bulk_s", "farm.c_fast_s" };

        /// Giá 1 thùng: theo hợp đồng, uy tín 100 giảm tối đa 15%.
        public static double CratePrice(GameState s) =>
            ContractPrice[Mathf.Clamp(s.contract, 0, 2)] * (1.0 - 0.15 * Mathf.Clamp(s.farmRep, 0, 100) / 100.0)
            * (s.farmOwned ? 1.0 - FarmEstate.CrateDiscount : 1.0); // Farm của mình: tự cung cấp, rẻ hơn

        public static float TruckIntervalMult(GameState s) => ContractInterval[Mathf.Clamp(s.contract, 0, 2)];

        /// Xe giao tới: trả được thì uy tín tăng, không đủ tiền thì uy tín giảm.
        public static void OnDeliveryPaid(GameState s) => s.farmRep = Mathf.Min(100f, s.farmRep + 0.25f);
        public static void OnDeliveryMissed(GameState s) => s.farmRep = Mathf.Max(0f, s.farmRep - 2f);

        // ----- phá sản + vay -----
        public const long LoanWait = 2 * 3600;            // chờ 2 giờ thực sau khi phá sản
        public const double RepayShare = 0.25;

        // Gói vay: vay càng nhiều (nhanh lấy lại quy mô) thì lãi càng cao. Lãi tính theo giờ thực, cộng dồn.
        public static readonly string[] LoanKeys = { "loan.small", "loan.medium", "loan.large" };
        public static readonly double[] LoanMult = { 1.0, 2.5, 5.0 };
        public static readonly double[] LoanRates = { 0.06, 0.10, 0.15 }; // lãi mỗi ngày (24 giờ thực)

        /// Gói nhỏ nhất đủ trả ít nhất một ngày mặt bằng + điện để mở lại không sập ngay.
        public static double LoanBase(GameState s) => Math.Max(200 * (1 + s.milestonesReached), Math.Ceiling((Rent(s) + Power(s)) / 50) * 50);
        public static double LoanAmount(GameState s, int pack) => LoanBase(s) * LoanMult[pack];
        /// Nợ sau ngần ấy giờ nếu chưa trả đồng nào (lãi gộp theo giờ).
        public static double DebtAfter(double amount, double ratePerDay, double hours) => amount * Math.Pow(1 + ratePerDay, hours / 24.0);
        public static double RatePerDay(GameState s) => s.loanRate > 0 ? s.loanRate : 0.10;

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static bool Bankrupt(GameState s) => s.bankruptUnix > 0;
        public static long LoanWaitLeft(GameState s) => Math.Max(0, s.bankruptUnix + LoanWait - Now);
        public static bool CanBorrow(GameState s) => Bankrupt(s) && s.loanBalance <= 0 && LoanWaitLeft(s) == 0;

        public static void Borrow(GameState s, int pack)
        {
            if (!CanBorrow(s)) return;
            double amt = LoanAmount(s, pack) + Math.Max(0, -s.money); // gói vay gồm cả phần âm tiền (lương cuối) để mở lại không bị phá sản ngay
            s.money += amt;
            s.loanBalance = amt;
            s.loanRate = LoanRates[pack];
            s.loanLastUnix = Now;
            s.bankruptUnix = 0;
            s.debtDue = 0;
            s.shopClosed = false; // có vốn vay → mở cửa lại
            negTimer = 0;
            Ranking.Submit(s, true); // mở lại → lên bảng xếp hạng lại
        }

        // ----- mở khoá Farm + gây vốn lại sau phá sản -----
        public const int FarmUnlockMilestone = 2;   // đạt cột mốc này thì mở Farm để thương lượng hợp đồng

        /// Số vốn cần có để tự mở lại nhà hàng sau phá sản (không vay).
        public static double ReopenGoal(GameState s) => 60 + 30 * s.milestonesReached;

        public static bool CanReopen(GameState s) => Bankrupt(s) && s.money + s.farmWageOwed >= ReopenGoal(s);

        /// Đủ vốn (tính cả lương chưa lĩnh): thoát phá sản, mở cửa lại nhà hàng.
        public static void Reopen(GameState s)
        {
            if (!CanReopen(s)) return;
            s.money += s.farmWageOwed;
            s.farmWageOwed = 0;
            s.bankruptUnix = 0;
            s.debtDue = 0;
            s.shopClosed = false;
            negTimer = 0;
            Ranking.Submit(s, true); // mở lại → lên bảng xếp hạng lại
        }

        public static void RepayAll(GameState s)
        {
            if (s.loanBalance <= 0 || s.money < s.loanBalance) return;
            s.money -= s.loanBalance;
            s.loanBalance = 0;
        }

        /// Phần thu bị giữ lại để trả nợ (gọi khi có tiền vào).
        public static double TakeRepayment(GameState s, double income)
        {
            if (s.loanBalance <= 0 || income <= 0) return 0;
            double r = Math.Min(s.loanBalance, income * RepayShare);
            s.loanBalance -= r;
            if (s.loanBalance < 0.01) s.loanBalance = 0;
            return r;
        }

        static float negTimer, stepAcc;
        public static event Action BecameBankrupt;

        /// Cho thời gian trôi h giờ game: cộng lương + chi phí phải trả, sang ngày mới thì chốt sổ.
        public static void Advance(GameState s, double h)
        {
            double before = s.clock;
            if (!Bankrupt(s))
            {
                Crew.Work(s, h);
                if (!GameClock.Night(s))
                {
                    // tiền nhà, điện, đất chia đều cho 18 giờ hoạt động
                    double part = h / (24.0 - GameClock.DayStart), rest = (Rent(s) + Power(s)) * part, farm = FarmLand(s) * part;
                    s.billsDue += rest + farm;
                    Ledger.Add(Ledger.RestBill, rest);
                    Ledger.Add(Ledger.FarmBill, farm);
                }
            }
            s.clock = before + h;
            if (Math.Floor(s.clock / 24.0) > Math.Floor(before / 24.0)) Settle(s);
            else if (before % 24.0 < GameClock.DayStart && s.clock % 24.0 >= GameClock.DayStart) Crew.NewDay(s);
        }

        /// 0:00: trả tiền nhà / điện / đất của ngày; tới kỳ thì trả lương. Mở báo cáo cuối ngày.
        static void Settle(GameState s)
        {
            int day = GameClock.Day(s) - 1; // ngày vừa hết
            double pay = s.billsDue;
            s.billsDue = 0;
            s.paidWages = 0;
            if (day >= NextPayDay(s) && s.wagesDue > 0)
            {
                s.paidWages = s.wagesDue;
                pay += s.wagesDue;
                s.wagesDue = 0;
            }
            if (day >= NextPayDay(s)) s.lastPayDay = day;
            if (pay > 0) { s.money -= pay; Hud.I?.MoneySpend(pay); }
            Ledger.Close(s);
            s.reportDay = Bankrupt(s) ? 0 : day;
        }

        /// Lương trả lúc hết ngày này.
        public static int NextPayDay(GameState s) => s.lastPayDay + Crew.PayDays[Crew.Mode(s)];

        /// Số giờ còn lại để bù tiền âm trước khi phá sản.
        public static float DebtHoursLeft(GameState s) => s.debtDue <= 0 ? 0 : Mathf.Max(0f, (float)(s.debtDue - s.clock));
        public const double DebtGrace = 24;

        /// Gọi mỗi khung hình từ GameManager.
        public static void Tick(GameState s, float dt)
        {
            if (dt <= 0) return;
            stepAcc += dt;
            if (stepAcc >= 0.2f) { Advance(s, stepAcc / GameClock.HourSeconds); stepAcc = 0; }

            // Lãi vay theo ngày thực (tính dồn theo giờ)
            if (s.loanBalance > 0)
            {
                long now = Now;
                if (s.loanLastUnix <= 0) s.loanLastUnix = now;
                long hours = (now - s.loanLastUnix) / 3600;
                if (hours > 0)
                {
                    s.loanBalance *= Math.Pow(1 + RatePerDay(s), hours / 24.0);
                    s.loanLastUnix += hours * 3600;
                }
            }

            // Phá sản: hết tiền nhập thùng VÀ hết sạch hàng để bán (vựa, kho, băng chuyền, máy, món đang làm).
            // Còn hàng thì vẫn bán tiếp được, chưa phá sản. Chờ thêm vài giây cho chắc (hàng có thể đang chuyển chỗ).
            // Tiền âm (không đủ trả lương / tiền nhà): có 1 ngày để bù, quá hạn thì phá sản
            if (Bankrupt(s) || s.money >= 0) s.debtDue = 0;
            else if (s.debtDue <= 0)
            {
                s.debtDue = s.clock + DebtGrace;
                Hud.I?.Toast(Loc.T("bank.neg_toast"));
                AudioManager.Play("angry", 0.7f);
            }
            else if (s.clock >= s.debtDue) { GoBankrupt(s); return; }
            if (!Bankrupt(s) && OutOfMoney(s) && !HasStock(s))
            {
                negTimer += dt;
                if (negTimer >= StuckGrace) GoBankrupt(s);
            }
            else negTimer = 0;
        }

        const float StuckGrace = 4f;

        /// Không đủ tiền nhập dù chỉ 1 thùng thô.
        public static bool OutOfMoney(GameState s) => s.money < CratePrice(s);

        /// Còn hàng có thể biến thành tiền không.
        public static bool HasStock(GameState s)
        {
            if (s.yardCrates > 0) return true;
            foreach (var n in s.stock) if (n > 0) return true;
            if (Conveyor.I != null && Conveyor.I.BoxCount > 0) return true;
            if (MachineSlot.AnyHolding) return true;
            if (OrderSystem.I != null)
                foreach (var it in OrderSystem.I.Items)
                    if (it.state == ItemState.Cooking || it.state == ItemState.Ready || it.state == ItemState.Carried) return true;
            return false;
        }

        /// Kết quả lần phá sản gần nhất (để báo cho người chơi).
        public static int LastQuitStaff;
        public static double LastFinalWages;

        /// Phá sản: đóng cửa, đầu bếp + bồi bàn nghỉ việc và được trả lương cuối (tiền đang hết nên ghi thành nợ / âm tiền).
        static void GoBankrupt(GameState s)
        {
            int chefs = s.chefs.Count, waiters = s.waiterCount;
            double wages = s.wagesDue; // lương còn nợ nhân viên
            int hands = Crew.FarmTeam(s).Count;
            s.farmHands.Clear(); // nhân công Farm cũng nghỉ
            Farm.I?.SyncHands();
            // chủ nợ chỉ giữ lại phần âm vừa phải để còn gây dựng lại được
            s.money = Math.Max(s.money - wages - s.billsDue, -ReopenGoal(s));
            s.wagesDue = s.billsDue = 0;
            s.debtDue = 0;
            s.reportDay = 0;
            s.staff.Clear();
            s.tenure.Clear();
            s.chefs.Clear();
            s.waiterCount = 0;
            s.waiterZones.Clear();
            GameManager.I?.NotifyStaffChanged(); // bồi bàn đi về hết
            s.bankruptUnix = Now;
            s.shopClosed = true;
            s.farmUnlocked = true;
            negTimer = 0;
            LastQuitStaff = chefs + waiters + hands;
            LastFinalWages = wages;
            Ranking.Submit(s, true); // tạm rời bảng xếp hạng
            BecameBankrupt?.Invoke();
        }

        /// Sắp phá sản: hết tiền nhập thùng, chỉ còn bán nốt hàng đang có.
        public static bool Struggling(GameState s) => !Bankrupt(s) && OutOfMoney(s);

        internal static KeyTime Find(System.Collections.Generic.List<KeyTime> list, string id, bool add)
        {
            foreach (var e in list) if (e.id == id) return e;
            if (!add) return null;
            var n = new KeyTime { id = id };
            list.Add(n);
            return n;
        }
    }

    /// Sổ thu chi theo ngày game (hôm nay / hôm qua), tách nhà hàng / Farm.
    public static class Ledger
    {
        public const int RestIn = 0, FarmIn = 1, RestOut = 2, FarmOut = 3, RestWage = 4, FarmWage = 5, RestBill = 6, FarmBill = 7, Count = 8;

        static List<double> Fit(List<double> l) { while (l.Count < Count) l.Add(0); return l; }

        public static void Add(int cat, double v)
        {
            if (v > 0 && GameManager.I != null) Fit(GameManager.I.S.dayBook)[cat] += v;
        }

        public static double Today(GameState s, int cat) => Fit(s.dayBook)[cat];
        public static double Last(GameState s, int cat) => Fit(s.lastBook)[cat];

        /// Hết ngày: cất sổ hôm nay thành sổ hôm qua.
        public static void Close(GameState s)
        {
            s.lastBook = Fit(s.dayBook);
            s.dayBook = Fit(new List<double>());
        }
    }

    /// Hao mòn thiết bị: bếp / máy / xe chạy đủ Limit phút thì hỏng, phải trả tiền sửa mới chạy lại.
    /// id: "counter:<món>", "machine:<ô>", "truck".
    public static class Wear
    {
        public static float Limit(string id) => id.StartsWith("truck") ? 12f : id.StartsWith("machine") ? 15f : 18f;

        public static float Used(GameState s, string id) => Economy.Find(s.wear, id, false)?.minutes ?? 0f;
        public static bool Broken(GameState s, string id) => Used(s, id) >= Limit(id);
        /// Độ bền còn lại 0..1.
        public static float Health(GameState s, string id) => Mathf.Clamp01(1f - Used(s, id) / Limit(id));

        /// Gọi khi thiết bị đang chạy. Vừa hỏng thì báo.
        public static void Work(GameState s, string id, float dt, string name)
        {
            var e = Economy.Find(s.wear, id, true);
            if (e.minutes >= Limit(id)) return;
            e.minutes += dt / 60f;
            if (e.minutes >= Limit(id))
            {
                Hud.I?.Toast(Loc.F("repair.broken", name));
                AudioManager.Play("ui_error", 0.7f);
            }
        }

        public static bool Repair(GameState s, string id, double cost)
        {
            if (!GameManager.I.TrySpend(cost)) { Hud.I.Toast(Loc.T("ui.not_enough")); return false; }
            Ledger.Add(Ledger.RestOut, cost);
            var e = Economy.Find(s.wear, id, false);
            if (e != null) e.minutes = 0f;
            AudioManager.Play("ui_buy", 0.8f);
            return true;
        }

        /// Tuỳ chọn "Bảo trì" trong bảng thiết bị: độ bền + nút sửa (chỉ bấm được khi đã hỏng hoặc dưới 50%).
        public static UpgradeOption Option(GameState s, string id, Func<double> cost)
        {
            return new UpgradeOption
            {
                label = () => Loc.T(Broken(s, id) ? "repair.need" : "repair.title"),
                icon = Art.Sprite(UIKit.SpeedIcon),
                value = () => Loc.F("repair.health", Mathf.RoundToInt(Health(s, id) * 100)),
                cost = () => 0,
                maxed = () => Health(s, id) > 0.5f,
                buttonText = () => Health(s, id) > 0.5f ? Loc.T("repair.good") : Fmt.Num(cost()),
                buy = () => Repair(s, id, cost())
            };
        }
    }
}
