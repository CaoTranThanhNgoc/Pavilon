using System;

namespace PanPastry
{
    /// Nhà hàng đối thủ trong bảng xếp hạng: luôn có đủ người để so tài kể cả khi ít người chơi thật.
    /// Giá trị của mỗi quán là một hàm cố định theo giờ thật: lớn dần theo ngày và lên xuống liên tục như giá cổ phiếu
    /// → mọi tài khoản / máy cùng lúc thấy đúng một bảng như nhau, và tính lại được quá khứ để vẽ biểu đồ.
    public static class Rivals
    {
        static readonly string[] Names =
        {
            "Quán Phở Hồng", "Bếp Nhà Mây", "Golden Spoon", "Sài Gòn Corner", "Bánh Mì Xanh", "Little Bistro",
            "Cơm Tấm Xưa", "Maple Kitchen", "Bếp Bà Năm", "Sunny Diner", "Quán Gió", "Pasta Lane",
            "Hủ Tiếu Mỹ Tho", "Blue Plate", "Bếp Lửa Hồng", "Tiệm Bánh Mây", "Urban Grill", "Chè & Cafe Thu",
            "Olive Garden Row", "Quán Ốc Đêm", "Peppermill", "Bún Chả Hà Thành", "Rosemary House", "Nhà Hàng Sen",
            "Copper Pot", "Bếp Phố Cổ", "Crispy Corner", "Lẩu Nấm Rừng", "Silver Fork", "Bánh Xèo Cô Ba",
            "Harbor Eats", "Quán Cây Me", "Brick Oven", "Gà Nướng Ò Ó", "Lemon Leaf", "Bếp Chú Tư",
            "Waffle Street", "Mì Quảng Bà Mua", "Green Bowl", "Nhà Hàng Biển Xanh", "Tasty Town", "Quán Nhỏ Đà Lạt",
            "Morning Toast", "Bếp Việt Xưa", "Spice Route"
        };

        public static int Count => Names.Length;
        public static string Name(int i) => Names[i];

        /// Giờ thật (giây, giờ UTC) — mốc chung của mọi máy.
        public static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        // số ngẫu nhiên cố định theo chỉ số đối thủ (mọi máy thấy giống nhau)
        static double Hash(int i, int salt)
        {
            unchecked
            {
                uint h = (uint)(i * 73856093) ^ (uint)(salt * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        // các nhịp lên xuống chồng nhau: vài giây → cả ngày (chu kỳ giây, biên độ)
        static readonly double[] Period = { 15, 60, 240, 1200, 7200, 86400 }, Amp = { 0.006, 0.012, 0.025, 0.05, 0.09, 0.15 };

        /// Đường ngẫu nhiên mượt trong khoảng −1..1.
        static double Noise(int i, int wave, double t)
        {
            double x = t / Period[wave] + Hash(i, 50 + wave);
            int k = (int)Math.Floor(x);
            double f = x - k;
            f = f * f * (3 - 2 * f);
            int id = i * 8 + wave;
            return (Hash(id, k) * (1 - f) + Hash(id, k + 1) * f) * 2 - 1;
        }

        // Mốc chung cho mọi người chơi (2026-11-01 UTC): đối thủ lớn lên theo thời gian thực, tối đa 365 ngày
        static readonly long Epoch = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

        /// Giá trị quán thứ i lúc t (cùng thang với Ranking.Score: tiền × chất lượng).
        /// Khởi điểm 250 → 160 nghìn tuỳ trình độ, mỗi ngày tăng 1.5–4%, cộng các nhịp lên xuống.
        public static double Score(int i, double t)
        {
            double start = 250 * Math.Pow(10, 2.8 * Math.Pow(Hash(i, 1), 1.1));
            double days = Math.Max(0, Math.Min(365, (t - Epoch) / 86400.0));
            double sway = 0;
            for (int w = 0; w < Period.Length; w++) sway += Amp[w] * Noise(i, w, t);
            return Math.Round(start * (1 + (0.015 + 0.025 * Hash(i, 2)) * days) * Math.Exp(sway));
        }
    }
}
