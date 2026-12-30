using System;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Tạo uGUI bằng code cho prototype.
    public static class UIKit
    {
        public static readonly Color Cream = new Color(1f, 0.96f, 0.88f, 0.97f);
        public static readonly Color Ink = new Color(0.25f, 0.17f, 0.12f);
        public static readonly Color Green = new Color(0.36f, 0.72f, 0.36f);
        public static readonly Color Gray = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color Yellow = new Color(0.98f, 0.76f, 0.2f);
        public static readonly Color Red = new Color(0.9f, 0.3f, 0.25f);
        public static readonly Color Parchment = new Color(1f, 0.93f, 0.78f);
        public static readonly Color Wood = new Color(0.47f, 0.33f, 0.22f, 0.98f);

        // Bộ UI gỗ "Cartoon RPG UI" (cùng concept nhà hàng gỗ của game)
        public const string PanelSprite = "Ui/Cartoon RPG UI_Window - Popup";
        public const string BannerSprite = "Ui/Cartoon RPG UI_Window - Dialogue";
        public const string RowSprite = "Ui/Cartoon RPG UI_Progress Bar - Background";
        public const string BarFillSprite = "Ui/Cartoon RPG UI_Progress Bar - Exp";
        public const string CashIcon = "Ui/Artboard 4";
        // Bộ icon UI_update
        public const string CloseIcon = "Ui/Btn_Close", MenuIcon = "UI_update/Artboard 60", PlayIcon = "UI_update/Artboard 61",
            MapIcon = "UI_update/Artboard 4", NotesIcon = "UI_update/Artboard 12", GlobeIcon = "UI_update/Artboard 7",
            SpeedIcon = "UI_update/Artboard 8", ShopIcon = "UI_update/Artboard 5", AdIcon = "UI_update/Artboard 6",
            OnlineIcon = "UI_update/Artboard 3", GiftIcon = "UI_update/Artboard 9", CoinIcon = "UI_update/Artboard 13",
            CrownIcon = "UI_update/Artboard 15", StarIcon = "UI_update/Artboard 69", TalkIcon = "UI_update/Artboard 71",
            RibbonRed = "UI_update/Artboard 19", RibbonOrange = "UI_update/Artboard 16";
        public const string BadgeIcon = "Ui/Artboard 9";

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name) =>
            Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static Image Image(RectTransform rt, Color color, bool round = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (round) img.sprite = Gfx.Circle;
            return img;
        }

        /// multiline = false: một dòng, tự thu nhỏ khi chữ dài (tiếng Việt/Anh dài ngắn khác nhau).
        /// multiline = true: xuống dòng + tự thu nhỏ cho vừa khung (dùng cho thông báo).
        // ----- Thang cỡ chữ thống nhất (mọi chữ cùng lớp có cùng cỡ) -----
        public const int SizeDisplay = 48, SizeTitle = 36, SizeHeading = 30, SizeBody = 26, SizeSmall = 22;

        /// Đưa cỡ chữ bất kỳ về một bậc của thang: số lớn / tiêu đề bảng / tiêu đề mục / chữ thường / chữ phụ.
        public static int Snap(int size) =>
            size >= 44 ? SizeDisplay : size >= 34 ? SizeTitle : size >= 29 ? SizeHeading : size >= 24 ? SizeBody : SizeSmall;

        public static Text Text(RectTransform rt, int size, TextAnchor anchor, Color color, FontStyle style = FontStyle.Bold,
            bool multiline = false)
        {
            size = Snap(size);
            var t = rt.gameObject.AddComponent<UpperText>(); // chữ thường; tiêu đề lớn / nút dùng font Bungee (dạng in hoa sẵn)
            t.font = Gfx.Font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            var _ = Gfx.Font; // nạp font trước để biết file đã đậm sẵn chưa
            if (size >= 44) { t.font = Gfx.DisplayFont; t.fontStyle = FontStyle.Normal; } // tiêu đề / số lớn: font Bungee (đã đậm sẵn)
            t.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold; // toàn game chữ đậm cho dễ đọc; file đã đậm thì không đậm giả thêm
            if (size <= SizeBody) Small(t); // chữ nhỏ (26 / 22): font Oswald
            t.raycastTarget = false;
            if (multiline)
            {
                Body(t); // chữ nhiều dòng = chữ dài → font Nunito
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(10, size * 9 / 10); // gần như giữ nguyên cỡ: các đoạn cùng lớp đều nhau
                t.resizeTextMaxSize = size;
            }
            else
            {
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                var fit = rt.gameObject.AddComponent<AutoFitText>();
                fit.maxSize = size;
                fit.minSize = size; // không co chữ: dài thì xuống dòng, chữ cùng lớp luôn cùng cỡ
            }
            return t;
        }

        /// Đổi chữ sang font chữ dài (Nunito Bold — file đã đậm sẵn nên không in đậm giả thêm).
        public static Text Body(Text t)
        {
            if (t.fontSize <= SizeBody && Gfx.HasSmallFont) return Small(t); // chữ nhỏ giữ font Oswald
            t.font = Gfx.BodyFont; // cùng font với cả game
            return t;
        }

        /// Chữ nhỏ: font Oswald SemiBold (file đã đậm sẵn → không in đậm giả).
        public static Text Small(Text t)
        {
            if (!Gfx.HasSmallFont) return t;
            t.font = Gfx.SmallFont;
            t.fontStyle = FontStyle.Normal;
            return t;
        }

        public static Button Button(RectTransform rt, Color color, Action onClick, out Text label, int fontSize = 32)
        {
            fontSize = fontSize >= 44 ? SizeDisplay : fontSize >= 34 ? SizeTitle : SizeHeading; // chữ nút: 3 cỡ (nút lớn / vừa / thường)
            var img = Image(rt, color);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = cb;
            b.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); onClick(); });
            label = Text(Rect(rt, "Label", Vector2.zero, Vector2.one, new Vector2(24, 13), new Vector2(-24, -9)), // lề rộng: chữ không sát viền / gờ nổi của nút
                fontSize, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            label.font = Gfx.DisplayFont; // chữ trên nút: font Bungee (đã đậm sẵn)
            label.fontStyle = FontStyle.Normal;
            label.lineSpacing = 0.85f;
            // chữ trên nút luôn nằm 1 hàng trong lòng nút: dài thì co nhỏ lại (tới 60%), không xuống dòng tràn ra ngoài
            var bfit = label.GetComponent<AutoFitText>();
            if (bfit != null) { bfit.minSize = Mathf.RoundToInt(fontSize * 0.6f); bfit.oneLine = true; }
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.45f);
            outline.effectDistance = new Vector2(2, -2);
            return b;
        }

        /// Nút dùng sprite UI có sẵn (Ui/Btn_Green, Btn_Gray...). Thiếu hình thì dùng màu fallback.
        public static Button Button(RectTransform rt, string spriteKey, Color fallback, Action onClick, out Text label, int fontSize = 32)
        {
            var b = Button(rt, fallback, onClick, out label, fontSize);
            SetSprite((Image)b.targetGraphic, spriteKey, fallback, ThinButton);
            return b;
        }

        // Hệ số làm mỏng viền khung 9-slice (càng lớn viền càng mảnh)
        public const float ThinPanel = 2.2f, ThinRow = 2.8f, ThinButton = 1.7f, ThinBanner = 2.2f;

        /// thin: hệ số làm mỏng viền 9-slice; null = giữ nguyên.
        public static void SetSprite(Image img, string key, Color fallback, float? thin = null)
        {
            if (key == RowSprite)
            {
                // thẻ / ô / hàng: khung bo tròn viền nâu (tạo sẵn), tô màu theo fallback — thay khung vuông của bộ UI cũ
                img.sprite = RoundCard;
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = CardRadiusPx / CardRadius;
                img.color = fallback;
                return;
            }
            if (thin.HasValue) img.pixelsPerUnitMultiplier = thin.Value;
            var sp = Art.Sprite(key);
            if (sp == null)
            {
                img.sprite = null;
                img.color = fallback;
                return;
            }
            if (img.sprite == sp) return;
            img.sprite = sp;
            img.color = Color.white;
            img.type = sp.border.sqrMagnitude > 0 ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        }

        // ----- khung bo tròn tạo sẵn -----
        const int CardTex = 64, CardRadiusPx = 24, CardBorderPx = 5;
        const float CardRadius = 16f; // bán kính bo (đơn vị UI)
        static Sprite roundCard;

        /// Ô bo tròn: lõi trắng (tô màu bằng Image.color), viền nâu đậm mảnh; 9-slice nên co giãn mọi kích thước.
        public static Sprite RoundCard
        {
            get
            {
                if (roundCard != null) return roundCard;
                var tex = new Texture2D(CardTex, CardTex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[CardTex * CardTex];
                var border = new Color(0.42f, 0.26f, 0.14f);
                for (int y = 0; y < CardTex; y++)
                    for (int x = 0; x < CardTex; x++)
                    {
                        // khoảng cách có dấu tới mép hình chữ nhật bo góc (âm = bên trong)
                        float cx = Mathf.Max(CardRadiusPx - (x + 0.5f), (x + 0.5f) - (CardTex - CardRadiusPx), 0f);
                        float cy = Mathf.Max(CardRadiusPx - (y + 0.5f), (y + 0.5f) - (CardTex - CardRadiusPx), 0f);
                        float d = Mathf.Sqrt(cx * cx + cy * cy) - CardRadiusPx;
                        float a = Mathf.Clamp01(0.5f - d);
                        float edge = Mathf.Clamp01(d + CardBorderPx + 0.5f); // 1 = trong dải viền
                        var c = Color.Lerp(Color.white, border, edge);
                        px[y * CardTex + x] = new Color(c.r, c.g, c.b, a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                roundCard = Sprite.Create(tex, new Rect(0, 0, CardTex, CardTex), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                    new Vector4(CardRadiusPx, CardRadiusPx, CardRadiusPx, CardRadiusPx));
                return roundCard;
            }
        }

        /// Biến Image thành khối bo tròn (bán kính theo đơn vị UI; = nửa chiều cao → hình viên thuốc).
        public static Image Round(Image img, Color color, float radius)
        {
            img.sprite = RoundFill;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = CardRadiusPx / Mathf.Max(1f, radius);
            img.color = color;
            return img;
        }

        static Sprite roundFill;
        /// Khối bo tròn trơn (không viền) — tô màu bằng Image.color; ghép 2 lớp để có viền màu tuỳ ý.
        public static Sprite RoundFill
        {
            get
            {
                if (roundFill != null) return roundFill;
                var tex = new Texture2D(CardTex, CardTex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[CardTex * CardTex];
                for (int y = 0; y < CardTex; y++)
                    for (int x = 0; x < CardTex; x++)
                    {
                        float cx = Mathf.Max(CardRadiusPx - (x + 0.5f), (x + 0.5f) - (CardTex - CardRadiusPx), 0f);
                        float cy = Mathf.Max(CardRadiusPx - (y + 0.5f), (y + 0.5f) - (CardTex - CardRadiusPx), 0f);
                        float d = Mathf.Sqrt(cx * cx + cy * cy) - CardRadiusPx;
                        px[y * CardTex + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                roundFill = Sprite.Create(tex, new Rect(0, 0, CardTex, CardTex), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                    new Vector4(CardRadiusPx, CardRadiusPx, CardRadiusPx, CardRadiusPx));
                return roundFill;
            }
        }

        // ----- icon vẽ sẵn (bộ icon của game thiếu): người, khoá, nốt nhạc, loa, gạch chéo -----
        static readonly System.Collections.Generic.Dictionary<string, Sprite> glyphs = new System.Collections.Generic.Dictionary<string, Sprite>();

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// Độ phủ (0..1) của hình tại điểm p (toạ độ 0..1, gốc dưới trái). Trả về khoảng cách có dấu (âm = bên trong).
        static float GlyphDist(string kind, Vector2 p)
        {
            switch (kind)
            {
                case "user":
                {
                    float head = Vector2.Distance(p, new Vector2(0.5f, 0.68f)) - 0.19f;
                    var q = (p - new Vector2(0.5f, 0.1f)); q.x /= 0.36f; q.y /= 0.34f;
                    float body = (q.magnitude - 1f) * 0.34f;
                    if (p.y < 0.1f) body = Mathf.Max(body, 0.1f - p.y);
                    return Mathf.Min(head, body);
                }
                case "lock":
                {
                    var c = new Vector2(0.5f, 0.32f); var hb = new Vector2(0.3f, 0.24f);
                    var dq = new Vector2(Mathf.Abs(p.x - c.x) - hb.x + 0.06f, Mathf.Abs(p.y - c.y) - hb.y + 0.06f);
                    float box = new Vector2(Mathf.Max(dq.x, 0), Mathf.Max(dq.y, 0)).magnitude + Mathf.Min(Mathf.Max(dq.x, dq.y), 0) - 0.06f;
                    float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(0.5f, 0.6f)) - 0.17f) - 0.055f;
                    if (p.y < 0.56f) ring = Mathf.Max(ring, 0.56f - p.y);
                    float keyhole = Vector2.Distance(p, new Vector2(0.5f, 0.35f)) - 0.06f;
                    return Mathf.Max(Mathf.Min(box, ring), -keyhole);
                }
                case "music":
                {
                    var h1 = p - new Vector2(0.3f, 0.24f); h1.y *= 1.35f;
                    var h2 = p - new Vector2(0.72f, 0.32f); h2.y *= 1.35f;
                    float heads = Mathf.Min(h1.magnitude - 0.14f, h2.magnitude - 0.14f);
                    float stems = Mathf.Min(Seg(p, new Vector2(0.42f, 0.26f), new Vector2(0.42f, 0.82f)), Seg(p, new Vector2(0.84f, 0.34f), new Vector2(0.84f, 0.9f))) - 0.045f;
                    float beam = Seg(p, new Vector2(0.42f, 0.8f), new Vector2(0.84f, 0.88f)) - 0.075f;
                    return Mathf.Min(heads, Mathf.Min(stems, beam));
                }
                case "speaker":
                {
                    float box = Mathf.Max(Mathf.Abs(p.x - 0.22f) - 0.1f, Mathf.Abs(p.y - 0.5f) - 0.14f);
                    // phễu: tam giác (0.3,0.36)-(0.56,0.14)-(0.56,0.86)-(0.3,0.64)
                    float k = Mathf.InverseLerp(0.3f, 0.56f, p.x);
                    float half = Mathf.Lerp(0.14f, 0.36f, k);
                    float cone = Mathf.Max(Mathf.Max(0.3f - p.x, p.x - 0.56f), Mathf.Abs(p.y - 0.5f) - half);
                    var w = p - new Vector2(0.58f, 0.5f);
                    float ang = Mathf.Abs(Mathf.Atan2(w.y, w.x));
                    float waves = Mathf.Min(Mathf.Abs(w.magnitude - 0.16f), Mathf.Abs(w.magnitude - 0.3f)) - 0.04f;
                    if (ang > 0.9f || w.x < 0) waves = 1f;
                    return Mathf.Min(Mathf.Min(box, cone), waves);
                }
                case "slash": return Seg(p, new Vector2(0.14f, 0.86f), new Vector2(0.86f, 0.14f)) - 0.07f;
                case "play":
                {
                    // tam giác bo góc nhẹ, trọng tâm hơi lệch phải cho cân mắt
                    var a = new Vector2(0.3f, 0.18f); var b = new Vector2(0.3f, 0.82f); var c = new Vector2(0.84f, 0.5f);
                    float e1 = (p.x - a.x) * -1f;                                  // cạnh trái
                    float e2 = Vector2.Dot(p - b, new Vector2(0.32f, 0.54f).normalized);   // cạnh trên (pháp tuyến ra ngoài)
                    float e3 = Vector2.Dot(p - a, new Vector2(0.32f, -0.54f).normalized);  // cạnh dưới
                    return Mathf.Max(e1, Mathf.Max(e2, e3));
                }
                case "mail":
                {
                    var dq = new Vector2(Mathf.Abs(p.x - 0.5f) - 0.36f, Mathf.Abs(p.y - 0.5f) - 0.26f);
                    float box = Mathf.Abs(new Vector2(Mathf.Max(dq.x, 0), Mathf.Max(dq.y, 0)).magnitude + Mathf.Min(Mathf.Max(dq.x, dq.y), 0)) - 0.05f;
                    float v = Mathf.Min(Seg(p, new Vector2(0.16f, 0.74f), new Vector2(0.5f, 0.46f)), Seg(p, new Vector2(0.5f, 0.46f), new Vector2(0.84f, 0.74f))) - 0.05f;
                    return Mathf.Min(box, v);
                }
                default: return 1f;
            }
        }

        /// Icon vẽ sẵn màu trắng (tô màu bằng Image.color): "user", "lock", "music", "speaker", "slash", "mail".
        public static Sprite Glyph(string kind)
        {
            if (glyphs.TryGetValue(kind, out var s)) return s;
            const int N = 96;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = GlyphDist(kind, new Vector2((x + 0.5f) / N, (y + 0.5f) / N)) * N;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            glyphs[kind] = s;
            return s;
        }

        /// Icon hoạt hình có màu + viền nâu đậm (cùng kiểu bộ icon UI của game): "music", "speaker", "slash",
        /// và bản tắt "music_off" (nốt xám + gạch đỏ), "speaker_off" (loa + dấu × đỏ).
        public static Sprite CartoonIcon(string kind)
        {
            string key = "c_" + kind;
            if (glyphs.TryGetValue(key, out var s)) return s;
            const int N = 128;
            const float Outline = 0.05f;
            var ink = new Color(0.23f, 0.14f, 0.08f);
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // thu nhỏ hình vào giữa để chừa chỗ viền
                    var p = (new Vector2((x + 0.5f) / N, (y + 0.5f) / N) - new Vector2(0.5f, 0.5f)) / 0.84f + new Vector2(0.5f, 0.5f);
                    float dA, dB; Color cA, cB; Color hi = Color.clear; float dHi = 1f;
                    bool off = kind.EndsWith("_off");
                    string baseKind = off ? kind.Substring(0, kind.Length - 4) : kind;
                    if (baseKind == "music")
                    {
                        var h1 = p - new Vector2(0.3f, 0.24f); h1.y *= 1.35f;
                        var h2 = p - new Vector2(0.72f, 0.32f); h2.y *= 1.35f;
                        dA = Mathf.Min(h1.magnitude - 0.14f, h2.magnitude - 0.14f);                      // đầu nốt
                        dB = Mathf.Min(Mathf.Min(Seg(p, new Vector2(0.42f, 0.26f), new Vector2(0.42f, 0.82f)), Seg(p, new Vector2(0.84f, 0.34f), new Vector2(0.84f, 0.9f))) - 0.05f,
                            Seg(p, new Vector2(0.42f, 0.8f), new Vector2(0.84f, 0.88f)) - 0.08f);           // thân + gạch nối
                        cA = new Color(1f, 0.56f, 0.16f); cB = new Color(1f, 0.79f, 0.24f);
                        dHi = Mathf.Min(Vector2.Distance(p, new Vector2(0.26f, 0.28f)), Vector2.Distance(p, new Vector2(0.68f, 0.36f))) - 0.035f;
                        hi = new Color(1f, 1f, 1f, 0.85f);
                    }
                    else if (baseKind == "speaker")
                    {
                        float box = Mathf.Max(Mathf.Abs(p.x - 0.22f) - 0.1f, Mathf.Abs(p.y - 0.5f) - 0.14f);
                        float k = Mathf.InverseLerp(0.3f, 0.56f, p.x);
                        float cone = Mathf.Max(Mathf.Max(0.3f - p.x, p.x - 0.56f), Mathf.Abs(p.y - 0.5f) - Mathf.Lerp(0.14f, 0.36f, k));
                        dA = Mathf.Min(box, cone);
                        var w = p - new Vector2(0.56f, 0.5f);
                        float ang = Mathf.Abs(Mathf.Atan2(w.y, w.x));
                        dB = Mathf.Min(Mathf.Abs(w.magnitude - 0.17f), Mathf.Abs(w.magnitude - 0.31f)) - 0.045f;
                        if (ang > 0.85f || w.x < 0) dB = 1f;
                        cA = new Color(0.35f, 0.66f, 0.9f); cB = Color.white;
                        if (off)
                        {
                            // tắt: bỏ sóng âm, thay bằng dấu × đỏ bên phải loa
                            dB = Mathf.Min(Seg(p, new Vector2(0.66f, 0.36f), new Vector2(0.9f, 0.64f)), Seg(p, new Vector2(0.66f, 0.64f), new Vector2(0.9f, 0.36f))) - 0.06f;
                            cB = new Color(1f, 0.35f, 0.29f);
                        }
                        dHi = Seg(p, new Vector2(0.16f, 0.58f), new Vector2(0.26f, 0.58f)) - 0.025f;
                        hi = new Color(1f, 1f, 1f, 0.8f);
                    }
                    else // slash
                    {
                        dA = Seg(p, new Vector2(0.14f, 0.86f), new Vector2(0.86f, 0.14f)) - 0.07f; dB = 1f;
                        cA = new Color(1f, 0.35f, 0.29f); cB = cA;
                    }
                    if (off && baseKind == "music")
                    {
                        // tắt: nốt nhạc xám + gạch chéo đỏ đè lên
                        cA = new Color(0.62f, 0.58f, 0.55f); cB = new Color(0.72f, 0.68f, 0.64f); hi = Color.clear;
                        float sl = Seg(p, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f)) - 0.07f;
                        if (sl < Mathf.Min(dA, dB)) { dA = sl; cA = new Color(1f, 0.35f, 0.29f); }
                        else dA = Mathf.Min(dA, sl);
                    }
                    float u = Mathf.Min(dA, dB);
                    float aOut = Mathf.Clamp01(0.5f - (u - Outline) * N);            // cả hình + viền
                    float aIn = Mathf.Clamp01(0.5f - u * N);                          // phần màu bên trong
                    var fill = dA <= dB ? cA : cB;
                    var c = Color.Lerp(ink, fill, aIn);
                    if (hi.a > 0) c = Color.Lerp(c, new Color(hi.r, hi.g, hi.b, 1f), Mathf.Clamp01(0.5f - dHi * N) * hi.a * aIn);
                    px[y * N + x] = new Color(c.r, c.g, c.b, aOut);
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            glyphs[key] = s;
            return s;
        }

        /// Màu nền tối mờ phía sau bảng / popup: làm tối phần còn lại để mắt tập trung vào bảng.
        public static readonly Color DimColor = new Color(0.06f, 0.04f, 0.03f, 0.62f);

        /// Nền tối phía sau một bảng (không có lớp phủ riêng): tự hiện / ẩn theo bảng, nằm ngay dưới bảng; chạm vùng tối → onTap.
        public static void Backdrop(RectTransform panel, Action onTap)
        {
            if (panel.GetComponent<BackdropLink>() != null) return; // đã có nền tối
            var dim = Fill(panel.parent, panel.name + "Dim");
            Bleed(dim);
            var img = Image(dim, DimColor);
            var b = dim.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            if (onTap != null) b.onClick.AddListener(() => onTap());
            dim.gameObject.SetActive(panel.gameObject.activeSelf);
            panel.gameObject.AddComponent<BackdropLink>().dim = dim;
        }

        /// Giãn khung ra ngoài vùng an toàn (tai thỏ, thanh home, thanh trên) để lớp tối phủ kín cả màn hình.
        static void Bleed(RectTransform rt)
        {
            rt.offsetMin = new Vector2(-4000, -4000);
            rt.offsetMax = new Vector2(4000, 4000);
        }

        /// Lớp tối cho bảng có khung phủ toàn màn hình (root): root chỉ chặn bấm, lớp tối là con đầu tiên phủ tràn cả màn hình.
        public static Image DimFill(RectTransform root)
        {
            var hit = Image(root, new Color(0, 0, 0, 0));
            var dim = Rect(root, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Bleed(dim);
            dim.SetAsFirstSibling();
            Image(dim, DimColor);
            return hit;
        }

        /// Cờ ngôn ngữ đang dùng (Việt Nam / Anh).
        public static Sprite CurrentFlag => Art.Sprite(Loc.Current == Lang.VI ? "Logo/vietnam" : "Logo/united-kingdom");

        /// Nút tròn viền nâu đậm (cùng kiểu hình nút nhạc / âm thanh) có cờ tròn phủ kín bên trong. Trả về Image của cờ.
        public static Image FlagCircle(RectTransform rt)
        {
            var ring = Image(rt, new Color(0.42f, 0.23f, 0.18f), true);
            ring.raycastTarget = false;
            var img = Icon(Rect(rt, "Flag", Vector2.zero, Vector2.one, new Vector2(7, 7), new Vector2(-7, -7)), CurrentFlag);
            img.preserveAspect = true;
            return img;
        }

        public static Image Icon(RectTransform rt, Sprite sprite)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            return img;
        }
    }
}

namespace PanPastry
{
    /// Bật / tắt nền tối cùng lúc với bảng, luôn đặt nền ngay dưới bảng.
    public class BackdropLink : MonoBehaviour
    {
        public RectTransform dim;

        void OnEnable()
        {
            if (dim == null) return;
            dim.gameObject.SetActive(true);
            LateUpdate();
        }

        void LateUpdate()
        {
            // bảng có thể được đưa lên trên cùng sau khi mở: giữ nền tối nằm NGAY DƯỚI bảng (không đảo qua lại → không chớp)
            if (dim == null) return;
            int p = transform.GetSiblingIndex(), d = dim.GetSiblingIndex();
            if (d > p) dim.SetSiblingIndex(p);            // nền đang ở trên bảng: chèn xuống trước bảng
            else if (d < p - 1) dim.SetSiblingIndex(p - 1); // có thứ khác chen giữa: đẩy nền lên sát bảng
        }

        void OnDisable() { if (dim != null) dim.gameObject.SetActive(false); }
    }

    /// Chữ UI có thể bật hiện in hoa (Upper = true) mà không sửa nội dung gốc; mặc định giữ nguyên chữ thường.
    public class UpperText : Text
    {
        public bool Upper;

        public override string text
        {
            get => base.text;
            set => base.text = Upper ? Caps.Up(value) : value;
        }
    }

    /// Đổi chữ sang in hoa (đúng cả chữ tiếng Việt có dấu), bỏ qua phần nằm trong thẻ &lt;...&gt;.
    public static class Caps
    {
        public static string Up(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.IndexOf('<') < 0) return s.ToUpperInvariant();
            var sb = new System.Text.StringBuilder(s.Length);
            bool tag = false;
            foreach (char c in s)
            {
                if (c == '<') tag = true;
                sb.Append(tag ? c : char.ToUpperInvariant(c));
                if (c == '>') tag = false;
            }
            return sb.ToString();
        }
    }

    /// Chữ trong thế giới (TextMesh) luôn in hoa: chữ đổi thì đổi sang in hoa ở cuối khung hình.
    public class UpperTextMesh : MonoBehaviour
    {
        TextMesh tm;
        string last;

        void Awake() => tm = GetComponent<TextMesh>();

        void LateUpdate()
        {
            if (tm == null || tm.text == last) return;
            tm.text = Caps.Up(tm.text);
            last = tm.text;
        }
    }

    /// Thu nhỏ cỡ chữ (một dòng) cho tới khi vừa khung chữ nhật của nó. Chỉ tính lại khi chữ hoặc khung đổi.
    [RequireComponent(typeof(Text))]
    public class AutoFitText : MonoBehaviour
    {
        public int maxSize = 32, minSize = 12;
        public bool oneLine; // nút: không bao giờ xuống dòng, chỉ co chữ
        Text t;
        RectTransform rt;
        string last;
        Vector2 lastSize;

        void Awake()
        {
            t = GetComponent<Text>();
            rt = (RectTransform)transform;
        }

        /// Có chữ mang dấu chồng (mũ / trăng / móc + dấu thanh) — cao hơn chữ thường.
        static bool HasStackedMark(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if (c > 127 && "ẤẦẨẪẬẮẰẲẴẶẾỀỂỄỆỐỒỔỖỘỚỜỞỠỢỨỪỬỮỰấầẩẫậắằẳẵặếềểễệốồổỗộớờởỡợứừửữựÁÀẢÃẠÉÈẺẼẸÍÌỈĨỊÓÒỎÕỌÚÙỦŨỤÝỲỶỸỴ".IndexOf(c) >= 0) return true;
            return false;
        }

        void LateUpdate()
        {
            var size = rt.rect.size;
            if (t.text == last && size == lastSize) return;
            last = t.text;
            lastSize = size;
            if (size.x <= 0 || size.y <= 0) return;
            int s = maxSize;
            t.fontSize = s;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (oneLine)
            {
                // chữ trên nút: luôn nằm gọn trong lòng nút — chừa chỗ cho dấu tiếng Việt chồng trên chữ hoa (Ấ, Ổ, Ữ…)
                float room = size.y * (HasStackedMark(t.text) ? 0.78f : 0.9f);
                while (s > 10 && (t.preferredWidth > size.x * 0.92f || t.preferredHeight > room)) t.fontSize = --s;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                return;
            }
            float maxW = size.x * 0.96f; // chừa chút lề hai bên, chữ không chạm khung
            while (s > minSize && (t.preferredWidth > maxW || t.preferredHeight > size.y * 1.15f))
                t.fontSize = --s;
            if (t.preferredWidth > maxW)
            {
                // vẫn quá dài ở cỡ tối thiểu: xuống dòng (giữ cỡ chữ), chỉ khi còn tràn chiều cao mới co thêm chút nữa
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                int floor = Mathf.Max(10, maxSize / 2);
                while (s > floor && t.preferredHeight > size.y * 1.15f) t.fontSize = --s;
            }
        }
    }
}
