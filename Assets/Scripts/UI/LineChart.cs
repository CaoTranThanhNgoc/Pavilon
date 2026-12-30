using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Biểu đồ đường (kiểu chứng khoán) vẽ thẳng bằng mesh UI. Điểm theo toạ độ 0..1 trong khung; nét có viền mềm nên không răng cưa.
    public class LineChart : MaskableGraphic
    {
        class Line { public List<Vector2> pts; public Color color; public float width; public bool lead; }

        const float Feather = 1.2f;
        readonly List<Line> lines = new List<Line>();

        public void Clear() { lines.Clear(); SetVerticesDirty(); }

        /// lead: đường chính — tô nhạt phần dưới đường và có chấm tròn ở giá trị mới nhất.
        public void Add(List<Vector2> pts, Color c, float width, bool lead)
        {
            if (pts.Count < 2) return;
            lines.Add(new Line { pts = pts, color = c, width = width, lead = lead });
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            foreach (var l in lines)
            {
                var p = l.pts.ConvertAll(q => new Vector2(r.xMin + q.x * r.width, r.yMin + q.y * r.height));
                if (l.lead) Area(vh, p, r, l.color);
                Stroke(vh, p, l.color, l.width / 2f);
                if (l.lead) Dot(vh, p[p.Count - 1], l.color, l.width * 1.7f);
            }
        }

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        static void Area(VertexHelper vh, List<Vector2> p, Rect r, Color c)
        {
            int v = vh.currentVertCount;
            for (int i = 0; i < p.Count; i++)
            {
                float k = Mathf.Clamp01((p[i].y - r.yMin) / r.height);
                vh.AddVert(p[i], Fade(c, 0.06f + 0.26f * k), Vector2.zero);
                vh.AddVert(new Vector3(p[i].x, r.yMin), Fade(c, 0.06f), Vector2.zero);
                if (i == 0) continue;
                int b = v + i * 2;
                vh.AddTriangle(b - 2, b, b + 1);
                vh.AddTriangle(b - 2, b + 1, b - 1);
            }
        }

        static void Stroke(VertexHelper vh, List<Vector2> p, Color c, float half)
        {
            int v = vh.currentVertCount;
            var clear = Fade(c, 0f);
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = i > 0 ? (p[i] - p[i - 1]).normalized : Vector2.zero, b = i < p.Count - 1 ? (p[i + 1] - p[i]).normalized : Vector2.zero;
                if (a == Vector2.zero) a = b;
                if (b == Vector2.zero) b = a;
                Vector2 t = (a + b).normalized, n = new Vector2(-t.y, t.x);
                n *= 1f / Mathf.Max(0.5f, Vector2.Dot(n, new Vector2(-a.y, a.x))); // nối góc liền nét
                vh.AddVert(p[i] - n * (half + Feather), clear, Vector2.zero);
                vh.AddVert(p[i] - n * half, c, Vector2.zero);
                vh.AddVert(p[i] + n * half, c, Vector2.zero);
                vh.AddVert(p[i] + n * (half + Feather), clear, Vector2.zero);
                if (i == 0) continue;
                int q = v + i * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(q - 4 + k, q - 3 + k, q + 1 + k);
                    vh.AddTriangle(q - 4 + k, q + 1 + k, q + k);
                }
            }
        }

        static void Dot(VertexHelper vh, Vector2 at, Color c, float radius)
        {
            const int N = 24;
            int v = vh.currentVertCount;
            vh.AddVert(at, c, Vector2.zero);
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(at + d * radius, c, Vector2.zero);
                vh.AddVert(at + d * (radius + Feather), Fade(c, 0f), Vector2.zero);
                if (i == 0) continue;
                int q = v + 1 + i * 2;
                vh.AddTriangle(v, q - 2, q);
                vh.AddTriangle(q - 2, q - 1, q + 1);
                vh.AddTriangle(q - 2, q + 1, q);
            }
        }
    }

    /// Gọi lại đều đặn khi đối tượng đang hiện (theo giờ thật: vẫn chạy khi game tạm dừng ở menu).
    public class UiTick : MonoBehaviour
    {
        public float every = 1f;
        public Action call;
        float t;

        void OnEnable() => t = 0f;

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (t < every) return;
            t = 0f;
            call?.Invoke();
        }
    }
}
