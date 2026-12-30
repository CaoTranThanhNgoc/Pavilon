using System;
using UnityEngine;

namespace PanPastry
{
    /// Đồng hồ trong game: 1 ngày = 10 phút thật (1 giờ game = 25 giây).
    /// GameState.clock đếm số giờ kể từ 0:00 ngày 1; ván mới bắt đầu lúc 6:00.
    /// • Nhà hàng đón khách 6:00–24:00. • Farm làm việc 6:00–18:00. • 0:00–6:00 mọi nơi nghỉ (có thể ngủ tới sáng).
    public static class GameClock
    {
        public const float DaySeconds = 600f, HourSeconds = DaySeconds / 24f;
        public const float DayStart = 6f, FarmEnd = 18f;

        /// Giờ cao điểm: bữa trưa và bữa tối.
        static readonly float[] RushFrom = { 11.5f, 18f }, RushTo = { 13f, 19.5f };

        public static int Day(GameState s) => (int)Math.Floor(s.clock / 24.0) + 1;
        public static float Hour(GameState s) => (float)(s.clock % 24.0);

        /// 0:00–6:00: nhà hàng, dây chuyền, xe hàng đều nghỉ.
        public static bool Night(GameState s) => Hour(s) < DayStart;
        public static bool FarmOpen(GameState s) { float h = Hour(s); return h >= DayStart && h < FarmEnd; }

        public static bool RushNow(GameState s)
        {
            float h = Hour(s);
            for (int i = 0; i < RushFrom.Length; i++) if (h >= RushFrom[i] && h < RushTo[i]) return true;
            return false;
        }

        /// Giây thật còn lại của cao điểm đang diễn ra.
        public static float RushLeft(GameState s)
        {
            float h = Hour(s);
            for (int i = 0; i < RushFrom.Length; i++) if (h >= RushFrom[i] && h < RushTo[i]) return (RushTo[i] - h) * HourSeconds;
            return 0f;
        }

        /// Giờ bắt đầu cao điểm kế tiếp.
        public static float NextRush(GameState s)
        {
            float h = Hour(s);
            foreach (var r in RushFrom) if (h < r) return r;
            return RushFrom[0];
        }

        /// Khách đông / vắng theo giờ (nhân với nhịp khách gốc).
        public static float Demand(GameState s)
        {
            float h = Hour(s);
            return h < 8f ? 0.9f : h < 11f ? 1.05f : h < 14f ? 1.2f : h < 17f ? 1f : h < 21f ? 1.25f : 0.85f;
        }

        /// Ban đêm (hoặc quán phá sản mà Farm đã hết giờ làm): không còn việc gì, được ngủ tới sáng.
        public static bool CanSleep(GameState s) => Night(s) || (Economy.Bankrupt(s) && !FarmOpen(s));

        /// Ngủ tới 6:00: thời gian nhảy tới sáng, sổ sách (lương, tiền nhà…) vẫn tính đủ.
        public static void Sleep(GameState s)
        {
            if (!CanSleep(s)) return;
            double day = Math.Floor(s.clock / 24.0) * 24.0;
            double to = Hour(s) < DayStart ? day + DayStart : day + 24.0 + DayStart;
            while (s.clock < to) Economy.Advance(s, Math.Min(0.25, to - s.clock));
        }

        /// "14:30" — phút nhảy từng 10 cho dễ nhìn.
        public static string Text(float hour)
        {
            int m = Mathf.FloorToInt(hour * 6f) * 10;
            return (m / 60 % 24).ToString("00") + ":" + (m % 60).ToString("00");
        }
    }
}
