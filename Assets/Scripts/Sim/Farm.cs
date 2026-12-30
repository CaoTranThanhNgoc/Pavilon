using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace PanPastry
{
    /// Bản đồ Farm (hình Happy Harvest), rộng gấp đôi màn hình theo chiều ngang và chiều dọc:
    ///   hàng trên  : bù nhìn · ruộng B · sạp chợ · nhà kho · ruộng A · nhà chủ Farm (văn phòng)
    ///   đường đá ngang giữa
    ///   hàng giữa  : đồng hoa · chuồng heo · chuồng gà · chuồng bò · ao nhỏ · bảng nhiệm vụ
    ///   đường đá dưới (cuối đường có xe về nhà hàng)
    ///   hàng dưới  : đồng cỏ (cỏ dại) · hồ câu cá có bến gỗ · vườn hoa
    /// Đã xin việc thì làm được mọi việc: gieo, tưới, thu hoạch, cho ăn, thu sản phẩm, câu cá, nhổ cỏ, bán nông sản ở chợ, đóng thùng.
    public class Farm : MonoBehaviour
    {
        public static Farm I { get; private set; }

        // Lương thấp hơn hẳn chạy nhà hàng: Farm là đường cứu, không phải cách cày tiền
        public const double WageHarvest = 0.8, WageAnimal = 1.0, WagePack = 1, WageCare = 0.4, WageFish = 1.8, WageWeed = 0.3, WageSell = 1.0, WagePick = 0.5, WageChop = 0.7;
        const float PackTime = 1.5f;
        static readonly Ingredient[] PenKinds = { Ingredient.Egg, Ingredient.Milk, Ingredient.Meat };
        /// Loại con của chuồng thứ i trên bản đồ (0 gà · 1 bò · 2 heo).
        static int PenKind(int i) => FarmZones.AnimalOf(FarmZones.ZoneOfPen(i));

        public static double WageOf(CareAction a) =>
            a == CareAction.Harvest ? WageHarvest : a == CareAction.Collect ? WageAnimal : a == CareAction.Fish ? WageFish
            : a == CareAction.Weed ? WageWeed : a == CareAction.Pick ? WagePick : a == CareAction.Chop ? WageChop : WageCare;

        // con vật: hình PSD, bộ điều khiển hoạt ảnh, object con của clip, chiều cao (đơn vị), số con, tốc độ
        static readonly (string psd, string ctrl, string child, float height, int count, float speed)[] PenAnimals =
        {
            ("HH/Chicken", "HH/ChickenCtrl", null, 0.8f, 4, 0.7f),
            ("HH/Cow", "HH/CowCtrl", "piggy", 2.1f, 2, 0.35f),     // bò to hơn người
            ("HH/Pig", "HH/PigCtrl", "piggy", 1.45f, 3, 0.5f),
        };


        internal static Sprite HH(string name) => Art.Sprite("HH/" + name);
        /// Cắt vùng (pixel, gốc trên-trái) từ một sheet Happy Harvest (64 px = 1 đơn vị).
        internal static Sprite Cut(string sheet, int x, int y, int w, int h, float pivotY = 0.5f) => Art.Slice("HH/" + sheet, x, y, w, h, pivotY, 0, 64f);

        // biểu tượng việc cần làm
        public static Sprite WaterIcon => HH("Sprite_WaterCan_Icon");
        public static Sprite FeedIcon => HH("Sprite_Wheat_icon");
        public static Sprite FishIcon => HH("FishIcon");
        public static Sprite QuestIcon(CareAction a) =>
            a == CareAction.Harvest ? HH("Sprite_Corn_icon") : a == CareAction.Water ? WaterIcon : a == CareAction.Plant ? HH("Sprite_Carrot_seedbag")
            : a == CareAction.Feed ? FeedIcon : a == CareAction.Collect ? Art.Sprite(IngredientDB.Icon(Ingredient.Egg)) : a == CareAction.Fish ? FishIcon
            : a == CareAction.Weed ? HH("Sprite_Grass_clump01") : a == CareAction.Pick ? HH("Sprite_Flowers_red")
            : a == CareAction.Chop ? HH("log_horizontal") : HH("Sprite_Basket");

        readonly List<CareSpot> spots = new List<CareSpot>();
        /// Văn phòng Farm (bảng dạng thẻ đọc các lựa chọn từ đây).
        public FarmOffice Office { get; private set; }

        // mặt nước (toạ độ cục bộ): tâm + bán trục của từng bầu dục — ông chủ không bước vào
        static readonly List<(Vector2 c, Vector2 r)> waterAreas = new List<(Vector2, Vector2)>();

        /// Điểm (toạ độ cục bộ Farm) nằm trên mặt nước.
        public static bool InWater(Vector2 local)
        {
            foreach (var w in waterAreas)
            {
                if (w.r.x <= 0 || w.r.y <= 0) continue;
                var d = local - w.c;
                if (d.x * d.x / (w.r.x * w.r.x) + d.y * d.y / (w.r.y * w.r.y) < 1f) return true;
            }
            return false;
        }
        /// Hai bàn chân đặt tại p có chạm nước không (nhân công: vị trí nhân vật = bàn chân).
        public static bool FeetInWater(Vector2 p) =>
            InWater(p) || InWater(p + new Vector2(-0.2f, 0)) || InWater(p + new Vector2(0.2f, 0));

        /// Ông chủ: vị trí nhân vật là giữa người, bàn chân thấp hơn 0.55 → phải xét cả chân lẫn thân.
        public static bool OwnerInWater(Vector2 p) => InWater(p) || FeetInWater(p + new Vector2(0, -0.55f));

        /// Độ "ngại đi" của mặt đất cho FarmPath: đường đá thoải mái nhất, cỏ hơi ngại, ruộng ngại nhất.
        public float GroundCost(Vector2 p)
        {
            var c = new Vector3Int(F(p.x), F(p.y), 0);
            if (soil != null && soil.HasTile(c)) return 3f;
            return paths != null && walk != null && paths.GetTile(c) == walk ? 1f : 1.6f;
        }
        readonly List<Rect> indoor = new List<Rect>(); // khung cửa nhà / kho: ông chủ bước vào thì ẩn hẳn (như đã vào trong)

        internal void AddIndoor(Rect localRect) => indoor.Add(localRect);

        /// Vị trí (toạ độ thế giới) đang ở trong khung cửa nhà / kho.
        public bool Indoors(Vector2 world)
        {
            var p = Layout.WorldToFarm(world);
            foreach (var r in indoor) if (r.Contains(p)) return true;
            return false;
        }
        float workTimer;
        CareSpot working;
        CareAction workingAction;
        bool built;

        GameState S => GameManager.I.S;

        void Awake() => I = this;

        /// Dựng bản đồ Farm (chỉ một lần, khi đã mở khoá hoặc lần đầu tới). Gốc bản đồ đặt ở Layout.FarmOrigin.
        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            waterAreas.Clear();
            FarmPath.Reset();
            transform.position = Layout.FarmOrigin;
            // dựng lỗi ở đâu thì vẫn chơi tiếp được (không làm hỏng ông chủ / camera), chỉ ghi lỗi ra Console
            try { BuildMap(); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        // ----- Tilemap -----
        const int CX0 = -68, CX1 = -6, CY0 = -14, CY1 = 5;   // vùng ô (mỗi ô 1×1 đơn vị, toạ độ cục bộ Farm)
        Tilemap ground, paths, soil, wet, forestTop, forestBottom;
        TileBase grass, grassDark, dirt, walk, dig, pines;

        Tilemap Map(Transform grid, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid, false);
            var tm = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = order;
            if (Gfx.SpriteMat != null) r.sharedMaterial = Gfx.SpriteMat;
            return tm;
        }

        static void Fill(Tilemap tm, TileBase tile, int x0, int y0, int x1, int y1)
        {
            if (tile == null) return;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++) tm.SetTile(new Vector3Int(x, y, 0), tile);
        }

        static int F(float v) => Mathf.FloorToInt(v);

        void BuildMap()
        {
            var grid = new GameObject("Grid").AddComponent<Grid>().transform;
            grid.SetParent(transform, false);
            ground = Map(grid, "Grass", -999);
            paths = Map(grid, "Paths", -998);
            soil = Map(grid, "Soil", -997);
            wet = Map(grid, "SoilWet", -996);
            forestTop = Map(grid, "ForestTop", -990);
            forestBottom = Map(grid, "ForestBottom", Gfx.SortY(CY0 + 1f));

            grass = Art.Obj<TileBase>("HH/Tile/Grass");
            grassDark = Art.Obj<TileBase>("HH/Tile/GrassDark");
            dirt = Art.Obj<TileBase>("HH/Tile/Dirt");
            walk = Art.Obj<TileBase>("HH/Tile/Walkway");
            dig = Art.Obj<TileBase>("HH/Tile/Soil");
            pines = Art.Obj<TileBase>("HH/Tile/Pines");
            var r = Layout.FarmRect;
            if (grass == null) Gfx.Box(transform, "GrassFallback", r.center, r.size + new Vector2(0, 2), new Color(0.45f, 0.68f, 0.32f), -999);

            // nền cỏ toàn khu, rừng thông viền trên / dưới / trái
            Fill(ground, grass, CX0, CY0, CX1, CY1);
            Fill(forestTop, pines, CX0, 4, CX1, CY1);
            Fill(forestBottom, pines, CX0, CY0, CX1, CY0 + 1);
            Fill(forestTop, pines, CX0, CY0 + 2, CX0 + 1, 3);

            // đường đá: đường giữa, lối đi dưới (ra cổng phải), các nhánh lên nhà / kho / chợ / ruộng, xuống hồ / đồng cỏ
            int py = F(Layout.PathY), ry = F(Layout.FarmRoadY);
            Fill(paths, walk, CX0 + 3, ry, CX1, ry);
            Fill(paths, walk, CX0 + 3, py, CX1, py);
            Fill(paths, walk, -7, py, -7, ry);                                       // cổng → đường giữa
            Fill(paths, walk, -48, py, -48, ry);                                     // nối 2 đường (giữa Farm cũ và khu tây)
            Fill(paths, walk, CX0 + 3, py, CX0 + 3, ry);                             // đầu tây nối 2 đường
            Fill(paths, walk, -58, ry, -58, 3);                                      // giữa ruộng tây và ruộng bìa rừng
            Fill(paths, walk, F(Layout.FarmOffice.x), ry, F(Layout.FarmOffice.x), 0); // → nhà chủ Farm
            Fill(paths, walk, F(Layout.PackingTable.x), ry, F(Layout.PackingTable.x), 0); // → nhà kho
            Fill(paths, walk, F(Layout.Market.x), ry, F(Layout.Market.x), 0);        // → sạp chợ
            Fill(paths, walk, -21, ry, -21, 3);                                      // giữa nhà kho và ruộng A
            Fill(paths, walk, -36, ry, -36, 3);                                      // cạnh ruộng B
            Fill(paths, walk, -26, F(Layout.Lake.yMax), -26, py);                    // xuống hồ câu
            Fill(paths, walk, -41, -8, -41, py);                                     // xuống đồng cỏ

            // ruộng đất cày (ô sẫm màu khi đã tưới), nền chuồng
            Fill(soil, dig, -20, 0, -13, 3);
            Fill(soil, dig, -44, 0, -37, 3);
            Fill(soil, dig, -66, 0, -59, 3);                                         // ruộng tây
            Fill(soil, dig, -57, 0, -50, 3);                                         // ruộng bìa rừng
            for (int i = 0; i < Layout.Pens; i++)
            {
                var p = Layout.Pen(i);
                var h = Layout.PenSize / 2f;
                Fill(paths, PenKind(i) == 2 ? dirt : grassDark, F(p.x - h.x + 0.3f), -4, Mathf.CeilToInt(p.x + h.x - 0.3f) - 1, -2);
            }
            Fill(paths, grassDark, -46, -12, -36, -7);                               // đồng cỏ (cỏ dại mọc)

            var title = WorldLabel.Create(transform, "Title", new Vector2(-27f, Layout.HalfHeight - 0.45f), WorldLabel.SizeRegion, 8f, 3000);
            var west = WorldLabel.Create(transform, "WestTitle", new Vector2(-57f, Layout.HalfHeight - 0.45f), WorldLabel.SizeRegion, 8f, 3000);
            west.gameObject.AddComponent<LocWorldLabel>().key = "farm.west";
            title.gameObject.AddComponent<LocWorldLabel>().key = "farm.name";

            BuildFields();
            BuildPens();
            Water(Layout.Pond, "Pond", 3, false);
            Water(Layout.Lake, "Lake", 6, true);
            BuildBarn();
            BuildMarket();
            BuildWeeds();
            BuildGarden();
            BuildGarden2();
            BuildWoodYard();
            BuildDecor();

            // vật cản chung: bìa rừng trái, mép phải
            Block(r.xMin, r.yMin, r.xMin + 1.6f, Layout.FarmLedgeY);
            Block(r.xMax - 0.12f, -1.0f, r.xMax + 0.12f, Layout.FarmLedgeY);
            Block(r.xMax - 0.12f, r.yMin, r.xMax + 0.12f, Layout.PathY - 0.6f);

            // Văn phòng (chạm để thương lượng / xin việc) + bảng nhiệm vụ
            var office = new GameObject("FarmOffice").AddComponent<FarmOffice>();
            Office = office;
            office.transform.SetParent(transform, false);
            office.Build();
            BuildQuestBoard();
            var car = new GameObject("FarmCar").AddComponent<FarmCar>(); // xe về nhà hàng
            car.transform.SetParent(transform, false);
            car.transform.localPosition = Layout.FarmCarPark;
            car.Build(true);
            // chủ Farm: bảng giá mở khoá / mua giống đặt giữa từng khu
            for (int z = 0; z < FarmZones.Count; z++) FarmZoneSign.Create(transform, z);
            SyncHands();
        }

        // ----- nhân công (khi đã mua Farm) -----
        readonly List<FarmHand> hands = new List<FarmHand>();
        bool handsPlaced; // lần đầu dựng Farm: người trong ca đã ở khu của mình; thuê sau đó thì đi từ cổng vào

        /// Tạo / bỏ nhân công cho khớp danh sách đã thuê.
        public void SyncHands()
        {
            if (!built) return;
            var team = new List<int>();
            foreach (var post in S.farmHands) { int w = FarmWorkers.At(post); if (w >= 0 && !team.Contains(w)) team.Add(w); }
            for (int i = hands.Count - 1; i >= 0; i--)
                if (hands[i] == null || !team.Contains(hands[i].Worker))
                {
                    if (hands[i] != null) hands[i].Quit(); // cất hàng rồi đi ra cổng
                    hands.RemoveAt(i);
                }
            foreach (int w in team)
            {
                var h = hands.Find(x => x.Worker == w);
                if (h != null) { h.SetZones(spots); continue; }
                h = new GameObject("FarmHand").AddComponent<FarmHand>();
                h.transform.SetParent(transform, false);
                h.Init(w, spots, handsPlaced);
                hands.Add(h);
            }
            handsPlaced = true;
        }

        // ----- Ruộng: 2 thửa × 8 luống 2×2 ô, mỗi luống 1 loại cây -----
        static Sprite softBlob;
        /// Vệt tròn mép mờ (tạo một lần): dùng cho đất ướt.
        static Sprite SoftBlob
        {
            get
            {
                if (softBlob != null) return softBlob;
                const int N = 64;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01((1f - d) / 0.45f);
                        a = a * a * (3f - 2f * a);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                softBlob = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0f), N);
                return softBlob;
            }
        }

        void BuildFields()
        {
            for (int i = 0; i < Layout.CropPlots; i++)
            {
                var p = Layout.CropPlot(i);
                int zone = i < 8 ? 0 : i < 16 ? 1 : i < 24 ? 7 : 8;   // ruộng phải / trái / tây / bìa rừng
                // chủ Farm: luống trồng đúng loại cây đã chọn cho ruộng; Farm của chủ cũ: xen kẽ 3 loại cho đẹp
                int crop = S.farmOwned ? FarmGoods.CropOf(zone) : (i + i / 4) % FarmGoods.CropCount;
                // đất ướt: vệt sẫm mép mềm dưới luống (không đổi ô vuông)
                var blob = Put(transform, "WetSoil", SoftBlob, p + new Vector2(0, -1.05f), -995, Color.clear);
                blob.drawMode = SpriteDrawMode.Simple;
                blob.transform.localScale = new Vector3(2.3f / SoftBlob.bounds.size.x, 2.0f / SoftBlob.bounds.size.y, 1);
                blob.color = new Color(0.22f, 0.11f, 0.05f, 0.45f);
                blob.enabled = false;
                System.Action<bool> setWet = w => blob.enabled = w;
                var plot = new GameObject("CropPlot").AddComponent<CropPlot>();
                plot.transform.SetParent(transform, false);
                plot.farmZone = zone;
                plot.Init(p, crop, setWet, 100 + i);
                spots.Add(plot);
            }
        }

        // ----- Chuồng: rào gỗ 4 phía, cổng mở ở rào trên (đi qua mới vào được), máng ăn, con vật -----
        const float GateHalf = 0.55f, FenceScale = 0.7f;
        static float PenGateX(int i) => Layout.Pen(i).x + (i == 2 ? 0.9f : 0f);

        void FenceRow(Vector2 a, Vector2 b, bool horizontal, int order)
        {
            var sp = horizontal ? Cut("Sprite_Tiles_Fence", 32, 0, 64, 64, 0.08f) : Cut("Sprite_Tiles_Fence", 192, 0, 64, 64, 0.08f);
            var sr = Put(transform, horizontal ? "FenceH" : "FenceV", sp, horizontal ? new Vector2((a.x + b.x) / 2f, a.y) : new Vector2(a.x, Mathf.Min(a.y, b.y)), order, new Color(0.7f, 0.5f, 0.25f));
            if (sp == null) return;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = horizontal ? new Vector2(Mathf.Abs(b.x - a.x) / FenceScale, 1f) : new Vector2(1f, Mathf.Abs(b.y - a.y) / FenceScale + 0.6f);
            sr.transform.localScale = new Vector3(FenceScale, FenceScale, 1);
        }

        void BuildPens()
        {
            var sz = Layout.PenSize;
            for (int i = 0; i < Layout.Pens; i++)
            {
                var p = Layout.Pen(i);
                float top = p.y + sz.y / 2f, bot = p.y - sz.y / 2f, x0 = p.x - sz.x / 2f, x1 = p.x + sz.x / 2f;
                float gx = PenGateX(i), g0 = gx - GateHalf, g1 = gx + GateHalf;
                FenceRow(new Vector2(x0, top), new Vector2(g0, top), true, Gfx.SortY(top));
                FenceRow(new Vector2(g1, top), new Vector2(x1, top), true, Gfx.SortY(top));
                FenceRow(new Vector2(x0, bot), new Vector2(x1, bot), true, Gfx.SortY(bot));
                FenceRow(new Vector2(x0, bot), new Vector2(x0, top), false, Gfx.SortY(bot, -1));
                FenceRow(new Vector2(x1, bot), new Vector2(x1, top), false, Gfx.SortY(bot, -1));
                const float T = 0.12f;
                Block(x0 - T, top - T, g0, top + T);           // rào trên (trừ cổng)
                Block(g1, top - T, x1 + T, top + T);
                Block(x0 - T, bot - T, x1 + T, bot + T);       // rào dưới
                Block(x0 - T, bot - T, x0 + T, top + T);       // rào trái
                Block(x1 - T, bot - T, x1 + T, top + T);       // rào phải

                // máng ăn (mờ khi trống) + thùng gỗ
                var feed = PutFit("Feed", HH("Sprite_Basket"), new Vector2(x1 - 0.7f, bot + 0.35f), 0.55f);
                PutSolid("Barrel", HH("Sprite_Barrel"), new Vector2(x0 + 0.55f, top - 0.55f), 0.8f);
                Block(x0 + 0.25f, top - 0.6f, x0 + 0.85f, top - 0.3f);

                var a = PenAnimals[PenKind(i)];
                var area = Rect.MinMaxRect(x0 + 0.6f, bot + 0.35f, x1 - 0.6f, top - 0.55f);
                var herd = new List<FarmAnimal>();
                for (int k = 0; k < a.count; k++)
                {
                    var critter = new GameObject("Animal").AddComponent<FarmAnimal>();
                    critter.transform.SetParent(transform, false);
                    critter.Init(a.psd, a.ctrl, a.child, a.height, area, a.speed);
                    herd.Add(critter);
                }
                var pen = new GameObject("AnimalPen").AddComponent<AnimalPen>();
                pen.transform.SetParent(transform, false);
                pen.farmZone = FarmZones.ZoneOfPen(i);
                pen.Init(p, sz, Art.Sprite(IngredientDB.Icon(PenKinds[PenKind(i)])), feed, herd, new Vector2(gx + 1.15f, top + 0.6f), 200 + i);
                spots.Add(pen);
            }
        }

        // ----- Mặt nước tự nhiên: nhiều hình bầu dục chồng nhau (mặt nạ) tạo thành vũng nước méo tự nhiên trên nền cỏ;
        //       quanh mép là khóm cỏ, cỏ lau, đá nhỏ đè lên mép nước nên không thấy đường viền cứng;
        //       súng nước, cá bơi; hồ lớn có bến gỗ để câu cá -----
        static int waterMasks;

        /// Ảnh mặt nước: 32 điểm ảnh / đơn vị, trong suốt ngoài hồ; mép mờ dần, màu từ nông (mép) tới sâu (giữa), loang nhẹ.
        static Sprite WaterSprite(Rect pr, (Vector2 at, Vector2 size)[] lobes, int seed)
        {
            const int Ppu = 32;
            int tw = Mathf.CeilToInt(pr.width * Ppu), th = Mathf.CeilToInt(pr.height * Ppu);
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[tw * th];
            var shallow = new Color(0.3f, 0.5f, 0.7f);
            var deep = new Color(0.13f, 0.26f, 0.45f);
            float ox = (seed & 255) * 0.37f, oy = ((seed >> 8) & 255) * 0.29f;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    var p = new Vector2(pr.xMin + (x + 0.5f) / Ppu, pr.yMin + (y + 0.5f) / Ppu);
                    // "độ vào trong" lớn nhất trong các bầu dục: 1 ở tâm, 0 ở mép, âm ngoài mép
                    float inside = -1f;
                    foreach (var l in lobes)
                    {
                        var d = p - l.at;
                        float rx = l.size.x / 2f, ry = l.size.y / 2f;
                        float v = 1f - Mathf.Sqrt(d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry));
                        if (v > inside) inside = v;
                    }
                    if (inside <= 0f) { px[y * tw + x] = new Color32(0, 0, 0, 0); continue; }
                    float edgeMeters = inside * Mathf.Min(pr.width, pr.height) * 0.5f;     // khoảng cách gần đúng tới mép (đơn vị)
                    float a = Mathf.Clamp01(edgeMeters / 0.18f);                         // mép mờ dần ~0.18 đơn vị
                    float depth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edgeMeters / 1.6f));
                    float n = Mathf.PerlinNoise(ox + p.x * 0.45f, oy + p.y * 0.45f) - 0.5f; // loang nhẹ
                    var col = Color.Lerp(shallow, deep, depth) * (1f + n * 0.12f);
                    col.a = a;
                    px[y * tw + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            sp.name = "Water";
            return sp;
        }
        readonly List<Transform> waterRipples = new List<Transform>();
        bool wasOpen;

        void Update()
        {
            // theo dõi làm chậm: còn việc cần làm mà bỏ mặc quá lâu → cảnh cáo
            if (built)
            {
                bool waiting = false;
                foreach (var sp in spots) if (sp != null && sp.Needed != CareAction.None) { waiting = true; break; }
                FarmJob.Tick(waiting && GameClock.FarmOpen(S), Time.deltaTime);
                bool open = GameClock.FarmOpen(S);
                if (wasOpen && !open && S.atFarm) Hud.I?.Toast(Loc.T("farm.closed_toast"));
                wasOpen = open;
            }
            // vân sóng trôi chậm cho mặt nước sống động
            float t = Time.time;
            for (int i = 0; i < waterRipples.Count; i++)
            {
                var r = waterRipples[i];
                if (r == null) continue;
                var p = r.localPosition;
                r.localPosition = new Vector3(p.x + Mathf.Sin(t * 0.35f + i * 1.7f) * 0.004f, p.y + Mathf.Cos(t * 0.27f + i) * 0.001f, 0);
            }
        }

        void Water(Rect pr, string name, int fish, bool docks)
        {
            var c = pr.center;
            float w = pr.width, h = pr.height;
            // các thuỳ nước (tâm, kích thước): thân chính + 3 thuỳ lệch → viền nước lồi lõm tự nhiên
            var lobes = new (Vector2 at, Vector2 size)[]
            {
                (c, new Vector2(w * 0.92f, h * 0.86f)),
                (c + new Vector2(-w * 0.27f, -h * 0.1f), new Vector2(w * 0.5f, h * 0.8f)),
                (c + new Vector2(w * 0.28f, h * 0.08f), new Vector2(w * 0.48f, h * 0.78f)),
                (c + new Vector2(w * 0.04f, -h * 0.18f), new Vector2(w * 0.6f, h * 0.62f)),
            };
            int lo = -986 + 6 * waterMasks; waterMasks++; // mỗi mặt nước một dải thứ tự vẽ riêng (trên nền cỏ / đường)
            // Mặt nước vẽ thành MỘT ảnh tạo sẵn: hình méo tự nhiên (hợp các bầu dục), mép mềm, nông sáng ở mép → sâu đậm ở giữa,
            // vân nước loang lổ nhẹ — không có khối / đường thẳng nào
            var water = Put(transform, name, WaterSprite(pr, lobes, name.GetHashCode()), c, lo - 1, new Color(0.2f, 0.36f, 0.56f));
            // ánh sáng phản chiếu: vài vệt bầu dục mảnh, mờ, trôi nhẹ trong vùng giữa hồ
            var glintRng = new System.Random(name.GetHashCode() ^ 7);
            int glints = Mathf.Max(3, (int)(w / 2.2f));
            for (int k = 0; k < glints; k++)
            {
                var at = c + new Vector2((float)(glintRng.NextDouble() - 0.5) * w * 0.5f, (float)(glintRng.NextDouble() - 0.5) * h * 0.35f);
                var glint = Gfx.Box(transform, name + "Glint", at, new Vector2(0.8f + (float)glintRng.NextDouble() * 1.1f, 0.08f + (float)glintRng.NextDouble() * 0.05f),
                    new Color(0.85f, 0.93f, 1f, 0.14f), lo, true);
                waterRipples.Add(glint.transform);
            }
            // không lội xuống nước: kiểm tra đúng hình hồ (hợp các bầu dục, đúng mép nước) — xem InWater
            foreach (var l in lobes) waterAreas.Add((l.at, l.size / 2f));
            FarmAnimal.AddPondFish(transform, Rect.MinMaxRect(c.x - w * 0.3f, c.y - h * 0.25f, c.x + w * 0.3f, c.y + h * 0.2f), fish, lo); // trên mặt nước

            // súng nước + hoa
            var rng = new System.Random(name.GetHashCode());
            for (int k = 0; k < Mathf.Max(3, (int)(w / 2f)); k++)
            {
                var at = c + new Vector2((float)(rng.NextDouble() - 0.5) * w * 0.6f, (float)(rng.NextDouble() - 0.5) * h * 0.45f);
                PutFit("Lily", HH("Sprite_WaterLilly_leaf"), at, 0.32f + (float)rng.NextDouble() * 0.15f, lo + 1);
                if (k % 2 == 0) PutFit("LilyFlower", HH("Sprite_WaterLilly_flower"), at + new Vector2(0.05f, 0.05f), 0.24f, lo + 2);
            }

            // khóm cỏ dày dọc theo mép nước ngoài cùng (che đường viền), xen đá nhỏ
            bool Inside(Vector2 p, int except)
            {
                for (int i = 0; i < lobes.Length; i++)
                {
                    if (i == except) continue;
                    var d = p - lobes[i].at;
                    float rx = lobes[i].size.x / 2f - 0.05f, ry = lobes[i].size.y / 2f - 0.05f;
                    if (d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry) < 1f) return true;
                }
                return false;
            }
            for (int i = 0; i < lobes.Length; i++)
            {
                var l = lobes[i];
                float rx = l.size.x / 2f, ry = l.size.y / 2f;
                int n = Mathf.CeilToInt(Mathf.PI * (rx + ry) / 0.24f); // dày, không chừa khe hở trên mép nước
                for (int k = 0; k < n; k++)
                {
                    float a = (k + (float)rng.NextDouble() * 0.4f) / n * Mathf.PI * 2f;
                    var p = l.at + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                    if (Inside(p, i)) continue; // điểm nằm trong thuỳ khác: không phải mép ngoài
                    var at = p + new Vector2(0, -0.14f);
                    int pick = rng.Next(10);
                    if (pick < 6) PutFit("EdgeGrass", HH("Sprite_Grass_clump01"), at, 0.5f + (float)rng.NextDouble() * 0.25f).flipX = rng.Next(2) == 0;
                    else if (pick < 9) PutFit("EdgeGrass", HH("Sprite_Grass_clump02"), at, 0.36f + (float)rng.NextDouble() * 0.15f).flipX = rng.Next(2) == 0;
                    else PutFit("EdgeRock", HH(rng.Next(2) == 0 ? "Sprites_RockSmall" : "Sprite_RockMedium"), at, 0.25f + (float)rng.NextDouble() * 0.15f);
                }
            }
            PutSolid("Rock", HH("Sprite_RocksBig"), new Vector2(pr.xMin + 0.2f, c.y + h * 0.2f), 0.85f);
            if (!docks) return;
            // bến gỗ câu cá ở mép trên hồ (gần đường xuống)
            foreach (float dx in new[] { -w * 0.3f, 0f, w * 0.3f })
            {
                // mép nước trên cùng tại x này (xét mọi thuỳ nước)
                float y = c.y;
                foreach (var l in lobes)
                {
                    float ex = (c.x + dx - l.at.x) / (l.size.x / 2f);
                    if (Mathf.Abs(ex) < 1f) y = Mathf.Max(y, l.at.y + l.size.y / 2f * Mathf.Sqrt(1f - ex * ex));
                }
                // chỗ câu: tảng đá phẳng sát mép nước + khóm cỏ (đứng ngay bên trên để câu)
                var at = new Vector2(c.x + dx, y + 0.05f);
                PutFit("FishRock", HH("Sprite_RockMedium"), at + new Vector2(-0.45f, -0.05f), 0.4f);
                PutFit("FishGrass", HH("Sprite_Grass_clump01"), at + new Vector2(0.5f, -0.05f), 0.5f);
                var fishSpot = new GameObject("FishingSpot").AddComponent<FishingSpot>();
                fishSpot.transform.SetParent(transform, false);
                // chỗ câu = ngay icon con cá trên bờ: đi tới chạm vào icon là câu (không phải lội xuống hồ)
                fishSpot.Init(at + new Vector2(0, 0.55f), at + new Vector2(0, 0.75f));
                spots.Add(fishSpot);
            }
        }
        // ----- Nhà kho đóng thùng (sheet Warehouse: nhà kho đỏ mái tím, cửa mở) -----
        void BuildBarn()
        {
            var pt = Layout.PackingTable;
            var feet = pt + new Vector2(0, 0.7f);
            var sp = Cut("Sprite_Tiles_Warehouse", 128, 128, 512, 648, 0f);
            var barn = Put(transform, "Barn", sp, feet, Gfx.SortY(feet.y), new Color(0.6f, 0.25f, 0.2f));
            if (sp != null) barn.transform.localScale = Vector3.one * 0.4f; // 512 px → ~3.2 đơn vị
            Block(feet.x - 1.55f, feet.y, feet.x - 0.55f, feet.y + 1.4f);   // hai bên cửa lớn
            Block(feet.x + 0.55f, feet.y, feet.x + 1.55f, feet.y + 1.4f);
            Block(feet.x - 1.55f, feet.y + 0.9f, feet.x + 1.55f, feet.y + 1.5f);
            AddIndoor(Rect.MinMaxRect(feet.x - 0.5f, feet.y + 0.2f, feet.x + 0.5f, feet.y + 0.95f)); // bước vào cửa lớn → khuất trong kho
            PutSolid("Barrel", HH("Sprite_Barrel"), feet + new Vector2(-2.0f, 0.1f), 0.85f);
            PutSolid("Basket", HH("Sprite_Basket"), feet + new Vector2(1.95f, -0.15f), 0.5f);
            PutSolid("Basket", HH("Sprite_Basket"), feet + new Vector2(2.35f, 0.05f), 0.45f);
            Block(feet.x - 2.3f, feet.y + 0.05f, feet.x - 1.7f, feet.y + 0.4f);
            FarmBarn.Create(transform, feet); // chủ Farm: chạm nhà kho để xem / bán nông sản
        }

        // ----- Sạp chợ nông sản (PSD Market có hoạt ảnh): bán giỏ nông sản -----
        void BuildMarket()
        {
            var m = Layout.Market;
            if (AddPsd("Market", "HH/Market", "HH/MarketCtrl", m, 2.4f) == null)
                PutFit("Market", HH("Sprite_Barrel"), m, 1.2f);
            Block(m.x - 1.3f, m.y + 0.1f, m.x + 1.3f, m.y + 0.8f);
            var spot = new GameObject("MarketSpot").AddComponent<MarketSpot>();
            spot.transform.SetParent(transform, false);
            spot.Init(m + new Vector2(0, -0.5f), m + new Vector2(0, 2.7f));
            spots.Add(spot);
            var lbl = WorldLabel.Create(transform, "MarketLabel", m + new Vector2(0, -0.75f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "farm.market";
        }

        // ----- Cỏ dại mọc trên đồng cỏ phía dưới bên trái -----
        void BuildWeeds()
        {
            var meadow = Rect.MinMaxRect(-45.5f, -11.6f, -36.5f, -7.4f);
            var rng = new System.Random(4242);
            System.Func<Vector2> place = () => new Vector2(meadow.xMin + (float)rng.NextDouble() * meadow.width, meadow.yMin + (float)rng.NextDouble() * meadow.height);
            for (int i = 0; i < 9; i++)
            {
                var weed = new GameObject("WeedSpot").AddComponent<WeedSpot>();
                weed.transform.SetParent(transform, false);
                weed.Init(HH("Sprite_Grass_clump01"), place);
                spots.Add(weed);
            }
            PutSolid("MeadowSign", HH("Sprite_Sign_up_right"), new Vector2(-41.8f, -6.3f), 1.1f);
            var lbl = WorldLabel.Create(transform, "MeadowLabel", new Vector2(-41.8f, -5.95f + 1.2f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "farm.meadow";
        }

        // ----- Vườn hoa (góc dưới phải): 2 hàng luống hoa trên nền đất, hái hoa nở cho vào giỏ -----
        void BuildGarden()
        {
            Fill(paths, dirt, -14, -10, -8, -7);
            Fill(paths, walk, -11, -6, -11, F(Layout.PathY));                       // lối xuống từ đường đá dưới
            string[] kinds = { "Sprite_Flowers_red", "Sprite_Flowers_yellow", "Sprite_Flowers_white" };
            int n = 0;
            foreach (float y in new[] { -7.9f, -9.5f })
                for (int i = 0; i < 4; i++)
                {
                    float x = i < 2 ? -13.4f + i * 1.25f : -10.1f + (i - 2) * 1.25f; // chừa lối giữa (x = -11)
                    var f = new GameObject("FlowerSpot").AddComponent<FlowerSpot>();
                    f.transform.SetParent(transform, false);
                    f.farmZone = 5;
                    f.Init(new Vector2(x, y), HH(kinds[n % kinds.Length]), 0.55f, 300 + n);
                    spots.Add(f);
                    n++;
                }
            PutSolid("GardenBush", HH("Sprite_Bush"), new Vector2(-14.9f, -10.9f), 1.0f);
            PutSolid("GardenBush", HH("Sprite_Bush"), new Vector2(-7.3f, -10.9f), 0.9f);
            PutFit("GardenCan", HH("Sprite_watercan_side"), new Vector2(-8.0f, -7.0f), 0.45f);
            PutSolid("GardenSign", HH("Sprite_Sign_up_right"), new Vector2(-12.3f, -6.1f), 1.0f);
            var lbl = WorldLabel.Create(transform, "GardenLabel", new Vector2(-12.3f, -6.1f + 1.15f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "farm.garden";
        }

        // ----- Vườn hoa tây (khu mở rộng, hàng dưới): hoa vàng / trắng -----
        void BuildGarden2()
        {
            var g = Layout.Garden2;
            Fill(paths, dirt, F(g.xMin + 0.5f), -10, F(g.xMax - 0.5f), -7);
            int lane = F(g.center.x);
            Fill(paths, walk, lane, -6, lane, F(Layout.PathY));                     // lối xuống từ đường đá dưới
            string[] kinds = { "Sprite_Flowers_yellow", "Sprite_Flowers_white", "Sprite_Flowers_yellow", "Sprite_Flowers_red" };
            int n = 0;
            foreach (float y in new[] { -7.9f, -9.5f })
                for (int i = 0; i < 4; i++)
                {
                    float x = i < 2 ? lane - 2.4f + i * 1.25f : lane + 0.9f + (i - 2) * 1.25f; // chừa lối giữa
                    var f = new GameObject("FlowerSpot").AddComponent<FlowerSpot>();
                    f.transform.SetParent(transform, false);
                    f.farmZone = 11;
                    f.Init(new Vector2(x, y), HH(kinds[n % kinds.Length]), 0.55f, 340 + n);
                    spots.Add(f);
                    n++;
                }
            PutSolid("GardenBush", HH("Sprite_Bush"), new Vector2(g.xMin - 0.4f, -10.9f), 1.0f);
            PutSolid("GardenBush", HH("Sprite_Bush"), new Vector2(g.xMax + 0.2f, -10.9f), 0.9f);
            PutFit("GardenBasket", HH("Sprite_Basket"), new Vector2(g.xMax - 0.5f, -7.0f), 0.4f);
            PutSolid("GardenSign", HH("Sprite_Sign_up_right"), new Vector2(lane - 1.3f, -6.1f), 1.0f);
            var lbl = WorldLabel.Create(transform, "Garden2Label", new Vector2(lane - 1.3f, -6.1f + 1.15f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "farm.post_garden2";
        }

        // ----- Bãi củi (giữa sạp chợ và nhà kho): 2 thớt chẻ củi + đống gỗ -----
        void BuildWoodYard()
        {
            Fill(paths, dirt, -29, 0, -26, 2);
            var stump = HH("log_vertical");
            var logH = HH("log_horizontal");
            foreach (float x in new[] { -28.2f, -26.4f })
            {
                var w = new GameObject("WoodSpot").AddComponent<WoodSpot>();
                w.transform.SetParent(transform, false);
                w.farmZone = 6;
                w.Init(new Vector2(x, 0.7f), stump, logH, logH);
                spots.Add(w);
                Block(x - 0.2f, 0.65f, x + 0.2f, 0.85f);
            }
            // đống gỗ chờ chẻ phía sau
            for (int i = 0; i < 3; i++)
                PutFit("LogPile", logH, new Vector2(-27.6f + (i == 2 ? 0.3f : i * 0.6f), 2.3f + (i == 2 ? 0.25f : 0f)), 0.38f);
            Block(-28.1f, 2.2f, -26.6f, 2.6f);
            var lbl = WorldLabel.Create(transform, "WoodLabel", new Vector2(-27.3f, 3.35f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "farm.woodyard";
        }

        // ----- Bảng nhiệm vụ cạnh cổng ra -----
        void BuildQuestBoard()
        {
            var at = new Vector2(-8.3f, -3.3f);
            var go = new GameObject("QuestBoard");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var board = go.AddComponent<FarmQuestBoard>();
            Gfx.Collider(go, new Vector2(1.4f, 1.8f), new Vector2(0, 0.8f));
            var sign = PutSolid("Board", HH("Sprite_Sign_right"), at, 1.4f);
            sign.transform.SetParent(go.transform, true);
            Block(at.x - 0.2f, at.y - 0.1f, at.x + 0.2f, at.y + 0.2f);
            var lbl = WorldLabel.Create(go.transform, "QuestLabel", new Vector2(0, 1.75f), WorldLabel.SizeArea, 3.6f, 3000);
            lbl.gameObject.AddComponent<LocWorldLabel>().key = "quest.title";
            go.AddComponent<HideWhenFarmOwned>(); // chủ Farm không nhận nhiệm vụ làm thuê nữa
        }

        // ----- Trang trí: cây thông, bù nhìn, bụi, hoa, khóm cỏ, đá, khúc gỗ, biển chỉ đường, đèn -----
        static readonly Rect[] Busy =
        {
            Rect.MinMaxRect(-25.4f, 0.0f, -21.6f, 5f),     // nhà kho
            Rect.MinMaxRect(-20.3f, -0.2f, -12.7f, 4.2f),  // ruộng A
            Rect.MinMaxRect(-44.3f, -0.2f, -36.7f, 4.2f),  // ruộng B
            Rect.MinMaxRect(-33f, 0.0f, -29f, 4f),         // sạp chợ
            Rect.MinMaxRect(-9.6f, 0.2f, -5.2f, 5f),       // nhà chủ Farm
            Rect.MinMaxRect(-31f, -4.1f, -15.2f, -1.0f),   // chuồng
            Rect.MinMaxRect(-15.4f, -4.6f, -9.6f, -0.9f),  // ao nhỏ
            Rect.MinMaxRect(-34.4f, -12.4f, -17.1f, -5.9f),// hồ câu
            Rect.MinMaxRect(-46.3f, -12.3f, -35.7f, -6.8f),// đồng cỏ (cỏ dại)
            Rect.MinMaxRect(-68f, -1.1f, -5f, 0.1f),       // đường giữa
            Rect.MinMaxRect(-68f, -5.1f, -5f, -3.9f),      // lối đi dưới
            Rect.MinMaxRect(-66.3f, -0.2f, -49.7f, 4.2f),  // ruộng tây + ruộng bìa rừng
            Rect.MinMaxRect(-64.4f, -4.1f, -53.2f, -1.0f), // chuồng tây
            Rect.MinMaxRect(-65.3f, -5f, -64f, 0f),        // nhánh đầu tây
            Rect.MinMaxRect(-64.6f, -11.9f, -55.6f, -5.6f),// vườn hoa tây
            Rect.MinMaxRect(-7.3f, -5f, -5f, 0f),          // nhánh ra cổng
            Rect.MinMaxRect(-48.4f, -5f, -47.6f, 0f),      // nhánh trái
            Rect.MinMaxRect(-21.3f, -1f, -19.9f, 4f),      // nhánh giữa kho và ruộng A
            Rect.MinMaxRect(-36.3f, -1f, -35f, 4f),        // nhánh cạnh ruộng B
            Rect.MinMaxRect(-26.4f, -7f, -25.2f, -4f),     // nhánh xuống hồ
            Rect.MinMaxRect(-41.4f, -8f, -40.2f, -4f),     // nhánh xuống đồng cỏ
            Rect.MinMaxRect(-68f, -14f, -66.3f, 5.5f),     // rừng trái
            Rect.MinMaxRect(-68f, 3.8f, -5f, 6f),          // rừng trên
            Rect.MinMaxRect(-68f, -14f, -5f, -11.9f),      // rừng dưới
            Rect.MinMaxRect(-48.2f, 0.2f, -44.6f, 3.5f),   // bù nhìn + cây thông góc
            Rect.MinMaxRect(-9.2f, -4f, -7.4f, -1.5f),     // bảng nhiệm vụ
            Rect.MinMaxRect(-15.6f, -11.9f, -6.6f, -5.6f), // vườn hoa
            Rect.MinMaxRect(-29.2f, -0.2f, -25.4f, 4f),    // bãi củi
        };

        void BuildDecor()
        {
            // góc trái trên: cây thông lớn + bù nhìn + khúc gỗ
            PutSolid("Pine", HH("Sprite_Pinetree"), new Vector2(-47.4f, 0.6f), 3.6f);
            Block(-47.8f, 0.5f, -47.0f, 0.9f);
            AddPsd("Scarecrow", "HH/Scarecrow", "HH/ScarecrowCtrl", new Vector2(-45.6f, 1.3f), 1.7f);
            Block(-45.85f, 1.2f, -45.35f, 1.55f);
            PutSolid("Log", HH("log_horizontal"), new Vector2(-45.3f, 0.35f), 0.45f);
            // cạnh nhà chủ Farm: bụi cây, đèn đường
            PutSolid("Bush", HH("Sprite_Bush"), new Vector2(-10.6f, 0.4f), 1.1f);
            PutSolid("Bush", HH("Sprite_Bush"), new Vector2(-10.9f, 2.6f), 1.0f);
            Block(-11.2f, 0.35f, -10.0f, 0.75f);
            PutSolid("Lamp", HH("Sprite_Street_lamp"), new Vector2(-8.6f, 0.15f), 2.2f);
            // biển chỉ hướng xe chạy ra đường (muốn về nhà hàng thì tới xe — FarmCar)
            PutSolid("Sign", HH("Sprite_Sign_right"), new Vector2(-5.8f, -3.55f), 1.25f);
            // vài cây thông + bụi rải ở hàng giữa bên trái và vườn hoa dưới phải
            PutSolid("Pine", HH("Sprite_Pinetree"), new Vector2(-45.5f, -3.4f), 3.0f);
            PutSolid("Pine", HH("Sprite_Pinetree"), new Vector2(-38.0f, -2.2f), 2.6f);
            PutSolid("Bush", HH("Sprite_Bush"), new Vector2(-34.0f, -3.6f), 1.0f);
            foreach (var b in new[] { new Vector2(-45.85f, -3.5f), new Vector2(-38.35f, -2.3f), new Vector2(-34.4f, -3.7f) })
                Block(b.x, b.y, b.x + 0.7f, b.y + 0.4f);
            // khu tây (mở rộng): bù nhìn giữ ruộng, thông + bụi ở góc dưới, thùng gỗ cạnh chuồng
            AddPsd("Scarecrow", "HH/Scarecrow", "HH/ScarecrowCtrl", new Vector2(-58.0f, 3.75f), 1.5f);
            PutSolid("Pine", HH("Sprite_Pinetree"), new Vector2(-51.5f, -9.6f), 3.2f);
            PutSolid("Pine", HH("Sprite_Pinetree"), new Vector2(-53.6f, -7.6f), 2.6f);
            PutSolid("Bush", HH("Sprite_Bush"), new Vector2(-66.0f, -8.5f), 1.0f);
            PutSolid("Barrel", HH("Sprite_Barrel"), new Vector2(-52.6f, -1.6f), 0.8f);
            PutSolid("Lamp", HH("Sprite_Street_lamp"), new Vector2(-48.9f, 0.15f), 2.0f);

            // rải hoa, khóm cỏ, đá nhỏ (cố định theo seed), tránh nhà / ruộng / chuồng / đường / nước
            var rng = new System.Random(20261118);
            var r = Layout.FarmRect;
            float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            bool Free(Vector2 p, float pad)
            {
                foreach (var b in Busy)
                    if (p.x > b.xMin - pad && p.x < b.xMax + pad && p.y > b.yMin - pad && p.y < b.yMax + pad) return false;
                return true;
            }
            void Spread(string[] pics, float[] heights, int count, float pad)
            {
                for (int i = 0, placed = 0; i < count * 12 && placed < count; i++)
                {
                    var p = new Vector2(Rnd(r.xMin + 1.8f, r.xMax - 0.4f), Rnd(r.yMin + 1.5f, 3.6f));
                    if (!Free(p, pad)) continue;
                    int k = rng.Next(pics.Length);
                    PutFit("Detail", HH(pics[k]), p, heights[k]).flipX = rng.Next(2) == 0;
                    placed++;
                }
            }
            Spread(new[] { "Sprite_Grass_clump01", "Sprite_Grass_clump02", "Sprite_Grass_clump02" }, new[] { 0.5f, 0.3f, 0.25f }, 60, 0.15f);
            Spread(new[] { "Sprite_Flowers_red", "Sprite_Flowers_white", "Sprite_Flowers_yellow" }, new[] { 0.42f, 0.42f, 0.3f }, 40, 0.25f);
            Spread(new[] { "Sprites_RockSmall", "Sprite_RockMedium" }, new[] { 0.25f, 0.4f }, 12, 0.3f);
        }

        /// Đặt nhân vật / đồ vật PSD có xương (bù nhìn, sạp chợ) + bộ điều khiển hoạt ảnh, co theo chiều cao mong muốn.
        GameObject AddPsd(string name, string psdKey, string ctrlKey, Vector2 at, float height)
        {
            var prefab = Art.Obj<GameObject>(psdKey);
            if (prefab == null) return null;
            var root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.localPosition = at;
            var group = root.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingOrder = Gfx.SortY(at.y);
            var body = Instantiate(prefab, root.transform);
            body.transform.localPosition = Vector3.zero;
            var ctrl = Art.Obj<RuntimeAnimatorController>(ctrlKey);
            if (ctrl != null)
            {
                var anim = body.GetComponent<Animator>();
                if (anim == null) anim = body.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
            }
            var b = new Bounds(root.transform.position, Vector3.zero);
            foreach (var rr in body.GetComponentsInChildren<Renderer>()) b.Encapsulate(rr.bounds);
            if (b.size.y > 0.01f) root.transform.localScale = Vector3.one * (height / b.size.y);
            return root;
        }

        /// Như PutFit nhưng là vật cản: chặn một khoảng ở chân hình (rộng ~60% bề ngang hình) để không đi xuyên qua.
        internal SpriteRenderer PutSolid(string name, Sprite sp, Vector2 pos, float height, float depth = 0.35f)
        {
            var sr = PutFit(name, sp, pos, height);
            float half = sp != null ? sp.bounds.size.x * sr.transform.localScale.x * 0.3f : 0.3f;
            Block(pos.x - half, pos.y - 0.05f, pos.x + half, pos.y + depth);
            return sr;
        }

        /// Đặt hình (chân hình tại pos) co giãn theo chiều cao mong muốn; thứ tự vẽ theo chiều sâu (y) nếu không chỉ định.
        internal SpriteRenderer PutFit(string name, Sprite sp, Vector2 pos, float height, int order = int.MinValue)
        {
            var sr = Put(transform, name, sp, pos, order == int.MinValue ? Gfx.SortY(pos.y) : order, Color.clear);
            if (sp != null) { float s = height / Mathf.Max(0.01f, sp.bounds.size.y); sr.transform.localScale = new Vector3(s, s, 1); }
            return sr;
        }

        // ----- Vật cản: ông chủ không đi xuyên nhà, chuồng, ao, cây...; vào chuồng / nhà phải đi đúng cửa -----
        internal static void Block(float x0, float y0, float x1, float y1) => // toạ độ cục bộ Farm → vật cản toạ độ thế giới
            Nav.AddObstacle(new Rect(Layout.FarmToWorld(new Vector2(x0, y0)), new Vector2(x1 - x0, y1 - y0)));

        /// Đặt hình ở pos (chân hình), thiếu hình thì vẽ khối màu.
        internal static SpriteRenderer Put(Transform parent, string name, Sprite sp, Vector2 pos, int order, Color fallback)
        {
            if (sp == null) return Gfx.Box(parent, name, pos + new Vector2(0, 0.5f), Vector2.one, fallback, order);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            if (Gfx.SpriteMat != null) sr.sharedMaterial = Gfx.SpriteMat;
            return sr;
        }

        /// Ông chủ đang làm thuê đứng ở worldPos: làm việc chỗ đó cần (mọi loại việc: gieo, tưới, thu hoạch, cho ăn, thu sản phẩm,
        /// câu cá, nhổ cỏ, bán nông sản ở chợ, đóng thùng ở nhà kho). Trả về tiến độ 0..1 (âm = không làm gì).
        public float Work(Vector2 worldPos, float dt)
        {
            var pos = Layout.WorldToFarm(worldPos);
            if (S.farmJob < 0 && !S.farmOwned) { working = null; workTimer = 0; return -1; }
            if (!GameClock.FarmOpen(S)) { working = null; workTimer = 0; return -1; } // trời tối: Farm nghỉ
            CareSpot target = null;
            float best = float.MaxValue;
            foreach (var sp in spots)
            {
                if (sp == null || sp.Needed == CareAction.None || !sp.InReach(pos)) continue;
                float d = Vector2.Distance(pos, sp.Pos);
                if (d < best) { best = d; target = sp; }
            }
            bool packing = target == null && !S.farmOwned && Vector2.Distance(pos, Layout.PackingTable) < 1.4f; // chủ Farm: không đóng thùng ăn lương
            if (target == null && !packing) { working = null; workTimer = 0; return -1; }
            float need = target != null ? target.ActionTime : PackTime;
            var act = target != null ? target.Needed : CareAction.None;
            if (target != working || act != workingAction) { working = target; workingAction = act; workTimer = 0; }
            workTimer += dt;
            if (workTimer < need) return workTimer / need;
            workTimer = 0;
            if (S.farmOwned)
            {
                // chủ Farm tự làm: nông sản thu được bay vào kho (tự đem bán sau); câu cá / nhổ cỏ vẫn ra tiền ngay
                int good = target != null ? target.GoodFor(act) : -1;
                target?.Do();
                FarmEstate.OwnerResult(act, good, worldPos + Vector2.up * 0.8f);
                return 1f;
            }
            double pay = (target != null ? target.Wage : WagePack) * FarmJob.Mult; // tay nghề càng cao lương càng cao
            target?.Do();
            FarmJob.OnTask();
            if (act == CareAction.Harvest || act == CareAction.Collect || act == CareAction.Pick) S.farmBasket++; // nông sản cho vào giỏ, mang ra chợ bán
            if (act != CareAction.None) FarmQuests.Report(act);
            S.farmWageOwed += pay;
            FloatingText.Spawn(worldPos + Vector2.up * 1.3f, "+" + Fmt.Price(pay), new Color(0.6f, 1f, 0.5f), 0.32f);
            AudioManager.Play(act == CareAction.Harvest || act == CareAction.Collect || act == CareAction.Sell || act == CareAction.Fish ? "pay" : "ui_click", 0.5f, 0.1f);
            return 1f;
        }

        // ----- rời Farm -----
        /// Lĩnh lương đã làm (gọi khi xin vắng mặt / nghỉ việc).
        public static void PayWage(GameState s)
        {
            if (s.farmWageOwed <= 0) return;
            double w = s.farmWageOwed;
            s.farmWageOwed = 0;
            s.money += w; // lương làm thuê không bị trừ nợ: để người chơi có vốn gây dựng lại
            FloatingText.SpawnMoney(Layout.FarmToWorld(Layout.FarmOffice) + Vector2.up, w);
            AudioManager.Play("pay");
        }
    }

    /// Ẩn hẳn khi đã mua Farm (vd. bảng nhiệm vụ làm thuê).
    public class HideWhenFarmOwned : MonoBehaviour
    {
        void Update() { if (GameManager.I != null && GameManager.I.S.farmOwned) gameObject.SetActive(false); }
    }

    /// Văn phòng Farm: chạm để mở bảng thương lượng hợp đồng / xin việc / xin vắng mặt / nghỉ việc.
    public class FarmOffice : MonoBehaviour, ISelectable
    {
        GameState S => GameManager.I.S;
        public string Title => Loc.T("farm.office");
        public Zone Zone => Zone.Line;

        public void Build()
        {
            transform.localPosition = Layout.FarmOffice;
            // Nhà chủ Farm: hình ghép sẵn từ scene mẫu Happy Harvest (mặt tiền 9 ô + mái ngói đỏ 11 ô), rộng ~3.8 đơn vị
            const float Width = 3.8f, FeetY = -2.0f;  // chân nhà thấp hơn tâm 2 đơn vị
            var sp = Farm.HH("Farmhouse");
            var house = Farm.Put(transform, "House", sp, new Vector2(0, FeetY), Gfx.SortY(Layout.FarmOffice.y + FeetY), new Color(0.85f, 0.75f, 0.55f));
            float sc = sp != null ? Width / sp.bounds.size.x : 1f;
            house.transform.localScale = new Vector3(sc, sc, 1);
            float h = sp != null ? sp.bounds.size.y * sc : 4f;
            Gfx.Collider(gameObject, new Vector2(Width, h), new Vector2(0, FeetY + h / 2f));

            var label = WorldLabel.Create(transform, "Label", new Vector2(0, FeetY - 0.35f), WorldLabel.SizeArea, 3.6f, 3000);
            label.gameObject.AddComponent<LocWorldLabel>().key = "farm.office";

            // Cửa chính giữa mặt tiền, trên bậc thềm: đi lên tới cửa → mở bảng văn phòng
            float cx = Layout.FarmOffice.x, fy = Layout.FarmOffice.y + FeetY;
            doorSpot = new Vector2(cx, fy + 0.35f);

            // Vật cản: tường nhà; chừa bậc thềm giữa để đi lên cửa
            float hx0 = cx - Width / 2f + 0.1f, hx1 = cx + Width / 2f - 0.1f, s0 = cx - 0.42f, s1 = cx + 0.42f;
            Farm.Block(hx0, fy + 0.1f, s0, fy + 1.3f);
            Farm.Block(s1, fy + 0.1f, hx1, fy + 1.3f);
            Farm.Block(hx0, fy + 0.75f, hx1, fy + 1.9f);
            Farm.I.AddIndoor(Rect.MinMaxRect(s0, fy + 0.22f, s1, fy + 0.8f)); // bước vào cửa → khuất trong nhà
        }
        Vector2 doorSpot;
        bool enteredDoor;

        // Bước lên bậc thềm vào cửa → tự mở bảng văn phòng (một lần mỗi lần vào)
        void Update()
        {
            var o = Owner.I;
            if (o == null || !S.atFarm) { enteredDoor = false; return; }
            float d = Vector2.Distance(Layout.WorldToFarm(o.transform.position), doorSpot);
            if (!enteredDoor && d < 0.4f) { enteredDoor = true; Hud.I.OpenSheet(this); }
            else if (enteredDoor && d > 1.0f) enteredDoor = false;
        }

        void Reopen() => Hud.I.OpenSheet(this);

        /// Dòng "Vốn mở lại nhà hàng X / Y" — đủ vốn thì nút sáng: nghỉ việc, lĩnh lương, về mở cửa lại.
        internal static UpgradeOption ReopenOption(System.Action refresh)
        {
            var s = GameManager.I.S;
            return new UpgradeOption
            {
                label = () => Loc.T("bank.reopen"),
                icon = Art.Sprite(UIKit.ShopIcon),
                value = () => Loc.F("bank.reopen_goal", Fmt.Price(s.money + s.farmWageOwed), Fmt.Price(Economy.ReopenGoal(s))),
                cost = () => 0,
                locked = () => Economy.CanReopen(s) ? null : Loc.T("bank.reopen_need"),
                buttonText = () => Loc.T("bank.reopen_btn"),
                buy = () =>
                {
                    Economy.Reopen(s);
                    s.farmJob = -1;
                    Hud.I.CloseSheet();
                    Hud.I.Toast(Loc.T("bank.reopened"), Zone.Hall);
                    AudioManager.Play("pay");
                    if (s.atFarm) Owner.I.LeaveFarm();
                }
            };
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            bool here = S.atFarm;
            // Thông tin chung
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("farm.rep"),
                icon = Art.Sprite(UIKit.StarIcon),
                value = () => Mathf.RoundToInt(S.farmRep) + "/100 · " + Loc.F("farm.price_now", Fmt.Price(Economy.CratePrice(S)))
            });

            // Phá sản: làm thuê gây vốn → đủ vốn thì về mở lại nhà hàng
            if (Economy.Bankrupt(S)) { var ro = ReopenOption(() => Reopen()); ro.tag = "card"; list.Add(ro); }

            // Mua lại Farm / quản lý nhân công khi đã là chủ Farm
            if (!S.farmOwned)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.buy"),
                    icon = Art.Sprite(UIKit.CrownIcon),
                    value = () => Loc.F("farm.buy_hint", Mathf.RoundToInt((float)(FarmEstate.CrateDiscount * 100))),
                    cost = () => FarmEstate.Price,
                    locked = () => here ? null : Loc.T("farm.need_visit"),
                    buttonText = () => Fmt.Num(FarmEstate.Price),
                    buy = () => { FarmEstate.Buy(); Reopen(); },
                    tag = "card", gold = true
                });
            else
            {
                // khu vực: mở khoá từng khu, mua hạt giống / vật nuôi
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.zones"),
                    icon = Farm.HH("Sprite_Corn_seedbag"),
                    value = () => Loc.F("farm.zones_val", S.farmZones.Count, FarmZones.Count),
                    cost = () => 0,
                    buttonText = () => Loc.T("farm.zones_btn"),
                    buy = () => Hud.I.OpenSheet(FarmZonesSheet.I),
                    tag = "card", gold = true
                });
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.store"),
                    icon = Farm.HH("Sprite_Basket"),
                    value = () => Loc.F("farm.store_val", FarmGoods.StoredTotal, Fmt.Price(FarmGoods.StoreValue)),
                    cost = () => 0,
                    buttonText = () => Loc.T("farm.zone_enter"),
                    buy = () => Hud.I.OpenSheet(FarmStoreSheet.I),
                    tag = "card"
                });
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("hr.title"),
                    icon = FarmWorkers.Portrait(3),
                    value = () => Loc.F("hr.team_day", Crew.FarmTeam(S).Count, Fmt.Price(Crew.FarmDay(S))),
                    cost = () => 0,
                    buttonText = () => Loc.T("hr.open"),
                    buy = () => Hud.I.OpenSheet(HrSheet.Farm), // lịch làm, lương, phân khu
                    tag = "card"
                });
            }

            // Hợp đồng mua thùng thô: phải có mặt ở Farm mới thương lượng được
            // (chủ Farm tự cung cấp thùng thô: không còn hợp đồng)
            for (int c = 0; c < (S.farmOwned ? 0 : Economy.ContractPrice.Length); c++)
            {
                int ci = c;
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T(Economy.ContractKeys[ci]),
                    icon = Art.Sprite("Objects_1/box_03"),
                    iconColor = Color.gray,
                    value = () => Loc.F("farm.contract_val", Fmt.Price(Economy.ContractPrice[ci]), Economy.ContractInterval[ci].ToString("0.0")),
                    cost = () => 0,
                    locked = () => here ? null : Loc.T("farm.need_visit"),
                    maxed = () => S.contract == ci,
                    buttonText = () => Loc.T(S.contract == ci ? "farm.using" : "farm.choose"),
                    buy = () => { S.contract = ci; Hud.I.Toast(Loc.F("farm.contract_set", Loc.T(Economy.ContractKeys[ci]))); Reopen(); }
                });
            }

            // Bảng lương (mức lương từng việc, tay nghề, quy định nghỉ phép / cảnh cáo / đuổi việc) — chỉ khi chưa là chủ Farm
            if (!S.farmOwned) list.Add(new UpgradeOption
            {
                label = () => Loc.T("job.pay_title"),
                icon = Art.Sprite(UIKit.CoinIcon),
                value = () => Loc.F("job.pay_hint", Mathf.RoundToInt((float)((FarmJob.Mult - 1) * 100))),
                cost = () => 0,
                buttonText = () => Loc.T("loan.open_btn"),
                buy = () => { Hud.I.CloseSheet(); Hud.I.OpenJobPopup(); },
                tag = "button", shortLabel = () => Loc.T("farm.b_pay")
            });

            // Việc làm (chủ Farm thì không đi làm thuê)
            if (S.farmOwned) { }
            else if (S.farmJob < 0)
            {
                // một việc duy nhất: làm được mọi việc ở Farm (trồng trọt, chăn nuôi, câu cá, nhổ cỏ, bán ở chợ, đóng thùng)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.apply_any"),
                    icon = Art.Anim("Waiters/Idle")?.frames[0],
                    value = () => Loc.T("farm.apply_any_hint"),
                    cost = () => 0,
                    locked = () => here ? null : Loc.T("farm.need_visit"),
                    buttonText = () => Loc.T("farm.apply_btn"),
                    buy = () => { FarmJob.Hire(); Hud.I.Toast(Loc.T("farm.hired_any")); Reopen(); },
                    tag = "button", shortLabel = () => Loc.T("farm.apply_btn")
                });
            }            else
            {
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.job_any"),
                    icon = Art.Sprite(UIKit.CoinIcon),
                    value = () => Loc.F("job.status", Fmt.Price(S.farmWageOwed), FarmJob.Level, S.farmWarnings, FarmJob.MaxWarnings),
                    tag = "card"
                });
                if (here)
                {
                    list.Add(new UpgradeOption
                    {
                        tag = "button", shortLabel = () => Loc.T("farm.absence_btn"), icon = Art.Sprite(UIKit.MapIcon),
                        label = () => Loc.T("farm.absence"),
                        value = () => Loc.T("farm.absence_hint"),
                        cost = () => 0,
                        buttonText = () => Loc.T("farm.absence_btn"),
                        buy = () => { FarmJob.Absence(); Owner.I.LeaveFarm(); Hud.I.CloseSheet(); }
                    });
                    list.Add(new UpgradeOption
                    {
                        tag = "button", shortLabel = () => Loc.T("farm.quit_btn"), icon = Art.Sprite(UIKit.CloseIcon),
                        label = () => Loc.T("farm.quit"),
                        value = () => Loc.T("farm.quit_hint"),
                        cost = () => 0,
                        buttonText = () => Loc.T("farm.quit_btn"),
                        buy = () => { FarmJob.Quit(); Owner.I.LeaveFarm(); Hud.I.CloseSheet(); }
                    });
                }
            }

            // Đi lại
            if (!here)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T(S.farmJob >= 0 ? "farm.go_work" : "farm.go"),
                    icon = Art.Sprite(UIKit.MapIcon),
                    value = () => Loc.T(S.farmOwned ? "farm.go_owner_hint" : "farm.go_hint"),
                    cost = () => 0,
                    buttonText = () => Loc.T("farm.go_btn"),
                    buy = () => { Owner.I.GoToFarm(); Hud.I.CloseSheet(); },
                    tag = "button", shortLabel = () => Loc.T("farm.go")
                });
            else if (S.farmJob < 0)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("farm.back"),
                    icon = Art.Sprite(UIKit.ShopIcon),
                    value = () => Loc.T("farm.back_hint"),
                    cost = () => 0,
                    buttonText = () => Loc.T("farm.back_btn"),
                    buy = () => { Owner.I.LeaveFarm(); Hud.I.CloseSheet(); },
                    tag = "button", shortLabel = () => Loc.T("farm.back")
                });
        }
    }

    /// Ngân hàng: xem nợ, vay khi phá sản (chờ 2 giờ), trả hết nợ, hoặc đi làm thuê ở Farm.
    public class Bank : ISelectable
    {
        public static readonly Bank I = new Bank();
        GameState S => GameManager.I.S;
        public string Title => Loc.T("bank.title");
        public Zone Zone => Zone.Hall;

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("bank.status"),
                icon = Art.Sprite(UIKit.CoinIcon),
                value = () =>
                {
                    if (Economy.Bankrupt(S)) return Loc.T("bank.bankrupt");
                    if (Economy.Struggling(S)) return Loc.T("bank.warn");
                    return Loc.T("bank.ok");
                }
            });
            // Giải thích chi phí cố định: bị trừ tiền liên tục theo thời gian
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("bank.upkeep"),
                icon = Art.Sprite(UIKit.SpeedIcon),
                value = () => Loc.F("hr.per_day", Fmt.Price(Economy.Bankrupt(S) ? 0 : Economy.DayCost(S)))
            });
            list.Add(new UpgradeOption
            {
                // Vay vốn: mở bảng các gói vay (số tiền, lãi theo ngày / giờ, nợ dự kiến)
                label = () => Loc.T("loan.title"),
                icon = Art.Sprite(UIKit.CashIcon),
                value = () => Loc.F("loan.range", Fmt.Num(Economy.LoanAmount(S, 0)), Fmt.Num(Economy.LoanAmount(S, Economy.LoanKeys.Length - 1)),
                    Mathf.RoundToInt((float)(Economy.LoanRates[0] * 100)), Mathf.RoundToInt((float)(Economy.LoanRates[Economy.LoanRates.Length - 1] * 100))),
                cost = () => 0,
                buttonText = () => Loc.T("loan.open_btn"),
                buy = () => Hud.I.OpenSheet(LoanSheet.I)
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.F("bank.debt", Fmt.Price(S.loanBalance)),
                icon = Art.Sprite(UIKit.CloseIcon),
                value = () => Loc.T("bank.repay_hint"),
                cost = () => S.loanBalance,
                maxed = () => S.loanBalance <= 0,
                buttonText = () => S.loanBalance <= 0 ? Loc.T("bank.no_debt") : Fmt.Num(S.loanBalance),
                buy = () => { S.money += S.loanBalance; Economy.RepayAll(S); Hud.I.OpenSheet(this); } // TrySpend đã trừ: hoàn lại rồi trả đúng số nợ
            });
            // luôn có: thiếu vốn thì đi làm thuê thay vì vay (đi lần đầu là mở luôn ô Farm)
            list.Add(new UpgradeOption
            {
                label = () => Loc.T(S.farmOwned ? "farm.go" : "bank.work"),
                icon = Art.Sprite(IngredientDB.Icon(Ingredient.Wheat)),
                value = () => Loc.T(S.farmOwned ? "farm.go_owner_hint" : "bank.work_hint"),
                cost = () => 0,
                maxed = () => S.atFarm,
                buttonText = () => Loc.T(S.atFarm ? "bank.at_farm" : "farm.go_btn"),
                buy = () => { Owner.I.GoToFarm(); Hud.I.CloseSheet(); }
            });
            // Phá sản: thanh lý tài sản lấy vốn + thanh vốn để tự mở lại nhà hàng (không cần vay)
            if (Economy.Bankrupt(S))
            {
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("bank.liquidate"),
                    icon = Art.Sprite(UIKit.ShopIcon),
                    value = () => Loc.F("bank.liquidate_hint", Mathf.RoundToInt((float)(Liquidation.Rate * 100))),
                    cost = () => 0,
                    buttonText = () => Loc.T("bank.liquidate_btn"),
                    buy = () => Hud.I.OpenSheet(Liquidation.I)
                });
                list.Add(FarmOffice.ReopenOption(() => Hud.I.OpenSheet(this)));
            }
        }
    }
}
