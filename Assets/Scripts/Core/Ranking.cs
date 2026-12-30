using System;
using UnityEngine;

namespace PanPastry
{
    /// Giá trị quán trên bảng xếp hạng = tiền đang có × chất lượng phục vụ (cả hai số đều xem được ở Sổ quản lý).
    /// Tiền giảm hay chất lượng giảm thì giá trị giảm theo ngay, thứ hạng tụt theo; đang âm tiền thì tính là 0.
    ///   Q = 0.5 + 0.5·(sao/5) + 0.3·(tỉ lệ khách hài lòng) + 0.2·(tỉ lệ phục vụ xuất sắc)   (0.5 → 1.5)
    /// Quán phá sản: tạm rời bảng (gửi kèm cờ "đóng cửa"), mở lại thì lên bảng lại.
    public static class Ranking
    {
        public const string Board = "restaurant_score";

        public static double Quality(GameState s)
        {
            int all = s.servedCount + s.angryCount;
            double happy = all > 0 ? (double)s.servedCount / all : 1.0;
            double fast = s.servedCount > 0 ? (double)s.fastCount / s.servedCount : 0.0;
            return 0.5 + 0.5 * Mathf.Clamp(s.rating, 0f, 5f) / 5.0 + 0.3 * happy + 0.2 * fast;
        }

        public static double Score(GameState s) => Math.Round(Math.Max(0, s.money) * Quality(s));

        // ----- nhật ký giá trị cho biểu đồ: mỗi 10 giây chơi một mốc, giữ 30 phút gần nhất -----
        public const int LogMax = 180;
        public const float LogEvery = 10f;
        static float logTimer;
        /// Phần đã trôi qua của mốc đang chờ ghi (0..1).
        public static float SinceLog => Mathf.Clamp01(logTimer / LogEvery);

        public static void Tick(GameState s, float dt)
        {
            logTimer += dt;
            if (logTimer < LogEvery && s.scoreLog.Count > 0) return;
            logTimer = 0f;
            s.scoreLog.Add(Score(s));
            if (s.scoreLog.Count > LogMax + 1) s.scoreLog.RemoveRange(0, s.scoreLog.Count - LogMax - 1);
        }

        // ----- gửi điểm lên máy chủ (tối đa mỗi phút một lần, hoặc ngay khi thoát game) -----
        static float lastSubmit = -999f;

        /// Đổi tài khoản: bắt đầu đếm lại.
        public static void ResetTimers() { logTimer = 0f; lastSubmit = -999f; }

        /// Tên hiện trên bảng: tên nhà hàng người chơi đặt (giữ nguyên mọi ngôn ngữ); chưa đặt thì tên đăng nhập / "Quán của bạn".
        public static string DisplayName
        {
            get
            {
                var s = GameManager.I?.S;
                if (s != null && !string.IsNullOrEmpty(s.shopName)) return s.shopName;
                return AccountManager.LoggedIn ? AccountManager.ShortName : "Khách " + AccountManager.GuestCode; // tên không dịch (hiện cho mọi người)
            }
        }

        public static void Submit(GameState s, bool force)
        {
            if (!AccountManager.BoardOnline) return; // tài khoản đăng nhập hoặc khách (phiên ẩn danh) đều gửi điểm
            if (!force && Time.unscaledTime - lastSubmit < 60f) return;
            lastSubmit = Time.unscaledTime;
            bool closed = Economy.Bankrupt(s);
            CloudBridge.Impl.SubmitScore(Board, Score(s), DisplayName, closed);
        }

        // ----- ghi nhận từ trận chơi -----
        public static void OnServed(GameState s, bool excellent, float waited)
        {
            s.servedCount++;
            s.waitSum += waited;
            if (excellent) s.fastCount++;
        }

        public static void OnAngry(GameState s) => s.angryCount++;
    }
}
