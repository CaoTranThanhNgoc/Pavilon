using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public enum StationStatus { Idle, Working, NoSupplies, Blocked }

    /// Hình quầy đầu bếp theo ảnh tham khảo: bếp trên tường, đầu bếp đứng sau quầy chữ L,
    /// khay món tròn phía trước quầy. Dùng chung cho quầy đã mở và quầy chưa mở (trắng đen).
    public static class CounterArt
    {
        public static int Tier(int level) =>
            1 + (level >= 10 ? 1 : 0) + (level >= 25 ? 1 : 0) + (level >= 50 ? 1 : 0) + (level >= 100 ? 1 : 0);

        public static readonly Vector2 ColliderSize = new Vector2(2.0f, 3.2f);
        public static readonly Vector2 ColliderOffset = new Vector2(0, -0.1f);
        public static readonly Vector2 TrayPos = new Vector2(-0.42f, -0.78f);

        /// Trả về FTable để đổi màu theo cấp.
        public static SpriteRenderer Build(Transform t, DishDef d, int order, int tier)
        {
            Gfx.Prop(t, "Stove", "Other Assets/KitchenSet", new Vector2(0, 0.95f), order - 10, 0.85f, new Vector2(1.6f, 0.9f), new Color(0.4f, 0.35f, 0.3f));
            var counter = Gfx.Prop(t, "Counter", "Other Assets/FTable" + tier, new Vector2(0, -0.3f), order, 0.75f,
                new Vector2(1.5f, 1.4f), new Color(0.9f, 0.55f, 0.3f));
            // Biển dọc trang trí xen kẽ (Display1/2) như ảnh tham khảo
            if (d.slot % 3 == 2)
                Gfx.Prop(t, "Banner", "Other Assets/Display" + (d.slot % 2 == 0 ? "1" : "2"), new Vector2(0.62f, -0.45f), order + 3, 0.6f,
                    new Vector2(0.4f, 0.9f), new Color(1f, 0.85f, 0.3f));
            Gfx.Prop(t, "Tray", "Other Assets/Display3", TrayPos, order + 4, 0.75f, new Vector2(0.8f, 0.75f), new Color(1f, 0.6f, 0.2f));
            Gfx.Food(t, "Dish", d, TrayPos + new Vector2(0, 0.03f), 0.5f, order + 5);
            return counter;
        }
    }

    /// Quầy đầu bếp: nhận thùng nguyên liệu từ băng phía trên, nấu theo đơn,
    /// đặt món lên khay trước quầy cho bồi bàn lấy.
    public class Counter : MonoBehaviour, ISelectable
    {
        const int OverloadQueue = 3;
        const float ChefScale = 0.62f;

        public DishDef Dish { get; private set; }
        public float GrabX => transform.position.x;

        StationStatus status;
        float progress;
        int stock;
        OrderItem current;
        int baseOrder, shownTier;

        SpriteRenderer counterSr, statusDot;
        SpriteAnimator chef;
        float chefX = ChefHomeX, chefTargetX = ChefHomeX, chefTimer;
        const float ChefHomeX = 0.18f, ChefMinX = -0.02f, ChefMaxX = 0.45f, ChefWalk = 0.55f;
        WorldLabel stockLabel;
        bool wasOut;
        Bar bar;
        readonly List<(SpriteRenderer sr, Material mat)> body = new List<(SpriteRenderer, Material)>();
        bool shownGray;
        float dryTime;

        /// Người chơi tạm đóng bếp (đầu bếp vẫn nhận lương; cho nghỉ việc mới thôi trả).
        public bool Closed => S.closedDishes.Contains(Dish.id);
        /// Hết nguyên liệu: quầy thiếu và kho cũng hết loại đó một lúc lâu → tạm ngưng nhận món.
        public bool OutOfStock => dryTime > 8f;
        public bool Serving => !Closed && !OutOfStock && !Broken;
        string WearId => "counter:" + Dish.id;
        /// Bếp hỏng (dùng lâu): ngưng nấu, khách không gọi món này cho tới khi sửa.
        public bool Broken => Wear.Broken(S, WearId);
        double RepairCost => 45 + 9 * Level;
        WorldTag repairTag;
        readonly List<SpriteRenderer> badges = new List<SpriteRenderer>();

        GameState S => GameManager.I.S;
        int Level => S.GetLevel(Dish.id);
        int Tier => CounterArt.Tier(Level);
        float CookTime => Balance.StationTime(Dish, Level);
        int Capacity => Balance.CounterBuffer(Dish, 4);

        public string Title => Dish.Name + " · " + Loc.F("ui.level", Level);
        public Zone Zone => Zone.Kitchen;
        public bool Starving => stock < Dish.supplies && OrderSystem.I.CountPending(Dish) > 0;

        public void Build(DishDef d)
        {
            Dish = d;
            transform.position = Layout.CounterSlot(d.slot);
            baseOrder = Gfx.SortY(transform.position.y);
            Gfx.Collider(gameObject, CounterArt.ColliderSize, CounterArt.ColliderOffset);

            shownTier = Tier;
            counterSr = CounterArt.Build(transform, d, baseOrder, shownTier);
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>()) body.Add((sr, sr.sharedMaterial)); // phần quầy (đổi xám khi đóng)
            chef = SpriteAnimator.Create(transform, "Chef", new Vector2(0.18f, 0.45f), ChefScale, baseOrder - 5);
            chef.Play("Chef/WaitForOrder1");
            // Đầu bếp tái dùng một sprite, phân cấp bằng huy hiệu sao (Docs mục 4)
            // Huy hiệu đi theo đầu bếp
            for (int i = 0; i < 3; i++)
                badges.Add(Gfx.Box(chef.transform, "Badge", new Vector2((i - 1) * 0.2f, 0.77f), new Vector2(0.15f, 0.15f),
                    new Color(1f, 0.82f, 0.2f), baseOrder - 4, true));
            chefTimer = Random.Range(0.5f, 2.5f);
            chefHere = Hired && Crew.OnShift(S, CrewId); // mở game giữa ca: đã đứng ở quầy

            bar = new Bar(transform, CounterArt.TrayPos + new Vector2(0, 0.5f), 0.8f, 0.12f, new Color(0.4f, 0.9f, 0.45f), 3001);
            statusDot = Gfx.Box(transform, "Dot", CounterArt.TrayPos + new Vector2(0.42f, 0.3f), new Vector2(0.18f, 0.18f), Color.gray, 3003, true);
            stockLabel = WorldLabel.Create(transform, "Stock", CounterArt.TrayPos + new Vector2(0f, -0.5f), WorldLabel.SizeInfo, 0.9f, 3000);
            repairTag = WorldTag.Create(transform, "Repair", new Vector2(0f, -0.1f), 1.5f);
            repairTag.Clicked = () => Wear.Repair(S, WearId, RepairCost);
            repairTag.Visible = false;

            // Chưa có đầu bếp: thẻ "Thuê đầu bếp" trên quầy + vòng sáng chỗ ông chủ đứng nấu
            chefTag = WorldTag.Create(transform, "ChefTag", new Vector2(0.15f, 1.0f), 1.5f);
            chefTag.Clicked = HireChef;
            var spot = (Vector2)Layout.CounterPickup(d.slot) - (Vector2)transform.position;
            cookSpot = Gfx.Pic(transform, "CookSpot", "UI_update/Artboard 49", spot, new Vector2(0.9f, 0.45f), -980, new Color(1f, 0.85f, 0.3f));
            cookSpot.sprite = cookSpot.sprite != null ? cookSpot.sprite : Gfx.Circle;

        }

        // ----- Đầu bếp: thuê riêng cho từng quầy; chưa thuê thì ông chủ tự nấu -----
        public bool Hired => S.chefs.Contains(Dish.id);
        string crewId;
        string CrewId => crewId ??= "chef:" + Dish.id;
        /// Đầu bếp đang đứng quầy.
        public bool HasChef => Hired && chefHere;

        bool chefHere, chefLeaving;
        Commuter chefWalk; // đang đi bộ tới / đi về

        /// Tới giờ phải có mặt: trong ca (ra khỏi nhà sớm cho kịp giờ), hoặc vừa hết ca mà còn món dở (nán lại tối đa ~1 giờ game).
        bool ChefDue => Hired && (Crew.OnShift(S, CrewId) || Crew.Soon(S, CrewId, Commute.Lead(ChefStand, Commuter.HallSpeed))
            || (chefHere && Crew.JustOff(S, CrewId, 1.2f) && OrderSystem.I.CountPending(Dish) + (current != null ? 1 : 0) > 0));
        Vector2 ChefStand => (Vector2)transform.position + new Vector2(ChefHomeX, 0.45f);

        /// Vào ca: đi bộ từ ngoài phố vào quầy. Hết ca / nghỉ việc: từ quầy đi ra khỏi quán.
        void ChefCommute()
        {
            bool due = ChefDue;
            if (chefHere)
            {
                if (due) return;
                chefHere = false;
                ChefGo((Vector2)transform.position + new Vector2(chefX, 0.45f), true);
            }
            else if (chefWalk == null) { if (due) ChefGo(Commute.Start(Dish.slot), false); }
            else if (chefLeaving == due) ChefGo(chefWalk.transform.position, !due); // đổi lịch giữa đường: quay lại
        }

        void ChefGo(Vector2 from, bool leave)
        {
            if (chefWalk == null) chefWalk = Commuter.Create(transform.parent, from, true, ChefScale, Color.white);
            chefLeaving = leave;
            if (leave) chefWalk.Go(Commute.WayOut(from, Commute.Lane(Dish.slot)), null);
            else chefWalk.Go(Commute.WayIn(from, ChefStand), () => { chefHere = true; chefX = chefTargetX = ChefHomeX; });
        }

        /// Nhận món được: chưa thuê đầu bếp (ông chủ tự nấu), đầu bếp đang trong ca, hoặc ông chủ đang đứng nấu.
        public bool Staffed => !Hired || OwnerCooking || Crew.OnShift(S, CrewId);
        float ownerUntil;
        /// Ông chủ đang đứng ở chỗ nấu (gọi mỗi khung hình khi còn đứng đó).
        public void OwnerHere() => ownerUntil = Time.time + 0.15f;
        bool OwnerCooking => Time.time < ownerUntil;
        public bool NeedsCook => current != null || (OrderSystem.I.FirstPending(Dish) != null && stock >= Dish.supplies);
        WorldTag chefTag;
        SpriteRenderer cookSpot;

        void HireChef()
        {
            if (Hired) return;
            if (!GameManager.I.TrySpend(Balance.ChefCost(S.chefs.Count))) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            S.chefs.Add(Dish.id);
            Hud.I.Toast(Loc.F("ui.chef_hired", Dish.Name), Zone.Kitchen);
        }

        public bool Accepts(int units) => stock + units <= Capacity;
        public int FreeRoom => Mathf.Max(0, Capacity - stock);

        public void Receive(int units)
        {
            stock += units;
            FloatingText.Spawn(new Vector2(GrabX, Layout.KitchenBeltY - 0.4f), "+" + units, IngredientDB.Color(Dish.ingredient), 0.3f);
        }

        void Update()
        {
            ChefCommute();
            // theo dõi hết nguyên liệu: quầy không đủ cho 1 món và kho cũng hết loại đó
            if (stock < Dish.supplies && S.Stock(Dish.ingredient) <= 0) dryTime += Time.deltaTime;
            else dryTime = 0f;
            if (current == null)
            {
                progress = 0;
                var next = OrderSystem.I.FirstPending(Dish);
                if (next == null) { status = StationStatus.Idle; return; }
                if (stock < Dish.supplies) { status = StationStatus.NoSupplies; return; }
                stock -= Dish.supplies;
                current = next;
                current.state = ItemState.Cooking;
            }

            // Chưa thuê đầu bếp: chỉ nấu khi ông chủ đứng ở chỗ nấu trước quầy
            bool chefOn = HasChef;
            if (!Broken && (chefOn || OwnerCooking))
            {
                progress += Time.deltaTime / CookTime * (chefOn ? Crew.Pace(S, CrewId) : 1f);
                Wear.Work(S, WearId, Time.deltaTime, Loc.F("repair.kitchen_of", Dish.Name));
            }
            status = OrderSystem.I.CountPending(Dish) >= OverloadQueue ? StationStatus.Blocked : StationStatus.Working;
            if (progress >= 1f)
            {
                if (current.state == ItemState.Cooking)
                {
                    OrderSystem.I.MarkReady(current, Layout.CounterPickup(Dish.slot));
                    AudioManager.PlayAt("food_ready", transform.position, 0.45f, 0.15f);
                }
                current = null;
                progress = 0;
            }
        }

        void LateUpdate()
        {
            stockLabel.Set(stock + "/" + Capacity);
            bool gray = !Serving;
            bool broken = Broken;
            repairTag.Visible = broken;
            if (broken) repairTag.Set(Loc.T("repair.tag"), Fmt.Num(RepairCost), S.money >= RepairCost);
            // hết nguyên liệu: chỉ báo một lần bằng thông báo, quầy giữ màu xám cho tới khi có hàng lại
            bool isOut = OutOfStock;
            if (isOut && !wasOut && !Closed) Hud.I?.Toast(Loc.F("kitchen.out_toast", Dish.Name), Zone.Kitchen);
            wasOut = isOut;
            if (gray != shownGray)
            {
                shownGray = gray;
                var gm = Art.GrayMaterial;
                foreach (var (sr, mat) in body)
                {
                    if (sr == null) continue;
                    if (gm != null) sr.sharedMaterial = gray ? gm : mat;
                    sr.color = gray ? (gm != null ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.55f, 0.55f, 0.55f)) : Color.white;
                }
            }
            bar.Set(progress);
            bar.Visible = status == StationStatus.Working || status == StationStatus.Blocked;
            statusDot.color = status switch
            {
                StationStatus.Working => new Color(0.3f, 0.85f, 0.35f),
                StationStatus.NoSupplies => new Color(1f, 0.8f, 0.2f),
                StationStatus.Blocked => new Color(0.95f, 0.25f, 0.2f),
                _ => new Color(0.6f, 0.6f, 0.6f)
            };
            statusDot.enabled = status != StationStatus.Idle;
            // Ô tồn kho đổi màu theo trạng thái: cam = thiếu nguyên liệu, đỏ = quá tải
            stockLabel.Bg = status switch
            {
                StationStatus.NoSupplies => new Color(0.8f, 0.5f, 0.05f, 0.92f),
                StationStatus.Blocked => new Color(0.75f, 0.15f, 0.12f, 0.92f),
                _ => WorldLabel.DarkBg
            };

            bool chefOn = HasChef;
            chef.gameObject.SetActive(chefOn);
            chefTag.Visible = !Hired;
            if (!Hired)
            {
                double cost = Balance.ChefCost(S.chefs.Count);
                chefTag.Set(Loc.T("ui.hire_chef"), Fmt.Num(cost), S.money >= cost);
            }
            // vòng chỗ nấu sáng lên khi có món chờ nấu mà chưa có đầu bếp
            cookSpot.enabled = !chefOn;
            cookSpot.color = new Color(1f, 0.85f, 0.3f, NeedsCook ? 0.45f + Mathf.Sin(Time.time * 5f) * 0.2f : 0.18f);

            int stars = Mathf.Min(3, Tier);
            MoveChef();
            chef.Play(current != null ? "Chef/Cooking" : "Chef/WaitForOrder1");
            chef.Speed = 1f + 0.25f * (stars - 1);
            for (int i = 0; i < badges.Count; i++) badges[i].enabled = i < stars;

            // Quầy đổi màu theo cấp: FTable1 → FTable5
            if (counterSr != null && Tier != shownTier)
            {
                shownTier = Tier;
                var sp = Art.Sprite("Other Assets/FTable" + shownTier);
                if (sp != null) counterSr.sprite = sp;
            }
        }

        // Đầu bếp đi qua lại trong quầy: rảnh thì đi thong thả, đang nấu thì đổi chỗ nhanh hơn (bếp ↔ khay)
        void MoveChef()
        {
            chefTimer -= Time.deltaTime;
            if (chefTimer <= 0)
            {
                bool cooking = current != null;
                chefTargetX = cooking ? (chefTargetX > ChefHomeX ? ChefMinX : ChefMaxX) : Random.Range(ChefMinX, ChefMaxX);
                chefTimer = cooking ? Random.Range(0.8f, 1.4f) : Random.Range(2f, 4f);
            }
            float prev = chefX;
            chefX = Mathf.MoveTowards(chefX, chefTargetX, ChefWalk * Time.deltaTime);
            bool walking = Mathf.Abs(chefX - prev) > 1e-5f;
            float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.03f : 0f;
            chef.transform.localPosition = new Vector3(chefX, 0.45f + bob, 0);
            if (walking) chef.Flip = chefX < prev;
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.hire_chef"),
                icon = Art.Anim("Chef/WaitForOrder1")?.frames[0],
                value = () => Loc.T(!Hired ? "ui.chef_no" : Crew.OnShift(S, CrewId) ? "ui.chef_yes" : "ui.chef_off"),
                cost = () => Balance.ChefCost(S.chefs.Count),
                maxed = () => Hired,
                buttonText = () => Hired ? Loc.T("ui.chef_have") : Fmt.Num(Balance.ChefCost(S.chefs.Count)),
                buy = () => { if (!Hired) S.chefs.Add(Dish.id); }
            });
            if (Hired) list.Add(Crew.Option(S, CrewId));
            // tạm đóng / mở lại bếp: đóng thì khách không gọi món này, đầu bếp vẫn nhận lương
            list.Add(new UpgradeOption
            {
                label = () => Loc.T(Closed ? "kitchen.reopen" : "kitchen.close"),
                icon = Art.Food(Dish),
                value = () => Loc.T(Closed ? "kitchen.closed_val" : OutOfStock ? "kitchen.out_val" : "kitchen.open_val"),
                cost = () => 0,
                buttonText = () => Loc.T(Closed ? "kitchen.reopen_btn" : "kitchen.close_btn"),
                buy = () =>
                {
                    if (Closed) S.closedDishes.Remove(Dish.id);
                    else S.closedDishes.Add(Dish.id);
                    Hud.I.Toast(Loc.F(Closed ? "kitchen.closed_toast" : "kitchen.opened_toast", Dish.Name), Zone.Kitchen);
                }
            });
            list.Add(Wear.Option(S, WearId, () => RepairCost));
            if (Hired)
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("kitchen.fire"),
                    icon = Art.Anim("Chef/WaitForOrder1")?.frames[0],
                    value = () => Loc.F("kitchen.fire_val", Fmt.Price(Crew.DayPay(S, CrewId))),
                    cost = () => 0,
                    buttonText = () => Loc.T("kitchen.fire_btn"),
                    buy = () => { Crew.Fire(S, CrewId); Hud.I.Toast(Loc.F("kitchen.fired", Dish.Name), Zone.Kitchen); Hud.I.CloseSheet(); }
                });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.speed"),
                icon = Art.Food(Dish),
                value = () => $"{Balance.StationTime(Dish, Level):0.0}s → {Balance.StationTime(Dish, Level + 1):0.0}s",
                cost = () => Balance.StationUpgradeCost(Dish, Level),
                buy = () => S.SetLevel(Dish.id, Level + 1)
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.price"),
                value = () =>
                {
                    string v = Fmt.Num(Dish.price * Balance.PriceMult(Level));
                    int next = Balance.NextPriceMilestone(Level);
                    return next > 0 ? v + "  (" + Loc.F("ui.price_next", next) + ")" : v;
                }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.uses"),
                icon = Art.Sprite(IngredientDB.Icon(Dish.ingredient)),
                value = () => Loc.F("ui.uses_value", Dish.supplies, IngredientDB.Name(Dish.ingredient))
            });
        }
    }

    /// Quầy chưa mở: hình thật trắng đen + thẻ giá. Chạm là mở quầy (món mới) ngay nếu đủ tiền.
    public class LockedCounter : MonoBehaviour, IClickable
    {
        DishDef dish;
        WorldTag priceTag;

        public void Build(DishDef d)
        {
            dish = d;
            transform.position = Layout.CounterSlot(d.slot);
            int order = Gfx.SortY(transform.position.y);
            Gfx.Collider(gameObject, CounterArt.ColliderSize, CounterArt.ColliderOffset);
            CounterArt.Build(transform, d, order, 1);
            var gray = Art.GrayMaterial;
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
            {
                if (gray != null)
                {
                    sr.sharedMaterial = gray;
                    sr.color = new Color(0.9f, 0.9f, 0.9f, 1f);
                }
                else sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);
            }
            // Chỉ hiện giá mở, đặt giữa quầy
            priceTag = WorldTag.Create(transform, "Price", new Vector2(0, 0.15f), 1.5f);
            priceTag.Clicked = OnClick;
        }

        void Update()
        {
            priceTag.Set("", Fmt.Num(dish.unlockCost), GameManager.I.S.money >= dish.unlockCost);
        }

        public void OnClick()
        {
            if (GameManager.I.TrySpend(dish.unlockCost)) GameManager.I.Unlock(dish);
            else Hud.I.Toast(Loc.T("ui.not_enough"));
        }
    }
}
