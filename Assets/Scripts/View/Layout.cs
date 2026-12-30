using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public enum Zone { Line, Kitchen, Hall }

    /// Bố cục: dây chuyền bên trái; nhà hàng bên phải với dải bếp phía trên, sảnh phía dưới
    /// (giống ảnh tham khảo). Thùng nguyên liệu chảy trái → phải rồi dọc tường sau bếp.
    public static class Layout
    {
        public const float WorldWidth = 89.2f;
        public const float RestaurantEnd = 70f; // tường bên phải có cửa ra vào
        public const float HalfHeight = 5.4f;

        /// Tỉ lệ vẽ asset: 100 px = 0.8 đơn vị world.
        public const float ArtScale = 0.8f;

        public const float LineEnd = 26f;          // hết khu dây chuyền / bắt đầu nhà hàng
        public const float KitchenFloorY = 1.8f;   // ranh giới dải bếp (trên) và sảnh (dưới)

        public static float ZoneCenter(Zone z) => z == Zone.Line ? 13f : z == Zone.Kitchen ? 41f : 54f;

        // ----- Khu Farm (bên trái dây chuyền): ruộng, chuồng, bàn đóng thùng, văn phòng -----
        // Farm là một bản đồ riêng (cùng scene, đặt xa phía dưới nhà hàng): mọi toạ độ Farm bên dưới là toạ độ CỤC BỘ
        // tính từ gốc FarmOrigin; đi qua lại bằng chuyển cảnh, không có lối đi bộ nối thẳng.
        public static readonly Vector2 FarmOrigin = new Vector2(0f, -60f);
        public static Vector2 FarmToWorld(Vector2 local) => local + FarmOrigin;
        public static Vector2 WorldToFarm(Vector2 world) => world - FarmOrigin;
        public const float WorldMinX = -6f;                       // mép trái bản đồ nhà hàng (sân xe tải)
        public const float FarmX0 = -67.5f, FarmX1 = -5f, FarmY0 = -13f;   // bản đồ Farm rộng ~62 × 18 đơn vị (camera kéo / đi theo); phía tây là khu mở rộng
        public const float FarmCenterX = (FarmX0 + FarmX1) / 2f;
        public static readonly Rect FarmRect = Rect.MinMaxRect(FarmX0, FarmY0, FarmX1, HalfHeight);
        public static readonly Vector2 Market = new Vector2(-31f, 0.6f);            // sạp chợ nông sản (chân sạp)
        public static readonly Rect Lake = Rect.MinMaxRect(-34f, -11.8f, -17.5f, -6.3f); // hồ câu cá (hàng dưới)
        // Bố cục như trang trại thật: bờ cỏ + bụi cây viền trên/dưới, nền đất, đường lát đá nối các khu
        //   hàng trên: cây thông + bù nhìn · nhà kho đóng thùng · ruộng 8 luống · bụi cây · nhà chủ Farm (văn phòng)
        //   đường đá ngang giữa farm
        //   hàng dưới: chuồng heo · chuồng gà · chuồng bò · ao cá · sân xe tải
        public static readonly Vector2 FarmOffice = new Vector2(-7.4f, 2.5f);      // tâm nhà (chân nhà thấp hơn 2.0)
        public static readonly Vector2 FarmGate = new Vector2(-6.6f, PathY);       // chỗ đứng khi vào game ở Farm (cạnh xe)
        // Xe đi lại nhà hàng ↔ Farm (FarmCar): chỗ đậu, chỗ đứng lên xe (lệch so với xe), mốc x chuyển cảnh, mốc x xe hiện ra khi tới
        public static readonly Vector2 TownCarPark = new Vector2(71.8f, -4.3f);     // góc dưới trái sân trước quán
        public static readonly Vector2 FarmCarPark = new Vector2(-8.9f, -4.95f);    // cuối đường đá dưới (cục bộ Farm)
        public static readonly Vector2 CarDoorOffset = new Vector2(1.65f, -0.1f);
        public const float TownCarExitX = 77.5f, TownCarEntryX = 85f, FarmCarExitX = -6.2f, FarmCarEntryX = -2.8f;
        public static readonly Vector2 PackingTable = new Vector2(-23.6f, 0.9f);   // trước cửa nhà kho
        // 2 thửa ruộng × 8 luống 2×2 ô (thẳng hàng với lưới tile): ruộng A ô x -20..-13, ruộng B ô x -44..-37; y 0..3
        /// Luống i: 0–7 ruộng phải · 8–15 ruộng trái · 16–23 ruộng tây · 24–31 ruộng bìa rừng (mỗi ruộng 4 × 2 luống).
        static readonly float[] FieldX = { -19f, -43f, -65f, -56f };
        public static Vector2 CropPlot(int i) => new Vector2(FieldX[i / 8] + (i % 4) * 2f, i % 8 < 4 ? 3f : 1f);
        public const int CropPlots = 32;
        public const float FarmRoadY = -0.5f, FarmLedgeY = 4.0f; // đường đá ngang (hàng ô y = -1); mép rừng thông phía trên
        // gà · bò · heo · gà tây · bò tây
        static readonly Vector2[] PenAt = { new Vector2(-23.0f, -2.5f), new Vector2(-17.7f, -2.5f), new Vector2(-28.4f, -2.5f), new Vector2(-61.8f, -2.5f), new Vector2(-55.8f, -2.5f) };
        public static Vector2 Pen(int i) => PenAt[i];
        public static readonly Vector2 PenSize = new Vector2(4.6f, 2.4f);
        public const int Pens = 5;
        public static readonly Rect Garden2 = Rect.MinMaxRect(-63.5f, -10.8f, -56.5f, -6.6f); // vườn hoa tây (hàng dưới, khu mở rộng)
        public static readonly Rect Pond = Rect.MinMaxRect(-15.1f, -4.3f, -9.9f, -1.0f);

        // Đường đá dọc mép dưới Farm (cục bộ), dẫn ra cổng bên phải
        public const float PathY = -4.5f, PathHalf = 0.5f; // hàng ô y = -5
        /// Bản đồ Farm kéo dài thêm xuống dưới chừng này: camera hạ xuống được để đường đá không bị hàng nút che.
        public const float ViewPadBottom = 1.3f;
        /// Vùng camera được xem trên bản đồ Farm (toạ độ thế giới).
        public static Rect FarmView => new Rect(FarmToWorld(new Vector2(FarmX0, FarmY0 - 0.6f)), new Vector2(FarmX1 - FarmX0, HalfHeight - FarmY0 + 0.6f));

        // Dây chuyền: một băng uốn lượn 3 tầng.
        //   Tầng 1 (→): thùng thô từ xe tải; máy sơ chế bên dưới gắp thùng thô, thả nguyên liệu xuống tầng 2.
        //   Tầng 2 (←): nguyên liệu; máy chế biến bên dưới gắp nguyên liệu, thả hàng chế biến xuống tầng 3.
        //   Tầng 3 (→): tới ngã rẽ → làn bếp (thang lên tường sau bếp) hoặc làn kho.
        public const float RoadEndX = 3.4f;
        // Xe tải đậu góc dưới trái, đổ thùng vào vựa ngay phía trên
        public static readonly Vector2 TruckPark = new Vector2(1.3f, -2.9f);
        public static readonly Vector2 TruckOff = new Vector2(-5f, -2.9f);
        public static readonly Vector2 ControlPanel = new Vector2(12.0f, -3.6f);

        public const float Row1Y = 3.8f, Row2Y = 1.15f, Row3Y = -1.5f, KitchenBeltY = 4.85f, LiftX = 24.6f, TrunkEndX = 54.4f;
        // Sơ đồ: mọi nhánh nối thẳng; chỗ chia hướng đặt vòng xoay (chạm để chọn hướng từng loại hàng).
        //   Làn trên cùng (cao bằng băng tường bếp) chạy ngược về đầu tầng 1.
        //   Ngã rẽ cuối tầng 3: → lên trục bếp  |  ↓ vào kho
        //   Vòng xoay trên trục bếp (góc trên): → vào bếp  |  ← làn trên về đầu băng (hàng cho máy chế biến dùng lại)
        public const float LineStartX = 1.0f, LineTurnX = 21.0f, SplitX = 22.4f, TopLoopY = KitchenBeltY;
        public static readonly Vector2 KitchenRoundabout = new Vector2(LiftX, KitchenBeltY);
        public static readonly Vector2 SplitPoint = new Vector2(SplitX, Row3Y);
        public static readonly Vector2 KitchenJoin = new Vector2(LiftX, Row3Y);      // ngã ba: nhánh bếp nhập thẳng trục bếp
        public static readonly Vector2[] MainLane =
        {
            new Vector2(LineStartX, Row1Y), new Vector2(LineTurnX, Row1Y), new Vector2(LineTurnX, Row2Y),
            new Vector2(3.4f, Row2Y), new Vector2(3.4f, Row3Y), SplitPoint
        };
        public static readonly Vector2[] TopLoopLane = { KitchenRoundabout, new Vector2(LineStartX, TopLoopY), new Vector2(LineStartX, Row1Y) };
        public static readonly Vector2[] KitchenLinkLane = { SplitPoint, KitchenJoin };
        // Kho ngay dưới ngã tư: hàng vào thẳng nóc kho; trục bếp ra cạnh phải kho, rẽ lên, gặp nhánh bếp ở ngã ba rồi lên tường bếp
        public const float StoreRoofY = -2.55f, StoreOutY = -3.6f;
        public static readonly Vector2 Warehouse = new Vector2(SplitX, -3.85f);
        public static readonly Vector2[] StoreLane = { SplitPoint, new Vector2(SplitX, StoreRoofY) };
        public static readonly Vector2[] KitchenLane =
        {
            new Vector2(SplitX + 0.7f, StoreOutY), new Vector2(LiftX, StoreOutY), new Vector2(LiftX, KitchenBeltY), new Vector2(TrunkEndX, KitchenBeltY)
        };
        // Vựa thùng thô: nhà kho nhỏ ngay dưới điểm đầu tầng 1
        public static readonly Vector2 YardHouse = new Vector2(1.15f, 2.3f);
        public static readonly Vector2 PriceBoard = new Vector2(17.0f, -3.6f);
        public static readonly Vector2 RawBin = new Vector2(55.15f, KitchenBeltY - 0.15f);

        /// Ô máy: 0..5 hàng sơ chế (giữa tầng 1 và 2), 6..11 hàng chế biến (giữa tầng 2 và 3).
        public static Vector2 MachineSlot(int i) =>
            new Vector2(5.4f + (i % 6) * 2.9f, i < 6 ? (Row1Y + Row2Y) / 2f : (Row2Y + Row3Y) / 2f);

        // Bếp
        public static Vector2 CounterSlot(int i) => new Vector2(30.4f + i * 2.1f, 3.15f);
        public static Vector2 CounterPickup(int i) => CounterSlot(i) + new Vector2(-0.35f, -1.75f);
        public static readonly Vector2 StaffDesk = new Vector2(58.0f, 3.0f);
        public static readonly Vector2 HireSpot = new Vector2(55.3f, 2.8f); // cạnh tủ lon đỏ
        public static readonly Vector2 WaiterHome = new Vector2(42f, 1.45f);
        public const float WaiterRowY = 1.45f, WaiterRowX0 = 29.5f, WaiterRowX1 = 55.5f; // hàng chờ của bồi bàn
        public static readonly Vector2 OwnerStart = new Vector2(46f, -2.1f); // ông chủ đứng giữa sảnh lúc vào game
        /// Chỗ chờ của bồi bàn phục vụ ngoài hiên: góc hiên cạnh cửa, xếp ngang
        public static Vector2 PatioWaiterHome(int k) => new Vector2(71.3f + (k % 3) * 0.65f, 1.7f + (k / 3) * 0.9f);

        // Sảnh: 6 cột × 2 hàng bàn, hàng chờ xếp ngang dưới mép bếp (bên phải quầy nhân viên)
        public const int TableColumns = 6;
        public const float TableColumnGap = 3.4f;
        public static Vector2 TableSlot(int i) => new Vector2(31.6f + (i % TableColumns) * TableColumnGap, i < TableColumns ? -0.6f : -3.9f);
        public static Vector2 QueueSlot(int i) => new Vector2(57.4f + i * 0.95f, 1.35f);
        public const float DoorY = -1.45f, DoorHalf = 1.1f;
        public static readonly Vector2 DoorInside = new Vector2(RestaurantEnd - 0.9f, DoorY);
        public static readonly Vector2 Entrance = new Vector2(WorldWidth + 1.5f, DoorY);
        public static readonly Vector2 DoorOutside = new Vector2(RestaurantEnd + 0.9f, DoorY);
        public const float OutsideAisleY = -2.1f; // lối đi ngoài hiên dẫn vào cửa (trùng lối giữa trong sảnh)

        // Ngoài cổng: hiên (bàn ngoài trời, quầy giao hàng) → vỉa hè → đường có xe chạy
        public const float PatioEnd = 79.5f, RoadX0 = 82.4f, RoadX1 = 87.8f;
        public static readonly Rect PatioRect = Rect.MinMaxRect(RestaurantEnd + 0.25f, -HalfHeight, PatioEnd, HalfHeight);
        public static readonly Rect RoadRect = Rect.MinMaxRect(RoadX0, -HalfHeight - 1f, RoadX1, HalfHeight + 1f);
        // Bàn ngoài trời lùi về phía vỉa hè, chừa trống khoảng trước cửa; dải dưới cùng để trống cho xe đi Farm đậu và chạy ra đường
        public static Vector2 PatioTableSlot(int i) => new Vector2(74.2f + (i % 2) * 3.2f, i < 2 ? -0.6f : 2.9f);
        // Quầy lễ tân (góc phải dải bếp, trong quán): lễ tân trực đơn online, shipper vào đây lấy món
        public static readonly Vector2 Reception = new Vector2(67.0f, 3.0f);
        public static readonly Vector2 DeliveryWaiterPos = new Vector2(66.1f, 1.3f);   // bồi bàn đặt món
        public static readonly Vector2 ReceptionFront = new Vector2(67.6f, 1.3f);      // shipper đứng chờ (xếp hàng sang phải)
        public static Vector2 BikeSpot(int i) => new Vector2(RoadX0 + 0.5f, 3.7f - i * 1.0f); // bãi đậu xe shipper
        public static readonly Vector2 SignBoard = new Vector2(79.05f, 1.0f);
        public static readonly Vector2 HotBoard = new Vector2(79.05f, -3.5f);
        public static readonly Vector2[] DecorSpots =
        {
            new Vector2(79.05f, 4.5f), new Vector2(79.05f, -0.5f), new Vector2(72.0f, 4.6f), new Vector2(70.8f, 3.2f), new Vector2(73.7f, -2.95f)
        };
        public const int CarSprites = 12;
        public const int PeopleBias = 1500; // người đang đi/đứng vẽ trên đồ đạc trong quán (dưới nhãn, thẻ giá, bong bóng)
        public const int GateBias = PeopleBias + 600; // tường, khung cửa, mái hiên, đèn, biển ở cổng: luôn trên người

        // Vỉa hè một chiều (đi từ trên xuống): các làn đi bộ và đầu / cuối đường
        public static readonly float[] SidewalkLanes = { 80.1f, 80.9f, 81.7f };
        public const float StreetTopY = HalfHeight + 1.2f, StreetBottomY = -HalfHeight - 1.2f;
        public const float WalkSpeed = 0.9f; // người đi bộ ngoài phố đi thong thả
    }

    /// Một dòng trong bảng nâng cấp. cost = null → dòng thông tin, không có nút.
    public class UpgradeOption
    {
        public Func<string> label;
        public Sprite icon;
        public Color iconColor = Color.white;
        public Func<string> value;
        public Func<double> cost;
        public Func<string> locked; // khác rỗng → khoá, hiện lý do trên nút
        public Func<bool> maxed;
        public Func<string> buttonText; // khác null: hiện chữ này thay cho giá (vd. Xoay / Chọn)
        public Action buy;
        // Bảng dạng thẻ (Văn phòng Farm): "card" = thẻ lớn, "button" = nút lớn dưới cùng; gold = thẻ nền vàng nổi bật
        public string tag;
        public bool gold;
        public Func<string> shortLabel; // chữ ngắn trên nút lớn (không có thì dùng label)
    }

    public interface ISelectable
    {
        string Title { get; }
        Zone Zone { get; }
        void GetOptions(List<UpgradeOption> list);
    }

    /// Vật chạm vào là làm ngay (vd. thẻ giá "Mua"), không mở bảng.
    public interface IClickable
    {
        void OnClick();
    }

    public static class Selection
    {
        public static event Action<Vector2> Tapped;

        public static void Select(Vector2 worldPos)
        {
            Tapped?.Invoke(worldPos);
            Component best = null;
            float bestArea = float.MaxValue;
            foreach (var c in Physics2D.OverlapPointAll(worldPos))
            {
                Component target = (Component)c.GetComponent<IClickable>() ?? (Component)c.GetComponent<ISelectable>();
                if (target == null) continue;
                float area = c.bounds.size.x * c.bounds.size.y;
                if (area < bestArea) { bestArea = area; best = target; }
            }
            if (best is IClickable click)
            {
                Hud.I.CloseSheet();
                click.OnClick();
            }
            else if (best is ISelectable sel) Hud.I.OpenSheet(sel);
            else Hud.I.CloseSheet();
        }
    }
}
