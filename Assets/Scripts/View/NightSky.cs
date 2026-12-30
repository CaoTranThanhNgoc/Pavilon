using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Trời sáng / tối theo đồng hồ game (số liệu ở SkyCurve):
    /// • Ngày: tia nắng xiên đổi hướng theo giờ, bóng mây trôi, ô nắng qua cửa sổ trên sàn quán, bụi phấn lấp lánh.
    /// • Chiều vàng → chạng vạng → đêm xanh: nhân màu lên cảnh (giữ nguyên độ tương phản, không phủ màn xám).
    /// • Đêm: đèn soi lại màu thật của cảnh quanh nó, đom đóm ở Farm; trong quán sáng khi người chơi bật công tắc (LightSwitch).
    /// Chỉ là vài tấm phủ + 3 shader nhỏ, không dùng đèn 2D nên nhẹ cho điện thoại và không phải đổi vật liệu của hình nào.
    public class NightSky : MonoBehaviour
    {
        const int Order = 4900;      // trên mọi vật và nhãn, dưới khách giận / màn hướng dẫn
        const int FloorOrder = -970; // ngay trên sàn, dưới đồ đạc và người
        const int Motes = 16;

        const int MaxLamps = 6; // số đèn shader tính cùng lúc

        Material mulOut, mulIn, mulLine, rays, beams, window, mote;
        readonly List<SpriteRenderer> sunny = new List<SpriteRenderer>(); // các tấm chỉ cần khi có nắng
        readonly List<Vector4> outLamps = new List<Vector4>(), inLamps = new List<Vector4>(), lineLamps = new List<Vector4>(); // x, y, 1/bán kính ngang, 1/bán kính dọc
        readonly Vector4[] near = new Vector4[MaxLamps];
        readonly List<Transform> panes = new List<Transform>();
        readonly List<SpriteRenderer> motes = new List<SpriteRenderer>();
        readonly float[] rgb = new float[3];
        float indoor = -1f, line = -1f; // 0..1: đèn trong quán · đèn khu dây chuyền (-1 = chưa đặt)
        Camera cam;

        static readonly int Tint = Shader.PropertyToID("_Tint"), Cloud = Shader.PropertyToID("_Cloud"), Skew = Shader.PropertyToID("_Skew"),
            View = Shader.PropertyToID("_View"), NoiseTex = Shader.PropertyToID("_Noise"),
            Lamps = Shader.PropertyToID("_Lamps"), LampColor = Shader.PropertyToID("_LampColor");

        void Start()
        {
            Shader mul = Resources.Load<Shader>("Shaders/SkyMul"), ray = Resources.Load<Shader>("Shaders/SkyRays"), glow = Resources.Load<Shader>("Shaders/SkyGlow");
            if (mul == null || ray == null || glow == null || !mul.isSupported || !ray.isSupported || !glow.isSupported)
            {
                Debug.LogWarning("[PanPastry] Thiếu shader ánh sáng (Resources/Shaders/Sky*), bỏ qua hiệu ứng ngày đêm.");
                enabled = false;
                return;
            }
            var noise = Tex(SkyCurve.Noise(128), 128, TextureWrapMode.Repeat);
            mulOut = new Material(mul);
            mulIn = new Material(mul);
            mulLine = new Material(mul);
            rays = new Material(ray);
            beams = new Material(ray); // cùng tia nắng nhưng cộng thêm rất mỏng: thấy rõ tia trên nền tối
            beams.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.OneMinusDstColor);
            foreach (var m in new[] { mulOut, mulIn, mulLine, rays, beams }) m.SetTexture(NoiseTex, noise);
            window = new Material(glow);
            mote = new Material(glow);

            const float wall = Layout.RestaurantEnd + 0.25f;
            var lineArea = Rect.MinMaxRect(-20f, -12f, Layout.LineEnd, 12f);
            var inside = Rect.MinMaxRect(Layout.LineEnd, -12f, wall, 12f);
            var outside = Rect.MinMaxRect(wall, -12f, 110f, 12f);
            var farm = new Rect(Layout.FarmToWorld(new Vector2(Layout.FarmX0 - 15f, Layout.FarmY0 - 8f)), new Vector2(Layout.FarmX1 - Layout.FarmX0 + 30f, 32f));
            Cover("SkyLine", lineArea, mulLine, Order);
            Cover("SkyInside", inside, mulIn, Order);
            Cover("SkyOutside", outside, mulOut, Order);
            Cover("SkyFarm", farm, mulOut, Order);
            foreach (var m in new[] { rays, beams })
            {
                sunny.Add(Cover("RaysOutside", outside, m, Order + 1));
                sunny.Add(Cover("RaysFarm", farm, m, Order + 1));
            }

            Lamp(Layout.DoorOutside + new Vector2(0.3f, 0.3f), 5f);
            Lamp(Layout.PatioTableSlot(0) + new Vector2(1.6f, 0.4f), 5.4f);
            Lamp(Layout.PatioTableSlot(2) + new Vector2(1.6f, 0f), 5.4f);
            Lamp(new Vector2(81f, 3.6f), 4.4f);
            Lamp(new Vector2(81f, -3.6f), 4.4f);
            Lamp(Layout.TownCarPark + new Vector2(0.8f, 0.2f), 4.2f);
            Lamp(Layout.FarmToWorld(Layout.FarmOffice + new Vector2(0f, -1.9f)), 5.6f);
            Lamp(Layout.FarmToWorld(Layout.PackingTable + new Vector2(0f, 0.4f)), 5.4f);
            Lamp(Layout.FarmToWorld(Layout.FarmCarPark + new Vector2(0.8f, 0.2f)), 4.2f);
            Lamp(Layout.FarmToWorld(Layout.Market + new Vector2(0f, 0.2f)), 4.6f);

            // trong quán: vầng sáng đèn trần (đêm) + ô nắng qua cửa sổ (ngày)
            for (int i = 0; i < 4; i++) inLamps.Add(new Vector4(34.5f + i * 9f, -1.2f, 1f / 6.5f, 1f / 5.5f));
            // khu dây chuyền không theo công tắc của quán: vài đèn làm việc, nghỉ đêm thì tắt
            for (int i = 0; i < 3; i++) lineLamps.Add(new Vector4(6f + i * 7.4f, 0.4f, 1f / 4.6f, 1f / 4.4f));
            for (int i = 0; i < 5; i++) panes.Add(Glow("SunPane", PaneAt(i, 0f), new Vector2(6.2f, 4.6f), Pane, window, FloorOrder).transform);

            for (int i = 0; i < Motes; i++)
                motes.Add(Glow("Mote", new Vector2(Random.Range(-10f, 10f), Random.Range(-6f, 6f)), Vector2.one * 0.15f, Halo, mote, Order + 2));
        }

        static Vector2 PaneAt(int i, float slope) => new Vector2(33.3f + i * 6.8f - slope * 1.6f, -2.2f);

        SpriteRenderer Cover(string name, Rect r, Material m, int order) => Glow(name, r.center, r.size, Gfx.Square, m, order);

        SpriteRenderer Glow(string name, Vector2 at, Vector2 size, Sprite sp, Material m, int order)
        {
            var sr = Gfx.Box(transform, name, at, size, Color.white, order);
            sr.sprite = sp;
            sr.sharedMaterial = m;
            return sr;
        }

        void Lamp(Vector2 at, float size) => outLamps.Add(new Vector4(at.x, at.y, 1f / (size * 0.62f), 1f / (size * 0.5f)));

        /// Đưa vào shader các đèn gần khung hình nhất (nhiều nhất MaxLamps).
        void SetLamps(Material m, List<Vector4> all, Vector2 c, Vector3 color)
        {
            m.SetVector(LampColor, color);
            all.Sort((a, b) => ((Vector2)a - c).sqrMagnitude.CompareTo(((Vector2)b - c).sqrMagnitude));
            for (int i = 0; i < MaxLamps; i++) near[i] = i < all.Count ? all[i] : new Vector4(0f, 9999f, 1f, 1f);
            m.SetVectorArray(Lamps, near);
        }

        // ----- hình tạo sẵn: độ sáng nằm ở alpha -----
        static Texture2D Tex(float[] v, int n, TextureWrapMode wrap)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = wrap };
            var px = new Color[v.Length];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(v[i], v[i], v[i], v[i]);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        static Sprite Make(float[] v, int n) =>
            Sprite.Create(Tex(v, n, TextureWrapMode.Clamp), new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);

        static Sprite halo, pane;
        static Sprite Pane => pane != null ? pane : pane = Make(SkyCurve.Window(128), 128);
        /// Quầng sáng tròn mờ dần ra mép, rộng đúng 1 đơn vị.
        static Sprite Halo
        {
            get
            {
                if (halo != null) return halo;
                const int n = 64;
                var v = new float[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f));
                        v[y * n + x] = a * a;
                    }
                return halo = Make(v, n);
            }
        }

        void OnDestroy()
        {
            foreach (var m in new[] { mulOut, mulIn, mulLine, rays, beams, window, mote }) if (m != null) Destroy(m);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if (cam == null) cam = Camera.main;
            float h = GameClock.Hour(gm.S), dark = SkyCurve.Dark(h), slope = SkyCurve.Slope(h);
            SkyCurve.Ambient(h, rgb);
            var amb = new Vector3(rgb[0], rgb[1], rgb[2]);
            SkyCurve.Sun(h, rgb);
            var sun = new Vector3(rgb[0], rgb[1], rgb[2]);

            mulOut.SetVector(Tint, amb);
            mulOut.SetFloat(Cloud, 0.34f * Mathf.Clamp01(sun.x * 2f));

            // trong quán: theo công tắc đèn; khu dây chuyền: có đèn trong giờ mở cửa
            float litIn = gm.S.lightsOn ? 1f : 0f, litLine = gm.Taking ? 1f : 0f;
            indoor = indoor < 0f ? litIn : Mathf.MoveTowards(indoor, litIn, Time.deltaTime * 4f);
            line = line < 0f ? litLine : Mathf.MoveTowards(line, litLine, Time.deltaTime * 0.5f);
            var wallLight = Vector3.Lerp(new Vector3(0.93f, 0.91f, 0.87f), new Vector3(1f, 0.88f, 0.7f), dark); // ngày: hơi dịu cho ô nắng nổi lên · đêm: đèn vàng
            mulIn.SetVector(Tint, Vector3.Lerp(wallLight, amb, (1f - indoor) * dark));
            mulLine.SetVector(Tint, Vector3.Lerp(wallLight, amb, dark));

            window.SetVector(Tint, sun * 0.85f);
            window.SetFloat(Skew, slope * 0.55f);
            for (int i = 0; i < panes.Count; i++) panes[i].localPosition = PaneAt(i, slope);

            if (cam == null) return;
            Vector2 c = cam.transform.position;
            float hh = cam.orthographicSize, hw = hh * cam.aspect;
            SetLamps(mulOut, outLamps, c, new Vector3(1f, 0.74f, 0.42f) * (0.95f * dark));
            SetLamps(mulIn, inLamps, c, new Vector3(0.42f, 0.32f, 0.18f) * (dark * indoor));
            SetLamps(mulLine, lineLamps, c, new Vector3(0.7f, 0.54f, 0.34f) * (dark * line));
            var view = new Vector4(c.y + hh, c.y - hh, gm.S.atFarm ? Layout.FarmOrigin.y - 4f : 0f, slope);
            rays.SetVector(Tint, sun * 0.95f);
            rays.SetVector(View, view);
            beams.SetVector(Tint, sun * 0.2f);
            beams.SetVector(View, view);
            foreach (var r in sunny) r.enabled = sun.x > 0.004f;
            Drift(c, hw, hh, dark, sun, gm.S.atFarm);
        }

        /// Hạt sáng lơ lửng quanh khung hình, chỉ ở ngoài trời: ngày là bụi phấn trong nắng, đêm là đom đóm (Farm).
        void Drift(Vector2 c, float hw, float hh, float dark, Vector3 sun, bool atFarm)
        {
            bool fly = dark > 0.5f;
            mote.SetVector(Tint, fly ? new Vector3(0.75f, 0.95f, 0.25f) * (atFarm ? (dark - 0.5f) * 2f : 0f) : sun * 0.9f);
            for (int i = 0; i < motes.Count; i++)
            {
                var t = motes[i].transform;
                Vector2 p = t.position;
                float k = i * 1.7f, time = Time.time;
                p += new Vector2(Mathf.Sin(time * 0.5f + k) * 0.35f + (fly ? 0f : 0.18f), Mathf.Cos(time * 0.4f + k * 2f) * 0.3f) * Time.deltaTime;
                // ra khỏi khung hình thì vòng sang mép bên kia
                p.x = c.x - hw + Mathf.Repeat(p.x - c.x + hw, 2f * hw);
                p.y = c.y - hh + Mathf.Repeat(p.y - c.y + hh, 2f * hh);
                t.position = p;
                float size = fly ? 0.26f : 0.1f + 0.05f * (i % 3);
                t.localScale = new Vector3(size, size, 1f);
                bool show = atFarm || p.x > Layout.RestaurantEnd + 0.4f;
                float glow = Mathf.Sin(time * (fly ? 1.3f : 0.8f) + k * 3f);
                motes[i].color = new Color(1f, 1f, 1f, show ? Mathf.Clamp01(fly ? glow : 0.5f + 0.5f * glow) : 0f);
            }
        }
    }
}
