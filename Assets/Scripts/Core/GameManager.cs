using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PanPastry
{
    [Serializable]
    public class LevelEntry
    {
        public string id;
        public int level;
    }

    /// Một số đo theo id (thâm niên nhân sự, độ hao mòn thiết bị) — tính bằng phút.
    [Serializable]
    public class KeyTime
    {
        public string id;
        public float minutes;
    }

    [Serializable]
    public class MachineEntry
    {
        public int slot;          // 0..5: hàng máy sơ chế; 6..11: hàng máy chế biến
        public int recipe = 1;    // RecipeDB id
        public int level = 1;     // tốc độ
        public int yieldLevel = 1; // sản lượng ×2 mỗi cấp
    }

    [Serializable]
    public class GameState
    {
        public double money = Balance.StartMoney;
        public float rating = Balance.RatingStart;
        public List<MachineEntry> machines = new List<MachineEntry>();
        public List<int> stock = new List<int>();       // hàng trong kho theo Ingredient
        public int storageLevel = 1;
        public int feedLevel = 1;
        public List<int> routes = new List<int>();      // ngã tư: hướng từng loại hàng (-1 = mặc định)
        public List<int> routesTop = new List<int>();   // vòng xoay tầng 1
        public List<int> routesKitchen = new List<int>(); // vòng xoay trục bếp
        public int yardCrates = 8;                      // thùng thô đang chất ở vựa
        public bool truckPaused;                        // tạm dừng nhập thùng
        public int yardFeedLevel = 1;                   // tốc độ xuất thùng từ vựa lên băng
        public bool shopClosed;                         // nhà hàng đóng cửa: không đón khách mới
        public bool lightsOn;                           // công tắc đèn trong nhà hàng (LightSwitch)
        public int signLevel, decorLevel;               // mặt tiền: biển quảng cáo + trang trí
        public bool patioOpen;                          // đã mở khu ngoài trời
        public int patioTables;
        public bool onlineUnlocked, onlineOn;           // đơn online / giao hàng
        public int onlineLevel = 1;
        public double revenueDelivery;
        public bool tutorialDone;
        public string hotDishId = "";                   // món hot người chơi chọn ("" = tắt)
        public bool adsOn = true;                       // biển quảng cáo đang bật
        public int beltLevel = 1;
        public int grabLevel = 1;
        public int truckCount = 1;
        public int truckSpeedLevel = 1;
        public int truckCapLevel = 1;
        public List<string> unlocked = new List<string>();
        public List<LevelEntry> levels = new List<LevelEntry>();
        public int waiterCount = 1;
        public List<int> waiterZones = new List<int>(); // khu phục vụ từng bồi bàn: 0 mọi nơi, 1 trong quán, 2 ngoài hiên
        public List<string> chefs = new List<string>(); // quầy đã thuê đầu bếp (theo id món)
        public List<string> closedDishes = new List<string>(); // bếp người chơi tạm đóng (khách không gọi món đó; đầu bếp vẫn nhận lương)
        public bool staffInit;                          // đã thiết lập nhân sự khởi đầu (bản lưu cũ: cho đủ đầu bếp)

        // Chất lượng phục vụ (cho bảng xếp hạng)
        public int servedCount, angryCount, fastCount;  // khách ăn xong / bỏ về / phục vụ nhanh + đúng khẩu vị
        public double waitSum;                          // tổng giây chờ từ lúc ngồi tới lúc ăn
        public List<double> scoreLog = new List<double>(); // giá trị quán theo thời gian (biểu đồ bảng xếp hạng, Ranking.Tick)
        public long firstPlayUnix;                      // lúc bắt đầu chơi (đối thủ trong bảng xếp hạng tiến bộ theo)
        public string owner = "";                       // bản lưu này của ai (AccountManager.StampFor)
        public string shopName = "";                    // tên nhà hàng người chơi đặt (hiện trên bảng xếp hạng)

        // Kinh tế: phá sản, vay, hợp đồng Farm
        public long bankruptUnix;                       // lúc phá sản (0 = không)
        public double loanBalance;                      // nợ còn lại
        public double loanRate;                         // lãi mỗi ngày của khoản vay hiện tại (0 = bản lưu cũ: 10%)
        public long loanLastUnix;                       // lần tính lãi gần nhất
        public int contract;                            // hợp đồng thùng thô: 0 thường, 1 sỉ, 2 gấp
        public float farmRep = 30f;                     // uy tín với Farm 0..100
        // Làm thuê ở Farm
        public int farmJob = -1;                        // -1 chưa có việc; 0 trồng trọt, 1 chăn nuôi, 2 đóng thùng
        public double farmWageOwed;                     // lương chưa lĩnh
        public bool atFarm;                             // ông chủ đang ở Farm
        public bool farmUnlocked;                       // Farm đã mở (phá sản hoặc đạt cột mốc)
        public int farmBasket;                          // nông sản đang mang trong giỏ (bán ở sạp chợ)
        public List<int> farmQuests = new List<int>();  // nhiệm vụ Farm: mỗi cái 3 số (loại, cần, đã làm)
        public int farmTasks;                           // số việc đã làm ở Farm (tay nghề → tăng lương)
        public int farmWarnings;                        // số lần bị cảnh cáo làm chậm (đủ 3 → đuổi việc)
        public int farmStreak;                          // việc làm liên tục không bị cảnh cáo (đủ 20 → xoá 1 cảnh cáo)
        public bool farmOwned;                          // đã mua lại Farm (việc ở Farm thành doanh thu, được thuê nhân công)
        public List<int> farmHands = new List<int>();   // khu đã thuê nhân công (xem FarmEstate.PostKeys)
        public List<int> farmZones = new List<int>();   // chủ Farm: các khu đã mở khoá (cùng chỉ số với FarmEstate.PostKeys)
        public List<int> farmStock = new List<int>();   // chủ Farm: tồn kho từng khu — số vật nuôi / hạt hoa / khúc gỗ
        public List<int> farmSeeds = new List<int>();   // chủ Farm: hạt giống từng loại cây (FarmGoods.Crops)
        public List<int> farmCrop = new List<int>();    // chủ Farm: loại cây đang trồng ở từng ruộng (theo chỉ số khu)
        public List<int> farmLevels = new List<int>();  // chủ Farm: cấp nâng cấp từng loại nông sản (FarmGoods)
        public List<int> farmStore = new List<int>();   // chủ Farm: kho nông sản chờ bán (theo FarmGoods)
        public List<int> farmAuto = new List<int>();    // chủ Farm: bật tự mua giống / gỗ khi hết (theo FarmGoods, 1 = bật)
        public List<int> farmCrew = new List<int>();    // chủ Farm: người làm ở từng khu (chỉ số FarmWorkers, -1 = trống)
        public double farmEarned, farmSpent;            // chủ Farm: tổng thu / tổng chi riêng của Farm (sổ doanh thu tách nhánh)
        public List<KeyTime> tenure = new List<KeyTime>(); // (bản lưu cũ) thâm niên theo phút → đổi sang số lần tăng lương trong staff
        // Thời gian + nhân sự
        public double clock = GameClock.DayStart;       // số giờ game đã trôi qua kể từ 0:00 ngày 1
        public List<StaffEntry> staff = new List<StaffEntry>(); // hồ sơ từng người: ca làm, tăng lương, tâm trạng
        public int payMode;                             // kỳ trả lương (Crew.PayDays)
        public int lastPayDay;                          // ngày trả lương gần nhất
        public double wagesDue, billsDue;               // lương / tiền nhà, điện đã phát sinh chưa trả
        public double debtDue;                          // hạn bù tiền âm (giờ game, 0 = không âm)
        public double paidWages;                        // lương đã trả ở lần chốt sổ gần nhất
        public int reportDay;                           // báo cáo cuối ngày chờ xem (0 = không có)
        public List<double> dayBook = new List<double>(), lastBook = new List<double>(); // sổ hôm nay / hôm qua (Ledger)
        public List<KeyTime> wear = new List<KeyTime>();   // hao mòn từng thiết bị (phút chạy) → cần sửa
        public int waiterSpeedLevel = 1;
        public int tableCount = Balance.StartTables;
        public int milestonesReached;

        // Chỉ số cho leaderboard sau này (Docs mục 6.7)
        public double revenueOnline;
        public double revenueOffline;
        public double bestRevenuePerMinute;
        public int perfectRushStreak;
        public int bestPerfectRushStreak;

        public double incomeRate; // tiền/giây ở nhịp thường, dùng tính offline
        public long lastSaveUnix;

        public double TotalRevenue => revenueOnline + revenueOffline;

        public MachineEntry GetMachine(int slot)
        {
            foreach (var e in machines) if (e.slot == slot) return e;
            return null;
        }

        public int Stock(Ingredient ing)
        {
            while (stock.Count < IngredientDB.All.Length) stock.Add(0);
            return stock[(int)ing];
        }

        public void AddStock(Ingredient ing, int units)
        {
            Stock(ing);
            stock[(int)ing] = Math.Max(0, stock[(int)ing] + units);
        }

        public int StockTotal()
        {
            int n = 0;
            foreach (var i in IngredientDB.All) n += Stock(i);
            return n;
        }

        public int GetLevel(string id)
        {
            foreach (var e in levels) if (e.id == id) return e.level;
            return 1;
        }

        public void SetLevel(string id, int level)
        {
            foreach (var e in levels) if (e.id == id) { e.level = level; return; }
            levels.Add(new LevelEntry { id = id, level = level });
        }
    }

    public class GameManager : MonoBehaviour
    {
        // Mỗi tài khoản một bản lưu riêng; chưa đăng nhập thì dùng bản lưu "khách" (v5).
        // Chủ của bản lưu được chốt lúc nạp: dù tài khoản đổi giữa chừng cũng không bao giờ ghi sang ô của người khác.
        string user;
        bool retired;
        /// Thời điểm của bản lưu lúc nạp (so với bản trên mây).
        public long LoadedUnix { get; private set; }
        /// Thế giới này sắp bị thay: thôi chạy và thôi lưu.
        public void Retire() { retired = true; if (this != null) enabled = false; }

        public static GameManager I { get; private set; }
        public GameState S { get; private set; }

        public event Action<DishDef> DishUnlocked;
        public event Action StaffChanged;
        public event Action TablesChanged;

        public string StartupMessage;

        float saveTimer, rateTimer, sessionTime;
        double rateAccum, rushRevenue, windowSum;
        int rushAngry;
        bool inRush;
        readonly Queue<KeyValuePair<float, double>> window = new Queue<KeyValuePair<float, double>>();

        public bool InRush => inRush;
        /// Nhà hàng đang đón khách: người chơi để mở cửa và đang trong giờ 6:00–24:00.
        public bool Taking => !S.shopClosed && !GameClock.Night(S);
        public double RevenuePerMinute => sessionTime >= 60f ? windowSum : windowSum * 60f / Mathf.Max(10f, sessionTime);
        // 2 bồi bàn đầu thuê được ngay (ông chủ cần người phụ); từ người thứ 3 cần đạt mốc doanh thu
        public bool HireUnlocked => S.waiterCount < 2 || S.milestonesReached >= Balance.HireUnlockMilestones;
        public double NextMilestone => Balance.MilestoneValue(S.milestonesReached);
        public double PrevMilestone => S.milestonesReached == 0 ? 0 : Balance.MilestoneValue(S.milestonesReached - 1);

        void Awake()
        {
            I = this;
            Load();
            AccountManager.WorldLoaded();
        }

        void Start()
        {
            CheckMilestones();
            gameObject.AddComponent<NightSky>(); // trời sáng / tối theo giờ
            AccountManager.RestoreOnStart(); // đang đăng nhập: đồng bộ với bản lưu trên mây
        }

        void Update()
        {
            float dt = Time.deltaTime;
            sessionTime += dt;
            Economy.Tick(S, dt); // lương, tiền điện, lãi vay, phá sản

            Ranking.Tick(S, dt);

            // Cao điểm theo giờ trong ngày (bữa trưa, bữa tối); đóng cửa thì không có
            bool rushNow = Taking && GameClock.RushNow(S);
            if (rushNow && !inRush)
            {
                inRush = true;
                rushRevenue = 0;
                rushAngry = 0;
                Hud.I?.Toast(Loc.T("rush.start"), Zone.Hall);
                AudioManager.Play("rush_start");
            }
            else if (!rushNow && inRush)
            {
                inRush = false;
                EndRush();
            }

            while (window.Count > 0 && window.Peek().Key < sessionTime - 60f) windowSum -= window.Dequeue().Value;
            if (sessionTime >= 60f && windowSum > S.bestRevenuePerMinute) S.bestRevenuePerMinute = windowSum;

            rateTimer += dt;
            if (rateTimer >= 10f)
            {
                if (!inRush)
                {
                    double rate = rateAccum / rateTimer;
                    S.incomeRate = S.incomeRate <= 0 ? rate : S.incomeRate * 0.8 + rate * 0.2;
                }
                rateAccum = 0;
                rateTimer = 0;
            }

            saveTimer += dt;
            if (saveTimer >= 10f) { saveTimer = 0; Save(); }

            if (Application.isEditor && Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
                ResetSave();
        }

        void EndRush()
        {
            if (rushAngry == 0 && rushRevenue > 0)
            {
                double bonus = rushRevenue * Balance.RushPerfectBonus;
                S.money += bonus;
                S.perfectRushStreak++;
                S.bestPerfectRushStreak = Math.Max(S.bestPerfectRushStreak, S.perfectRushStreak);
                Hud.I?.Toast(Loc.F("rush.perfect", Fmt.Num(bonus)));
                AudioManager.Play("rush_perfect");
            }
            else
            {
                S.perfectRushStreak = 0;
                Hud.I?.Toast(Loc.F("rush.summary", Fmt.Num(rushRevenue), rushAngry));
                AudioManager.Play("rush_end");
            }
        }

        public bool TrySpend(double cost) => TrySpend(cost, false);

        /// Chi tiêu của Farm (giống, vật nuôi, mở khu, thuê người, nâng cấp) — ghi riêng vào nhánh Farm.
        public bool TrySpendFarm(double cost, bool silent = false)
        {
            if (!TrySpend(cost, silent)) return false;
            Ledger.Add(Ledger.FarmOut, cost);
            S.farmSpent += cost;
            return true;
        }

        public bool TrySpend(double cost, bool silent)
        {
            if (S.money + 1e-6 < cost) return false;
            S.money -= cost;
            if (cost > 0) Hud.I?.MoneySpend(cost);
            return true;
        }

        public void Earn(double amount, Vector3 worldPos) => Earn(amount, worldPos, false);

        /// farm: khoản thu của Farm (tách riêng trong sổ doanh thu).
        public void Earn(double amount, Vector3 worldPos, bool farm)
        {
            Ledger.Add(farm ? Ledger.FarmIn : Ledger.RestIn, amount);
            if (farm) S.farmEarned += amount;
            // đang nợ ngân hàng: một phần khoản thu tự trả nợ
            S.money += amount - Economy.TakeRepayment(S, amount);
            S.revenueOnline += amount;
            rateAccum += amount;
            window.Enqueue(new KeyValuePair<float, double>(sessionTime, amount));
            windowSum += amount;
            if (inRush) rushRevenue += amount;
            FloatingText.SpawnMoney(worldPos, amount);
            CheckMilestones();
        }

        void CheckMilestones()
        {
            while (S.TotalRevenue >= NextMilestone)
            {
                double value = NextMilestone;
                S.milestonesReached++;
                double reward = value * Balance.MilestoneRewardFraction;
                S.money += reward;
                Hud.I?.Toast(Loc.F("milestone.reached", Fmt.Num(value), Fmt.Num(reward)));
                AudioManager.Play("jingle_milestone");
                if (S.milestonesReached == Balance.HireUnlockMilestones) StaffChanged?.Invoke();
            }
        }

        /// Tăng đánh giá chậm, càng gần 5⭐ càng khó lên; giảm (khách bỏ về) giữ nguyên.
        public void CustomerSatisfied(bool excellent)
        {
            float gain = Balance.RatingGain * (excellent ? 1f : Balance.RatingGainSlow)
                         * Mathf.Clamp01((5.2f - S.rating) / 2.5f);
            S.rating = Mathf.Min(5f, S.rating + gain);
        }

        public void CustomerLeftAngry()
        {
            S.rating = Mathf.Max(1f, S.rating - Balance.RatingLoss);
            if (inRush) rushAngry++;
        }

        public bool IsUnlocked(DishDef d) => S.unlocked.Contains(d.id);

        /// Khách gọi được món này: đã mở, bếp không tạm đóng, còn nguyên liệu và đầu bếp quầy đó đang trong ca.
        public bool Orderable(DishDef d)
        {
            if (!IsUnlocked(d) || S.closedDishes.Contains(d.id)) return false;
            if (World.I != null) foreach (var c in World.I.Counters) if (c.Dish == d) return !c.OutOfStock && !c.Broken && c.Staffed;
            return true;
        }

        // ----- Thu hút khách -----
        /// Món hot do người chơi chọn ở bảng "Món hot" (đóng cửa thì không tính).
        public DishDef HotDish
        {
            get
            {
                if (string.IsNullOrEmpty(S.hotDishId) || !Taking) return null;
                var d = DishDB.All.Find(x => x.id == S.hotDishId);
                return d != null && IsUnlocked(d) ? d : null;
            }
        }

        public void SetHotDish(DishDef d)
        {
            S.hotDishId = d != null ? d.id : "";
            if (d != null) Hud.I?.Toast(Loc.F("ui.hot_toast", d.Name), Zone.Hall);
        }

        /// Hệ số thu hút: biển quảng cáo (khi bật) + trang trí + món hot (khi chọn).
        public float Attraction => 1f + (S.adsOn ? Balance.SignBonus * S.signLevel : 0f) + Balance.DecorBonus * S.decorLevel
                                   + (HotDish != null ? Balance.HotBonus : 0f);

        /// Chọn món: món hot hay được gọi hơn; còn lại ưu tiên đúng khẩu vị (pref null = bất kỳ).
        public DishDef PickDish(Cuisine? pref)
        {
            if (HotDish != null && Orderable(HotDish) && UnityEngine.Random.value < Balance.HotDishChance) return HotDish;
            var all = new List<DishDef>();
            var preferred = new List<DishDef>();
            bool anyOpen = false;
            foreach (var d in DishDB.All) anyOpen |= Orderable(d);
            foreach (var d in DishDB.All)
            {
                // bếp đóng / hết nguyên liệu: khách không gọi món đó (mọi bếp đều đóng thì gọi như thường)
                if (!IsUnlocked(d) || (anyOpen && !Orderable(d))) continue;
                all.Add(d);
                if (pref.HasValue && d.cuisine == pref.Value) preferred.Add(d);
            }
            if (all.Count == 0) return null;
            var pool = preferred.Count > 0 && UnityEngine.Random.value < Balance.PreferMatchChance ? preferred : all;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        public void Unlock(DishDef d)
        {
            if (IsUnlocked(d)) return;
            S.unlocked.Add(d.id);
            DishUnlocked?.Invoke(d);
            AudioManager.Play("jingle_unlock");
        }

        public void NotifyStaffChanged() => StaffChanged?.Invoke();
        public void NotifyTablesChanged() => TablesChanged?.Invoke();

        void Load()
        {
            user = AccountManager.CurrentUser;
            string json = AccountManager.LoadSlot();
            S = string.IsNullOrEmpty(json) ? new GameState() : JsonUtility.FromJson<GameState>(json);
            LoadedUnix = S.lastSaveUnix;
            if (user.Length == 0) S.shopName = ""; // tên quán chỉ đặt được khi có tài khoản
            foreach (var d in DishDB.All)
                if (d.unlockCost <= 0 && !S.unlocked.Contains(d.id)) S.unlocked.Add(d.id);
            // Khởi đầu: sơ chế Trứng + Lúa mì, chế biến Lúa mì → Bột (cho Trứng ốp la + Bánh mì)
            if (S.machines.Count == 0)
            {
                S.machines.Add(new MachineEntry { slot = 0, recipe = RecipeDB.IdOf(Ingredient.Egg) });
                S.machines.Add(new MachineEntry { slot = 1, recipe = RecipeDB.IdOf(Ingredient.Wheat) });
                S.machines.Add(new MachineEntry { slot = Balance.MachinesPerRow, recipe = RecipeDB.IdOf(Ingredient.Flour) });
            }

            // Nhân sự khởi đầu: người chơi mới tự làm (chưa có đầu bếp, chưa có bồi bàn);
            // bản lưu cũ giữ nguyên như trước (mọi quầy đã mở đều có đầu bếp)
            if (!S.staffInit)
            {
                S.staffInit = true;
                if (string.IsNullOrEmpty(json)) S.waiterCount = 0;
                else foreach (var id in S.unlocked) if (!S.chefs.Contains(id)) S.chefs.Add(id);
            }
            // Không có thu nhập khi đã thoát game: thoát là mọi thứ dừng hẳn
        }

        public void Save() => Save(false);

        /// Lưu trên máy; đang đăng nhập tài khoản mây thì đẩy lên mây (force: đẩy ngay, vd. khi thoát game).
        public void Save(bool force)
        {
            if (retired) return;
            S.owner = AccountManager.StampFor(user);
            S.lastSaveUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var json = JsonUtility.ToJson(S);
            PlayerPrefs.SetString(AccountManager.KeyFor(user), json);
            PlayerPrefs.Save();
            AccountManager.OnSaved(json, force);
            Ranking.Submit(S, force);
        }

        void ResetSave()
        {
            PlayerPrefs.DeleteKey(AccountManager.KeyFor(user));
            Retire(); // không để autosave ghi đè lại trước khi thoát Play
            Hud.I?.Toast(Loc.T("ui.reset"));
        }

        void OnApplicationPause(bool paused) { if (paused && enabled) Save(true); }
        // Rời khỏi game (chuyển app / thu nhỏ cửa sổ): lưu lại, thế giới đứng yên cho tới khi quay lại
        void OnApplicationFocus(bool focus) { if (!focus && enabled) Save(true); }
        void OnApplicationQuit() { if (enabled) Save(true); }
    }
}
