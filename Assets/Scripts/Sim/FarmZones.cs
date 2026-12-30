using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Khu vực của Farm khi đã mua lại (cùng chỉ số với FarmEstate.PostKeys), chia 3 nhóm:
    ///   Trồng trọt : 0 ruộng phải · 1 ruộng trái · 7 ruộng tây · 8 ruộng bìa rừng
    ///   Chăn nuôi  : 2 chuồng gà · 3 chuồng bò · 4 chuồng heo · 9 chuồng gà tây · 10 chuồng bò tây
    ///   Vườn & gỗ  : 5 vườn hoa · 11 vườn hoa tây · 6 bãi củi
    /// Farm mua về trống trơn: mỗi khu phải trả tiền mở khoá, rồi mua hạt giống / vật nuôi / hạt hoa / gỗ cho khu đó.
    /// Chưa mua Farm (đi làm thuê) thì Farm của chủ cũ: mọi khu đều có sẵn, không tốn gì.
    public static class FarmZones
    {
        public const int Count = 12;
        public enum Kind { Crops, Animals, Flowers, Logs }

        /// Các nhóm khu (thứ tự hiện trong bảng khu vực).
        public static readonly int[][] Groups = { new[] { 0, 1, 7, 8 }, new[] { 2, 3, 4, 9, 10 }, new[] { 5, 11, 6 } };
        public static readonly string[] GroupKeys = { "farm.grp_crops", "farm.grp_animals", "farm.grp_garden" };

        public static readonly double[] UnlockPrice = { 500, 800, 600, 1200, 900, 400, 300, 1500, 2000, 1400, 2400, 1000 };

        public static Kind KindOf(int z) =>
            z == 0 || z == 1 || z == 7 || z == 8 ? Kind.Crops
            : z == 5 || z == 11 ? Kind.Flowers : z == 6 ? Kind.Logs : Kind.Animals;

        /// Loại vật nuôi của chuồng: 0 gà · 1 bò · 2 heo.
        public static int AnimalOf(int z) => z == 2 || z == 9 ? 0 : z == 3 || z == 10 ? 1 : 2;
        /// Chuồng thứ mấy trên bản đồ (Layout.Pen).
        public static int PenOf(int z) => z == 9 ? 3 : z == 10 ? 4 : z - 2;
        public static int ZoneOfPen(int pen) => pen < 3 ? 2 + pen : 6 + pen;
        public static readonly int[] MaxAnimals = { 4, 2, 3 };       // gà · bò · heo (khớp số con vẽ sẵn trong chuồng)
        public static readonly double[] AnimalPrice = { 40, 120, 70 };

        /// Gói hạt hoa / gỗ (số lượng, giá).
        public static (int amount, double price)[] Packs(int z) =>
            KindOf(z) == Kind.Flowers ? new[] { (8, 8.0), (24, 20.0) }
            : KindOf(z) == Kind.Logs ? new[] { (10, 10.0), (30, 25.0) }
            : new (int, double)[0];

        static GameState S => GameManager.I.S;

        internal static List<int> Fit(List<int> l, int n, int def)
        {
            while (l.Count < n) l.Add(def);
            return l;
        }
        static List<int> Stock => Fit(S.farmStock, Count, 0);

        public static string Name(int z) => Loc.T(FarmEstate.PostKeys[z]);

        /// Khu đang khoá (chỉ khi đã là chủ Farm). z &lt; 0: chỗ không thuộc khu nào (câu cá, cỏ dại, chợ).
        public static bool Locked(int z) => z >= 0 && z < Count && S.farmOwned && !S.farmZones.Contains(z);

        /// Tồn kho của khu: ruộng = hạt giống của loại cây đang trồng; chuồng = số con; vườn = hạt hoa; bãi củi = gỗ.
        public static int Amount(int z)
        {
            if (z < 0 || z >= Count) return 0;
            if (KindOf(z) == Kind.Crops) return FarmGoods.Seeds(FarmGoods.CropOf(z));
            return Stock[z];
        }

        /// Còn hàng để dùng (chưa là chủ Farm: luôn còn).
        public static bool HasStock(int z) => z < 0 || z >= Count || !S.farmOwned || (!Locked(z) && Amount(z) > 0);

        /// Dùng 1 đơn vị (gieo 1 luống, trồng 1 cây hoa, 1 khúc gỗ). Chưa là chủ Farm: miễn phí.
        public static bool Take(int z)
        {
            if (z < 0 || z >= Count || !S.farmOwned) return true;
            if (Locked(z) || Amount(z) <= 0) return false;
            if (KindOf(z) == Kind.Crops) FarmGoods.UseSeed(FarmGoods.CropOf(z));
            else Stock[z]--;
            return true;
        }

        /// Số con đang có trong chuồng (chưa là chủ Farm: chuồng đầy như cũ).
        public static int Animals(int z, int max)
        {
            if (!S.farmOwned) return max;
            if (Locked(z)) return 0;
            return Mathf.Clamp(Stock[z], 0, max);
        }
        public static int Animals(int z) => Animals(z, MaxAnimals[AnimalOf(z)]);

        /// Khu đã mở nhưng chưa có gì để làm (hết giống / chưa có con nào).
        public static bool Empty(int z) => S.farmOwned && !Locked(z) && Amount(z) <= 0;

        public static void Unlock(int z)
        {
            if (!S.farmOwned || !Locked(z)) return;
            S.farmZones.Add(z);
            Hud.I?.Toast(Loc.F("farm.zone_opened", Name(z)));
            AudioManager.Play("jingle_milestone");
            GameManager.I.Save(true);
        }

        /// Trả tiền rồi mở khoá (false = không đủ tiền).
        public static bool TryUnlock(int z)
        {
            if (!Locked(z)) return true;
            if (!GameManager.I.TrySpendFarm(UnlockPrice[z])) { Hud.I.Toast(Loc.T("ui.not_enough")); return false; }
            Unlock(z);
            return true;
        }

        /// Thêm hàng vào khu (vật nuôi bị giới hạn theo sức chứa chuồng).
        public static void Add(int z, int amount)
        {
            if (z < 0 || z >= Count) return;
            int max = KindOf(z) == Kind.Animals ? MaxAnimals[AnimalOf(z)] : int.MaxValue;
            Stock[z] = Mathf.Min(max, Stock[z] + amount);
            GameManager.I.Save(true);
        }

        /// Dòng tồn kho ngắn (vd. "Hạt giống: 12", "Vật nuôi: 2/4").
        public static string StockText(int z)
        {
            if (Locked(z)) return Loc.T("farm.zone_locked");
            switch (KindOf(z))
            {
                case Kind.Crops: return Loc.F("farm.zone_seeds", Amount(z));
                case Kind.Flowers: return Loc.F("farm.zone_flowers", Amount(z));
                case Kind.Logs: return Loc.F("farm.zone_logs", Amount(z));
                default: return Loc.F("farm.zone_animals", Animals(z), MaxAnimals[AnimalOf(z)]);
            }
        }

        /// Hình minh hoạ lớn của khu: ruộng = cây đang trồng; chuồng = con vật; vườn = hoa; bãi củi = gỗ.
        public static Sprite Picture(int z)
        {
            switch (KindOf(z))
            {
                case Kind.Crops: return FarmGoods.CropPicture(FarmGoods.CropOf(z));
                case Kind.Animals: return FarmIcons.Animal(AnimalOf(z));
                case Kind.Flowers: return Farm.HH(z == 5 ? "Sprite_Flowers_red" : "Sprite_Flowers_yellow");
                default: return Farm.HH("log_horizontal");
            }
        }

        /// Hàng (nông sản) mà khu làm ra — để nâng cấp giá trị.
        public static int GoodOf(int z)
        {
            switch (KindOf(z))
            {
                case Kind.Crops: return FarmGoods.CropOf(z);
                case Kind.Animals: return FarmGoods.Chicken + AnimalOf(z);
                case Kind.Flowers: return FarmGoods.Flower;
                default: return FarmGoods.Wood;
            }
        }

        /// Vị trí (toạ độ cục bộ Farm) đặt bảng giá / nút mua của khu.
        public static Vector2 SignPos(int z) => KindOf(z) == Kind.Animals ? Layout.Pen(PenOf(z)) : FarmEstate.PostArea(z).center;
    }

    /// Nông sản của Farm và phần nâng cấp từng loại (chỉ khi là chủ Farm):
    ///   0 bắp · 1 lúa mì · 2 cà rốt (cây trồng, có hạt giống giá khác nhau) · 3 gà · 4 bò · 5 heo · 6 hoa · 7 gỗ.
    /// Mỗi cấp tăng giá trị mỗi lần thu hoạch; tối đa cấp 5.
    public static class FarmGoods
    {
        public const int Corn = 0, Wheat = 1, Carrot = 2, Chicken = 3, Cow = 4, Pig = 5, Flower = 6, Wood = 7, Count = 8, CropCount = 3;
        public const int MaxLevel = 5;

        static readonly string[] Keys = { "farm.g_corn", "farm.g_wheat", "farm.g_carrot", "farm.g_chicken", "farm.g_cow", "farm.g_pig", "farm.g_flower", "farm.g_wood" };
        /// Giá bán một món trong kho ở cấp 1 (bắp, lúa mì, cà rốt, trứng, sữa, thịt, hoa, gỗ).
        static readonly double[] BaseValue = { 6, 4, 10, 5, 12, 9, 3, 4 };
        static readonly string[] ProductKeys = { "farm.g_corn", "farm.g_wheat", "farm.g_carrot", "farm.p_egg", "farm.p_milk", "farm.p_meat", "farm.g_flower", "farm.g_wood" };
        static readonly double[] UpgradeBase = { 150, 100, 250, 200, 400, 300, 120, 100 };

        // ----- cây trồng: hình các giai đoạn, túi hạt, icon nông sản, trồng theo hàng (bắp / lúa) hay từng củ (cà rốt) -----
        public static readonly (string[] stages, string seed, string icon, bool row)[] CropArt =
        {
            (new[] { "Sprite_Corn_01", "Sprite_Corn_02", "Sprite_Corn_03", "Sprite_Corn_04", "Sprite_Corn_05" }, "Sprite_Corn_seedbag", "Sprite_Corn_icon", true),
            (new[] { "Sprite_Wheat_01", "Sprite_Wheat_02", "Sprite_Wheat_03", "Sprite_Wheat_04", "Sprite_Wheat_05" }, "Sprite_Wheat_seedbag", "Sprite_Wheat_icon", true),
            (new[] { "Sprite_Carrot_00", "Sprite_Carrot_01", "Sprite_Carrot_02", "Sprite_Carrot_03" }, "Sprite_Carrot_seedbag", "Sprite_Carrot_icon", false),
        };
        /// Giá gói 10 hạt giống (gói 30 hạt rẻ hơn 15%).
        public static readonly double[] SeedPrice = { 12, 8, 22 };
        /// Tốc độ lớn (lúa mì nhanh, cà rốt chậm nhưng đắt).
        public static readonly float[] GrowSpeed = { 1f, 1.35f, 0.75f };
        static readonly int[] DefaultCrop = { Corn, Wheat, 0, 0, 0, 0, 0, Carrot, Corn, 0, 0, 0 };

        static GameState S => GameManager.I.S;

        public static string Name(int g) => Loc.T(Keys[g]);

        public static Sprite Icon(int g)
        {
            if (g < CropCount) return Farm.HH(CropArt[g].icon);
            if (g <= Pig) return FarmIcons.Animal(g - Chicken);
            return g == Flower ? Farm.HH("Sprite_Flowers_red") : Farm.HH("log_horizontal");
        }
        public static Sprite SeedBag(int c) => Farm.HH(CropArt[c].seed);
        /// Hình nông sản trong kho (gà → trứng, bò → sữa, heo → thịt).
        public static Sprite ProductIcon(int g) =>
            g == Chicken ? PanPastry.Art.Sprite(IngredientDB.Icon(Ingredient.Egg)) : g == Cow ? PanPastry.Art.Sprite(IngredientDB.Icon(Ingredient.Milk))
            : g == Pig ? PanPastry.Art.Sprite(IngredientDB.Icon(Ingredient.Meat)) : Icon(g);
        public static string ProductName(int g) => Loc.T(ProductKeys[g]);

        // ----- kho nông sản: thu hoạch cho vào đây, chủ Farm tự đem bán -----
        public static int Stored(int g) => FarmZones.Fit(S.farmStore, Count, 0)[g];
        public static int StoredTotal { get { int n = 0; for (int g = 0; g < Count; g++) n += Stored(g); return n; } }
        public static double StoreValue { get { double v = 0; for (int g = 0; g < Count; g++) v += Stored(g) * Value(g); return v; } }
        public static void Store(int g, int n) => FarmZones.Fit(S.farmStore, Count, 0)[g] += n;

        /// Bán hết một loại (g &lt; 0: bán hết kho). Trả về số tiền thu được.
        public static double Sell(int g, Vector2 world)
        {
            double total = 0;
            var l = FarmZones.Fit(S.farmStore, Count, 0);
            for (int k = 0; k < Count; k++)
            {
                if (g >= 0 && k != g) continue;
                total += l[k] * Value(k);
                l[k] = 0;
            }
            if (total <= 0) return 0;
            GameManager.I.Earn(total, world, true);
            AudioManager.Play("pay");
            GameManager.I.Save(true);
            return total;
        }

        // ----- tự mua: hết giống / hạt hoa / gỗ thì tự mua gói nhỏ (đủ tiền) -----
        public static bool Auto(int g) => FarmZones.Fit(S.farmAuto, Count, 0)[g] == 1;
        public static void SetAuto(int g, bool on) => FarmZones.Fit(S.farmAuto, Count, 0)[g] = on ? 1 : 0;
        /// Hình nông sản đã thu (minh hoạ lớn cho ruộng).
        public static Sprite CropPicture(int c) => Farm.HH(CropArt[c].icon);

        public static int Level(int g) => Mathf.Clamp(FarmZones.Fit(S.farmLevels, Count, 1)[g], 1, MaxLevel);
        public static double Mult(int g) => 1.0 + 0.35 * (Level(g) - 1);
        public static double Value(int g) => BaseValue[g] * Mult(g);
        public static double UpgradeCost(int g) => System.Math.Round(UpgradeBase[g] * System.Math.Pow(2.2, Level(g) - 1));
        public static bool Maxed(int g) => Level(g) >= MaxLevel;

        public static void Upgrade(int g)
        {
            if (Maxed(g)) return;
            FarmZones.Fit(S.farmLevels, Count, 1)[g] = Level(g) + 1;
            Hud.I?.Toast(Loc.F("farm.g_upgraded", Name(g), Level(g)));
            GameManager.I.Save(true);
        }

        // ----- hạt giống & loại cây đang trồng -----
        public static int Seeds(int c) => FarmZones.Fit(S.farmSeeds, CropCount, 0)[c];
        public static void AddSeeds(int c, int n) { FarmZones.Fit(S.farmSeeds, CropCount, 0)[c] += n; GameManager.I.Save(true); }
        public static void UseSeed(int c) { var l = FarmZones.Fit(S.farmSeeds, CropCount, 0); if (l[c] > 0) l[c]--; }
        public static double PackPrice(int c, int amount) => System.Math.Round(SeedPrice[c] * amount / 10.0 * (amount >= 30 ? 0.85 : 1.0));

        public static int CropOf(int zone)
        {
            if (zone < 0 || zone >= FarmZones.Count) return Corn;
            var l = S.farmCrop;
            while (l.Count < FarmZones.Count) l.Add(DefaultCrop[l.Count]);
            return Mathf.Clamp(l[zone], 0, CropCount - 1);
        }
        public static void SetCrop(int zone, int c)
        {
            CropOf(zone);
            S.farmCrop[zone] = c;
        }
    }

    /// Người làm thuê ở Farm (hình nhân vật trong Materia/Worker): mỗi người nhanh / chậm, lương khác nhau.
    public static class FarmWorkers
    {
        public static readonly string[] Art = { "Citizen", "Assistant", "Inspector", "Herbalist", "Hunter", "Healer", "Blacksmith", "Blacksmith2", "Jeweler", "Jeweler2" };
        static readonly string[] NamesVi = { "Hai Lúa", "Tèo", "Bé Đen", "Mận", "Tồ", "Đực", "Mén", "Na", "Cu Tí", "Út" };
        static readonly string[] NamesEn = { "Kenny", "Peem", "Nam", "Lada", "Lom", "Din", "Eart", "Binto", "Noon", "Bulan" };
        /// Tốc độ làm việc (1 = bình thường).
        public static readonly float[] Speed = { 0.9f, 1.0f, 1.1f, 1.2f, 1.3f, 1.15f, 1.45f, 1.6f, 1.4f, 1.75f };
        /// Lương mỗi phút.
        public static readonly double[] Wage = { 1.0, 1.3, 1.6, 1.8, 2.1, 1.7, 2.6, 3.1, 2.5, 3.6 };
        /// Phí tuyển.
        public static readonly double[] HireCost = { 80, 100, 130, 160, 200, 150, 260, 320, 240, 400 };
        public static int Count => Art.Length;

        /// Tên luôn hiện cả tiếng Việt và tiếng Anh (dù đang chọn ngôn ngữ nào).
        public static string Name(int w) => w >= 0 && w < Count ? NamesVi[w] + " · " + NamesEn[w] : "";
        public static int Stars(int w) => Speed[w] >= 1.5f ? 3 : Speed[w] >= 1.15f ? 2 : 1;
        public static bool CanWalk(int w) => PanPastry.Art.Anim("Worker/" + Art[w] + "/Walk_Side") != null;
        public static Sprite Portrait(int w)
        {
            var a = PanPastry.Art.Anim("Worker/" + Art[w] + "/Idle");
            return a != null && a.frames.Length > 0 ? a.frames[0] : PanPastry.Art.Anim("Waiters/Idle")?.frames[0];
        }

        static GameState S => GameManager.I.S;

        /// Người đang làm ở khu (-1 = chưa thuê). Bản lưu cũ đã thuê mà chưa chọn người: coi là người số 2.
        public static int At(int zone)
        {
            var l = FarmZones.Fit(S.farmCrew, FarmZones.Count, -1);
            if (!S.farmHands.Contains(zone)) return -1;
            if (l[zone] < 0 || l[zone] >= Count) l[zone] = 1;
            return l[zone];
        }

        /// Mỗi người nhận tối đa ngần này khu.
        public const int MaxZones = 3;

        /// Các khu người này đang làm (rỗng = chưa thuê).
        public static List<int> ZonesOf(int w)
        {
            var l = new List<int>();
            foreach (var z in S.farmHands) if (At(z) == w) l.Add(z);
            return l;
        }

        public static void Assign(int zone, int w) => FarmZones.Fit(S.farmCrew, FarmZones.Count, -1)[zone] = w;
    }

    /// Hình con vật (gà / bò / heo) cho bảng UI: con vật chỉ có dạng PSD có xương nên chụp một lần bằng camera phụ
    /// (chụp trên nền đen và nền trắng để tính độ trong suốt), lưu lại dùng mãi.
    public static class FarmIcons
    {
        static readonly Sprite[] cache = new Sprite[3];
        static readonly bool[] tried = new bool[3];
        static readonly string[] Psd = { "HH/Chicken", "HH/Cow", "HH/Pig" };
        static readonly Ingredient[] Fallback = { Ingredient.Egg, Ingredient.Milk, Ingredient.Meat };

        public static Sprite Animal(int k)
        {
            if (cache[k] != null) return cache[k];
            if (!tried[k])
            {
                tried[k] = true;
                try { cache[k] = Snap(Psd[k]); }
                catch (System.Exception e) { Debug.LogWarning("[PanPastry] Không chụp được hình con vật: " + e.Message); }
            }
            return cache[k] != null ? cache[k] : PanPastry.Art.Sprite(IngredientDB.Icon(Fallback[k]));
        }

        static Sprite Snap(string key)
        {
            var prefab = PanPastry.Art.Obj<GameObject>(key);
            if (prefab == null) return null;
            const int N = 256;
            var go = Object.Instantiate(prefab, new Vector3(4000f, 4000f, 0f), Quaternion.identity);
            foreach (var an in go.GetComponentsInChildren<Animator>()) an.enabled = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var camGo = new GameObject("IconCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.08f + 0.01f;
            cam.transform.position = new Vector3(b.center.x, b.center.y, -20f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            var rt = new RenderTexture(N, N, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;

            Color32[] Shot(Color bg)
            {
                cam.backgroundColor = bg;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, N, N), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                var px = t.GetPixels32();
                Object.Destroy(t);
                return px;
            }
            var black = Shot(new Color(0, 0, 0, 1));
            var white = Shot(new Color(1, 1, 1, 1));
            cam.targetTexture = null;
            Object.Destroy(rt);
            Object.Destroy(camGo);
            go.SetActive(false);
            Object.Destroy(go);

            // độ trong suốt = 1 − (trắng − đen); màu thật = đen / độ trong suốt
            var outPx = new Color32[N * N];
            int solid = 0;
            for (int i = 0; i < outPx.Length; i++)
            {
                var k = black[i]; var w = white[i];
                float a = Mathf.Clamp01(1f - ((w.r - k.r) + (w.g - k.g) + (w.b - k.b)) / (3f * 255f));
                if (a < 0.02f) { outPx[i] = new Color32(0, 0, 0, 0); continue; }
                if (a > 0.5f) solid++;
                outPx[i] = new Color32((byte)Mathf.Min(255f, k.r / a), (byte)Mathf.Min(255f, k.g / a), (byte)Mathf.Min(255f, k.b / a), (byte)(a * 255));
            }
            if (solid < 200) return null; // chụp hỏng (không thấy gì): dùng icon nông sản
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(outPx);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// Dấu hiệu để Hud mở đúng bảng: danh sách khu (dạng lưới) / một khu.
    public class FarmZonesSheet : ISelectable
    {
        public static readonly FarmZonesSheet I = new FarmZonesSheet();
        public string Title => Loc.T("farm.zones");
        public Zone Zone => Zone.Line;
        public void GetOptions(List<UpgradeOption> list) { }
    }

    public class FarmZoneSheet : ISelectable
    {
        static readonly FarmZoneSheet[] all = new FarmZoneSheet[FarmZones.Count];
        public static FarmZoneSheet Of(int z) => all[z] ?? (all[z] = new FarmZoneSheet(z));
        public readonly int zone;
        FarmZoneSheet(int z) => zone = z;
        public string Title => FarmZones.Name(zone);
        public Zone Zone => Zone.Line;
        public void GetOptions(List<UpgradeOption> list) { }
    }

    /// Bảng giá đặt giữa mỗi khu trong Farm (chỉ khi đã là chủ Farm):
    /// khu khoá → nút giá mở khoá (chạm là mở); khu đã mở nhưng hết giống / chưa có con → nút "Mua giống" mở bảng của khu.
    public class FarmZoneSign : MonoBehaviour
    {
        int zone;
        WorldTag priceTag;
        float timer;

        public static void Create(Transform farm, int z)
        {
            var go = new GameObject("ZoneSign");
            go.transform.SetParent(farm, false);
            go.transform.localPosition = FarmZones.SignPos(z);
            var s = go.AddComponent<FarmZoneSign>();
            s.zone = z;
            s.priceTag = WorldTag.Create(go.transform, "Price", Vector2.zero, 1.9f);
            s.priceTag.Clicked = s.OnClick;
            s.Sync();
        }

        void OnClick()
        {
            if (FarmZones.Locked(zone) && !FarmZones.TryUnlock(zone)) return;
            Hud.I.OpenSheet(FarmZoneSheet.Of(zone)); // mở xong thì mua giống / vật nuôi luôn
            Sync();
        }

        void Sync()
        {
            var s = GameManager.I.S;
            if (!s.farmOwned) { priceTag.Visible = false; return; }
            if (FarmZones.Empty(zone)) AutoBuy();
            if (FarmZones.Locked(zone))
            {
                double price = FarmZones.UnlockPrice[zone];
                priceTag.Visible = true;
                priceTag.Set(FarmZones.Name(zone), Fmt.Num(price), s.money >= price);
            }
            else if (FarmZones.Empty(zone))
            {
                priceTag.Visible = true;
                var k = FarmZones.KindOf(zone);
                string key = k == FarmZones.Kind.Animals ? "farm.tag_animals" : k == FarmZones.Kind.Logs ? "farm.tag_logs" : "farm.tag_seeds";
                priceTag.Set(FarmZones.Name(zone), Loc.T(key), true, false);
            }
            else priceTag.Visible = false;
        }

        /// Khu hết giống / hạt hoa / gỗ mà đã bật "Tự mua": tự mua gói nhỏ nhất (đủ tiền mới mua).
        void AutoBuy()
        {
            var k = FarmZones.KindOf(zone);
            if (k == FarmZones.Kind.Animals || !FarmGoods.Auto(FarmZones.GoodOf(zone))) return;
            double price;
            if (k == FarmZones.Kind.Crops)
            {
                int c = FarmGoods.CropOf(zone);
                price = FarmGoods.PackPrice(c, 10);
                if (!GameManager.I.TrySpendFarm(price, true)) return;
                FarmGoods.AddSeeds(c, 10);
            }
            else
            {
                var p = FarmZones.Packs(zone)[0];
                price = p.price;
                if (!GameManager.I.TrySpendFarm(price, true)) return;
                FarmZones.Add(zone, p.amount);
            }
            FloatingText.Spawn((Vector2)transform.position + Vector2.up * 0.6f, "-" + Fmt.Price(price), new Color(1f, 0.45f, 0.35f), 0.32f);
        }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0) return;
            timer = 0.3f;
            Sync();
        }
    }

    /// Thông tin một nhân công Farm (chạm vào người đang làm): tên Việt · Anh, khu, lương + thâm niên, tốc độ, hàng đang cầm.
    public class WorkerInfoSheet : ISelectable
    {
        readonly int w;
        readonly FarmHand hand;
        public WorkerInfoSheet(int worker, FarmHand h) { w = worker; hand = h; }
        public string Title => FarmWorkers.Name(w);
        public Zone Zone => Zone.Line;
        GameState S => GameManager.I.S;

        public void GetOptions(List<UpgradeOption> list)
        {
            var zones = FarmWorkers.ZonesOf(w);
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.w_zone"),
                icon = zones.Count > 0 ? FarmZones.Picture(zones[0]) : null,
                value = () => zones.Count > 0 ? string.Join(" · ", zones.ConvertAll(FarmZones.Name)) : "—",
                cost = () => 0,
                buttonText = () => Loc.T("hr.zones"),
                buy = () => Hud.I.OpenSheet(FarmHandsSheet.I)
            });
            if (zones.Count > 0) list.Add(Crew.Option(S, Crew.FarmId(w)));
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.w_speed"),
                icon = Art.Sprite(UIKit.StarIcon),
                value = () => new string('★', FarmWorkers.Stars(w)) + "  ×" + FarmWorkers.Speed[w].ToString("0.00")
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.w_carry"),
                icon = FarmWorkers.Portrait(w),
                value = () => hand != null && hand.Carried > 0 ? Loc.F("farm.w_carry_val", hand.Carried) : Loc.T("farm.w_carry_none")
            });
            if (zones.Count > 0)
            {
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.w_fire"),
                    icon = Art.Sprite(UIKit.CloseIcon),
                    value = () => Loc.T("farm.w_fire_val"),
                    cost = () => 0,
                    buttonText = () => Loc.T("farm.w_fire_btn"),
                    buy = () => { Crew.Fire(S, Crew.FarmId(w)); Hud.I.CloseSheet(); }
                });
            }
        }
    }

    /// Dấu hiệu mở bảng kho nông sản.
    public class FarmStoreSheet : ISelectable
    {
        public static readonly FarmStoreSheet I = new FarmStoreSheet();
        public string Title => Loc.T("farm.store");
        public Zone Zone => Zone.Line;
        public void GetOptions(List<UpgradeOption> list) { }
    }

    /// Nhà kho Farm (chủ Farm): đi vào cửa kho là bảng kho nông sản (xem / bán) tự mở; chạm vào nhà kho cũng mở được. Nhãn trên mái ghi số hàng đang cất.
    public class FarmBarn : MonoBehaviour, IClickable
    {
        WorldLabel label;
        float timer;

        public static void Create(Transform farm, Vector2 feet)
        {
            var go = new GameObject("BarnClick");
            go.transform.SetParent(farm, false);
            go.transform.localPosition = feet;
            Gfx.Collider(go, new Vector2(3.0f, 2.6f), new Vector2(0, 1.3f));
            var b = go.AddComponent<FarmBarn>();
            b.label = WorldLabel.Create(go.transform, "StoreLabel", new Vector2(0, 2.85f), WorldLabel.SizeArea, 3.6f, 3000);
            b.Sync();
        }

        public void OnClick()
        {
            if (GameManager.I.S.farmOwned) Hud.I.OpenSheet(FarmStoreSheet.I);
        }

        void Sync()
        {
            bool owned = GameManager.I.S.farmOwned;
            label.Set(owned ? Loc.T("farm.store") + " · " + FarmGoods.StoredTotal : "");
        }

        bool armed; // đóng bảng rồi phải bước ra khỏi cửa mới tự mở lại

        void Walk()
        {
            var o = Owner.I;
            var s = GameManager.I.S;
            if (o == null || !s.atFarm || !s.farmOwned || o.Traveling) { armed = false; return; }
            Vector2 d = (Vector2)(o.transform.position - transform.position); // gốc = chân cửa kho
            bool inDoor = Mathf.Abs(d.x) < 0.7f && d.y > -0.3f && d.y < 1.2f;
            if (Mathf.Abs(d.x) > 1f || d.y < -0.55f) armed = true;
            if (!armed || !inDoor || Hud.I.SheetOpen || Hud.I.MenuOpen) return;
            armed = false;
            Hud.I.OpenSheet(FarmStoreSheet.I);
        }

        void Update()
        {
            Walk();
            timer -= Time.unscaledDeltaTime;
            if (timer > 0) return;
            timer = 0.4f;
            Sync();
        }
    }
}
