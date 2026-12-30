using UnityEngine;

namespace PanPastry
{
    /// Nhãn chữ trong thế giới: chữ trắng viền nâu đậm (kiểu chữ game), không nền — đọc rõ trên mọi nền sàn / cỏ.
    /// Cỡ chữ theo 3 bậc cố định (Region / Area / Info) để các nhãn cùng cấp luôn bằng nhau;
    /// chỉ co lại khi chữ vượt maxWidth (hiếm — maxWidth đặt rộng).
    /// Bg (tô màu trạng thái cũ) giờ đổi màu chữ: DarkBg = bình thường, màu khác = chữ màu đó.
    public class WorldLabel : MonoBehaviour
    {
        /// Bậc cỡ chữ: tên vùng lớn · tên khu / công trình · thông số nhỏ (tồn kho, giá, trạng thái).
        public const float SizeRegion = 0.26f, SizeArea = 0.2f, SizeInfo = 0.18f;
        public static readonly Color DarkBg = new Color(0.16f, 0.1f, 0.06f, 0.82f);
        static readonly Color Stroke = new Color(0.2f, 0.12f, 0.06f, 1f);
        static readonly Vector2[] Dirs =
        {
            new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
            new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, -0.7f)
        };

        TextMesh tm;
        TextMesh[] outline;
        float size, maxWidth, baseCharSize;
        string last;
        Color textColor = Color.white;

        public static WorldLabel Create(Transform parent, string name, Vector2 localPos, float size, float maxWidth, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<WorldLabel>();
            l.size = size;
            l.maxWidth = maxWidth;
            // viền: 8 bản chữ màu nâu đậm lệch quanh chữ chính, cộng 1 bản đổ bóng xuống dưới
            float r = size * 0.075f;
            l.outline = new TextMesh[Dirs.Length + 1];
            for (int i = 0; i < Dirs.Length; i++)
                l.outline[i] = Gfx.Text(go.transform, "Stroke", Dirs[i] * r + new Vector2(0, 0.01f), "", size, Stroke, order);
            l.outline[Dirs.Length] = Gfx.Text(go.transform, "Shadow", new Vector2(0, 0.01f - r * 1.9f), "", size, new Color(0, 0, 0, 0.35f), order - 1);
            l.tm = Gfx.Text(go.transform, "Text", new Vector2(0, 0.01f), "", size, Color.white, order + 1);
            l.baseCharSize = l.tm.characterSize;
            return l;
        }

        public void Set(string text)
        {
            if (text == last) return;
            last = text;
            tm.text = text;
            foreach (var o in outline) o.text = text;
            if (string.IsNullOrEmpty(text)) return;

            float w = Measure(text, size);
            float scale = w > maxWidth ? maxWidth / w : 1f;
            tm.characterSize = baseCharSize * scale;
            foreach (var o in outline) o.characterSize = tm.characterSize;
        }

        /// Màu trạng thái (giữ API cũ): DarkBg → chữ thường; màu khác → chữ đổi sang màu đó (làm sáng cho nổi trên viền tối).
        public Color Bg
        {
            set => tm.color = Same(value, DarkBg) ? textColor : Color.Lerp(new Color(value.r, value.g, value.b, 1f), Color.white, 0.2f);
        }

        public Color TextColor { set { textColor = value; tm.color = value; } }

        static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

        /// Bề rộng chữ (đơn vị world) của TextMesh tạo bởi Gfx.Text với cùng size.
        public static float Measure(string text, float size)
        {
            var font = Gfx.Font;
            font.RequestCharactersInTexture(text, Gfx.TextFontSize, FontStyle.Bold);
            float px = 0;
            foreach (char ch in text)
                if (font.GetCharacterInfo(ch, out var info, Gfx.TextFontSize, FontStyle.Bold)) px += info.advance;
            return px * size / Gfx.TextFontSize;
        }
    }
}
