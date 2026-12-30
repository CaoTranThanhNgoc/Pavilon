using UnityEngine;

namespace PanPastry
{
    /// Hình khối và chữ cho bản prototype xám. Khi ghép asset thật chỉ cần thay sprite ở đây và ở từng object.
    public static class Gfx
    {
        public const int TextFontSize = 64;

        static Sprite square, circle;
        static Material spriteMat;
        static bool matChecked;
        static Font font;

        public static Sprite Square
        {
            get
            {
                if (square == null)
                {
                    var t = new Texture2D(4, 4) { filterMode = FilterMode.Point };
                    var px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    t.SetPixels(px);
                    t.Apply();
                    square = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
                }
                return square;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    const int n = 64;
                    var t = new Texture2D(n, n) { filterMode = FilterMode.Bilinear };
                    var px = new Color[n * n];
                    float r = n / 2f;
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                            px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d));
                        }
                    t.SetPixels(px);
                    t.Apply();
                    circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
                }
                return circle;
            }
        }

        /// Chữ dài dùng chung font chính.
        public static Font BodyFont => Font;

        static Font smallFont;
        /// Font chữ nhỏ (chữ thường 26 / chữ phụ 22 trên UI): Oswald SemiBold — hẹp, cao, dễ đọc ở cỡ nhỏ. Không có file thì dùng font chính.
        public static Font SmallFont
        {
            get
            {
                if (smallFont != null) return smallFont;
                foreach (var name in new[] { "Fonts/static/Oswald-SemiBold", "Fonts/static/Oswald-Medium", "Fonts/static/Oswald-Regular" })
                {
                    smallFont = Resources.Load<Font>(name);
                    if (smallFont != null) break;
                }
                if (smallFont == null) smallFont = Font;
                return smallFont;
            }
        }
        public static bool HasSmallFont => SmallFont != Font;

        static Font displayFont;
        /// Font tiêu đề / nút bấm / số tiền lớn: Bungee (khối, nổi bật). Không có file thì dùng font chính.
        public static Font DisplayFont
        {
            get
            {
                if (displayFont != null) return displayFont;
                displayFont = Resources.Load<Font>("Fonts/Bungee-Regular");
                if (displayFont == null) displayFont = Font;
                return displayFont;
            }
        }

        /// File font đã là bản đậm (vd. Roboto-Bold) → không in đậm giả thêm (FontStyle.Normal).
        public static bool FontIsBold { get; private set; }

        /// Font chữ toàn game (đủ dấu tiếng Việt, luôn đậm cho dễ đọc trên điện thoại):
        /// ưu tiên Roboto trong Resources/Fonts (Roboto-Bold, rồi Roboto-SemiBold / Medium / Regular), sau đó GameFont;
        /// không có thì dùng font hệ thống có tiếng Việt (Segoe UI trên Windows, Roboto trên Android, Helvetica Neue trên iOS).
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                // Oswald SemiBold: chữ nội dung toàn game; cả game chỉ dùng Oswald + Bungee
                foreach (var name in new[] { "static/Oswald-SemiBold", "static/Oswald-Medium", "static/Oswald-Bold", "Roboto-Bold", "GameFont" })
                {
                    font = Resources.Load<Font>("Fonts/" + name);
                    if (font != null) { FontIsBold = name.Contains("Bold") || name.Contains("Medium"); break; }
                }
                if (font == null)
                {
                    try { font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Roboto", "Helvetica Neue", "Noto Sans", "Arial" }, TextFontSize); }
                    catch { font = null; }
                }
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        // Unlit để prototype không phụ thuộc đèn 2D trong scene.
        public static Material SpriteMat
        {
            get
            {
                if (!matChecked)
                {
                    matChecked = true;
                    var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (sh != null) spriteMat = new Material(sh);
                }
                return spriteMat;
            }
        }

        public static SpriteRenderer Box(Transform parent, string name, Vector2 localPos, Vector2 size, Color color,
            int order, bool round = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = round ? Circle : Square;
            sr.color = color;
            sr.sortingOrder = order;
            if (SpriteMat != null) sr.sharedMaterial = SpriteMat;
            return sr;
        }

        /// Thứ tự vẽ theo chiều sâu: vật ở thấp hơn (y nhỏ) vẽ đè lên vật ở cao hơn.
        public static int SortY(float y, int bias = 0) => 1000 - Mathf.RoundToInt(y * 20f) + bias;

        /// Sprite từ ArtLibrary, co giãn giữ tỉ lệ để nằm vừa khung fit. Thiếu hình thì dùng hình khối.
        public static SpriteRenderer Pic(Transform parent, string name, string key, Vector2 localPos, Vector2 fit,
            int order, Color fallback)
        {
            var sp = Art.Sprite(key);
            if (sp == null) return Box(parent, name, localPos, fit, fallback, order);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            if (SpriteMat != null) sr.sharedMaterial = SpriteMat;
            FitTo(sr, fit);
            return sr;
        }

        /// Đồ vật vẽ theo kích thước gốc của asset × ArtScale × mul.
        public static SpriteRenderer Prop(Transform parent, string name, string key, Vector2 localPos, int order,
            float mul, Vector2 fallbackSize, Color fallback)
        {
            var sp = Art.Sprite(key);
            if (sp == null) return Box(parent, name, localPos, fallbackSize, fallback, order);
            var sr = Pic(parent, name, key, localPos, Vector2.one, order, fallback);
            float s = Layout.ArtScale * 100f / sp.pixelsPerUnit * mul;
            sr.transform.localScale = new Vector3(s, s, 1);
            return sr;
        }

        public static void FitTo(SpriteRenderer sr, Vector2 fit)
        {
            if (sr.sprite == null) return;
            var size = sr.sprite.bounds.size;
            float s = Mathf.Min(fit.x / size.x, fit.y / size.y);
            sr.transform.localScale = new Vector3(s, s, 1);
        }

        public static SpriteRenderer Food(Transform parent, string name, DishDef d, Vector2 localPos, float size, int order) =>
            Pic(parent, name, d.sprite, localPos, new Vector2(size, size), order, IngredientDB.Color(d.ingredient));

        /// Lát sàn bằng một sprite lặp lại.
        public static void Tile(Transform parent, string key, Rect area, float tile, int order, Color fallback)
        {
            var sp = Art.Sprite(key);
            if (sp == null)
            {
                Box(parent, "Floor", area.center, area.size, fallback, order);
                return;
            }
            var root = new GameObject("Tiles_" + key).transform;
            root.SetParent(parent, false);
            // Chia đều cho khít vùng (ô có thể giãn nhẹ, không bị cắt).
            int nx = Mathf.Max(1, Mathf.RoundToInt(area.width / tile));
            int ny = Mathf.Max(1, Mathf.RoundToInt(area.height / tile));
            float tw = area.width / nx, th = area.height / ny;
            var size = sp.bounds.size;
            // phủ chồng 1% để không hở đường kẻ giữa các ô
            var scale = new Vector3(tw / size.x * 1.01f, th / size.y * 1.01f, 1);
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                {
                    var sr = Pic(root, "T", key, new Vector2(area.xMin + (ix + 0.5f) * tw, area.yMin + (iy + 0.5f) * th),
                        Vector2.one, order, fallback);
                    sr.transform.localScale = scale;
                }
        }

        /// size = chiều cao chữ xấp xỉ theo đơn vị world.
        public static TextMesh Text(Transform parent, string name, Vector2 localPos, string text, float size,
            Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = TextFontSize;
            tm.characterSize = size * 10f / TextFontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            tm.color = color;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.sortingOrder = order;
            return tm;
        }

        public static BoxCollider2D Collider(GameObject go, Vector2 size, Vector2 offset = default)
        {
            var c = go.AddComponent<BoxCollider2D>();
            c.size = size;
            c.offset = offset;
            return c;
        }
    }

    /// Thanh tiến trình / thời gian trong world (trên nhân vật, máy, quầy):
    /// khung = sprite "Progress Bar - Background" của bộ UI (9-slice, cùng kiểu thanh loading), phần chạy màu nằm trong lòng khung.
    public class Bar
    {
        public const string FrameKey = "Ui/Cartoon RPG UI_Progress Bar - Background";
        const float FrameEdgePx = 16f; // độ dày viền nâu trong hình gốc (cao 100 px)
        readonly GameObject root;
        readonly Transform fill;
        readonly SpriteRenderer fillSr;
        readonly float width, height, inset;

        public Bar(Transform parent, Vector2 localPos, float width, float height, Color fg, int order)
        {
            root = new GameObject("Bar");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            var frame = Art.Sprite(FrameKey);
            if (frame != null && frame.border.sqrMagnitude > 0)
            {
                // thanh có khung: giữ đúng tỉ lệ dọc của hình gốc (viền 16/100 px, góc bo ~11 px)
                // → phần chạy nằm vừa khít lòng khung, không đè lên viền
                height *= 1.6f;
                var go = new GameObject("Frame");
                go.transform.SetParent(root.transform, false);
                float k = height / (frame.rect.height / frame.pixelsPerUnit);
                go.transform.localScale = new Vector3(k, k, 1);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = frame;
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = new Vector2(width / k, height / k);
                sr.sortingOrder = order;
                if (Gfx.SpriteMat != null) sr.sharedMaterial = Gfx.SpriteMat;
                inset = height * FrameEdgePx / frame.rect.height;
            }
            else
            {
                Gfx.Box(root.transform, "Bg", Vector2.zero, new Vector2(width, height), new Color(0, 0, 0, 0.45f), order);
                inset = 0f;
            }
            this.width = width - 2f * inset;
            this.height = height - 2f * inset;
            fillSr = Gfx.Box(root.transform, "Fill", Vector2.zero, new Vector2(this.width, this.height), fg, order + 1);
            fill = fillSr.transform;
            Set(0);
        }

        public void Set(float v)
        {
            v = Mathf.Clamp01(v);
            fillSr.enabled = v > 0.001f;
            fill.localScale = new Vector3(width * v, height, 1);
            fill.localPosition = new Vector3(-width / 2f + width * v / 2f, 0, 0);
        }

        public Color Color { set => fillSr.color = value; }
        public bool Visible { set { if (root.activeSelf != value) root.SetActive(value); } }

        public static Color PatienceColor(float v) =>
            v > 0.5f ? Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.85f, 0.35f), (v - 0.5f) * 2f)
                     : Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(1f, 0.85f, 0.2f), v * 2f);
    }

    public class FloatingText : MonoBehaviour
    {
        const float Life = 1.2f;
        TextMesh tm;
        Color color;
        float t;
        SpriteRenderer extra;
        TextMesh shadowTm;

        /// "+12" kèm đồng xu (Objects_1/item_money) bay lên tại chỗ nhận tiền.
        public static void SpawnMoney(Vector3 pos, double amount)
        {
            const int top = 6000; // trên mọi lớp khác (bàn, thẻ món, nhãn)
            string label = "+" + Fmt.Num(amount);
            pos.y = Mathf.Min(pos.y, MaxY); // đừng bay vào dưới thanh HUD phía trên
            var tm = Gfx.Text(null, "MoneyText", pos + Vector3.up * 0.5f, label, 0.5f, new Color(1f, 0.9f, 0.25f), top + 2);
            tm.anchor = TextAnchor.MiddleLeft;
            tm.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            // bóng đổ tối phía sau để đọc rõ trên mọi nền
            var shadow = Gfx.Text(tm.transform, "Shadow", new Vector2(0.03f, -0.03f), label, 0.5f, new Color(0.25f, 0.12f, 0.02f, 0.9f), top + 1);
            shadow.anchor = TextAnchor.MiddleLeft;
            shadow.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            var coin = Gfx.Pic(tm.transform, "Coin", "Objects_1/item_money", new Vector2(-0.26f, 0), new Vector2(0.42f, 0.42f), top, new Color(1f, 0.85f, 0.2f));
            var ft = tm.gameObject.AddComponent<FloatingText>();
            ft.tm = tm;
            ft.color = tm.color;
            ft.extra = coin;
            ft.shadowTm = shadow;
        }

        const float MaxY = 3.6f;

        /// Chữ bay chung: lớp trên cùng + bóng đổ để không bị nhân vật / đồ vật khác che.
        public static void Spawn(Vector3 pos, string text, Color color, float size = 0.4f)
        {
            pos.y = Mathf.Min(pos.y, MaxY);
            const int top = 6000;
            var main = Gfx.Text(null, "FloatText", pos + Vector3.up * 0.4f, text, size, color, top + 2);
            main.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            var sh = Gfx.Text(main.transform, "Shadow", new Vector2(0.03f, -0.03f), text, size, new Color(0.15f, 0.08f, 0.02f, 0.9f), top + 1);
            sh.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            var f = main.gameObject.AddComponent<FloatingText>();
            f.tm = main;
            f.color = color;
            f.shadowTm = sh;
        }

        void Update()
        {
            t += Time.deltaTime;
            transform.position += Vector3.up * (Time.deltaTime * 0.9f);
            tm.color = new Color(color.r, color.g, color.b, 1f - t / Life);
            if (extra != null) extra.color = new Color(1, 1, 1, 1f - t / Life);
            if (shadowTm != null) shadowTm.color = new Color(0.25f, 0.12f, 0.02f, 0.9f * (1f - t / Life));
            if (t >= Life) Destroy(gameObject);
        }
    }
}
