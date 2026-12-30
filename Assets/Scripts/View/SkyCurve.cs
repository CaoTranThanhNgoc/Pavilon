using System;

namespace PanPastry
{
    /// Số liệu ánh sáng theo giờ (0–24), không dính tới Unity để thử được bên ngoài.
    /// Mọi màu là giá trị tuyến tính (project dùng Linear), đưa thẳng vào shader.
    public static class SkyCurve
    {
        // giờ, r, g, b: màu nhân lên cảnh ngoài trời (1,1,1 = giữ nguyên)
        static readonly float[] Amb =
        {
            0f, 0.090f, 0.130f, 0.330f,
            4.8f, 0.100f, 0.150f, 0.360f,
            6f, 0.550f, 0.430f, 0.430f,
            7.2f, 0.980f, 0.830f, 0.660f,
            9f, 1f, 0.970f, 0.900f,
            12f, 1f, 1f, 0.980f,
            15.5f, 1f, 0.960f, 0.870f,
            17f, 1f, 0.790f, 0.520f,
            18.2f, 0.720f, 0.420f, 0.350f,
            19.5f, 0.250f, 0.230f, 0.430f,
            21.5f, 0.110f, 0.160f, 0.380f,
            24f, 0.090f, 0.130f, 0.330f,
        };

        // giờ, r, g, b: nắng (màu × độ mạnh); đêm = 0
        static readonly float[] SunKeys =
        {
            0f, 0f, 0f, 0f,
            5.8f, 0f, 0f, 0f,
            7.2f, 0.80f, 0.54f, 0.26f,
            9.5f, 0.66f, 0.55f, 0.36f,
            12f, 0.50f, 0.46f, 0.36f,
            15f, 0.66f, 0.54f, 0.33f,
            17f, 0.88f, 0.50f, 0.20f,
            18.4f, 0f, 0f, 0f,
            24f, 0f, 0f, 0f,
        };

        static void Eval(float[] k, float h, float[] rgb)
        {
            int n = k.Length / 4;
            for (int i = 1; i < n; i++)
            {
                if (h > k[i * 4]) continue;
                float a = k[(i - 1) * 4], t = (h - a) / (k[i * 4] - a);
                t = t * t * (3f - 2f * t);
                for (int c = 0; c < 3; c++) rgb[c] = k[(i - 1) * 4 + 1 + c] * (1f - t) + k[i * 4 + 1 + c] * t;
                return;
            }
            for (int c = 0; c < 3; c++) rgb[c] = k[1 + c];
        }

        public static void Ambient(float h, float[] rgb) { Eval(Amb, h, rgb); }
        public static void Sun(float h, float[] rgb) { Eval(SunKeys, h, rgb); }

        /// 0 = trời sáng · 1 = tối hẳn.
        public static float Dark(float h)
        {
            var a = new float[3];
            Ambient(h, a);
            return Clamp01((0.75f - a[0]) / 0.6f);
        }

        /// Độ nghiêng của tia nắng: sáng từ bên phải (hướng đông), trưa gần thẳng đứng, chiều từ bên trái.
        public static float Slope(float h) { return Math.Max(-0.8f, Math.Min(0.8f, (h - 12.6f) / 6f * 0.85f)); }

        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        /// Mây: nhiễu mịn n×n lát lặp được, trải đều 0..1.
        public static float[] Noise(int n)
        {
            var px = new float[n * n];
            float lo = 9f, hi = -9f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f, amp = 0.6f;
                    for (int cells = 4; cells <= 32; cells *= 2) { v += amp * Cell(x * cells / (float)n, y * cells / (float)n, cells); amp *= 0.45f; }
                    px[y * n + x] = v;
                    if (v < lo) lo = v;
                    if (v > hi) hi = v;
                }
            for (int i = 0; i < px.Length; i++) px[i] = (px[i] - lo) / (hi - lo);
            return px;
        }

        static float Cell(float x, float y, int cells)
        {
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0 % cells, y0 % cells, cells), b = Hash((x0 + 1) % cells, y0 % cells, cells);
            float c = Hash(x0 % cells, (y0 + 1) % cells, cells), d = Hash((x0 + 1) % cells, (y0 + 1) % cells, cells);
            return (a * (1f - fx) + b * fx) * (1f - fy) + (c * (1f - fx) + d * fx) * fy;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 974711);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// Ô nắng qua cửa sổ 2×2 (n×n, độ sáng 0..1): mép mờ, chừa lề hai bên để còn xô nghiêng.
        public static float[] Window(int n)
        {
            var px = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    px[y * n + x] = (Pane(u, 0.31f, 0.485f) + Pane(u, 0.515f, 0.69f)) * (Pane(v, 0.09f, 0.48f) + Pane(v, 0.52f, 0.91f)) * (0.55f + 0.45f * v);
                }
            return px;
        }

        static float Pane(float x, float a, float b)
        {
            const float soft = 0.022f;
            return Clamp01((x - a) / soft + 0.5f) * Clamp01((b - x) / soft + 0.5f);
        }
    }
}
