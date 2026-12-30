using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Tìm đường trong Farm (toạ độ cục bộ): đi vòng quanh hồ / ao, rào chuồng, nhà…; ưu tiên đường đá, hạn chế giẫm lên ruộng.
    /// Lưới ô 0.25 dựng một lần sau khi bản đồ xong (vật cản trong Farm đứng yên).
    public static class FarmPath
    {
        const float Cell = 0.25f, X0 = Layout.FarmX0, Y0 = Layout.FarmY0;
        static readonly int W = Mathf.CeilToInt((Layout.FarmX1 - X0) / Cell), H = Mathf.CeilToInt((Layout.FarmLedgeY + 0.2f - Y0) / Cell);
        static float[] workerGrid, ownerGrid; // giá đi qua ô; 0 = không đi được

        public static void Reset() => workerGrid = ownerGrid = null;

        static Vector2 At(int i) => new Vector2(X0 + (i % W + 0.5f) * Cell, Y0 + (i / W + 0.5f) * Cell);
        static int Index(Vector2 p) =>
            Mathf.Clamp(Mathf.FloorToInt((p.y - Y0) / Cell), 0, H - 1) * W + Mathf.Clamp(Mathf.FloorToInt((p.x - X0) / Cell), 0, W - 1);

        static float[] Grid(bool owner)
        {
            var g = owner ? ownerGrid : workerGrid;
            if (g != null) return g;
            g = new float[W * H];
            for (int i = 0; i < g.Length; i++)
            {
                var p = At(i);
                bool wet = owner ? Farm.OwnerInWater(p) : Farm.FeetInWater(p);
                g[i] = wet || Nav.Blocked(Layout.FarmToWorld(p), owner ? 0.25f : 0.12f) ? 0f : Farm.I.GroundCost(p);
            }
            if (owner) ownerGrid = g; else workerGrid = g;
            return g;
        }

        /// Ô đi được gần nhất.
        static int Free(float[] g, int i)
        {
            if (g[i] > 0) return i;
            int cx = i % W, cy = i / W, best = -1;
            float bd = float.MaxValue;
            for (int r = 1; r < 16 && best < 0; r++)
                for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(H - 1, cy + r); y++)
                    for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                    {
                        float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                        if (g[y * W + x] > 0 && d < bd) { bd = d; best = y * W + x; }
                    }
            return best;
        }

        /// Các điểm cần đi qua từ a tới b (gồm b). Không có đường thì trả về đi thẳng.
        public static List<Vector2> Find(Vector2 a, Vector2 b, bool owner = false)
        {
            var result = new List<Vector2>();
            var g = Grid(owner);
            int start = Free(g, Index(a)), goal = Free(g, Index(b));
            if (start < 0 || goal < 0) { result.Add(b); return result; }

            // A*: đống nhị phân theo f = quãng đã đi + ước lượng còn lại
            var cost = new float[g.Length];
            var from = new int[g.Length];
            var closed = new bool[g.Length];
            for (int i = 0; i < cost.Length; i++) { cost[i] = float.MaxValue; from[i] = -1; }
            var heap = new List<KeyValuePair<float, int>>();
            int gx = goal % W, gy = goal / W;
            float Guess(int i)
            {
                int dx = Mathf.Abs(i % W - gx), dy = Mathf.Abs(i / W - gy);
                return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
            }
            cost[start] = 0f;
            Push(heap, Guess(start), start);
            while (heap.Count > 0)
            {
                int cur = Pop(heap);
                if (cur == goal) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                int cx = cur % W, cy = cur / W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= W || y >= H) continue;
                        int n = y * W + x;
                        if (closed[n] || g[n] <= 0) continue;
                        bool diag = dx != 0 && dy != 0;
                        if (diag && (g[cy * W + x] <= 0 || g[y * W + cx] <= 0)) continue; // không lách qua góc vật cản
                        float c = cost[cur] + (diag ? 1.4142f : 1f) * (g[cur] + g[n]) * 0.5f;
                        if (c >= cost[n]) continue;
                        cost[n] = c;
                        from[n] = cur;
                        Push(heap, c + Guess(n), n);
                    }
            }
            if (goal != start && from[goal] < 0) { result.Add(b); return result; }

            var cells = new List<int>();
            for (int i = goal; i >= 0; i = from[i]) cells.Add(i);
            cells.Reverse();
            // bỏ điểm gấp khúc khi đi thẳng được mà không tốn hơn (không rời đường đá, không cắt qua nước)
            int at = 0;
            while (at < cells.Count - 1)
            {
                int far = at + 1;
                for (int j = Mathf.Min(cells.Count - 1, at + 60); j > at + 1; j--)
                    if (Straight(g, cells[at], cells[j]) <= (cost[cells[j]] - cost[cells[at]]) * 1.03f) { far = j; break; }
                result.Add(At(cells[far]));
                at = far;
            }
            // điểm cuối đúng chỗ cần tới (nếu đứng được)
            if (g[Index(b)] > 0)
            {
                if (result.Count > 0) result[result.Count - 1] = b;
                else result.Add(b);
            }
            else if (result.Count == 0) result.Add(At(goal));
            return result;
        }

        /// Giá đi thẳng giữa 2 ô; vướng vật cản = vô cùng.
        static float Straight(float[] g, int a, int b)
        {
            Vector2 p = At(a), q = At(b);
            float len = Vector2.Distance(p, q) / Cell, sum = 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt(len * 2f));
            for (int i = 0; i <= n; i++)
            {
                float v = g[Index(Vector2.Lerp(p, q, i / (float)n))];
                if (v <= 0) return float.MaxValue;
                sum += v;
            }
            return sum / (n + 1) * len;
        }

        static void Push(List<KeyValuePair<float, int>> h, float f, int v)
        {
            h.Add(new KeyValuePair<float, int>(f, v));
            int i = h.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (h[p].Key <= h[i].Key) break;
                (h[p], h[i]) = (h[i], h[p]);
                i = p;
            }
        }

        static int Pop(List<KeyValuePair<float, int>> h)
        {
            int top = h[0].Value, last = h.Count - 1;
            h[0] = h[last];
            h.RemoveAt(last);
            for (int i = 0; ;)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < h.Count && h[l].Key < h[m].Key) m = l;
                if (r < h.Count && h[r].Key < h[m].Key) m = r;
                if (m == i) return top;
                (h[m], h[i]) = (h[i], h[m]);
                i = m;
            }
        }
    }
}