using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Khu ngoài cổng: sân hiên có bàn ngoài trời (mở khoá rồi mua từng bàn, nằm né lối vào cửa), biển hiệu + trang trí
    /// mặt tiền (tăng thu hút khách), bảng "Món hot", vỉa hè, bãi đậu xe shipper và đường có xe chạy.
    public class Patio : MonoBehaviour, ISelectable
    {
        public static Patio I { get; private set; }

        readonly List<Seat> seats = new List<Seat>();
        int built;
        Transform ghost, ghostFurniture, lockedRoot;
        WorldTag tag;

        GameState S => GameManager.I.S;
        public string Title => Loc.T("title.patio");
        public Zone Zone => Zone.Hall;

        void Awake() => I = this;

        public void Build()
        {
            var area = Layout.PatioRect;
            transform.position = area.center;
            Gfx.Collider(gameObject, area.size);

            // Sàn hiên gạch ấm, viền gỗ phía vỉa hè
            Gfx.Tile(transform.parent, "Floor/06", area, 1.6f, -999, new Color(0.85f, 0.7f, 0.55f));
            Gfx.Box(transform.parent, "PatioEdge", new Vector2(area.xMax, area.center.y), new Vector2(0.12f, area.height), new Color(0.55f, 0.36f, 0.2f), -998);

            lockedRoot = new GameObject("Locked").transform;
            lockedRoot.SetParent(transform, false);
            var sign = WorldLabel.Create(lockedRoot, "Label", new Vector2(0, 1.1f), WorldLabel.SizeRegion, 5f, 3000);
            sign.gameObject.AddComponent<LocWorldLabel>().key = "ui.patio_locked";

            ghost = new GameObject("Ghost").transform;
            ghost.SetParent(transform, false);
            tag = WorldTag.Create(transform, "Price", Vector2.zero, 1.9f);
            tag.Clicked = Buy;
            Sync();
        }

        bool CanBuyTable => S.patioOpen && S.patioTables < Balance.MaxPatioTables;
        double NextCost => S.patioOpen ? Balance.PatioTableCost(S.patioTables) : Balance.PatioUnlockCost;

        void Buy()
        {
            if (S.patioOpen && S.patioTables >= Balance.MaxPatioTables) return;
            if (!GameManager.I.TrySpend(NextCost)) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            if (!S.patioOpen) S.patioOpen = true;
            else S.patioTables++;
            Sync();
        }

        void Sync()
        {
            lockedRoot.gameObject.SetActive(!S.patioOpen);
            while (S.patioOpen && built < S.patioTables)
            {
                var t = new GameObject("PatioTable").AddComponent<HallTable>();
                t.transform.SetParent(transform, false);
                t.Build(Layout.PatioTableSlot(built), seats, HallTable.StyleFor(built * 2 + 1 + (built % 2)));
                Hall.I.AddSeats(seats.GetRange(seats.Count - t.SeatCount, t.SeatCount));
                built++;
            }
            bool showGhost = CanBuyTable;
            ghost.gameObject.SetActive(showGhost);
            if (ghostFurniture != null) Destroy(ghostFurniture.gameObject);
            if (showGhost)
            {
                ghost.position = Layout.PatioTableSlot(built);
                ghostFurniture = new GameObject("Furniture").transform;
                ghostFurniture.SetParent(ghost, false);
                var gray = Art.GrayMaterial;
                foreach (var sr in HallTable.BuildFurniture(ghostFurniture, 0f, 900, HallTable.StyleFor(built * 2 + 1 + (built % 2))))
                {
                    if (gray != null) sr.sharedMaterial = gray;
                    sr.color = new Color(0.8f, 0.8f, 0.8f, 0.55f);
                }
            }
            tag.transform.position = S.patioOpen ? (Vector3)(Layout.PatioTableSlot(built) + new Vector2(0.3f, 0f)) : (Vector3)transform.position;
        }

        void Update()
        {
            bool show = !S.patioOpen || CanBuyTable;
            tag.Visible = show;
            if (show) tag.Set(Loc.T(S.patioOpen ? "ui.add_table" : "ui.patio_open"), Fmt.Num(NextCost), S.money >= NextCost);
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T(S.patioOpen ? "ui.patio_tables" : "ui.patio_open"),
                icon = Art.Sprite("Other Assets/TableSet2"),
                value = () => S.patioOpen ? $"{S.patioTables} → {S.patioTables + 1}" : Loc.T("ui.patio_hint"),
                cost = () => NextCost,
                maxed = () => S.patioOpen && S.patioTables >= Balance.MaxPatioTables,
                buy = Buy
            });
        }
    }

    /// Mặt tiền: biển quảng cáo đứng (nâng cấp tăng tỉ lệ người đi đường rẽ vào) + trang trí (đèn, chậu cây, ô dù)
    /// hiện dần theo cấp. Khi bếp đang nấu, mùi thơm bay ra cửa.
    public class Storefront : MonoBehaviour, ISelectable
    {
        public static Storefront I { get; private set; }

        readonly List<GameObject> decor = new List<GameObject>();
        SpriteRenderer board;
        WorldLabel label;
        float smokeTimer;
        int shownSign = -1;

        GameState S => GameManager.I.S;
        public string Title => Loc.T("title.storefront");
        public Zone Zone => Zone.Hall;

        void Awake() => I = this;

        public void Build()
        {
            transform.position = Layout.SignBoard;
            Gfx.Collider(gameObject, new Vector2(1.1f, 1.6f));
            board = Gfx.Prop(transform, "Board", "Other Assets/Display1", Vector2.zero, Gfx.SortY(transform.position.y, 20), 0.75f,
                new Vector2(0.5f, 1.1f), new Color(1f, 0.8f, 0.3f));
            label = WorldLabel.Create(transform, "Label", new Vector2(0, -0.9f), WorldLabel.SizeInfo, 2.6f, 3000);

            // Trang trí mặt tiền: mỗi cấp hiện thêm một món dọc mép hiên
            var spots = Layout.DecorSpots;
            string[] keys = { "Lamp1", "BushPot2", "Display2", "BushPot1", "Lamp1" };
            for (int i = 0; i < spots.Length; i++)
            {
                var key = keys[i % keys.Length];
                var sr = Gfx.Prop(transform.parent, "Decor", "Other Assets/" + key, spots[i], Gfx.SortY(spots[i].y, 20), key.StartsWith("Lamp") ? 0.75f : 0.7f,
                    new Vector2(0.5f, 0.8f), new Color(0.4f, 0.6f, 0.3f));
                decor.Add(sr.gameObject);
            }
        }

        void Update()
        {
            if (shownSign != S.signLevel)
            {
                shownSign = S.signLevel;
                transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Min(S.signLevel, 5));
            }
            // Chưa mua: biển mờ làm chỗ chạm, không có chữ
            board.color = S.signLevel > 0 && S.adsOn ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            label.gameObject.SetActive(S.signLevel > 0 && S.adsOn);
            for (int i = 0; i < decor.Count; i++) decor[i].SetActive(i < S.decorLevel);
            if (S.signLevel > 0) label.Set(Loc.F("ui.attract_label", Mathf.RoundToInt((GameManager.I.Attraction - 1f) * 100f)));

            // Mùi thơm: khói trắng nhẹ bay ra cửa khi có món đang nấu
            smokeTimer -= Time.deltaTime;
            if (smokeTimer <= 0 && OrderSystem.I.CountCooking() > 0)
            {
                smokeTimer = 0.45f;
                var p = new Vector2(Layout.RestaurantEnd + 0.4f, Layout.DoorY + Random.Range(-0.6f, 0.8f));
                var puff = Gfx.Box(null, "Aroma", p, new Vector2(0.22f, 0.22f), new Color(1f, 1f, 1f, 0.55f), 2300, true);
                Tween.Go(puff.transform, p + new Vector2(Random.Range(1.2f, 2.4f), Random.Range(0.4f, 1.2f)), 1.8f, 0.2f, 2.6f);
                puff.gameObject.AddComponent<FadeOut>().life = 1.8f;
            }
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.ads_toggle"),
                icon = Art.Sprite(UIKit.AdIcon),
                value = () => Loc.T(S.adsOn ? "ui.online_state_on" : "ui.online_state_off"),
                cost = () => 0,
                locked = () => S.signLevel <= 0 ? Loc.T("ui.ads_need_sign") : "",
                buttonText = () => Loc.T(S.adsOn ? "ui.pause" : "ui.resume"),
                buy = () => S.adsOn = !S.adsOn
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.sign"),
                icon = Art.Sprite(UIKit.AdIcon),
                value = () => $"+{Mathf.RoundToInt(Balance.SignBonus * S.signLevel * 100)}% → +{Mathf.RoundToInt(Balance.SignBonus * (S.signLevel + 1) * 100)}%",
                cost = () => Balance.SignCost(S.signLevel),
                maxed = () => S.signLevel >= Balance.MaxSign,
                buy = () => S.signLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.decor"),
                icon = Art.Sprite(UIKit.ShopIcon),
                value = () => $"+{Mathf.RoundToInt(Balance.DecorBonus * S.decorLevel * 100)}% → +{Mathf.RoundToInt(Balance.DecorBonus * (S.decorLevel + 1) * 100)}%",
                cost = () => Balance.DecorCost(S.decorLevel),
                maxed = () => S.decorLevel >= Balance.MaxDecor,
                buy = () => S.decorLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.attract_now"),
                icon = Art.Sprite(UIKit.StarIcon),
                value = () => Loc.F("ui.every", Hall.I.CurrentInterval.ToString("0.0")) + " · ×" + GameManager.I.Attraction.ToString("0.00")
            });
        }
    }

    /// Bảng "Món hot" ngoài cổng: người chơi tự chọn món hot (hoặc tắt). Món hot: khách đến dày hơn và hay gọi món này.
    public class HotBoard : MonoBehaviour, ISelectable
    {
        SpriteRenderer icon, board;
        WorldLabel label;
        string shown = "?";

        GameState S => GameManager.I.S;
        public string Title => Loc.T("title.hot");
        public Zone Zone => Zone.Hall;

        public void Build()
        {
            transform.position = Layout.HotBoard;
            Gfx.Collider(gameObject, new Vector2(1.2f, 1.2f));
            int order = Gfx.SortY(transform.position.y, 20);
            board = Gfx.Pic(transform, "Board", "Other Assets/OpenBox", Vector2.zero, Vector2.one, order, UIKit.Yellow);
            if (board.sprite != null)
            {
                var bs = board.sprite.bounds.size;
                board.transform.localScale = new Vector3(1.1f / bs.x, 0.9f / bs.y, 1);
            }
            label = WorldLabel.Create(transform, "Label", new Vector2(0, 0.62f), WorldLabel.SizeInfo, 2.6f, 3000);
        }

        void Update()
        {
            var d = GameManager.I.HotDish;
            label.Set(d != null ? Loc.T("ui.hot_on") : Loc.T("ui.hot_pick"));
            label.Bg = d != null ? new Color(0.85f, 0.25f, 0.1f, 0.95f) : WorldLabel.DarkBg;
            board.color = d != null ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            string id = d?.id ?? "";
            if (id == shown) return;
            shown = id;
            if (icon != null) Destroy(icon.gameObject);
            if (d != null) icon = Gfx.Food(transform, "Dish", d, new Vector2(0, -0.03f), 0.55f, Gfx.SortY(transform.position.y, 22));
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.hot_off"),
                icon = Art.Sprite(UIKit.CloseIcon),
                value = () => Loc.F("ui.hot_info", Mathf.RoundToInt(Balance.HotBonus * 100)),
                cost = () => 0,
                maxed = () => GameManager.I.HotDish == null,
                buttonText = () => Loc.T(GameManager.I.HotDish == null ? "ui.hot_is_off" : "ui.hot_turn_off"),
                buy = () => GameManager.I.SetHotDish(null)
            });
            foreach (var dish in DishDB.All)
            {
                if (!GameManager.I.IsUnlocked(dish)) continue;
                var d = dish;
                list.Add(new UpgradeOption
                {
                    label = () => d.Name,
                    icon = Art.Sprite(d.sprite),
                    value = () => Fmt.Price(d.price * Balance.PriceMult(S.GetLevel(d.id))),
                    cost = () => 0,
                    maxed = () => GameManager.I.HotDish == d,
                    buttonText = () => Loc.T(GameManager.I.HotDish == d ? "ui.hot_current" : "ui.hot_choose"),
                    buy = () => GameManager.I.SetHotDish(d)
                });
            }
        }
    }

    /// Một đơn online đang chờ: món + kiên nhẫn của shipper.
    public class DeliveryTicket
    {
        public OrderItem item;
        public float patience, patienceMax;
        public bool done, onDesk;   // onDesk: món đã đặt sẵn trên quầy lễ tân
        public Shipper shipper;
        public bool Waiting => !done && patience > 0;
        public float Urgency => patienceMax > 0 ? patience / patienceMax : 1f;
    }

    /// Quầy lễ tân trong quán (góc phải dải bếp): lễ tân trực đơn online. Có đơn → chuông báo rung ở quầy,
    /// bếp nấu → bồi bàn mang món ra quầy → shipper đậu xe ở bãi ngoài đường, đi bộ vào quầy lấy món rồi ra chạy đi.
    public class DeliveryHub : MonoBehaviour, ISelectable
    {
        public static DeliveryHub I { get; private set; }

        readonly List<DeliveryTicket> tickets = new List<DeliveryTicket>();
        readonly List<SpriteRenderer> slips = new List<SpriteRenderer>();
        readonly List<DishDef> slipDish = new List<DishDef>();
        WorldLabel label;
        WorldTag tag;
        SpriteAnimator receptionist;
        SpriteRenderer bellBg, bell;
        float timer = 6f, alarm;

        GameState S => GameManager.I.S;
        public string Title => Loc.T("title.delivery");
        public Zone Zone => Zone.Hall;
        public int Pending => tickets.Count;

        void Awake() => I = this;

        public void Build()
        {
            transform.position = Layout.Reception;
            Gfx.Collider(gameObject, new Vector2(2.2f, 2.0f), new Vector2(0, 0.1f));
            int order = Gfx.SortY(transform.position.y);

            // Lễ tân đứng sau quầy, quầy + máy tính tiền phía trước
            if (Art.Anim("Waiters/Idle") != null)
            {
                receptionist = SpriteAnimator.Create(transform, "Receptionist", new Vector2(0.15f, 0.55f), 0.62f, order - 6);
                receptionist.Play("Waiters/Idle");
                receptionist.Color = new Color(1f, 0.88f, 0.95f);
            }
            Gfx.Prop(transform, "Desk", "Other Assets/FTable2", new Vector2(0, -0.15f), order, 0.75f, new Vector2(1.6f, 1.2f), new Color(0.8f, 0.5f, 0.3f));
            Gfx.Prop(transform, "Register", "Other Assets/CashRegister", new Vector2(-0.4f, 0.3f), order + 2, 0.6f, new Vector2(0.4f, 0.4f), Color.gray);

            // Chuông báo đơn mới: bong bóng đỏ rung lắc trên đầu lễ tân
            bellBg = Gfx.Pic(transform, "BellBg", "Ui/Bubble_Background", new Vector2(0.55f, 1.55f), new Vector2(0.62f, 0.62f), 3010, new Color(1f, 0.35f, 0.25f));
            bell = Gfx.Pic(transform, "Bell", "Other Assets/CashRegister", new Vector2(0.55f, 1.57f), new Vector2(0.38f, 0.38f), 3011, Color.white);
            bellBg.enabled = bell.enabled = false;

            label = WorldLabel.Create(transform, "Label", new Vector2(0, -0.95f), WorldLabel.SizeInfo, 2.6f, 3000);
            tag = WorldTag.Create(transform, "Price", new Vector2(0, 0.2f), 1.6f);
            tag.Clicked = Unlock;
            for (int i = 0; i < Balance.MaxTicketsCap; i++)
            {
                slips.Add(null);
                slipDish.Add(null);
            }

            // Bãi đậu xe shipper ngoài đường: vạch kẻ + chữ P
            for (int i = 0; i < Balance.MaxTicketsCap; i++)
            {
                var p = Layout.BikeSpot(i);
                Gfx.Box(transform.parent, "ParkLine", p + new Vector2(0, 0.45f), new Vector2(0.9f, 0.05f), new Color(1f, 1f, 1f, 0.7f), -995);
            }
            Gfx.Text(transform.parent, "ParkSign", Layout.BikeSpot(0) + new Vector2(0, 0.95f), "P", 0.4f, Color.white, -990);
            Gfx.Box(transform.parent, "ParkSignBg", Layout.BikeSpot(0) + new Vector2(0, 0.95f), new Vector2(0.45f, 0.45f), new Color(0.15f, 0.4f, 0.85f), -991);
        }

        void Unlock()
        {
            if (S.onlineUnlocked) return;
            if (!GameManager.I.TrySpend(Balance.OnlineUnlockCost)) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            S.onlineUnlocked = true;
            S.onlineOn = true;
            Hud.I.Toast(Loc.T("ui.online_on_toast"), Zone.Hall);
        }

        void Update()
        {
            tag.Visible = !S.onlineUnlocked;
            if (!S.onlineUnlocked) tag.Set(Loc.T("ui.online_unlock"), Fmt.Num(Balance.OnlineUnlockCost), S.money >= Balance.OnlineUnlockCost);

            bool receiving = S.onlineUnlocked && S.onlineOn && GameManager.I.Taking;
            label.Set(!S.onlineUnlocked ? Loc.T("title.delivery")
                : receiving ? Loc.F("ui.online_label", tickets.Count) : Loc.T("ui.online_off"));
            label.Bg = receiving ? new Color(0.2f, 0.55f, 0.3f, 0.95f) : WorldLabel.DarkBg;

            if (receiving)
            {
                timer -= Time.deltaTime;
                if (timer <= 0)
                {
                    timer = Balance.OnlineInterval(S.onlineLevel) * Random.Range(0.8f, 1.25f);
                    if (tickets.Count < Balance.MaxTickets(S.onlineLevel)) NewTicket();
                }
            }

            for (int i = tickets.Count - 1; i >= 0; i--)
            {
                var t = tickets[i];
                if (t.done) { tickets.RemoveAt(i); continue; }
                if (t.shipper != null && t.shipper.AtDesk)
                {
                    t.patience -= Time.deltaTime;
                    // món đã nằm sẵn trên quầy: shipper tới là lấy luôn
                    if (t.onDesk) { Handover(t); tickets.RemoveAt(i); continue; }
                }
                if (t.patience <= 0)
                {
                    // Shipper chờ lâu quá: huỷ đơn
                    if (t.item.state != ItemState.Served) t.item.state = ItemState.Canceled;
                    t.done = true;
                    t.shipper?.Leave();
                    FloatingText.Spawn(transform.position + Vector3.up * 1.2f, Loc.T("ui.online_canceled"), new Color(1f, 0.4f, 0.3f), 0.32f);
                    AudioManager.PlayAt("online_cancel", transform.position, 0.5f, 0.5f);
                    tickets.RemoveAt(i);
                }
            }

            // Chuông báo: rung lắc vài giây sau mỗi đơn mới
            alarm = Mathf.Max(0, alarm - Time.deltaTime);
            bellBg.enabled = bell.enabled = alarm > 0;
            if (alarm > 0)
            {
                float a = Mathf.Sin(Time.time * 30f) * 14f * Mathf.Clamp01(alarm);
                bell.transform.localRotation = Quaternion.Euler(0, 0, a);
                bellBg.transform.localScale = Vector3.one * (0.62f / bellBg.sprite.bounds.size.x) * (1f + Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.15f);
            }
            UpdateSlips();
        }

        void NewTicket()
        {
            var d = GameManager.I.PickDish(null);
            if (d == null) return;
            var t = new DeliveryTicket { patienceMax = Balance.OnlinePatience, patience = Balance.OnlinePatience };
            t.item = new OrderItem { dish = d, ticket = t };
            OrderSystem.I.Add(t.item);
            t.shipper = Shipper.Spawn(transform.parent, FreeSpot());
            tickets.Add(t);
            alarm = 3f;
            AudioManager.PlayAt("online_bell", transform.position, 0.45f, 0.5f);
            FloatingText.Spawn(transform.position + Vector3.up * 1.4f, Loc.T("ui.online_new"), new Color(0.6f, 1f, 0.5f), 0.32f);
        }

        int FreeSpot()
        {
            for (int i = 0; i < Balance.MaxTicketsCap; i++)
            {
                bool used = false;
                foreach (var t in tickets) if (t.shipper != null && t.shipper.Spot == i) used = true;
                if (!used) return i;
            }
            return 0;
        }

        /// Chỗ shipper đứng chờ trước quầy (xếp hàng ngang).
        public Vector2 DeskFront(Shipper s)
        {
            int k = 0;
            foreach (var t in tickets)
            {
                if (t.shipper == s) break;
                if (t.shipper != null && !t.done) k++;
            }
            return Layout.ReceptionFront + new Vector2(0.62f * k, 0);
        }

        /// Bồi bàn đặt món lên quầy lễ tân: shipper đang chờ thì lấy luôn, chưa tới thì để sẵn trên quầy.
        public void OnDelivered(OrderItem it)
        {
            var t = it.ticket;
            if (t == null || t.done) { it.state = ItemState.Canceled; return; }
            it.state = ItemState.Served;
            t.onDesk = true;
            if (t.shipper != null && t.shipper.AtDesk)
            {
                Handover(t);
                tickets.Remove(t);
            }
        }

        void Handover(DeliveryTicket t)
        {
            t.done = true;
            var it = t.item;
            double pay = it.dish.price * Balance.PriceMult(S.GetLevel(it.dish.id)) * Balance.DeliveryPayMult;
            S.revenueDelivery += pay;
            GameManager.I.Earn(pay, transform.position + Vector3.up * 0.9f);
            AudioManager.PlayAt("delivery_done", transform.position, 0.7f, 0.2f);
            var s = t.shipper;
            var food = Gfx.Food(null, "Parcel", it.dish, transform.position + Vector3.up * 0.3f, 0.42f, 3200);
            Tween.Go(food.transform, s != null ? (Vector2)s.transform.position + Vector2.up * 0.6f : (Vector2)transform.position, 0.45f, 0.5f, 0.6f,
                () => s?.TakeParcel(it.dish));
        }

        void UpdateSlips()
        {
            for (int i = 0; i < slips.Count; i++)
            {
                var d = i < tickets.Count ? tickets[i].item.dish : null;
                if (slipDish[i] == d) continue;
                slipDish[i] = d;
                if (slips[i] != null) Destroy(slips[i].gameObject);
                slips[i] = d == null ? null : Gfx.Food(transform, "Slip", d, new Vector2(-0.6f + i * 0.3f, 0.95f), 0.28f, 3004);
            }
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            if (!S.onlineUnlocked)
            {
                list.Add(new UpgradeOption
                {
                    label = () => Loc.T("ui.online_unlock"),
                    icon = Art.Sprite("Other Assets/CashRegister"),
                    value = () => Loc.T("ui.online_hint"),
                    cost = () => Balance.OnlineUnlockCost,
                    buy = () => { S.onlineUnlocked = true; S.onlineOn = true; }
                });
                return;
            }
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.online_receive"),
                icon = Art.Sprite(UIKit.OnlineIcon),
                value = () => Loc.T(S.onlineOn ? "ui.online_state_on" : "ui.online_state_off"),
                cost = () => 0,
                buttonText = () => Loc.T(S.onlineOn ? "ui.pause" : "ui.resume"),
                buy = () => S.onlineOn = !S.onlineOn
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.online_rate"),
                icon = Art.Sprite(UIKit.SpeedIcon),
                value = () => Loc.F("ui.every", Balance.OnlineInterval(S.onlineLevel).ToString("0")) + " → " + Balance.OnlineInterval(S.onlineLevel + 1).ToString("0") + "s · "
                              + Loc.F("ui.online_max", Balance.MaxTickets(S.onlineLevel)),
                cost = () => Balance.OnlineUpgradeCost(S.onlineLevel),
                buy = () => S.onlineLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.online_revenue"),
                icon = Art.Sprite(UIKit.CoinIcon),
                value = () => Fmt.Num(S.revenueDelivery)
            });
        }
    }

    /// Shipper: chạy xe máy lên từ cuối đường, đậu ở bãi P, đi bộ qua hiên vào quầy lễ tân, nhận món,
    /// đi ra xe rồi chạy tiếp lên đầu đường.
    public class Shipper : MonoBehaviour
    {
        enum St { Ride, WalkIn, AtDesk, WalkOut, RideOut }

        const float RideSpeed = 3.2f, WalkSpeed = 2.2f;
        SpriteAnimator bike, body;
        Transform bikeT, bodyT;
        SpriteRenderer parcel;
        readonly List<Vector2> path = new List<Vector2>();
        St state;
        bool leave;
        public int Spot { get; private set; }
        public bool AtDesk => state == St.AtDesk;

        public static Shipper Spawn(Transform parent, int spot)
        {
            var s = new GameObject("Shipper").AddComponent<Shipper>();
            s.transform.SetParent(parent, false);
            s.Spot = spot;
            s.bikeT = new GameObject("Bike").transform;
            s.bikeT.SetParent(s.transform, false);
            s.bikeT.position = new Vector2(Layout.BikeSpot(spot).x, -Layout.HalfHeight - 1.5f);
            if (Art.Anim("Bike01") != null)
            {
                s.bike = SpriteAnimator.Create(s.bikeT, "Body", Vector2.zero, 0.85f, 0);
                s.bike.Play("Bike01");
            }
            else Gfx.Box(s.bikeT, "Body", Vector2.zero, new Vector2(0.5f, 0.8f), new Color(0.2f, 0.3f, 0.9f), 1400);
            s.bodyT = new GameObject("Rider").transform;
            s.bodyT.SetParent(s.transform, false);
            if (Art.Anim("Customer10/StandAndWait") != null)
            {
                s.body = SpriteAnimator.Create(s.bodyT, "Body", new Vector2(0.12f, 0), 0.8f, 0);
                s.body.Play("Customer10/StandAndWait");
            }
            s.bodyT.gameObject.SetActive(false); // đang ngồi xe: chỉ thấy xe
            s.state = St.Ride;
            return s;
        }

        public void Leave()
        {
            leave = true;
            if (state == St.AtDesk || state == St.WalkIn) StartWalkOut();
        }

        public void TakeParcel(DishDef d)
        {
            if (parcel == null) parcel = Gfx.Food(bodyT, "Parcel", d, new Vector2(0.3f, 0.35f), 0.34f, 0);
            Leave();
        }

        void StartWalkIn()
        {
            state = St.WalkIn;
            bodyT.gameObject.SetActive(true);
            bodyT.position = (Vector2)bikeT.position + new Vector2(-0.5f, 0);
            path.Clear();
            float lane = Layout.SidewalkLanes[0];
            path.Add(new Vector2(lane, bodyT.position.y));
            path.Add(new Vector2(lane, Layout.OutsideAisleY));
            path.Add(new Vector2(Layout.DoorOutside.x, Layout.OutsideAisleY));
            path.Add(Layout.DoorOutside);
            path.Add(Layout.DoorInside);
            path.AddRange(Nav.Route(Layout.DoorInside, Nav.NearestAisle(Layout.DoorInside), DeliveryHub.I.DeskFront(this), Nav.AisleY[0]));
        }

        void StartWalkOut()
        {
            state = St.WalkOut;
            path.Clear();
            path.AddRange(Nav.Route(bodyT.position, Nav.NearestAisle(bodyT.position), Layout.DoorInside, Nav.NearestAisle(Layout.DoorInside)));
            path.Add(Layout.DoorOutside);
            path.Add(new Vector2(Layout.DoorOutside.x, Layout.OutsideAisleY));
            float lane = Layout.SidewalkLanes[0];
            path.Add(new Vector2(lane, Layout.OutsideAisleY));
            path.Add(new Vector2(lane, bikeT.position.y));
            path.Add((Vector2)bikeT.position + new Vector2(-0.5f, 0));
        }

        bool Walk(float dt)
        {
            float step = WalkSpeed * dt;
            while (path.Count > 0 && step > 1e-5f)
            {
                Vector2 pos = bodyT.position;
                float d = Vector2.Distance(pos, path[0]);
                if (d > step) { bodyT.position = Vector2.MoveTowards(pos, path[0], step); return false; }
                bodyT.position = path[0];
                step -= d;
                path.RemoveAt(0);
            }
            return path.Count == 0;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (state)
            {
                case St.Ride:
                    var spot = Layout.BikeSpot(Spot);
                    bikeT.position = Vector2.MoveTowards(bikeT.position, spot, RideSpeed * dt);
                    if (((Vector2)bikeT.position - spot).sqrMagnitude < 0.0004f)
                    {
                        if (leave) state = St.RideOut;
                        else StartWalkIn();
                    }
                    break;
                case St.WalkIn:
                    if (Walk(dt)) state = St.AtDesk;
                    break;
                case St.AtDesk:
                    // đứng đúng chỗ xếp hàng trước quầy (người trước đi rồi thì nhích lên)
                    bodyT.position = Vector2.MoveTowards(bodyT.position, DeliveryHub.I.DeskFront(this), WalkSpeed * dt);
                    break;
                case St.WalkOut:
                    if (Walk(dt)) { bodyT.gameObject.SetActive(false); state = St.RideOut; }
                    break;
                case St.RideOut:
                    var p = bikeT.position;
                    p.y += RideSpeed * 1.15f * dt;
                    bikeT.position = p;
                    if (p.y > Layout.HalfHeight + 2f) Destroy(gameObject);
                    break;
            }
            if (bike != null)
            {
                bike.Speed = state == St.Ride || state == St.RideOut ? 1f : 0f;
                bike.Order = Gfx.SortY(bikeT.position.y, Layout.PeopleBias - 100);
            }
            if (body != null && bodyT.gameObject.activeSelf)
            {
                int order = Gfx.SortY(bodyT.position.y, Layout.PeopleBias);
                body.Order = order;
                bool walking = state == St.WalkIn || state == St.WalkOut;
                body.transform.localPosition = new Vector3(0.12f, walking ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.05f : 0f, 0);
                if (parcel != null) parcel.sortingOrder = order + 1;
            }
        }
    }

    /// Xe cộ chạy trên đường: làn trái đi xuống, làn phải đi lên.
    public class Traffic : MonoBehaviour
    {
        const int MaxCars = 6;
        readonly List<Transform> cars = new List<Transform>();
        readonly List<float> speeds = new List<float>();
        float timer = 1f;

        public void Build()
        {
            // Mặt đường: tile đường dọc, lặp theo chiều cao
            var r = Layout.RoadRect;
            var sp = Art.Sprite("RoadTile/01/1");
            if (sp != null)
            {
                float tileH = r.width / sp.bounds.size.x * sp.bounds.size.y;
                for (float y = r.yMin; y < r.yMax; y += tileH)
                {
                    var sr = Gfx.Pic(transform, "Road", "RoadTile/01/1", new Vector2(r.center.x, y + tileH / 2f), Vector2.one, -1000, Color.gray);
                    sr.transform.localScale = new Vector3(r.width / sp.bounds.size.x, r.width / sp.bounds.size.x, 1);
                }
            }
            else Gfx.Box(transform, "Road", r.center, r.size, new Color(0.3f, 0.3f, 0.32f), -1000);
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0 && cars.Count < MaxCars)
            {
                timer = Random.Range(2.5f, 6f);
                Spawn();
            }
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i];
                var p = c.position;
                p.y += speeds[i] * Time.deltaTime;
                c.position = p;
                c.GetComponentInChildren<SpriteRenderer>().sortingOrder = Gfx.SortY(p.y, 1300);
                if (Mathf.Abs(p.y) > Layout.HalfHeight + 3f)
                {
                    Destroy(c.gameObject);
                    cars.RemoveAt(i);
                    speeds.RemoveAt(i);
                }
            }
        }

        void Spawn()
        {
            bool down = Random.value < 0.5f;
            int n = Random.Range(1, Layout.CarSprites + 1);
            string key = "Car/car_updown/car_" + n.ToString("00");
            if (Art.Sprite(key) == null) return;
            var t = new GameObject("Car").transform;
            t.SetParent(transform, false);
            var sr = Gfx.Pic(t, "Body", key, Vector2.zero, new Vector2(1.3f, 2.1f), 0, Color.white);
            if (down) sr.transform.localRotation = Quaternion.Euler(0, 0, 180f);
            float x = down ? Layout.RoadRect.xMin + Layout.RoadRect.width * 0.28f : Layout.RoadRect.xMax - Layout.RoadRect.width * 0.28f;
            t.position = new Vector2(x, down ? Layout.HalfHeight + 2.5f : -Layout.HalfHeight - 2.5f);
            cars.Add(t);
            speeds.Add((down ? -1f : 1f) * Random.Range(2.5f, 4.5f));
        }
    }
}
