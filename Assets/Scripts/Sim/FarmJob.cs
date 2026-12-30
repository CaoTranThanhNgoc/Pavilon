using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Hợp đồng làm thuê ở Farm:
    /// • Lương theo việc (bảng lương), tay nghề tăng dần theo số việc đã làm → lương tăng tới +50%.
    /// • Làm chậm (có việc cần làm mà bỏ mặc quá lâu) → cảnh cáo; đủ 3 lần → bị đuổi: chỉ lĩnh một nửa lương chưa lĩnh, mất tay nghề.
    ///   Làm tốt liên tục 20 việc → xoá bớt 1 cảnh cáo.
    /// • Xin vắng mặt: lĩnh đủ lương, giữ việc và tay nghề. Nghỉ việc (xin phép): lĩnh đủ lương, mất tay nghề.
    ///   Nghỉ ngang (bỏ đi không xin phép): mất toàn bộ lương chưa lĩnh, mất việc — muốn làm lại phải xin việc từ đầu.
    public static class FarmJob
    {
        public const int TasksPerLevel = 25, MaxLevel = 6, MaxWarnings = 3, StreakToForgive = 20;
        public const float IdleLimit = 90f;          // có việc mà bỏ mặc quá 90 giây → cảnh cáo
        public const double FiredShare = 0.5;        // bị đuổi: chỉ lĩnh 50% lương chưa lĩnh

        static GameState S => GameManager.I.S;
        public static bool Working => S.farmJob >= 0;
        public static int Level => Mathf.Min(MaxLevel, 1 + S.farmTasks / TasksPerLevel);
        public static double Mult => 1.0 + 0.1 * (Level - 1);
        public static int TasksToNext => Level >= MaxLevel ? 0 : TasksPerLevel - S.farmTasks % TasksPerLevel;

        /// Thời gian bỏ mặc việc hiện tại (giây) — chỉ đếm khi đang ở Farm, có việc làm và còn việc cần làm.
        public static float Idle { get; private set; }

        public static void Hire()
        {
            S.farmJob = 0;
            S.farmWarnings = 0;
            S.farmStreak = 0;
            Idle = 0;
        }

        /// Vừa làm xong một việc.
        public static void OnTask()
        {
            int before = Level;
            S.farmTasks++;
            Idle = 0;
            S.farmStreak++;
            if (S.farmWarnings > 0 && S.farmStreak >= StreakToForgive)
            {
                S.farmWarnings--;
                S.farmStreak = 0;
                Hud.I.Toast(Loc.F("job.forgiven", S.farmWarnings, MaxWarnings));
            }
            if (Level > before) { Hud.I.Toast(Loc.F("job.level_up", Level, Mathf.RoundToInt((float)((Mult - 1) * 100)))); AudioManager.Play("pay"); }
        }

        /// Gọi mỗi khung hình khi ở Farm: còn việc cần làm mà không làm → đếm thời gian, quá hạn thì cảnh cáo.
        public static void Tick(bool workWaiting, float dt)
        {
            if (!Working || !S.atFarm || !workWaiting || Hud.I == null || Hud.I.SheetOpen || Hud.I.JobPopupOpen) return;
            Idle += dt;
            if (Idle < IdleLimit) return;
            Idle = 0;
            S.farmWarnings++;
            S.farmStreak = 0;
            AudioManager.Play("angry");
            if (S.farmWarnings >= MaxWarnings) { Fire(); return; }
            Hud.I.Toast(Loc.F("job.warned", S.farmWarnings, MaxWarnings));
        }

        /// Bị đuổi việc: lĩnh một nửa lương chưa lĩnh, mất tay nghề, phải xin việc lại từ đầu.
        public static void Fire()
        {
            double paid = S.farmWageOwed * FiredShare;
            S.money += paid;
            Reset();
            Hud.I.Toast(Loc.F("job.fired", Fmt.Price(paid)));
        }

        /// Xin vắng mặt: lĩnh đủ lương, giữ việc + tay nghề.
        public static void Absence() => Farm.PayWage(S);

        /// Nghỉ việc có xin phép: lĩnh đủ lương, mất tay nghề.
        public static void Quit()
        {
            Farm.PayWage(S);
            Reset();
        }

        /// Nghỉ ngang (bỏ về không xin phép): mất toàn bộ lương chưa lĩnh, mất việc.
        public static void WalkOff()
        {
            double lost = S.farmWageOwed;
            Reset();
            Hud.I.Toast(Loc.F("job.walked_off", Fmt.Price(lost)));
        }

        static void Reset()
        {
            S.farmWageOwed = 0;
            S.farmJob = -1;
            S.farmTasks = 0;
            S.farmWarnings = 0;
            S.farmStreak = 0;
            S.farmBasket = 0;
            Idle = 0;
        }
    }

    /// Bảng lương ở Farm: mức lương từng việc (đã cộng tay nghề) + quy định nghỉ phép / cảnh cáo / đuổi việc.
    public class FarmPayBoard : ISelectable
    {
        public static readonly FarmPayBoard I = new FarmPayBoard();
        public string Title => Loc.T("job.pay_title");
        public Zone Zone => Zone.Line;
        GameState S => GameManager.I.S;

        static readonly CareAction[] Rows =
            { CareAction.Plant, CareAction.Water, CareAction.Harvest, CareAction.Feed, CareAction.Collect, CareAction.Fish, CareAction.Weed, CareAction.Sell };

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.F("job.level", FarmJob.Level),
                icon = Art.Sprite(UIKit.StarIcon),
                value = () => FarmJob.Level >= FarmJob.MaxLevel ? Loc.F("job.level_max", Mathf.RoundToInt((float)((FarmJob.Mult - 1) * 100)))
                    : Loc.F("job.level_val", Mathf.RoundToInt((float)((FarmJob.Mult - 1) * 100)), FarmJob.TasksToNext)
            });
            foreach (var a in Rows)
            {
                var act = a;
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("job.act_" + act.ToString().ToLower()),
                    icon = Farm.QuestIcon(act),
                    value = () => act == CareAction.Sell ? Loc.F("job.wage_sell", Fmt.Price(Farm.WageSell * FarmJob.Mult))
                        : act == CareAction.None ? "" : Loc.F("job.wage", Fmt.Price(Farm.WageOf(act) * FarmJob.Mult))
                });
            }
            list.Add(new UpgradeOption { label = () => Loc.T("job.pack"), icon = Farm.HH("Sprite_Basket"), value = () => Loc.F("job.wage", Fmt.Price(Farm.WagePack * FarmJob.Mult)) });
            list.Add(new UpgradeOption { label = () => Loc.T("job.rule_absence"), icon = Art.Sprite(UIKit.MapIcon), value = () => Loc.T("job.rule_absence_val") });
            list.Add(new UpgradeOption { label = () => Loc.T("job.rule_quit"), icon = Art.Sprite(UIKit.ShopIcon), value = () => Loc.T("job.rule_quit_val") });
            list.Add(new UpgradeOption { label = () => Loc.T("job.rule_walkoff"), icon = Art.Sprite(UIKit.CloseIcon), value = () => Loc.T("job.rule_walkoff_val") });
            list.Add(new UpgradeOption
            {
                label = () => Loc.F("job.rule_warn", S.farmWarnings, FarmJob.MaxWarnings),
                icon = Art.Sprite(UIKit.RibbonRed),
                value = () => Loc.F("job.rule_warn_val", Mathf.RoundToInt(FarmJob.IdleLimit), Mathf.RoundToInt((float)(FarmJob.FiredShare * 100)), FarmJob.StreakToForgive)
            });
        }
    }

    /// Hỏi khi đang làm thuê mà lên xe về nhà hàng: xin vắng mặt / nghỉ việc / nghỉ ngang / ở lại.
    public class FarmLeaveSheet : ISelectable
    {
        public static readonly FarmLeaveSheet I = new FarmLeaveSheet();
        public string Title => Loc.T("job.leave_title");
        public Zone Zone => Zone.Line;
        GameState S => GameManager.I.S;

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption { label = () => Loc.T("farm.job_any"), icon = Art.Sprite(UIKit.CoinIcon), value = () => Loc.F("farm.owed", Fmt.Price(S.farmWageOwed)) });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.absence"), icon = Art.Sprite(UIKit.MapIcon), value = () => Loc.T("job.rule_absence_val"), cost = () => 0,
                buttonText = () => Loc.T("farm.absence_btn"),
                buy = () => { FarmJob.Absence(); Hud.I.CloseSheet(); Owner.I.LeaveFarm(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.quit"), icon = Art.Sprite(UIKit.ShopIcon), value = () => Loc.T("job.rule_quit_val"), cost = () => 0,
                buttonText = () => Loc.T("farm.quit_btn"),
                buy = () => { FarmJob.Quit(); Hud.I.CloseSheet(); Owner.I.LeaveFarm(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("job.walkoff"), icon = Art.Sprite(UIKit.CloseIcon), value = () => Loc.F("job.walkoff_val", Fmt.Price(S.farmWageOwed)), cost = () => 0,
                buttonText = () => Loc.T("job.walkoff_btn"),
                buy = () => { FarmJob.WalkOff(); Hud.I.CloseSheet(); Owner.I.LeaveFarm(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("job.stay"), icon = Art.Sprite(UIKit.StarIcon), value = () => Loc.T("job.stay_val"), cost = () => 0,
                buttonText = () => Loc.T("job.stay_btn"),
                buy = () => Hud.I.CloseSheet()
            });
        }
    }

    /// Bảng vay vốn: 3 gói (vay ít lãi thấp, vay nhiều lãi cao), lãi tính theo giờ thực, tự trả bằng một phần mỗi khoản thu.
    public class LoanSheet : ISelectable
    {
        public static readonly LoanSheet I = new LoanSheet();
        public string Title => Loc.T("loan.title");
        public Zone Zone => Zone.Hall;
        GameState S => GameManager.I.S;

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("loan.how"),
                icon = Art.Sprite(UIKit.NotesIcon),
                value = () => Loc.F("loan.how_val", Mathf.RoundToInt((float)(Economy.RepayShare * 100)))
            });
            // cách khác không mất lãi: đi làm thuê ở Farm (chủ Farm thì không còn làm thuê)
            if (!S.farmOwned) list.Add(new UpgradeOption
            {
                label = () => Loc.T("loan.work"),
                icon = Art.Sprite(IngredientDB.Icon(Ingredient.Wheat)),
                value = () => Loc.T("loan.work_val"),
                cost = () => 0,
                maxed = () => S.atFarm,
                buttonText = () => Loc.T(S.atFarm ? "bank.at_farm" : "farm.go_btn"),
                buy = () => { Owner.I.GoToFarm(); Hud.I.CloseSheet(); }
            });
            if (S.loanBalance > 0)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.F("loan.current", Fmt.Price(S.loanBalance)),
                    icon = Art.Sprite(UIKit.CashIcon),
                    value = () => Loc.F("loan.current_val", Pct(Economy.RatePerDay(S)), Pct(Economy.RatePerDay(S) / 24.0, 2),
                        Fmt.Price(Economy.DebtAfter(S.loanBalance, Economy.RatePerDay(S), 24)))
                });
            for (int p = 0; p < Economy.LoanKeys.Length; p++)
            {
                int k = p;
                list.Add(new UpgradeOption
                {
                    label = () => Loc.F(Economy.LoanKeys[k], Fmt.Num(Economy.LoanAmount(S, k))),
                    icon = Art.Sprite(UIKit.CashIcon),
                    value = () => Loc.F("loan.pack_val", Pct(Economy.LoanRates[k]), Pct(Economy.LoanRates[k] / 24.0, 2),
                        Fmt.Price(Economy.DebtAfter(Economy.LoanAmount(S, k), Economy.LoanRates[k], 24)),
                        Fmt.Price(Economy.DebtAfter(Economy.LoanAmount(S, k), Economy.LoanRates[k], 72))),
                    cost = () => 0,
                    locked = () =>
                    {
                        if (S.loanBalance > 0) return Loc.T("bank.has_loan");
                        if (!Economy.Bankrupt(S)) return Loc.T("bank.only_bankrupt");
                        long w = Economy.LoanWaitLeft(S);
                        return w > 0 ? Fmt.Duration(w) : null;
                    },
                    buttonText = () => Loc.T("bank.borrow_btn"),
                    buy = () => { Economy.Borrow(S, k); Hud.I.Toast(Loc.F("loan.done", Fmt.Price(Economy.LoanAmount(S, k))), Zone.Hall); Hud.I.OpenSheet(Bank.I); }
                });
            }
        }

        static string Pct(double v, int dec = 0) => (v * 100).ToString(dec == 0 ? "0" : "0.00") + "%";
    }
}
