using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Dựng thế giới bằng code: khu dây chuyền (trạm nguyên liệu + mạng băng) bên trái,
    /// nhà hàng bên phải (dải bếp phía trên, sảnh phía dưới) như ảnh tham khảo.
    public class World : MonoBehaviour
    {
        public static World I { get; private set; }

        public readonly List<Counter> Counters = new List<Counter>();
        readonly Dictionary<DishDef, LockedCounter> locked = new Dictionary<DishDef, LockedCounter>();

        void Awake()
        {
            I = this;
            Nav.ResetWorld();
        }

        void Start()
        {
            BuildFloors();
            gameObject.AddComponent<OrderSystem>();

            var conveyor = Child<Conveyor>("Conveyor");
            conveyor.Build();
            for (int k = 0; k < Balance.MachinesPerRow * 2; k++) Child<MachineSlot>("Machine_" + k).Build(k);
            Child<ControlPanel>("ControlPanel").Build();
            Child<Yard>("Yard").Build();
            Child<Splitter>("Splitter").Build();
            Child<Warehouse>("Warehouse").Build();
            Child<PriceBoard>("PriceBoard").Build();
            Child<Truck>("Truck").Build();

            foreach (var d in DishDB.All)
            {
                if (GameManager.I.IsUnlocked(d)) BuildCounter(d);
                else
                {
                    var l = Child<LockedCounter>("Locked_" + d.id);
                    l.Build(d);
                    locked[d] = l;
                }
            }
            Child<StaffDesk>("StaffDesk").Build();
            Child<Hall>("Hall").Build();
            BuildOutdoor(); // sau sảnh: bàn ngoài trời góp ghế vào sảnh
            Child<Farm>("Farm");            // bản đồ Farm riêng: chỉ dựng khi đã mở khoá (Farm.EnsureBuilt)
            Child<Owner>("Owner").Build(); // ông chủ — người chơi điều khiển
            GameManager.I.DishUnlocked += OnDishUnlocked;
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.DishUnlocked -= OnDishUnlocked;
        }

        void OnDishUnlocked(DishDef d)
        {
            if (locked.TryGetValue(d, out var l))
            {
                Destroy(l.gameObject);
                locked.Remove(d);
            }
            BuildCounter(d);
            FloatingText.Spawn(Layout.CounterSlot(d.slot) + Vector2.up, d.Name, Color.white, 0.35f);
        }

        void BuildCounter(DishDef d)
        {
            var c = Child<Counter>("Counter_" + d.id);
            c.Build(d);
            Counters.Add(c);
        }

        void BuildFloors()
        {
            float H = Layout.HalfHeight, W = Layout.RestaurantEnd;
            float rest = Layout.LineEnd, kitchenY = Layout.KitchenFloorY;
            Gfx.Tile(transform, "Floor/03", new Rect(Layout.WorldMinX, -H, Layout.RoadEndX - Layout.WorldMinX, 2 * H), 2.16f, -1000, new Color(0.4f, 0.4f, 0.42f));
            Gfx.Tile(transform, "Floor/02", new Rect(Layout.RoadEndX, -H, rest - Layout.RoadEndX, 2 * H), 2.16f, -1000, new Color(0.32f, 0.36f, 0.42f));
            // Nhà hàng: dải bếp màu cam phía trên (tường gỗ sau cùng), sảnh caro phía dưới
            Gfx.Tile(transform, "Floor/05", new Rect(rest, kitchenY, W - rest, H - kitchenY), 1.8f, -1000, new Color(0.97f, 0.58f, 0.15f));
            Gfx.Tile(transform, "Floor/01", new Rect(rest, 4.25f, W - rest, H - 4.25f), 1.15f, -999, new Color(0.55f, 0.36f, 0.2f));
            Gfx.Tile(transform, "Floor/15", new Rect(rest, -H, W - rest, kitchenY + H), 2.16f, -1000, new Color(0.98f, 0.8f, 0.6f));
            Gfx.Box(transform, "KitchenEdge", new Vector2((rest + W) / 2f, kitchenY), new Vector2(W - rest, 0.12f), new Color(0.75f, 0.4f, 0.1f), -998);
            // Vỉa hè bên ngoài cửa
            Gfx.Tile(transform, "Floor/04", new Rect(Layout.PatioEnd, -H, Layout.RoadX0 - Layout.PatioEnd, 2 * H), 2.16f, -1000, new Color(0.8f, 0.75f, 0.65f));
            Gfx.Tile(transform, "Floor/04", new Rect(Layout.RoadX1, -H, Layout.WorldWidth + 4f - Layout.RoadX1, 2 * H), 2.16f, -1000, new Color(0.8f, 0.75f, 0.65f));
            BuildDecor();
            BuildStreetLife();
        }

        SpriteRenderer Prop(string key, Vector2 pos, float mul, int bias = 0) =>
            Gfx.Prop(transform, key, "Other Assets/" + key, pos, Gfx.SortY(pos.y, bias), mul, new Vector2(0.5f, 0.5f), new Color(1, 1, 1, 0.2f));

        void BuildDecor()
        {
            // Vách gỗ ngăn dây chuyền và sảnh (băng chạy vào bếp qua phía trên)
            Prop("WoodWall2", new Vector2(Layout.LineEnd, -1.9f), 0.85f, 40);
            Prop("Lamp3", new Vector2(Layout.LineEnd + 0.36f, 0.15f), 0.8f, 60); // áp sát mặt tường trái

            // Dải bếp: tủ nước, tủ lon, bàn bánh kem, kệ donut chỉ để trang trí (như ảnh tham khảo)
            Prop("DrinkBox2", new Vector2(27.4f, 3.0f), 0.8f);
            Prop("BushPot1", new Vector2(28.7f, 2.4f), 0.75f);
            Prop("DrinkBox3", new Vector2(56.3f, 3.0f), 0.8f);
            Prop("CakeTable", new Vector2(60.0f, 3.0f), 0.8f);
            Prop("DonutsDisplay", new Vector2(61.4f, 3.0f), 0.8f);
            Prop("DrinkBox1", new Vector2(62.7f, 3.0f), 0.8f);
            Prop("BushPot2", new Vector2(64.2f, 2.4f), 0.75f);

            // Sảnh: cây cảnh, mái hiên + biển OPEN ở cửa vào bên phải
            Prop("BushPot2", new Vector2(27.2f, -4.5f), 0.8f);
            Prop("BushPot1", new Vector2(64.2f, -4.5f), 0.8f);
            BuildEntrance();

            // Công tắc đèn gắn trên tường gỗ phía sau, gần cửa ra vào
            Child<LightSwitch>("LightSwitch").Build(new Vector2(Layout.RestaurantEnd - 1.5f, 4.83f));
        }

        // Cổng đón khách: tường gỗ có ô cửa, mái hiên + bậc thềm ngoài cửa, biển OPEN, đèn, chậu cây, thảm chùi chân
        void BuildEntrance()
        {
            float wx = Layout.RestaurantEnd, dy = Layout.DoorY, half = Layout.DoorHalf;
            float H = Layout.HalfHeight;
            WallSegment(wx, dy + half, H);       // phần tường trên cửa
            WallSegment(wx, -H, dy - half);      // phần tường dưới cửa
            // khung cửa
            Gfx.Box(transform, "DoorFrameTop", new Vector2(wx, dy + half), new Vector2(0.55f, 0.12f), new Color(0.35f, 0.22f, 0.12f), Gfx.SortY(dy + half, Layout.GateBias + 60));
            Gfx.Box(transform, "DoorFrameBottom", new Vector2(wx, dy - half), new Vector2(0.55f, 0.12f), new Color(0.35f, 0.22f, 0.12f), Gfx.SortY(dy - half, Layout.GateBias + 60));

            // Thảm trong cửa — ô cửa — bậc thềm ngoài cửa nối liền nhau, cùng chiều cao ô cửa
            float doorH = half * 2f;
            PropFit("ShoesCarpet1", new Vector2(wx - 0.3f, dy), new Vector2(0.62f, doorH - 0.08f), Gfx.SortY(dy, -400), false);
            Gfx.Box(transform, "Threshold", new Vector2(wx, dy), new Vector2(0.5f, doorH - 0.1f), new Color(0.5f, 0.33f, 0.2f), Gfx.SortY(dy, -399));
            PropFit("Stair1", new Vector2(wx + 0.6f, dy - 0.4f), new Vector2(0.72f, doorH), Gfx.SortY(dy, -350), true);
            PropFit("Canov3", new Vector2(wx + 0.22f, dy + 0.04f), new Vector2(0.46f, doorH + 0.35f), Gfx.SortY(dy, Layout.GateBias + 80), true); // mái hiên áp tường
            // Đèn gắn tường hai bên cửa, chao đèn hướng ra đường
            Prop("Lamp2", new Vector2(wx + 0.3f, dy + half + 0.3f), 0.7f, Layout.GateBias + 70);
            Prop("Lamp2", new Vector2(wx + 0.3f, dy - half - 0.15f), 0.7f, Layout.GateBias + 70);
            // Biển Mở cửa / Đóng cửa ngay trên mái hiên (đổi chữ + màu theo trạng thái)
            var sign = new GameObject("OpenSign").AddComponent<OpenSign>();
            sign.transform.SetParent(transform, false);
            sign.transform.position = new Vector2(wx + 1.0f, dy + half + 0.45f);
            sign.Build(Gfx.SortY(dy + half + 0.45f, Layout.GateBias + 90));
            Prop("BushPot1", new Vector2(wx + 1.3f, dy + half - 0.15f), 0.65f);
            Prop("BushPot2", new Vector2(wx + 1.3f, dy - half - 0.05f), 0.65f);
            Prop("BushPot1", new Vector2(wx - 0.55f, 3.9f), 0.6f);
            BuildShopSign(wx, dy + half + 1.5f);
        }

        // Biển hiệu quán: bảng vàng viền cam (OpenBox) kéo dài + tên quán
        void BuildShopSign(float wx, float y)
        {
            var root = new GameObject("ShopSign").transform;
            root.SetParent(transform, false);
            root.position = new Vector2(wx + 1.45f, y);
            int order = Gfx.SortY(y, Layout.GateBias + 120);
            Gfx.Box(root, "Post", new Vector2(-1.25f, -0.5f), new Vector2(0.08f, 0.9f), new Color(0.35f, 0.22f, 0.12f), order - 1);
            var board = Gfx.Pic(root, "Board", "Other Assets/OpenBox", Vector2.zero, Vector2.one, order, UIKit.Yellow);
            var bs = board.sprite.bounds.size;
            board.transform.localScale = new Vector3(2.5f / bs.x, 0.75f / bs.y, 1);
            // Chữ đậm vừa phần ruột vàng, lề đều; đổi theo ngôn ngữ (Pavilon giữ nguyên)
            var text = Gfx.Text(root, "Name", new Vector2(0, -0.035f), "", ShopSignText.Size, new Color(0.5f, 0.12f, 0.04f), order + 1);
            text.gameObject.AddComponent<ShopSignText>();
        }

        // Khu ngoài cổng: hiên + bàn ngoài trời, mặt tiền, bảng món hot, quầy giao hàng, xe cộ
        void BuildOutdoor()
        {
            Child<Patio>("Patio").Build();
            Child<Storefront>("Storefront").Build();
            Child<HotBoard>("HotBoard").Build();
            Child<DeliveryHub>("DeliveryHub").Build();
            Child<Traffic>("Traffic").Build();
            var car = Child<FarmCar>("FarmCar"); // xe đi Farm, đậu trước quán
            car.transform.position = Layout.TownCarPark;
            car.Build(false);
        }

        void BuildStreetLife()
        {
            var street = new GameObject("Street").AddComponent<Street>();
            street.transform.SetParent(transform, false);
        }

        void WallSegment(float x, float y0, float y1)
        {
            if (y1 - y0 < 0.1f) return;
            var sr = Gfx.Pic(transform, "Wall", "Other Assets/WoodWall2", new Vector2(x, (y0 + y1) / 2f), new Vector2(1f, 1f),
                Gfx.SortY(y0, Layout.GateBias + 50), new Color(0.45f, 0.3f, 0.18f));
            var size = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(0.5f / size.x, (y1 - y0) / size.y, 1);
        }

        // Đặt asset với kích thước chính xác (khít các khe như ô cửa)
        void PropFit(string key, Vector2 pos, Vector2 size, int order, bool flip)
        {
            var sr = Gfx.Pic(transform, key, "Other Assets/" + key, pos, Vector2.one, order, new Color(0.6f, 0.45f, 0.3f));
            var b = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1);
            sr.flipX = flip;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }
    }

    /// Nhãn world đổi theo ngôn ngữ.
    public class LocLabel : MonoBehaviour
    {
        public string key;
        TextMesh tm;

        void Start()
        {
            tm = GetComponent<TextMesh>();
            Refresh();
            Loc.Changed += Refresh;
        }

        void OnDestroy() => Loc.Changed -= Refresh;
        void Refresh() => tm.text = Loc.T(key).ToUpperInvariant();
    }
}

namespace PanPastry
{
    /// Người đi đường trên vỉa hè: đi lên / xuống, thỉnh thoảng dừng lại đứng chờ, nhìn quanh rồi đi tiếp.
    public class Street : MonoBehaviour
    {
        const int MaxWalkers = 5;
        static float[] Lanes => Layout.SidewalkLanes;

        class Walker
        {
            public Transform t;
            public SpriteAnimator anim;
            public string skin;
            public float speed, dir, stopTimer, nextStopY;
        }

        readonly List<Walker> walkers = new List<Walker>();
        float spawnTimer = 1f;

        void Update()
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0 && walkers.Count < MaxWalkers)
            {
                spawnTimer = Random.Range(3f, 7f);
                Spawn();
            }

            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                var w = walkers[i];
                if (w.stopTimer > 0)
                {
                    w.stopTimer -= Time.deltaTime;
                    w.anim.Play(w.skin + "StandAndWait");
                }
                else
                {
                    var p = w.t.position;
                    p.y += w.dir * w.speed * Time.deltaTime;
                    w.t.position = p;
                    // dáng đứng có chân (asset không có dáng đi quay lưng), nhún nhẹ khi bước
                    w.anim.Play(w.skin + "StandAndWait");
                    w.anim.transform.localPosition = new Vector3(0.12f, Mathf.Abs(Mathf.Sin(Time.time * 9f + i)) * 0.05f, 0);
                    if ((w.dir < 0 && p.y < w.nextStopY) || (w.dir > 0 && p.y > w.nextStopY))
                    {
                        w.stopTimer = Random.Range(1.5f, 4f);
                        w.nextStopY = w.dir < 0 ? -99f : 99f; // mỗi người dừng tối đa một lần
                    }
                    if (Mathf.Abs(p.y) > Layout.HalfHeight + 1.5f)
                    {
                        Destroy(w.t.gameObject);
                        walkers.RemoveAt(i);
                        continue;
                    }
                }
                w.anim.Order = Gfx.SortY(w.t.position.y, Layout.PeopleBias);
            }
        }

        void Spawn()
        {
            int n = Random.Range(1, 11);
            string skin = "Customer" + n.ToString("00") + "/";
            if (Art.Anim(skin + "StandAndWait") == null) return;
            const float dir = -1f; // đường một chiều: chỉ đi xuống (asset không có dáng đi quay lưng)
            var t = new GameObject("Walker").transform;
            t.SetParent(transform, false);
            t.position = new Vector2(Lanes[Random.Range(0, Lanes.Length)], Layout.StreetTopY);
            var anim = SpriteAnimator.Create(t, "Body", new Vector2(0.12f, 0), 0.8f, 0);
            anim.Speed = Random.Range(0.8f, 1.2f);
            walkers.Add(new Walker
            {
                t = t, anim = anim, skin = skin, dir = dir, speed = Layout.WalkSpeed * Random.Range(0.75f, 1.15f),
                nextStopY = Random.value < 0.5f ? Random.Range(-3f, 3f) : dir * 99f
            });
        }
    }
}

namespace PanPastry
{
    /// Tên quán trên biển hiệu, tự đổi theo ngôn ngữ và co chữ cho vừa bảng.
    public class ShopSignText : MonoBehaviour
    {
        public const float Size = 0.26f;
        const float Room = 1.9f;
        TextMesh tm;
        float baseChar;
        string last;

        void Start()
        {
            tm = GetComponent<TextMesh>();
            baseChar = tm.characterSize;
        }

        void Update()
        {
            string name = Loc.T("shop.name");
            if (name == last) return;
            last = name;
            tm.text = name;
            float w = WorldLabel.Measure(name, Size) * 1.08f; // chữ đậm rộng hơn chữ thường một chút
            tm.characterSize = w > Room ? baseChar * Room / w : baseChar;
        }
    }

    /// Biển ngoài cổng: bảng vàng viền cam (OpenBox) với chữ "MỞ CỬA / OPEN" hoặc "ĐÓNG CỬA / CLOSED".
    public class OpenSign : MonoBehaviour
    {
        const float W = 1.05f, H = 0.42f, Size = 0.17f, Room = 0.8f;
        SpriteRenderer board;
        TextMesh text;
        float baseChar;
        string last;

        public void Build(int order)
        {
            board = Gfx.Pic(transform, "Board", "Other Assets/OpenBox", Vector2.zero, Vector2.one, order, UIKit.Yellow);
            if (board.sprite != null)
            {
                var bs = board.sprite.bounds.size;
                board.transform.localScale = new Vector3(W / bs.x, H / bs.y, 1);
            }
            text = Gfx.Text(transform, "Text", new Vector2(0, -0.02f), "", Size, new Color(0.35f, 0.18f, 0.08f), order + 1);
            text.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            baseChar = text.characterSize;
        }

        void Update()
        {
            bool closed = !GameManager.I.Taking;
            string s = Loc.T(closed ? "sign.closed" : "sign.open");
            if (s == last) return;
            last = s;
            text.text = s;
            float w = WorldLabel.Measure(s, Size) * 1.08f;
            text.characterSize = w > Room ? baseChar * Room / w : baseChar;
            // Đóng cửa: bảng xám, chữ đỏ
            board.color = closed ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
            text.color = closed ? new Color(0.75f, 0.12f, 0.08f) : new Color(0.35f, 0.18f, 0.08f);
        }
    }
}
