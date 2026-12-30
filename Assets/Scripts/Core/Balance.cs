using System;
using UnityEngine;

namespace PanPastry
{
    /// Mọi con số cân bằng nằm ở đây. Đầu game cố ý chậm, độ khó khách tăng dần theo mốc doanh thu.
    public static class Balance
    {
        // Quầy bếp
        public const double StationCostGrowth = 1.15;
        public const float SpeedPerLevel = 0.05f;
        public static readonly int[] PriceMilestoneLevels = { 10, 25, 50, 100 };
        public const float PriceMilestoneMult = 1.5f;
        public const int CounterBufferBoxes = 4; // quầy giữ tối đa ~4 thùng nguyên liệu

        // Giá bán / đơn vị theo thứ tự Ingredient (Egg, Meat, Milk, Flour, Veg, Wheat, Cheese, Sausage, Custard, Potato, Butter, Raw)
        public static readonly double[] IngredientPrice = { 3, 5, 3.5, 6, 3, 2, 15, 14, 14, 3, 10, 0.5 };

        // Máy: bậc 1 sơ chế (thùng thô → nguyên liệu), bậc 2 chế biến (nguyên liệu → hàng giá trị)
        public const int MachinesPerRow = 6;
        public const float MachineSpeedPerLevel = 0.1f;
        public const double MachineUpgradeBase = 30;
        public const double MachineUpgradeGrowth = 1.22;
        public const double YieldUpgradeBase = 300;
        public const double YieldUpgradeGrowth = 3.5;
        public static readonly double[] MachineBuyBase = { 0, 250, 1000 };
        public const double MachineBuyGrowth = 2.6;
        public const double MachineSlotStep = 0.2;

        // Kho
        public const int StorageBaseCap = 500;
        public const double StorageUpgradeBase = 1000;
        public const double StorageUpgradeGrowth = 3.0;
        public const float FeedBaseInterval = 1.6f;   // kho đẩy hàng lên bếp mỗi 1,6s
        public const double FeedUpgradeBase = 120;
        public const double FeedUpgradeGrowth = 1.6;

        // Băng chuyền + pít-tông gắp + thùng
        public const float BeltBaseSpeed = 2.2f;
        public const float BeltSpeedPerLevel = 0.05f;
        public const double BeltUpgradeBase = 80;
        public const double BeltUpgradeGrowth = 1.3;
        public const float GrabBaseInterval = 0.6f;
        public const float GrabPerLevel = 0.1f;
        public const double GrabUpgradeBase = 90;
        public const double GrabUpgradeGrowth = 1.4;

        // Đoàn xe tải thuê: chở thùng thô tới đầu băng
        public const float TruckBaseInterval = 12f;   // mỗi xe một chuyến / 12s
        public const float TruckSpeedPerLevel = 0.1f;
        public const int TruckBaseCrates = 30;
        public const int YardBaseCap = 80;
        public const double CrateCost = 0.3;          // giá nhập 1 thùng thô (trả khi xe đổ hàng)
        public const int MaxTrucks = 6;
        public const double TruckHireBase = 400;
        public const double TruckHireGrowth = 2.8;
        public const double TruckSpeedCostBase = 100;
        public const double TruckSpeedCostGrowth = 1.35;
        public const double TruckCapCostBase = 120;
        public const double TruckCapCostGrowth = 1.45;

        // Khởi đầu
        public const double StartMoney = 200;            // đủ nhập thùng + mở máy đầu, chưa đủ thuê người: ông chủ tự làm
        public const float RatingStart = 2.5f;

        // Ông chủ (người chơi điều khiển)
        public const float OwnerSpeed = 4.8f, OwnerReach = 1.0f, OwnerOrderTime = 0.8f;
        public const int OwnerCarry = 2;
        public static double ChefCost(int chefsHired) => 150 * Math.Pow(1.5, chefsHired);

        // Nhân viên
        public const float WaiterBaseSpeed = 3f;
        public const float WaiterSpeedPerLevel = 0.08f;
        public const double WaiterSpeedCostBase = 100;
        public const double WaiterSpeedCostGrowth = 1.25;
        public const double WaiterHireBase = 180;
        public const double WaiterHireGrowth = 1.55;   // người sau chỉ đắt hơn người trước ~55%
        public const int MaxWaiters = 8;
        public const int WaiterCarry2Level = 10;
        public const int HireUnlockMilestones = 2; // đạt mốc 1K và 10K

        // Sảnh
        public const int StartTables = 2;
        public const int MaxTables = 12; // 6 cột × 2 hàng, bàn 4 chỗ
        public const double TableBase = 250;
        public const double TableGrowth = 1.7;
        public const int QueueCap = 6;

        // Khách
        public const float SpawnIntervalAt1Star = 10f;
        public const float SpawnIntervalAt5Star = 4f;
        public const float QueuePatience = 40f;
        public const float SeatPatience = 35f;
        public const float PatiencePerStar = 0.9f;
        public const float ReadMenuTime = 3f;
        public const float TakeOrderTime = 1.5f;
        public const float EatTime = 4f;
        public const float TipRate = 0.2f;
        public const float TipFastFraction = 0.5f;
        public const float PreferMatchChance = 0.8f;
        public const float RatingLoss = 0.05f;
        public const float RatingGain = 0.012f;      // phục vụ nhanh + đúng khẩu vị
        public const float RatingGainSlow = 0.3f;    // phục vụ chậm / sai khẩu vị chỉ được 30%
        public const float VipMinRating = 4f;
        public const float VipChance = 0.15f;
        public const float VipPayMult = 2f;
        public const float VipPatienceMult = 0.6f;

        // Độ khó theo mốc doanh thu: mốc 0 khách thưa + kiên nhẫn, tăng dần tới mức chuẩn
        public const float EarlySpawnMult = 1.6f, EarlySpawnStep = 0.15f;
        public const float EarlyPatienceMult = 1.5f, EarlyPatienceStep = 0.1f;

        // Cao điểm
        public const float RushSpawnMult = 2f;
        public const float RushPatienceMult = 0.75f;
        public const float RushPerfectBonus = 0.5f;

        // Tiến trình
        public const double OfflineMaxSeconds = 7200;
        public const double MilestoneRewardFraction = 0.2;

        public static double StationUpgradeCost(DishDef d, int level) =>
            Math.Max(15, d.price * 4) * Math.Pow(StationCostGrowth, level - 1);

        public static float StationTime(DishDef d, int level) => d.time / (1f + SpeedPerLevel * (level - 1));

        public static int CounterBuffer(DishDef d, int boxUnits) => Math.Max(d.supplies * 2, boxUnits * CounterBufferBoxes);

        public static float PriceMult(int level)
        {
            float m = 1f;
            foreach (var l in PriceMilestoneLevels) if (level >= l) m *= PriceMilestoneMult;
            return m;
        }

        public static int NextPriceMilestone(int level)
        {
            foreach (var l in PriceMilestoneLevels) if (level < l) return l;
            return -1;
        }

        public static float MachineTime(Recipe r, int level) => r.time / (1f + MachineSpeedPerLevel * (level - 1));
        public static double MachineUpgradeCost(int tier, int level) => MachineUpgradeBase * tier * Math.Pow(MachineUpgradeGrowth, level - 1);
        /// Sản lượng: mỗi cấp ×2 số hàng ra
        public static int YieldMult(int level) => 1 << Mathf.Clamp(level - 1, 0, 16);
        public static double YieldUpgradeCost(int tier, int level) => YieldUpgradeBase * tier * Math.Pow(YieldUpgradeGrowth, level - 1);
        public static double MachineBuyCost(int tier, int ownedInTier, int index) =>
            MachineBuyBase[tier] * Math.Pow(MachineBuyGrowth, Math.Max(0, ownedInTier - 1)) * (1 + MachineSlotStep * index);

        public static int StorageCap(int level) => StorageBaseCap * (1 << Mathf.Clamp(level - 1, 0, 16));
        public static double StorageUpgradeCost(int level) => StorageUpgradeBase * Math.Pow(StorageUpgradeGrowth, level - 1);
        public static float FeedInterval(int level) => FeedBaseInterval / (1f + 0.15f * (level - 1));
        public static double FeedUpgradeCost(int level) => FeedUpgradeBase * Math.Pow(FeedUpgradeGrowth, level - 1);

        public static float BeltSpeed(int level) => BeltBaseSpeed * (1f + BeltSpeedPerLevel * (level - 1));
        public static double BeltUpgradeCost(int level) => BeltUpgradeBase * Math.Pow(BeltUpgradeGrowth, level - 1);
        public static float GrabInterval(int level) => GrabBaseInterval / (1f + GrabPerLevel * (level - 1));
        public static double GrabUpgradeCost(int level) => GrabUpgradeBase * Math.Pow(GrabUpgradeGrowth, level - 1);

        public static float TruckDriveSpeed(int level) => 5f * (1f + TruckSpeedPerLevel * (level - 1));
        public static float TruckInterval(int level, int trucks) =>
            TruckBaseInterval / (1f + TruckSpeedPerLevel * (level - 1)) / Mathf.Max(1, trucks);
        public static int TruckCrates(int level) => TruckBaseCrates + 8 * (level - 1);
        public static int YardCap(int level) => YardBaseCap + 30 * (level - 1);
        /// Vựa đẩy 1 thùng lên băng mỗi YardFeedInterval giây (khi máy còn cần)
        public static float YardFeedInterval(int level) => 0.22f / (1f + 0.15f * (level - 1));
        public static double YardFeedCost(int level) => 60 * Math.Pow(1.35, level - 1);
        public static double TruckHireCost(int count) => TruckHireBase * Math.Pow(TruckHireGrowth, count - 1);
        public static double TruckSpeedCost(int level) => TruckSpeedCostBase * Math.Pow(TruckSpeedCostGrowth, level - 1);
        public static double TruckCapCost(int level) => TruckCapCostBase * Math.Pow(TruckCapCostGrowth, level - 1);

        public static float WaiterSpeed(int level) => WaiterBaseSpeed * (1f + WaiterSpeedPerLevel * (level - 1));
        public static double WaiterSpeedCost(int level) => WaiterSpeedCostBase * Math.Pow(WaiterSpeedCostGrowth, level - 1);
        public static double WaiterHireCost(int count) => WaiterHireBase * Math.Pow(WaiterHireGrowth, count - 1);
        public static int WaiterCarry(int level) => level >= WaiterCarry2Level ? 3 : 2;

        public static double TableCost(int count) => TableBase * Math.Pow(TableGrowth, count - StartTables);

        // ----- Thu hút khách -----
        public const float SignBonus = 0.12f, DecorBonus = 0.15f, HotBonus = 0.3f, HotDishChance = 0.5f;
        public const int MaxSign = 10, MaxDecor = 5;
        public static double SignCost(int level) => 300 * Math.Pow(1.9, level);
        public static double DecorCost(int level) => 900 * Math.Pow(2.3, level);
        /// Khách theo đoàn: từ 3.5⭐ có nhóm 2, từ 4.5⭐ nhóm tới 4 người.
        public static int GroupSize(float rating)
        {
            if (rating < 3.5f || UnityEngine.Random.value > 0.35f) return 1;
            return rating < 4.5f ? 2 : UnityEngine.Random.Range(2, 5);
        }
        // Khu ngoài trời
        public const int MaxPatioTables = 4;
        public const double PatioUnlockCost = 3000;
        public static double PatioTableCost(int n) => 1200 * Math.Pow(1.9, n);
        // Đơn online / giao hàng
        public const double OnlineUnlockCost = 1500;
        public const float OnlinePatience = 80f;
        public const double DeliveryPayMult = 1.15;
        public const int MaxTicketsCap = 5;
        public static float OnlineInterval(int level) => 28f / (1f + 0.12f * (level - 1));
        public static int MaxTickets(int level) => Math.Min(MaxTicketsCap, 2 + (level - 1) / 3);
        public static double OnlineUpgradeCost(int level) => 400 * Math.Pow(1.6, level - 1);

        /// Nhiều ghế hơn → khách đến dày hơn (8 ghế là mức chuẩn).
        public static float SpawnInterval(float rating, int milestones, int seats) =>
            Mathf.Lerp(SpawnIntervalAt1Star, SpawnIntervalAt5Star, (rating - 1f) / 4f)
            * Mathf.Clamp(8f / Mathf.Max(1, seats), 0.45f, 1.4f)
            * Mathf.Max(1f, EarlySpawnMult - EarlySpawnStep * milestones);

        public static float PatienceMult(float rating, int milestones) =>
            Mathf.Pow(PatiencePerStar, Mathf.Floor(rating) - 1f)
            * Mathf.Max(1f, EarlyPatienceMult - EarlyPatienceStep * milestones);

        public static double MilestoneValue(int index) => 1000 * Math.Pow(10, index);
    }
}
