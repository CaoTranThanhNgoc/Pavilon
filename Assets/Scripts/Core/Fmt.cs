using System;

namespace PanPastry
{
    public static class Fmt
    {
        static readonly string[] suffix = { "", "K", "M", "B", "T", "Qa", "Qi" };

        /// Đơn giá: giữ 1 chữ số lẻ khi nhỏ (vd. 1.5).
        public static string Price(double v) => v < 10 ? v.ToString("0.#") : Num(v);

        public static string Num(double v)
        {
            if (v < 1000) return Math.Floor(v).ToString("0");
            int i = 0;
            while (v >= 1000 && i < suffix.Length - 1) { v /= 1000; i++; }
            return (v < 100 ? v.ToString("0.#") : v.ToString("0")) + suffix[i];
        }

        /// Đủ chữ số "12,480" (bảng xếp hạng: thấy được từng thay đổi nhỏ); từ 10 triệu trở lên thì viết gọn.
        public static string Full(double v) => v < 1e7 ? Math.Floor(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) : Num(v);

        /// Khoảng thời gian dài: "1h05m" / "4m09s".
        public static string Duration(long seconds)
        {
            long h = seconds / 3600, m = seconds % 3600 / 60, s = seconds % 60;
            return h > 0 ? $"{h}h{m:00}m" : $"{m}m{s:00}s";
        }

        public static string Time(float seconds)
        {
            int s = Math.Max(0, (int)Math.Ceiling(seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
