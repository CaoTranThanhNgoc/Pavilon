using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Hồ sơ một nhân sự (đầu bếp / bồi bàn / nhân công Farm).
    [Serializable]
    public class StaffEntry
    {
        public string id;          // "chef:<món>", "waiter:<số>", "farm:<người>"
        public int shifts = -1;    // các ca được phân (bit 0, 1, 2); -1 = chưa phân, 0 = cho nghỉ
        public int raises;         // số lần đã tăng lương
        public int refusals;       // số lần bị từ chối liên tiếp
        public float worked;       // giờ làm từ lần xét lương trước
        public float today;        // giờ đã làm hôm nay
        public bool asking;        // đang xin tăng lương
    }

    /// Nhân sự: ca làm trong ngày, lương theo giờ, tăng ca, xét lương.
    /// • Một ca 8 tiếng. Tối đa 2 ca / ngày; giờ thứ 9 trở đi tính lương ×1.5.
    /// • Làm đủ ReviewHours giờ thì xin tăng lương: duyệt → lương tăng; từ chối → làm chậm đi, từ chối quá 2 lần liên tiếp → nghỉ việc.
    public static class Crew
    {
        // nhà hàng 6:00–24:00: ba ca gối nhau vào bữa trưa và bữa tối · Farm: ban ngày
        static readonly int[] RestFrom = { 6, 11, 16 }, RestTo = { 14, 19, 24 }, FarmFrom = { 6, 10 }, FarmTo = { 14, 18 };
        public const int MaxShifts = 2, NormalHours = 8;
        public const double OvertimeMult = 1.5;

        public const float ReviewHours = 16f;
        public const double RaiseStep = 0.15;
        public const int MaxRaises = 6, RefusalsToQuit = 3; // từ chối quá 2 lần liên tiếp thì nghỉ việc
        public const float SulkPace = 0.85f;

        /// Kỳ trả lương: trả thưa thì giữ được tiền lâu hơn nhưng nhân viên đòi lương cao hơn.
        public static readonly int[] PayDays = { 1, 3, 7 };
        public static readonly double[] PayMult = { 1.0, 1.04, 1.1 };
        public static int Mode(GameState s) => Mathf.Clamp(s.payMode, 0, PayDays.Length - 1);

        // ----- ai đang làm cho mình -----
        public static bool IsFarm(string id) => id.StartsWith("farm:", StringComparison.Ordinal);
        public static bool IsChef(string id) => id.StartsWith("chef:", StringComparison.Ordinal);
        static int Num(string id) => int.TryParse(id.Substring(id.IndexOf(':') + 1), out int n) ? n : -1;

        static readonly string[] waiterIds = new string[32], farmIds = new string[32];
        public static string WaiterId(int i) => waiterIds[i] ??= "waiter:" + i;
        public static string FarmId(int w) => farmIds[w] ??= "farm:" + w;

        public static List<string> Rest(GameState s)
        {
            var l = new List<string>();
            foreach (var d in s.chefs) l.Add("chef:" + d);
            for (int i = 0; i < s.waiterCount; i++) l.Add(WaiterId(i));
            return l;
        }

        public static List<string> FarmTeam(GameState s)
        {
            var l = new List<string>();
            if (!s.farmOwned) return l;
            foreach (var z in s.farmHands)
            {
                int w = FarmWorkers.At(z);
                if (w >= 0 && !l.Contains(FarmId(w))) l.Add(FarmId(w));
            }
            return l;
        }

        static readonly List<string> all = new List<string>();
        static List<string> All(GameState s)
        {
            all.Clear();
            all.AddRange(Rest(s));
            all.AddRange(FarmTeam(s));
            return all;
        }

        static StaffEntry Find(GameState s, string id)
        {
            foreach (var e in s.staff) if (e.id == id) return e;
            return null;
        }

        /// Hồ sơ của người này; người mới vào được xếp sẵn ca đang thiếu người nhất.
        public static StaffEntry Get(GameState s, string id)
        {
            var e = Find(s, id);
            if (e == null)
            {
                e = new StaffEntry { id = id };
                // bản lưu cũ: giữ các lần tăng lương theo thâm niên (12 phút / lần)
                foreach (var t in s.tenure) if (t.id == id) e.raises = Mathf.Clamp(Mathf.FloorToInt(t.minutes / 12f), 0, MaxRaises);
                s.staff.Add(e);
            }
            if (e.shifts < 0) e.shifts = DefaultShift(s, id);
            return e;
        }

        static int DefaultShift(GameState s, string id)
        {
            bool farm = IsFarm(id);
            int n = ShiftCount(farm), best = 0, bestCount = int.MaxValue;
            for (int k = 0; k < n; k++)
            {
                int slot = farm ? k : (k + 1) % n; // nhà hàng: người đầu tiên vào ca giữa (gồm cả bữa trưa)
                int c = 0;
                foreach (var e in s.staff)
                    if (e.shifts > 0 && (e.shifts & (1 << slot)) != 0 && IsFarm(e.id) == farm && IsChef(e.id) == IsChef(id)) c++;
                if (c < bestCount) { bestCount = c; best = slot; }
            }
            return 1 << best;
        }

        // ----- ca làm -----
        public static int ShiftCount(bool farm) => farm ? FarmFrom.Length : RestFrom.Length;
        public static int From(bool farm, int k) => (farm ? FarmFrom : RestFrom)[k];
        public static int To(bool farm, int k) => (farm ? FarmTo : RestTo)[k];

        static bool InShift(int mask, bool farm, float hour)
        {
            for (int k = 0; k < ShiftCount(farm); k++)
                if ((mask & (1 << k)) != 0 && hour >= From(farm, k) && hour < To(farm, k)) return true;
            return false;
        }

        /// Ca nào đang diễn ra lúc này.
        public static bool ShiftNow(GameState s, bool farm, int k) => InShift(1 << k, farm, GameClock.Hour(s));

        /// Đang trong ca của mình.
        public static bool OnShift(GameState s, string id) => InShift(Get(s, id).shifts, IsFarm(id), GameClock.Hour(s));

        /// Còn không quá ngần ấy giờ nữa là vào ca (ra khỏi nhà đi làm).
        public static bool Soon(GameState s, string id, float hours)
        {
            float h = GameClock.Hour(s) + hours;
            return InShift(Get(s, id).shifts, IsFarm(id), h >= 24f ? h - 24f : h);
        }

        /// Vừa hết ca chưa quá ngần ấy giờ (nán lại làm nốt việc dở).
        public static bool JustOff(GameState s, string id, float hours)
        {
            float h = GameClock.Hour(s) - hours;
            return !OnShift(s, id) && InShift(Get(s, id).shifts, IsFarm(id), h < 0 ? h + 24f : h);
        }

        /// Số giờ làm một ngày (hai ca gối nhau thì giờ trùng chỉ tính một lần).
        public static int Hours(int mask, bool farm)
        {
            int n = 0;
            for (int h = 0; h < 24; h++) if (InShift(mask, farm, h + 0.5f)) n++;
            return n;
        }

        public static void Toggle(GameState s, string id, int k)
        {
            var e = Get(s, id);
            int bit = 1 << k;
            if ((e.shifts & bit) != 0) { e.shifts &= ~bit; return; }
            int n = 0;
            for (int i = 0; i < 3; i++) if ((e.shifts & (1 << i)) != 0) n++;
            if (n >= MaxShifts) { Hud.I?.Toast(Loc.F("hr.max_shift", MaxShifts)); return; }
            e.shifts |= bit;
        }

        /// Số người của một nhóm có mặt ở ca k.
        public static int Cover(GameState s, List<string> ids, int k, bool chefs)
        {
            int n = 0;
            foreach (var id in ids) if (IsChef(id) == chefs && (Get(s, id).shifts & (1 << k)) != 0) n++;
            return n;
        }

        // ----- lương -----
        /// Lương một ca 8 tiếng (đã gồm các lần tăng lương và kỳ trả lương).
        public static double ShiftPay(GameState s, string id) => ShiftPay(s, id, Get(s, id).raises);

        public static double ShiftPay(GameState s, string id, int raises)
        {
            double b = IsChef(id) ? Economy.ChefPay(s, id.Substring(5)) : IsFarm(id) ? Economy.FarmPay(s, Num(id)) : Economy.WaiterPay(s);
            return b * (1.0 + RaiseStep * raises) * PayMult[Mode(s)];
        }

        /// Lương một ngày theo lịch đang xếp, gồm tăng ca.
        public static double DayPay(GameState s, string id)
        {
            int h = Hours(Get(s, id).shifts, IsFarm(id));
            return ShiftPay(s, id) / NormalHours * (Math.Min(h, NormalHours) + OvertimeMult * Math.Max(0, h - NormalHours));
        }

        public static double DayPay(GameState s, List<string> ids)
        {
            double t = 0;
            foreach (var id in ids) t += DayPay(s, id);
            return t;
        }

        public static double ChefsDay(GameState s) { double t = 0; foreach (var d in s.chefs) t += DayPay(s, "chef:" + d); return t; }
        public static double WaitersDay(GameState s) { double t = 0; for (int i = 0; i < s.waiterCount; i++) t += DayPay(s, WaiterId(i)); return t; }
        public static double FarmDay(GameState s) => DayPay(s, FarmTeam(s));

        /// Tâm trạng: bị từ chối tăng lương thì làm chậm đi.
        public static float Pace(GameState s, string id) => Get(s, id).refusals > 0 ? SulkPace : 1f;

        // ----- chạy theo thời gian -----
        static float askToast, prune;

        /// Cộng giờ làm + lương phải trả trong h giờ vừa qua (gọi từ Economy.Advance).
        public static void Work(GameState s, double h)
        {
            List<string> quit = null;
            int asked = 0;
            foreach (var id in All(s))
            {
                var e = Get(s, id);
                bool farm = IsFarm(id);
                if (!InShift(e.shifts, farm, GameClock.Hour(s))) continue;
                double pay = ShiftPay(s, id, e.raises) / NormalHours * h * (e.today >= NormalHours ? OvertimeMult : 1.0);
                e.today += (float)h;
                e.worked += (float)h;
                s.wagesDue += pay;
                Ledger.Add(farm ? Ledger.FarmWage : Ledger.RestWage, pay);

                if (e.raises >= MaxRaises || e.worked < ReviewHours) continue;
                e.worked = 0;
                if (!e.asking) { e.asking = true; asked++; }
                else if (Reject(e)) (quit ??= new List<string>()).Add(id); // để đơn quá lâu cũng coi như từ chối
            }
            if (quit != null) for (int i = quit.Count - 1; i >= 0; i--) Quit(s, quit[i]); // từ người cuối lên: bồi bàn đánh số liên tục
            askToast -= (float)h;
            if (asked > 0 && askToast <= 0) { askToast = 2f; Hud.I?.Toast(Loc.F("hr.ask_toast", Asking(s).Count)); }

            prune -= (float)h;
            if (prune > 0) return;
            prune = 0.5f;
            s.staff.RemoveAll(x => !all.Contains(x.id));
        }

        /// 6:00 sáng: đếm lại giờ làm trong ngày.
        public static void NewDay(GameState s) { foreach (var e in s.staff) e.today = 0f; }

        // ----- xét lương -----
        public static List<string> Asking(GameState s)
        {
            var l = new List<string>();
            foreach (var e in s.staff) if (e.asking) l.Add(e.id);
            return l;
        }

        public static void Approve(GameState s, string id)
        {
            var e = Get(s, id);
            e.asking = false;
            e.refusals = 0;
            e.worked = 0;
            e.raises = Math.Min(MaxRaises, e.raises + 1);
        }

        static bool Reject(StaffEntry e)
        {
            e.asking = false;
            e.worked = 0;
            return ++e.refusals >= RefusalsToQuit;
        }

        public static void Refuse(GameState s, string id)
        {
            if (Reject(Get(s, id))) Quit(s, id);
            else Hud.I?.Toast(Loc.F("hr.sulk", Name(id), Get(s, id).refusals, RefusalsToQuit - 1));
        }

        static void Quit(GameState s, string id)
        {
            string who = Name(id);
            Fire(s, id);
            Hud.I?.Toast(Loc.F("hr.quit", who));
            AudioManager.Play("angry", 0.6f);
        }

        // ----- cho nghỉ việc -----
        public static void Fire(GameState s, string id)
        {
            s.staff.RemoveAll(e => e.id == id);
            s.tenure.RemoveAll(e => e.id == id);
            if (IsChef(id)) s.chefs.Remove(id.Substring(5));
            else if (IsFarm(id))
            {
                foreach (var z in FarmWorkers.ZonesOf(Num(id))) FarmEstate.Fire(z);
            }
            else
            {
                // bồi bàn đánh số liên tục: những người phía sau dồn lên một số
                int i = Num(id);
                if (i < 0 || i >= s.waiterCount) return;
                for (int k = i + 1; k < s.waiterCount; k++)
                {
                    var e = Find(s, WaiterId(k));
                    if (e != null) e.id = WaiterId(k - 1);
                }
                if (i < s.waiterZones.Count) s.waiterZones.RemoveAt(i);
                s.waiterCount--;
                StaffDesk.FiredIndex = i; // đúng người này đi ra khỏi quán
                GameManager.I.NotifyStaffChanged();
            }
        }

        // ----- hiển thị -----
        public static string Name(string id) =>
            IsChef(id) ? Loc.F("staff.chef_of", DishDB.Get(id.Substring(5))?.Name ?? "")
            : IsFarm(id) ? FarmWorkers.Name(Num(id)) : Loc.F("staff.waiter_n", Num(id) + 1);

        public static Sprite Portrait(string id) =>
            IsChef(id) ? Art.Anim("Chef/WaitForOrder1")?.frames[0]
            : IsFarm(id) ? FarmWorkers.Portrait(Num(id)) : Art.Anim("Waiters/Idle")?.frames[0];

        /// "Ca 6–14 · 26/ca": lịch và lương của một người (bảng thông tin khi chạm vào).
        public static string Summary(GameState s, string id)
        {
            var e = Get(s, id);
            bool farm = IsFarm(id);
            string t = "";
            for (int k = 0; k < ShiftCount(farm); k++)
                if ((e.shifts & (1 << k)) != 0) t += (t == "" ? "" : ", ") + From(farm, k) + "–" + To(farm, k) + "h";
            return (t == "" ? Loc.T("hr.off") : t) + " · " + Loc.F("hr.per_day", Fmt.Price(DayPay(s, id)));
        }

        /// Dòng "Lịch làm & lương" trong bảng của từng người: bấm mở bảng Nhân sự.
        public static UpgradeOption Option(GameState s, string id) => new UpgradeOption
        {
            label = () => Loc.T("hr.row"),
            icon = Art.Sprite(UIKit.NotesIcon),
            value = () => Summary(s, id),
            cost = () => 0,
            buttonText = () => Loc.T("hr.change"),
            buy = () => Hud.I.OpenSheet(IsFarm(id) ? HrSheet.Farm : HrSheet.Rest)
        };
    }
}
