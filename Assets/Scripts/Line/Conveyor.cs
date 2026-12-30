using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Má»™t lÃ n bÄƒng chuyá»n: Ä‘Æ°á»ng gáº¥p khÃºc, vá»‹ trÃ­ thÃ¹ng tÃ­nh theo quÃ£ng Ä‘Æ°á»ng s dá»c lÃ n.
    public class Lane
    {
        public readonly Vector2[] pts;
        readonly float[] cum;
        public float Length => cum[cum.Length - 1];

        public Lane(Vector2[] points)
        {
            pts = points;
            cum = new float[points.Length];
            for (int i = 1; i < points.Length; i++) cum[i] = cum[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        public Vector2 PosAt(float s)
        {
            s = Mathf.Clamp(s, 0, Length);
            // Gáº§n Ä‘iá»ƒm gáº¥p (trong bÃ¡n kÃ­nh bo): Ä‘i theo cung trÃ²n cho khá»›p hÃ¬nh bÄƒng
            for (int i = 1; i < pts.Length - 1; i++)
            {
                float r = Mathf.Min(Conveyor.CornerR, (cum[i] - cum[i - 1]) * 0.5f, (cum[i + 1] - cum[i]) * 0.5f);
                if (r <= 0.001f || Mathf.Abs(s - cum[i]) > r) continue;
                Vector2 d1 = (pts[i] - pts[i - 1]).normalized, d2 = (pts[i + 1] - pts[i]).normalized;
                float t = (s - (cum[i] - r)) / (2f * r);
                Vector2 c = pts[i] - d1 * r + d2 * r, from = pts[i] - d1 * r - c, to = pts[i] + d2 * r - c;
                float a0 = Mathf.Atan2(from.y, from.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float ang = a0 + delta * t;
                return c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            }
            for (int i = 1; i < pts.Length; i++)
                if (s <= cum[i]) return Vector2.Lerp(pts[i - 1], pts[i], (s - cum[i - 1]) / Mathf.Max(1e-4f, cum[i] - cum[i - 1]));
            return pts[pts.Length - 1];
        }

        /// s á»©ng vá»›i toáº¡ Ä‘á»™ x trÃªn Ä‘oáº¡n ngang thá»© seg (Ä‘oáº¡n tá»« pts[seg] tá»›i pts[seg+1]).
        public float SAtX(int seg, float x) =>
            cum[seg] + Mathf.Clamp(Mathf.Abs(x - pts[seg].x), 0, cum[seg + 1] - cum[seg]);

        public bool OnLastSegment(float s) => s >= cum[cum.Length - 2];
        public float SAtPoint(int i) => cum[i];
    }

    /// Äáº¿m sá»‘ sá»± kiá»‡n trong 60 giÃ¢y gáº§n nháº¥t (lÆ°u lÆ°á»£ng / phÃºt).
    public class RateMeter
    {
        readonly Queue<float> times = new Queue<float>();
        public void Add(int n = 1) { for (int i = 0; i < n; i++) times.Enqueue(Time.time); }
        public int PerMin
        {
            get
            {
                while (times.Count > 0 && Time.time - times.Peek() > 60f) times.Dequeue();
                return times.Count;
            }
        }
    }

    /// VÃ²ng xoay chia hÆ°á»›ng: hÃ¬nh vÃ²ng xoay (Ui/Roundabout náº¿u cÃ³, khÃ´ng thÃ¬ váº½ Ä‘Ä©a) + mÅ©i tÃªn chá»‰ hÆ°á»›ng vá»«a Ä‘áº©y.
    /// Cháº¡m Ä‘á»ƒ má»Ÿ báº£ng chá»n hÆ°á»›ng cho tá»«ng loáº¡i hÃ ng cá»§a vÃ²ng xoay nÃ y.
    public class Roundabout : MonoBehaviour, IClickable
    {
        public const string SpriteKey = "Ui/Roundabout", ArrowKey = "Ui/63";
        public const float Size = 1.2f;
        public int junction;
        Transform arrow;
        SpriteRenderer glow;
        Vector3 glowScale;

        void Start() { if (glow != null) glowScale = glow.transform.localScale; }

        static Sprite glowSprite;
        public static Sprite Glow => Art.Sprite(SpriteKey) ?? GlowSprite();

        /// VÃ²ng xoay sÃ¡ng mÃ u vÃ ng: quáº§ng sÃ¡ng má», 2 vÃ²ng trÃ²n, Ä‘Ä©a giá»¯a, vÃ i Ä‘á»‘m sÃ¡ng.
        static Sprite GlowSprite()
        {
            if (glowSprite != null) return glowSprite;
            const int N = 192;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            var rng = new System.Random(7);
            var dots = new Vector3[10];
            for (int d = 0; d < dots.Length; d++)
            {
                double a = rng.NextDouble() * Math.PI * 2, rr = 0.78 + rng.NextDouble() * 0.16;
                dots[d] = new Vector3((float)(Math.Cos(a) * rr), (float)(Math.Sin(a) * rr), 0.02f + (float)rng.NextDouble() * 0.025f);
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1f - r) * 0.55f;                                      // quáº§ng sÃ¡ng
                    a = Mathf.Max(a, Band(r, 0.66f, 0.045f));                                       // vÃ²ng ngoÃ i
                    a = Mathf.Max(a, Band(r, 0.50f, 0.05f));                                        // vÃ²ng trong
                    a = Mathf.Max(a, 1f - Mathf.Clamp01((r - 0.36f) / 0.02f));                      // Ä‘Ä©a giá»¯a
                    foreach (var d in dots)
                        a = Mathf.Max(a, 1f - Mathf.Clamp01((Mathf.Sqrt((u - d.x) * (u - d.x) + (v - d.y) * (v - d.y)) - d.z) / 0.02f));
                    float bright = r < 0.4f ? 1f : 0.92f;
                    px[y * N + x] = new Color(1f * bright, 0.86f * bright, 0.25f, Mathf.Clamp01(a) * (r > 0.98f ? 0f : 1f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return glowSprite;
        }

        static float Band(float r, float center, float half) => 1f - Mathf.Clamp01((Mathf.Abs(r - center) - half) / 0.015f);

        public static Roundabout Setup(GameObject go, Vector2 pos, int junction)
        {
            var r = go.AddComponent<Roundabout>();
            r.junction = junction;
            go.transform.position = pos;
            Gfx.Collider(go, new Vector2(Size, Size));
            int order = Gfx.SortY(pos.y, 30);
            var sr = new GameObject("Glow").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(go.transform, false);
            sr.sprite = Art.Sprite(SpriteKey) ?? GlowSprite();
            sr.sortingOrder = order;
            float s = Size * 1.5f / sr.sprite.bounds.size.x;
            sr.transform.localScale = new Vector3(s, s, 1);
            r.glow = sr;
            r.arrow = Gfx.Pic(go.transform, "Arrow", ArrowKey, Vector2.zero, new Vector2(0.42f, 0.42f), order + 4, Color.white).transform;
            r.arrow.GetComponent<SpriteRenderer>().color = new Color(0.45f, 0.26f, 0.06f);
            r.SetArrow(Conveyor.RouteAngle(junction, Conveyor.FirstRoute(junction)));
            return r;
        }

        public void SetArrow(float angle)
        {
            if (arrow != null) arrow.localRotation = Quaternion.Euler(0, 0, angle);
        }

        public void OnClick() => Hud.I.OpenRoute(junction);

        void Update()
        {
            // nhá»‹p sÃ¡ng nháº¹ cho biáº¿t Ä‘Ã¢y lÃ  chá»— cháº¡m Ä‘Æ°á»£c
            if (glow != null) glow.transform.localScale = glowScale * (1f + Mathf.Sin(Time.time * 3f) * 0.04f);
        }
    }

    /// HÆ°á»›ng cá»§a má»™t loáº¡i hÃ ng á»Ÿ ngÃ£ ráº½.
    public enum Route { Kitchen, Store, Loop, Next }

    /// Di chuyá»ƒn má»™t transform tá»›i Ä‘Ã­ch (cÃ³ vÃ²ng cung, thu nhá» dáº§n) rá»“i gá»i done vÃ  huá»· object.
    public class Tween : MonoBehaviour
    {
        Vector3 from, to, scale0;
        float t, dur, arc, endScale;
        Action done;

        public static void Go(Transform tr, Vector2 target, float duration, float arc, float endScale, Action done = null)
        {
            var tw = tr.gameObject.AddComponent<Tween>();
            tw.from = tr.position;
            tw.to = target;
            tw.dur = duration;
            tw.arc = arc;
            tw.endScale = endScale;
            tw.scale0 = tr.localScale;
            tw.done = done;
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur), e = k * k * (3f - 2f * k);
            transform.position = Vector3.Lerp(from, to, e) + Vector3.up * (arc * 4f * k * (1f - k));
            transform.localScale = scale0 * Mathf.Lerp(1f, endScale, e);
            if (k < 1f) return;
            done?.Invoke();
            Destroy(gameObject);
        }
    }

    /// SÆ¡ Ä‘á»“ cháº¿ biáº¿n: bÄƒng uá»‘n lÆ°á»£n 3 táº§ng â†’ ngÃ£ ráº½ â†’ lÃ n báº¿p (lÃªn tÆ°á»ng sau báº¿p) hoáº·c lÃ n kho.
    /// MÃ¡y gáº¯p hÃ ng á»Ÿ táº§ng trÃªn, tháº£ hÃ ng ra táº§ng dÆ°á»›i; quáº§y báº¿p gáº¯p Ä‘Ãºng loáº¡i; kho nháº­n hÃ ng dÆ°
    /// vÃ  Ä‘áº©y hÃ ng lÃªn báº¿p khi báº¿p thiáº¿u.
    public class Conveyor : MonoBehaviour
    {
        public static Conveyor I { get; private set; }

        public const int Row1Seg = 0, Row2Seg = 2, Row3Seg = 4;
        const float Width = 0.6f, Gap = 0.62f, BoxSize = 0.56f, RollerGap = 0.55f;
        const int Order = -500;

        public class Box
        {
            public Transform t;
            public Ingredient ing;
            public int units;
            public Lane lane;
            public float s;
            public int loops;           // sá»‘ láº§n Ä‘Ã£ quay láº¡i bÄƒng (chá»‘ng cháº¡y vÃ²ng mÃ£i)
            public int target = -1;     // thÃ¹ng thÃ´ gá»­i riÃªng cho mÃ¡y nÃ y (-1: mÃ¡y nÃ o cÅ©ng láº¥y Ä‘Æ°á»£c)
            public float targetS;       // vá»‹ trÃ­ phá»…u cá»§a mÃ¡y Ä‘Ã³ trÃªn bÄƒng; thÃ¹ng trÃ´i quÃ¡ thÃ¬ háº¿t "Ä‘áº·t chá»—"
            public bool passedKitchen;  // Ä‘Ã£ qua vÃ²ng xoay trá»¥c báº¿p (vÃ o báº¿p)
            public bool fromStore;      // hÃ ng kho Ä‘áº©y lÃªn báº¿p: luÃ´n vÃ o báº¿p
            public Vector2 from;        // vá»«a Ä‘Æ°á»£c mÃ¡y xáº£ ra: trÆ°á»£t tá»« mÃ¡y xuá»‘ng bÄƒng
            public float appear, appearDur;
        }

        class Roller
        {
            public Transform t;
            public Vector2 a, dir;
            public float len, d;
        }

        public Lane Main { get; private set; }
        public Lane Kitchen { get; private set; }
        public Lane Store { get; private set; }
        public Lane KitchenLink { get; private set; }
        public Lane TopLoop { get; private set; }
        public const int JunctionTop = 0, JunctionSplit = 1, JunctionKitchen = 2;
        readonly Roundabout[] junctions = new Roundabout[3];
        float KitchenS => Kitchen.SAtPoint(2);
        const int MaxLoops = 3;
        public bool StoreBlocked { get; private set; }
        public bool ReturnWaiting { get; private set; }
        public readonly RateMeter RawIn = new RateMeter(), ToKitchen = new RateMeter(), ToStore = new RateMeter(), Looped = new RateMeter();

        /// Sá»‘ thÃ¹ng thÃ´ Ä‘ang trÃªn Ä‘Æ°á»ng tá»›i Ä‘Ãºng mÃ¡y nÃ y.
        public int EnRoute(int slot)
        {
            int n = 0;
            foreach (var b in boxes) if (b.target == slot) n++;
            return n;
        }

        /// Tháº£ má»™t thÃ¹ng thÃ´ lÃªn Ä‘áº§u bÄƒng, Ä‘áº·t riÃªng cho mÃ¡y slot (phá»…u á»Ÿ vá»‹ trÃ­ targetS trÃªn bÄƒng).
        public void SpawnRawFor(int slot, float targetS, Vector2 from, float appearTime)
        {
            Spawn(Main, 0, Ingredient.Raw, 1, from, appearTime);
            var b = boxes[boxes.Count - 1];
            b.target = slot;
            b.targetS = targetS;
        }

        /// Sá»‘ thÃ¹ng thÃ´ Ä‘ang cháº¡y trÃªn bÄƒng (chÆ°a mÃ¡y nÃ o gáº¯p).
        public int RawOnBelt
        {
            get
            {
                int n = 0;
                foreach (var b in boxes) if (b.ing == Ingredient.Raw) n++;
                return n;
            }
        }

        readonly List<Box> boxes = new List<Box>();
        public int BoxCount => boxes.Count; // hàng đang chạy trên băng (xét phá sản: còn hàng để bán không)
        readonly List<Roller> rollers = new List<Roller>();
        readonly Dictionary<Lane, float> frontOfLane = new Dictionary<Lane, float>();
        float feedTimer;

        GameState S => GameManager.I.S;
        public float Speed => Balance.BeltSpeed(S.beltLevel);

        void Awake() => I = this;

        public void Build()
        {
            Main = new Lane(Layout.MainLane);
            Kitchen = new Lane(Layout.KitchenLane);
            Store = new Lane(Layout.StoreLane);
            KitchenLink = new Lane(Layout.KitchenLinkLane);
            TopLoop = new Lane(Layout.TopLoopLane);
            DrawLane(Main);
            DrawLane(Kitchen);
            DrawLane(Store);
            DrawLane(KitchenLink);
            DrawLane(TopLoop);
            junctions[JunctionKitchen] = Roundabout.Setup(new GameObject("KitchenRoundabout"), Layout.KitchenRoundabout, JunctionKitchen);
            junctions[JunctionKitchen].transform.SetParent(transform, true);
            Gfx.Prop(transform, "RawBin", "Other Assets/TrashCan", Layout.RawBin, Gfx.SortY(Layout.RawBin.y, 5), 0.9f,
                new Vector2(0.6f, 0.9f), new Color(0.5f, 0.5f, 0.55f));
        }

        // BÄƒng: bÃ³ng Ä‘á»• má»m â†’ viá»n vÃ ng â†’ thÃ¢n xÃ¡m â†’ sá»c giá»¯a sÃ¡ng hÆ¡n; gÃ³c bo cung trÃ²n, con lÄƒn cháº¡y theo chiá»u bÄƒng.
        // CÃ¡c lÃ n váº½ chung lá»›p nÃªn chá»— ná»‘i chá»¯ T liá»n máº¡ch.
        public const float CornerR = 0.2f; // bÃ¡n kÃ­nh quá»¹ Ä‘áº¡o thÃ¹ng khi Ã´m cua (hÃ¬nh bÄƒng váº½ gÃ³c vuÃ´ng bo nháº¹)
        static readonly Color ShadowCol = new Color(0.17f, 0.16f, 0.19f), EdgeCol = new Color(0.93f, 0.78f, 0.42f),
            BodyCol = new Color(0.33f, 0.33f, 0.39f), StripeCol = new Color(0.38f, 0.38f, 0.45f);

        void Layer(Transform root, Vector2[] p, float[] r, float w, Color col, int order, Vector2 off)
        {
            int n = p.Length;
            for (int i = 1; i < n; i++)
            {
                var dir = (p[i] - p[i - 1]).normalized;
                Vector2 a = p[i - 1] + dir * r[i - 1], b = p[i] - dir * r[i];
                float len = Vector2.Distance(a, b);
                if (len < 0.001f) continue;
                bool horizontal = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
                Gfx.Box(root, "Seg", (a + b) / 2f + off, horizontal ? new Vector2(len, w) : new Vector2(w, len), col, order);
            }
            for (int k = 1; k < n - 1; k++)
            {
                if (r[k] <= 0.001f) { SquareCorner(root, p[k - 1], p[k], p[k + 1], w, col, order, off); continue; }
                Vector2 d1 = (p[k] - p[k - 1]).normalized, d2 = (p[k + 1] - p[k]).normalized;
                Vector2 c = p[k] - d1 * r[k] + d2 * r[k];
                Vector2 from = p[k] - d1 * r[k] - c, to = p[k] + d2 * r[k] - c;
                float a0 = Mathf.Atan2(from.y, from.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                const int Steps = 18;
                for (int sIdx = 0; sIdx <= Steps; sIdx++)
                {
                    float ang = a0 + delta * sIdx / Steps;
                    Gfx.Box(root, "Arc", c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r[k] + off, new Vector2(w, w), col, order, true);
                }
            }
            Gfx.Box(root, "Cap", p[0] + off, new Vector2(w, w), col, order, true);
            Gfx.Box(root, "Cap", p[n - 1] + off, new Vector2(w, w), col, order, true);
        }

        /// GÃ³c vuÃ´ng bo nháº¹: khá»‘i vuÃ´ng wÃ—w á»Ÿ chá»— ráº½, chá»‰ bo trÃ²n gÃ³c ngoÃ i vá»›i bÃ¡n kÃ­nh nhá» (vá»«a Ä‘á»§ má»m, khÃ´ng phÃ¬nh to).
        const float OuterRound = 0.22f; // bÃ¡n kÃ­nh bo cá»§a lá»›p viá»n ngoÃ i cÃ¹ng; cÃ¡c lá»›p trong nhá» dáº§n cho Ä‘á»“ng tÃ¢m
        void SquareCorner(Transform root, Vector2 prev, Vector2 at, Vector2 next, float w, Color col, int order, Vector2 off)
        {
            Vector2 d1 = (at - prev).normalized, d2 = (next - at).normalized;
            if (Mathf.Abs(Vector2.Dot(d1, d2)) > 0.9f) return; // Ä‘i tháº³ng: cÃ¡c Ä‘oáº¡n Ä‘Ã£ liá»n nhau
            float h = w / 2f;
            float rc = Mathf.Clamp(OuterRound - (Width + 0.14f - w) / 2f, 0.04f, h);
            Vector2 u = d1, v = -d2; // hai trá»¥c cÃ¹ng hÆ°á»›ng vá» gÃ³c ngoÃ i
            Vector2 Size(float su, float sv) => new Vector2(Mathf.Abs(u.x) * su + Mathf.Abs(v.x) * sv, Mathf.Abs(u.y) * su + Mathf.Abs(v.y) * sv);
            Gfx.Box(root, "Corner", at + u * (-rc / 2f) + off, Size(2f * h - rc, 2f * h), col, order);
            Gfx.Box(root, "Corner", at + u * (h - rc / 2f) + v * (-rc / 2f) + off, Size(rc, 2f * h - rc), col, order);
            Gfx.Box(root, "CornerRound", at + (u + v) * (h - rc) + off, new Vector2(2f * rc, 2f * rc), col, order, true);
            // góc trong (lõm) cũng bo: miếng "fillet" lấp góc, bán kính tăng dần vào trong để mọi lớp viền đồng tâm
            float f = InnerRound + (Width + 0.16f - w) / 2f;
            Vector2 q = at - (u + v) * h; // điểm góc trong
            var fil = new GameObject("CornerFillet");
            fil.transform.SetParent(root, false);
            fil.transform.localPosition = q - (u + v) * (f / 2f) + off;
            fil.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(u.y, u.x) * Mathf.Rad2Deg);
            bool flip = Vector2.Dot(new Vector2(-u.y, u.x), v) < 0; // trục y của hình phải trùng v
            fil.transform.localScale = new Vector3(f, flip ? -f : f, 1);
            var sr = fil.AddComponent<SpriteRenderer>();
            sr.sprite = FilletSprite;
            sr.color = col;
            sr.sortingOrder = order;
            if (Gfx.SpriteMat != null) sr.sharedMaterial = Gfx.SpriteMat;
        }

        const float InnerRound = 0.06f; // bán kính bo góc trong của lớp ngoài cùng
        static Sprite filletSprite;
        /// Miếng lấp góc: ô vuông 1×1, đặc ở góc (+x,+y), khoét một phần tư hình tròn tâm ở góc (−x,−y) (mép mịn).
        static Sprite FilletSprite
        {
            get
            {
                if (filletSprite != null) return filletSprite;
                const int N = 64;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (y + 0.5f) * (y + 0.5f)) / N; // khoảng cách tới góc (0,0)
                        float a = Mathf.Clamp01((d - 1f) * N + 0.5f);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                filletSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
                return filletSprite;
            }
        }

        void DrawLane(Lane lane)
        {
            var root = new GameObject("Lane").transform;
            root.SetParent(transform, false);
            var p = lane.pts;
            var r = new float[p.Length]; // váº½ gÃ³c vuÃ´ng bo nháº¹ (SquareCorner) thay cho cung trÃ²n lá»›n
            Layer(root, p, r, Width + 0.16f, ShadowCol, Order - 6, new Vector2(0.04f, -0.08f)); // mÃ u Ä‘áº·c: cÃ¡c máº£nh chá»“ng nhau khÃ´ng bá»‹ Ä‘áº­m loang
            Layer(root, p, r, Width + 0.14f, EdgeCol, Order - 5, Vector2.zero);
            Layer(root, p, r, Width, BodyCol, Order - 4, Vector2.zero);
            Layer(root, p, r, Width - 0.18f, StripeCol, Order - 3, Vector2.zero);

            for (int i = 1; i < p.Length; i++)
            {
                Vector2 a0 = p[i - 1], b0 = p[i];
                var dir = (b0 - a0).normalized;
                bool horizontal = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
                float full = Vector2.Distance(a0, b0);
                var hit = new GameObject("Hit");
                hit.transform.SetParent(root, false);
                hit.transform.position = (a0 + b0) / 2f;
                Gfx.Collider(hit, (horizontal ? new Vector2(full, Width + 0.14f) : new Vector2(Width + 0.14f, full)) + new Vector2(0.1f, 0.1f));
                hit.AddComponent<BeltHit>();

                Vector2 a = a0 + dir * r[i - 1];
                float len = full - r[i - 1] - r[i];
                var rollerSize = horizontal ? new Vector2(0.06f, Width * 0.8f) : new Vector2(Width * 0.8f, 0.06f);
                for (float d = 0; d < len; d += RollerGap)
                {
                    var rt = Gfx.Box(root, "Roller", a + dir * d, rollerSize, new Color(1f, 1f, 1f, 0.08f), Order - 1).transform;
                    rollers.Add(new Roller { t = rt, a = a, dir = dir, len = len, d = d });
                }
            }
        }

        public bool CanPlace(Lane lane, float s)
        {
            foreach (var b in boxes) if (b.lane == lane && Mathf.Abs(b.s - s) < Gap) return false;
            return true;
        }

        /// MÃ¡y xáº£ hÃ ng: thÃ¹ng hiá»‡n á»Ÿ cá»­a mÃ¡y rá»“i trÆ°á»£t xuá»‘ng bÄƒng trong appearTime giÃ¢y.
        public void Spawn(Lane lane, float s, Ingredient ing, int units, Vector2 from, float appearTime)
        {
            Spawn(lane, s, ing, units);
            var b = boxes[boxes.Count - 1];
            b.from = from;
            b.appear = b.appearDur = appearTime;
            b.t.position = from;
            b.t.localScale = Vector3.one * 0.5f;
        }

        public void Spawn(Lane lane, float s, Ingredient ing, int units)
        {
            var t = new GameObject(ing == Ingredient.Raw ? "RawCrate" : "Box").transform;
            t.SetParent(transform, false);
            if (ing == Ingredient.Raw)
                Gfx.Pic(t, "Crate", "Objects_1/box_03", Vector2.zero, new Vector2(BoxSize, BoxSize), Order + 10, new Color(0.55f, 0.55f, 0.5f));
            else
            {
                Gfx.Pic(t, "Crate", "Ui/Bubble_Background", Vector2.zero, new Vector2(BoxSize, BoxSize), Order + 10, new Color(0.85f, 0.65f, 0.4f));
                Gfx.Pic(t, "Icon", IngredientDB.Icon(ing), new Vector2(0, 0.02f), new Vector2(BoxSize * 0.72f, BoxSize * 0.72f), Order + 11,
                    IngredientDB.Color(ing));
            }
            var box = new Box { t = t, ing = ing, units = units, lane = lane, s = s };
            t.position = lane.PosAt(s);
            boxes.Add(box);
        }

        /// MÃ¡y gáº¯p thÃ¹ng phÃ¹ há»£p Ä‘ang á»Ÿ ngay trÆ°á»›c phá»…u náº¡p (trÃªn Ä‘oáº¡n ngang seg cá»§a lÃ n chÃ­nh).
        /// ThÃ¹ng Ä‘Ã£ Ä‘áº·t cho mÃ¡y khÃ¡c thÃ¬ khÃ´ng gáº¯p (trá»« khi Ä‘Ã£ trÃ´i quÃ¡ mÃ¡y Ä‘Ã³ â€” chá»§ cá»§a nÃ³ khÃ´ng láº¥y ná»¯a).
        public Box TryGrab(int seg, float x, Func<Ingredient, bool> wants, int slot = -1, float window = 0.4f)
        {
            float s = Main.SAtX(seg, x);
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (b.lane != Main || b.appear > 0 || Mathf.Abs(b.s - s) > window || !wants(b.ing)) continue;
                if (b.target >= 0 && b.target != slot && b.s <= b.targetS + window) continue;
                boxes.RemoveAt(i);
                return b;
            }
            return null;
        }

        void Update()
        {
            float step = Speed * Time.deltaTime;

            foreach (var r in rollers)
            {
                r.d += step;
                if (r.d > r.len) r.d -= r.len;
                r.t.position = r.a + r.dir * r.d;
            }

            // ThÃ¹ng phÃ­a trÆ°á»›c Ä‘i trÆ°á»›c; thÃ¹ng sau dá»«ng khi sÃ¡t thÃ¹ng trÆ°á»›c (dá»“n hÃ ng)
            boxes.Sort((a, b) => b.s.CompareTo(a.s));
            frontOfLane.Clear();
            foreach (var b in boxes)
            {
                if (b.appear > 0)
                {
                    b.appear -= Time.deltaTime;
                    float k = 1f - Mathf.Max(0, b.appear) / b.appearDur;
                    b.t.position = Vector2.Lerp(b.from, b.lane.PosAt(b.s), k);
                    b.t.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, k);
                    frontOfLane[b.lane] = b.s;
                    continue;
                }
                float limit = frontOfLane.TryGetValue(b.lane, out var ahead) ? ahead - Gap : float.MaxValue;
                if (b.lane == Kitchen && !b.passedKitchen && b.s <= KitchenS + 0.001f) limit = Mathf.Min(limit, KitchenS);
                b.s = Mathf.Min(b.s + step, Mathf.Max(b.s, limit));
                frontOfLane[b.lane] = b.s;
                b.t.position = b.lane.PosAt(b.s);
            }

            StoreBlocked = false;
            ReturnWaiting = false;
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                var b = boxes[i];

                // TÆ°á»ng sau báº¿p: quáº§y Ä‘Ãºng loáº¡i vÃ  cÃ²n chá»— thÃ¬ gáº¯p
                if (b.lane == Kitchen && b.lane.OnLastSegment(b.s) && TryKitchenTake(b)) { Remove(i); continue; }

                if (b.lane == Kitchen && !b.passedKitchen && b.s >= KitchenS - 0.001f && b.s <= KitchenS + 0.001f) { KitchenDecide(b); continue; }
                if (b.s < b.lane.Length - 0.001f) continue;
                if (b.lane == Main) RouteBox(i, b);
                else if (b.lane == TopLoop)
                {
                    // LÃ n trÃªn vá» láº¡i Ä‘áº§u táº§ng 1 (Æ°u tiÃªn hÆ¡n thÃ¹ng má»›i tá»« vá»±a)
                    ReturnWaiting = true;
                    if (!CanPlace(Main, 0)) continue;
                    b.lane = Main;
                    b.s = 0;
                    b.target = -1; // thÃ¹ng quay vÃ²ng: mÃ¡y nÃ o thiáº¿u thÃ¬ láº¥y
                }
                else if (b.lane == KitchenLink)
                {
                    // NgÃ£ ba: nhÃ¡nh báº¿p nháº­p tháº³ng trá»¥c báº¿p
                    float sj = Kitchen.SAtPoint(1) + (Layout.Row3Y - Layout.StoreOutY);
                    if (!CanPlace(Kitchen, sj)) continue;
                    b.lane = Kitchen;
                    b.s = sj;
                    b.passedKitchen = false;
                }
                else if (b.lane == Store) { if (TryStore(b)) Remove(i); else StoreBlocked = true; }
                else if (b.lane == Kitchen)
                {
                    // Cuá»‘i lÃ n báº¿p: hÃ ng khÃ´ng ai láº¥y thÃ¬ cáº¥t láº¡i kho (kho Ä‘áº§y thÃ¬ bÃ¡n)
                    if (!TryStore(b)) GameManager.I.Earn(b.units * Balance.IngredientPrice[(int)b.ing], b.t.position);
                    Remove(i);
                }
            }

            FeedKitchenFromStore();
        }

        bool TryKitchenTake(Box b)
        {
            float x = b.t.position.x;
            foreach (var c in World.I.Counters)
            {
                if (c.Dish.ingredient != b.ing || Mathf.Abs(c.GrabX - x) > 0.12f || !c.Accepts(b.units)) continue;
                c.Receive(b.units);
                return true;
            }
            return false;
        }

        // ----- HÆ°á»›ng á»Ÿ cÃ¡c vÃ²ng xoay (chá»n theo tá»«ng loáº¡i hÃ ng) -----
        List<int> Store_(int j) => j == JunctionTop ? S.routesTop : j == JunctionKitchen ? S.routesKitchen : S.routes;

        public Route RouteOf(int j, Ingredient ing)
        {
            var list = Store_(j);
            int i = (int)ing;
            if (i < list.Count && list[i] >= 0)
            {
                var r = (Route)list[i];
                if (System.Array.IndexOf(Options(j), r) >= 0) return r;
            }
            return DefaultRoute(j, ing);
        }

        public void SetRoute(int j, Ingredient ing, Route r)
        {
            var list = Store_(j);
            while (list.Count <= (int)ing) list.Add(-1);
            list[(int)ing] = (int)r;
        }

        /// CÃ¡c hÆ°á»›ng Ä‘Æ°á»£c chá»n á»Ÿ má»—i vÃ²ng xoay.
        public static Route[] Options(int j) =>
            j == JunctionTop ? new[] { Route.Next, Route.Loop }
            : j == JunctionKitchen ? new[] { Route.Kitchen, Route.Loop }
            : new[] { Route.Kitchen, Route.Store };

        public static Route FirstRoute(int j) => Options(j)[0];

        public Route NextRoute(int j, Ingredient ing)
        {
            var opts = Options(j);
            int k = System.Array.IndexOf(opts, RouteOf(j, ing));
            return opts[(k + 1) % opts.Length];
        }

        static bool UsedByDish(Ingredient ing)
        {
            foreach (var d in DishDB.All) if (d.ingredient == ing) return true;
            return false;
        }

        static bool UsedByRecipe(Ingredient ing)
        {
            foreach (var r in RecipeDB.All) if (r.inA == ing || (r.hasB && r.inB == ing)) return true;
            return false;
        }

        // Máº·c Ä‘á»‹nh: thÃ¹ng thÃ´ trÃ n vÃ  hÃ ng chá»‰ dÃ¹ng Ä‘á»ƒ cháº¿ biáº¿n tiáº¿p thÃ¬ quay vá» Ä‘áº§u bÄƒng; hÃ ng mÃ³n Äƒn dÃ¹ng thÃ¬ vÃ o báº¿p;
        // hÃ ng khÃ´ng ai dÃ¹ng thÃ¬ vÃ o kho Ä‘á»ƒ bÃ¡n.
        static Route DefaultRoute(int j, Ingredient ing)
        {
            bool raw = ing == Ingredient.Raw, dish = UsedByDish(ing), recipe = UsedByRecipe(ing);
            if (j == JunctionTop) return raw ? Route.Loop : Route.Next;
            if (j == JunctionKitchen) return !dish && (raw || recipe) ? Route.Loop : Route.Kitchen;
            return raw || dish || recipe ? Route.Kitchen : Route.Store;
        }

        public static string RouteName(int j, Route r) => Loc.T(
            r == Route.Store ? "ui.route_store" : r == Route.Next ? "ui.route_down" : r == Route.Loop ? "ui.route_back"
            : j == JunctionSplit ? "ui.route_up_kitchen" : "ui.route_kitchen");

        public static float RouteAngle(int j, Route r) =>
            r == Route.Kitchen ? 0f : r == Route.Store || r == Route.Next ? -90f : j == JunctionKitchen ? 180f : 90f;

        public void SetArrow(int j, Route r) => junctions[j]?.SetArrow(RouteAngle(j, r));

        public void RegisterJunction(int j, Roundabout r) => junctions[j] = r;

        // VÃ²ng xoay trá»¥c báº¿p: vÃ o báº¿p hoáº·c quáº¹o trÃ¡i theo lÃ n trÃªn vá» Ä‘áº§u bÄƒng
        void KitchenDecide(Box b)
        {
            var mode = b.fromStore ? Route.Kitchen : RouteOf(JunctionKitchen, b.ing);
            if (mode == Route.Loop && b.loops >= MaxLoops) mode = Route.Kitchen; // cuá»‘i lÃ n báº¿p sáº½ cáº¥t kho
            if (mode == Route.Loop)
            {
                if (!CanPlace(TopLoop, 0)) return;
                b.lane = TopLoop;
                b.s = 0;
                b.loops++;
                Looped.Add(b.units);
            }
            else b.passedKitchen = true;
            SetArrow(JunctionKitchen, mode);
        }

        // NgÃ£ ráº½ cuá»‘i táº§ng 3: lÃªn trá»¥c báº¿p hoáº·c vÃ o kho
        void RouteBox(int i, Box b)
        {
            var mode = RouteOf(JunctionSplit, b.ing);
            // hÃ ng Ä‘á»‹nh vÃ o báº¿p mÃ  báº¿p Ä‘ang Ä‘á»§ â†’ cáº¥t kho (hÃ ng sáº½ quay vá» Ä‘áº§u bÄƒng thÃ¬ váº«n lÃªn)
            if (mode == Route.Kitchen && RouteOf(JunctionKitchen, b.ing) == Route.Kitchen && !KitchenNeeds(b.ing, b.units)) mode = Route.Store;
            if (mode == Route.Kitchen && RouteOf(JunctionKitchen, b.ing) == Route.Loop && b.loops >= MaxLoops) mode = Route.Store;
            Lane dest = mode == Route.Kitchen ? KitchenLink : Store;
            if (!CanPlace(dest, 0)) return; // chá» lÃ n Ä‘Ã­ch trá»‘ng (dá»“n hÃ ng)
            b.lane = dest;
            b.s = 0;
            (dest == KitchenLink ? ToKitchen : ToStore).Add(b.units);
            SetArrow(JunctionSplit, mode);
        }

        bool KitchenNeeds(Ingredient ing, int units)
        {
            int room = 0;
            foreach (var c in World.I.Counters) if (c.Dish.ingredient == ing) room += c.FreeRoom;
            // trá»« hÃ ng cÃ¹ng loáº¡i Ä‘ang cháº¡y trÃªn lÃ n báº¿p
            foreach (var x in boxes) if ((x.lane == Kitchen || x.lane == KitchenLink) && x.ing == ing) room -= x.units;
            return room >= units;
        }

        bool TryStore(Box b)
        {
            if (S.StockTotal() + b.units > Balance.StorageCap(S.storageLevel)) return false;
            S.AddStock(b.ing, b.units);
            Warehouse.I?.Pulse();
            AudioManager.PlayAt("line_store", Layout.Warehouse, 0.3f, 0.25f);
            return true;
        }

        // Kho tá»± Ä‘áº©y nguyÃªn liá»‡u báº¿p Ä‘ang thiáº¿u lÃªn lÃ n báº¿p
        void FeedKitchenFromStore()
        {
            feedTimer -= Time.deltaTime;
            if (feedTimer > 0 || !CanPlace(Kitchen, 0)) return;
            foreach (var c in World.I.Counters)
            {
                var ing = c.Dish.ingredient;
                int have = S.Stock(ing);
                if (have <= 0) continue;
                int units = Mathf.Min(have, Mathf.Max(c.Dish.supplies, 2));
                if (!KitchenNeeds(ing, units)) continue;
                S.AddStock(ing, -units);
                Spawn(Kitchen, 0, ing, units, Layout.Warehouse + new Vector2(0.3f, 0.2f), 0.35f);
                boxes[boxes.Count - 1].fromStore = true;
                feedTimer = Balance.FeedInterval(S.feedLevel);
                return;
            }
        }

        void Remove(int i)
        {
            Destroy(boxes[i].t.gameObject);
            boxes.RemoveAt(i);
        }
    }

    /// NhÃ£n world cÃ³ ná»n, tá»± Ä‘á»•i theo ngÃ´n ngá»¯.
    public class LocWorldLabel : MonoBehaviour
    {
        public string key;
        WorldLabel label;

        void Start() => label = GetComponent<WorldLabel>();
        void Update() => label.Set(Loc.T(key));
    }
}
