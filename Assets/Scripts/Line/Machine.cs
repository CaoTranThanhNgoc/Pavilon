using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Ô máy trong sơ đồ chế biến. Hàng 0..5: máy sơ chế (gắp thùng thô ở tầng 1, thả nguyên liệu xuống tầng 2).
    /// Hàng 6..11: máy chế biến (gắp 1–2 loại nguyên liệu ở tầng 2, thả hàng chế biến xuống tầng 3).
    /// Chạm máy để mở bảng công thức (◀ Chọn ▶) và nâng cấp.
    public class MachineSlot : MonoBehaviour, IClickable
    {
        const float PistonH = 0.45f, BodySize = 0.95f;

        int slot;
        int bufA, bufB;
        float progress, grabCooldown, topExtend, bottomExtend, outDelay;
        const float GrabAnim = 0.45f, OutAnim = 0.5f;
        bool working, hasOutput;

        Transform visual;
        SpriteRenderer pistonTop, pistonBottom, productIcon, statusDot;
        Sprite[] pistonFrames;
        Bar bar;
        WorldTag priceTag;
        int shownRecipe = -1;

        GameState S => GameManager.I.S;
        public MachineEntry Entry => S.GetMachine(slot);
        public int Tier => slot < Balance.MachinesPerRow ? 1 : 2;
        public Recipe Recipe => RecipeDB.Get(Entry?.recipe ?? 1);
        float X => transform.position.x;
        int InSeg => Tier == 1 ? Conveyor.Row1Seg : Conveyor.Row2Seg;
        int OutSeg => Tier == 1 ? Conveyor.Row2Seg : Conveyor.Row3Seg;

        int OwnedInTier
        {
            get
            {
                int n = 0;
                foreach (var m in S.machines) if ((m.slot < Balance.MachinesPerRow ? 1 : 2) == Tier) n++;
                return n;
            }
        }

        public double BuyCost => Balance.MachineBuyCost(Tier, OwnedInTier, slot % Balance.MachinesPerRow);

        static readonly List<MachineSlot> all = new List<MachineSlot>();

        /// Có máy nào còn giữ hàng (đang làm, chờ xả, còn nguyên liệu trong khay) không.
        public static bool AnyHolding
        {
            get
            {
                foreach (var m in all) if (m.working || m.hasOutput || m.bufA > 0 || m.bufB > 0) return true;
                return false;
            }
        }
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// Đệm đầu vào tối đa 2 mẻ: thùng đang trên đường tới thì máy vẫn có hàng làm, không đứng chờ.
        int BufCap(int perBatch) => perBatch * 2;

        /// Số thùng thô máy sơ chế còn có thể nhận.
        public int RawDemand
        {
            get
            {
                if (Entry == null || Tier != 1) return 0;
                var r = Recipe;
                return r.inA == Ingredient.Raw ? Mathf.Max(0, BufCap(r.inACount) - bufA) : 0;
            }
        }

        /// Vựa chọn máy được gửi thùng tiếp theo: máy còn thiếu nhiều nhất (trừ thùng đang trên đường tới nó);
        /// thiếu bằng nhau thì ưu tiên máy xa hơn, để máy cuối dây chuyền cũng có thùng.
        public static MachineSlot PickRawTarget(Conveyor conv)
        {
            MachineSlot best = null;
            int bestNeed = 0;
            foreach (var m in all)
            {
                int need = m.RawDemand - conv.EnRoute(m.slot);
                if (need <= 0) continue;
                if (best == null || need > bestNeed || (need == bestNeed && m.X > best.X)) { best = m; bestNeed = need; }
            }
            return best;
        }

        public int Slot => slot;
        public float GrabS => Conveyor.I.Main.SAtX(InSeg, X);

        // Bong bóng trạng thái: thiếu đầu vào (hình nguyên liệu đang thiếu) / đầu ra bị kẹt (hình hàng ra, nền đỏ)
        SpriteRenderer bubbleBg, bubbleIcon;
        float starveTime, blockTime;
        string WearId => "machine:" + slot;
        public bool Broken => Entry != null && Wear.Broken(S, WearId);
        double RepairCost => (25 + 12 * (Entry?.level ?? 1)) * Tier;

        public void Build(int k)
        {
            slot = k;
            transform.position = Layout.MachineSlot(k);
            Gfx.Collider(gameObject, new Vector2(1.4f, 2.0f));
            pistonFrames = new[]
            {
                Art.Sprite("Objects_2/object-10"), Art.Sprite("Objects_2/object-11"), Art.Sprite("Objects_2/object-12")
            };
            priceTag = WorldTag.Create(transform, "Price", Vector2.zero, 1.35f);
            priceTag.Clicked = () => { if (Entry == null) Buy(); else if (Broken) Wear.Repair(S, WearId, RepairCost); };
            Rebuild();
        }

        void Rebuild()
        {
            if (visual != null) Destroy(visual.gameObject);
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            int order = Gfx.SortY(transform.position.y);

            // Pít-tông gắn sát nóc / đáy máy, gai hướng ra phía băng
            pistonTop = Piston("PistonTop", BodySize / 2f + PistonH / 2f - 0.05f, true, order - 2);
            pistonBottom = Piston("PistonBottom", -BodySize / 2f - PistonH / 2f + 0.05f, false, order - 2);
            Gfx.Pic(visual, "Body", Tier == 1 ? "Objects_1/box_02" : "Objects_1/box_01", Vector2.zero,
                new Vector2(BodySize, BodySize), order, Tier == 1 ? new Color(0.3f, 0.55f, 0.65f) : new Color(0.7f, 0.25f, 0.2f));
            productIcon = null;
            shownRecipe = -1;

            if (Entry == null)
            {
                var gray = Art.GrayMaterial;
                foreach (var sr in visual.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (gray != null) sr.sharedMaterial = gray;
                    sr.color = new Color(0.85f, 0.85f, 0.85f, 0.6f);
                }
                bar = null;
                statusDot = null;
                return;
            }
            bar = new Bar(visual, new Vector2(0, -BodySize / 2f + 0.1f), 0.75f, 0.1f, new Color(0.4f, 0.9f, 0.45f), 3001);
            bubbleBg = Gfx.Pic(visual, "Bubble", "Ui/Bubble_Background", new Vector2(0.58f, 0.55f), new Vector2(0.46f, 0.46f), 3004, Color.white);
            bubbleIcon = Gfx.Pic(visual, "BubbleIcon", "Objects_1/box_03", new Vector2(0.58f, 0.57f), new Vector2(0.3f, 0.3f), 3005, Color.white);
            bubbleBg.enabled = bubbleIcon.enabled = false;
            statusDot = Gfx.Box(visual, "Dot", new Vector2(BodySize / 2f - 0.1f, BodySize / 2f - 0.1f), new Vector2(0.15f, 0.15f), Color.gray, 3003, true);
        }

        SpriteRenderer Piston(string name, float y, bool flip, int order)
        {
            var sr = Gfx.Pic(visual, name, "Objects_2/object-10", new Vector2(0, y), Vector2.one, order, new Color(0.4f, 0.4f, 0.45f));
            if (sr.sprite != null)
            {
                float s = PistonH / sr.sprite.bounds.size.y;
                sr.transform.localScale = new Vector3(s, s, 1);
            }
            sr.flipY = flip;
            return sr;
        }

        void Update()
        {
            var e = Entry;
            if (e == null)
            {
                priceTag.Visible = true;
                priceTag.Set("", Fmt.Num(BuyCost), S.money >= BuyCost);
                return;
            }
            // máy chạy lâu bị hỏng: hiện nút sửa, ngưng chế biến
            bool broken = Broken;
            priceTag.Visible = broken;
            if (broken) priceTag.Set(Loc.T("repair.tag"), Fmt.Num(RepairCost), S.money >= RepairCost);

            var r = Recipe;
            var conv = Conveyor.I;
            float dt = Time.deltaTime;

            // Pít-tông nạp: gắp thùng đúng đầu vào của công thức (giữ tối đa 2 mẻ)
            grabCooldown -= dt;
            if (grabCooldown <= 0)
            {
                var box = conv.TryGrab(InSeg, X, ing =>
                    (ing == r.inA && bufA < BufCap(r.inACount)) || (r.hasB && ing == r.inB && bufB < BufCap(r.inBCount)), slot);
                if (box != null)
                {
                    // Pít-tông kéo thùng vào máy
                    Tween.Go(box.t, (Vector2)transform.position + new Vector2(0, 0.3f), GrabAnim, 0f, 0.35f);
                    if (box.ing == r.inA) bufA += box.units; else bufB += box.units;
                    grabCooldown = Balance.GrabInterval(S.grabLevel);
                    topExtend = 1f;
                    AudioManager.PlayAt("line_piston", transform.position, 0.25f, 0.12f);
                }
            }

            // Chế biến khi đủ nguyên liệu
            if (!working && !hasOutput && !GameClock.Night(S) && bufA >= r.inACount && (!r.hasB || bufB >= r.inBCount))
            {
                bufA -= r.inACount;
                if (r.hasB) bufB -= r.inBCount;
                working = true;
                progress = 0;
            }
            if (working && !broken)
            {
                progress += dt / Balance.MachineTime(r, e.level);
                Wear.Work(S, WearId, dt, Loc.F("repair.machine_of", IngredientDB.Name(r.output)));
                if (progress >= 1f) { working = false; hasOutput = true; progress = 0; outDelay = 0.35f; }
            }

            // Pít-tông xả: đẩy hàng ra tầng dưới
            float outS = conv.Main.SAtX(OutSeg, X);
            outDelay -= dt;
            if (hasOutput && outDelay <= 0 && conv.CanPlace(conv.Main, outS))
            {
                conv.Spawn(conv.Main, outS, r.output, r.outCount * Balance.YieldMult(e.yieldLevel),
                    (Vector2)transform.position + new Vector2(0, -0.3f), OutAnim);
                hasOutput = false;
                bottomExtend = 1f;
                AudioManager.PlayAt("line_done", transform.position, 0.25f, 0.2f);
            }

            // Theo dõi nghẽn: đứng chờ đầu vào / có hàng mà không xả được
            bool starving = !working && !hasOutput && !GameClock.Night(S);
            starveTime = starving ? starveTime + dt : 0;
            blockTime = hasOutput && outDelay <= 0 ? blockTime + dt : 0;

            UpdateVisuals(r);
        }

        void UpdateVisuals(Recipe r)
        {
            float dt = Time.deltaTime;
            topExtend = Mathf.Max(0, topExtend - dt * 1.4f);
            bottomExtend = Mathf.Max(0, bottomExtend - dt * 1.4f);
            SetPistonFrame(pistonTop, topExtend);
            SetPistonFrame(pistonBottom, bottomExtend);

            if (shownRecipe != r.id)
            {
                shownRecipe = r.id;
                if (productIcon != null) Destroy(productIcon.gameObject);
                productIcon = Gfx.Pic(visual, "Product", IngredientDB.Icon(r.output), new Vector2(0, 0.04f), new Vector2(0.42f, 0.42f),
                    Gfx.SortY(transform.position.y, 3), IngredientDB.Color(r.output));
            }

            UpdateBubble(r);
            bar.Set(progress);
            bar.Visible = working;
            statusDot.color = hasOutput ? new Color(0.95f, 0.25f, 0.2f) : working ? new Color(0.3f, 0.85f, 0.35f) : new Color(1f, 0.8f, 0.2f);
        }

        void UpdateBubble(Recipe r)
        {
            bool blocked = blockTime > 1f, starved = !blocked && starveTime > 2f;
            bubbleBg.enabled = bubbleIcon.enabled = blocked || starved;
            if (!bubbleBg.enabled) return;
            // thiếu loại nào thì hiện loại đó (2 đầu vào: loại còn thiếu)
            var need = r.hasB && bufA >= r.inACount ? r.inB : r.inA;
            var ing = blocked ? r.output : need;
            var sp = Art.Sprite(IngredientDB.Icon(ing));
            if (sp != null && bubbleIcon.sprite != sp) { bubbleIcon.sprite = sp; Gfx.FitTo(bubbleIcon, new Vector2(0.3f, 0.3f)); }
            bubbleIcon.color = ing == Ingredient.Raw ? new Color(0.75f, 0.75f, 0.7f) : Color.white;
            float pulse = 0.85f + Mathf.Sin(Time.time * 5f) * 0.15f;
            bubbleBg.color = blocked ? new Color(1f, 0.45f, 0.4f, pulse) : new Color(1f, 0.92f, 0.55f, pulse);
        }

        void SetPistonFrame(SpriteRenderer sr, float extend)
        {
            if (pistonFrames[0] == null) return;
            sr.sprite = pistonFrames[extend > 0.66f ? 2 : extend > 0.33f ? 1 : 0];
        }

        public void OnClick()
        {
            if (Entry == null) Buy();
            else Hud.I.OpenRecipe(this);
        }

        void Buy()
        {
            if (Entry != null) return;
            if (!GameManager.I.TrySpend(BuyCost)) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            S.machines.Add(new MachineEntry { slot = slot, recipe = RecipeDB.OfTier(Tier)[0].id });
            Rebuild();
        }

        public void SetRecipe(int id)
        {
            var e = Entry;
            if (e == null || e.recipe == id) return;
            e.recipe = id;
            bufA = bufB = 0;
            working = hasOutput = false;
            progress = 0;
        }
    }

    /// Vùng chạm trên một đoạn băng: mở bảng thông tin băng chuyền.
    public class BeltHit : MonoBehaviour, ISelectable
    {
        public string Title => ControlPanel.I.Title;
        public Zone Zone => Zone.Line;
        public void GetOptions(List<UpgradeOption> list) => ControlPanel.I.GetOptions(list);
    }

    /// Thông tin băng chuyền (chạm vào băng bất kỳ): tốc độ băng, tốc độ gắp của pít-tông.
    public class ControlPanel : MonoBehaviour, ISelectable
    {
        public static ControlPanel I { get; private set; }
        GameState S => GameManager.I.S;

        public string Title => Loc.T("title.panel");
        public Zone Zone => Zone.Line;

        public void Build()
        {
            I = this;
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            var conv = Conveyor.I;
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.rate_in"),
                icon = Art.Sprite("Objects_1/box_03"),
                iconColor = new Color(0.75f, 0.75f, 0.7f),
                value = () => Loc.F("ui.per_min", conv.RawIn.PerMin) + " · " + Loc.F("ui.on_belt", conv.RawOnBelt)
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.route_kitchen") + " / " + Loc.T("ui.route_store"),
                value = () => Loc.F("ui.per_min", conv.ToKitchen.PerMin) + " / " + Loc.F("ui.per_min", conv.ToStore.PerMin)
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.belt_speed"),
                icon = Art.Sprite(UIKit.SpeedIcon),
                value = () => $"{Balance.BeltSpeed(S.beltLevel):0.00} → {Balance.BeltSpeed(S.beltLevel + 1):0.00}",
                cost = () => Balance.BeltUpgradeCost(S.beltLevel),
                buy = () => S.beltLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.grab_speed"),
                icon = Art.Sprite("Objects_2/object-11"),
                value = () => $"{Balance.GrabInterval(S.grabLevel):0.00}s → {Balance.GrabInterval(S.grabLevel + 1):0.00}s",
                cost = () => Balance.GrabUpgradeCost(S.grabLevel),
                buy = () => S.grabLevel++
            });
        }
    }

    /// Ngã tư cuối tầng 3: vòng xoay chọn hướng (bếp / kho / quay lại) cho từng loại hàng.
    public class Splitter : MonoBehaviour
    {
        public void Build() => Conveyor.I.RegisterJunction(Conveyor.JunctionSplit, Roundabout.Setup(gameObject, Layout.SplitPoint, Conveyor.JunctionSplit));
    }

    /// Kho: nhận hàng dư từ ngã rẽ, tự đẩy hàng bếp cần lên làn bếp, bán khi người chơi bấm.
    public class Warehouse : MonoBehaviour, ISelectable
    {
        public static Warehouse I { get; private set; }

        WorldLabel label;
        Transform body;
        float pulse;
        GameState S => GameManager.I.S;

        public string Title => Loc.T("title.store");
        public Zone Zone => Zone.Line;
        public bool Full => S.StockTotal() >= Balance.StorageCap(S.storageLevel) - 1;

        SpriteRenderer bodySr;
        int shownLevel;
        float pop;

        void Awake() => I = this;

        public static string SpriteFor(int level)
        {
            int i = Mathf.Clamp(level, 1, 8) - 1;
            return "warehouse/Houses and Warehouses_" + (i < 4 ? "Wooden" : "Brick") + " Warehouse - Level " + (i % 4 + 1);
        }

        public void Build()
        {
            transform.position = Layout.Warehouse;
            Gfx.Collider(gameObject, new Vector2(2.5f, 2.4f));
            shownLevel = S.storageLevel;
            bodySr = Gfx.Pic(transform, "Body", SpriteFor(shownLevel), new Vector2(0, 0.05f), new Vector2(2.6f, 2.6f),
                Gfx.SortY(transform.position.y), new Color(0.6f, 0.45f, 0.3f));
            body = bodySr.transform;
            label = WorldLabel.Create(transform, "Label", new Vector2(0, -1.4f), WorldLabel.SizeInfo, 3f, 3000);
        }

        public void Pulse() => pulse = 1f;

        void Update()
        {
            label.Set(Loc.F("ui.store_label", Fmt.Num(S.StockTotal()), Fmt.Num(Balance.StorageCap(S.storageLevel))));
            label.Bg = Full ? new Color(0.75f, 0.15f, 0.12f, 0.92f) : WorldLabel.DarkBg;

            // Lên cấp: đổi hình nhà kho + nảy to + lấp lánh + chữ bay
            if (shownLevel != S.storageLevel)
            {
                shownLevel = S.storageLevel;
                var sp = Art.Sprite(SpriteFor(shownLevel));
                if (sp != null) { bodySr.sprite = sp; Gfx.FitTo(bodySr, new Vector2(2.6f, 2.6f)); }
                pop = 1f;
                Sparkle(transform.position);
                AudioManager.Play("jingle_levelup");
                FloatingText.Spawn(transform.position + Vector3.up * 1.2f, Loc.F("ui.store_up", shownLevel), new Color(1f, 0.9f, 0.4f), 0.4f);
            }

            pulse = Mathf.Max(0, pulse - Time.deltaTime * 4f);
            pop = Mathf.Max(0, pop - Time.deltaTime * 2.5f);
            float k = 1f + pulse * 0.04f + Mathf.Sin(pop * Mathf.PI) * 0.25f;
            body.localScale = baseScale * k;
        }

        Vector3 baseScale = Vector3.one;

        void Start() => baseScale = body.localScale;

        // Vài tia lấp lánh (Objects_1/shine_*) bung ra quanh nhà kho
        public static void Sparkle(Vector2 center)
        {
            for (int n = 0; n < 6; n++)
            {
                var pos = center + Random.insideUnitCircle * 1.2f + Vector2.up * 0.3f;
                var sr = Gfx.Pic(null, "Shine", "Objects_1/shine_0" + (n % 3 + 1), pos, new Vector2(0.5f, 0.5f), 6100, Color.white);
                sr.gameObject.AddComponent<FadeOut>().life = 0.8f + n * 0.1f;
            }
        }

        double ValueOf(Ingredient ing) => S.Stock(ing) * Balance.IngredientPrice[(int)ing];

        void Sell(Ingredient ing)
        {
            double v = ValueOf(ing);
            if (v <= 0) return;
            S.AddStock(ing, -S.Stock(ing));
            GameManager.I.Earn(v, transform.position + Vector3.up * 0.6f);
            AudioManager.Play("sell", 0.9f, 0.1f);
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.sell_all"),
                icon = Art.Sprite(UIKit.CashIcon),
                value = () =>
                {
                    double t = 0;
                    foreach (var i in IngredientDB.All) t += ValueOf(i);
                    return Fmt.Num(t);
                },
                cost = () => 0,
                buttonText = () => Loc.T("ui.sell_all"),
                buy = () => { foreach (var i in IngredientDB.All) Sell(i); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.capacity_store"),
                icon = Art.Sprite("Objects_2/object-28"),
                value = () => $"{Balance.StorageCap(S.storageLevel)} → {Balance.StorageCap(S.storageLevel + 1)}",
                cost = () => Balance.StorageUpgradeCost(S.storageLevel),
                buy = () => S.storageLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.feed_speed"),
                value = () => Loc.F("ui.every", Balance.FeedInterval(S.feedLevel).ToString("0.0")) + " → " + Balance.FeedInterval(S.feedLevel + 1).ToString("0.0") + "s",
                cost = () => Balance.FeedUpgradeCost(S.feedLevel),
                buy = () => S.feedLevel++
            });
            foreach (var ing in IngredientDB.All)
            {
                if (S.Stock(ing) <= 0) continue;
                var type = ing;
                list.Add(new UpgradeOption
                {
                    label = () => IngredientDB.Name(type),
                    icon = Art.Sprite(IngredientDB.Icon(type)),
                    value = () => Loc.F("ui.in_stock", S.Stock(type)) + " · " + Fmt.Price(Balance.IngredientPrice[(int)type]),
                    cost = () => 0,
                    buttonText = () => S.Stock(type) > 0 ? Loc.F("ui.sell", Fmt.Num(ValueOf(type))) : "-",
                    maxed = () => S.Stock(type) <= 0,
                    buy = () => Sell(type)
                });
            }
        }
    }

    /// Bảng giá (đơn giá từng loại hàng) cạnh kho.
    public class PriceBoard : MonoBehaviour, IClickable
    {
        readonly List<TextMesh> rows = new List<TextMesh>(), prices = new List<TextMesh>();
        TextMesh title;
        float timer;

        public void Build()
        {
            transform.position = Layout.PriceBoard;
            Gfx.Collider(gameObject, new Vector2(4.9f, 2.6f));
            int order = Gfx.SortY(transform.position.y, 10);
            // Khung gỗ mảnh + giấy kem; lề trong đều 0.25 ở mọi phía
            Gfx.Box(transform, "Frame", Vector2.zero, new Vector2(4.9f, 2.6f), new Color(0.38f, 0.24f, 0.13f), order);
            Gfx.Box(transform, "Paper", Vector2.zero, new Vector2(4.74f, 2.44f), new Color(0.97f, 0.9f, 0.72f), order + 1);
            Gfx.Box(transform, "Divider", new Vector2(0, 0.74f), new Vector2(4.2f, 0.025f), new Color(0.6f, 0.45f, 0.3f, 0.6f), order + 2);
            title = Gfx.Text(transform, "Title", new Vector2(0, 0.98f), "", 0.22f, new Color(0.45f, 0.25f, 0.1f), order + 3);
            title.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
            for (int i = 0; i < IngredientDB.All.Length; i++)
            {
                var ing = IngredientDB.All[i];
                float x = i < 6 ? -2.05f : 0.3f, y = 0.5f - (i % 6) * 0.28f;
                Gfx.Pic(transform, "Icon", IngredientDB.Icon(ing), new Vector2(x, y), new Vector2(0.24f, 0.24f), order + 3, IngredientDB.Color(ing));
                var t = Gfx.Text(transform, "Row", new Vector2(x + 0.2f, y), "", 0.17f, new Color(0.3f, 0.2f, 0.12f), order + 3);
                t.anchor = TextAnchor.MiddleLeft;
                rows.Add(t);
                float right = x + 1.95f;
                var pr = Gfx.Text(transform, "Price", new Vector2(right - 0.17f, y), "", 0.17f, new Color(0.2f, 0.42f, 0.12f), order + 3);
                pr.anchor = TextAnchor.MiddleRight;
                pr.fontStyle = Gfx.FontIsBold ? FontStyle.Normal : FontStyle.Bold;
                prices.Add(pr);
                Gfx.Pic(transform, "Cash", UIKit.CashIcon, new Vector2(right - 0.03f, y), new Vector2(0.2f, 0.2f), order + 3, new Color(0.4f, 0.75f, 0.35f));
            }
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0) return;
            timer = 0.5f;
            title.text = Loc.T("title.prices");
            for (int i = 0; i < rows.Count; i++)
            {
                var ing = IngredientDB.All[i];
                rows[i].text = IngredientDB.Name(ing);
                prices[i].text = Fmt.Price(Balance.IngredientPrice[(int)ing]);
            }
        }

        public void OnClick() => Hud.I.OpenPrices();
    }
}

namespace PanPastry
{
    /// Hình mờ dần rồi tự huỷ (hiệu ứng lấp lánh).
    public class FadeOut : MonoBehaviour
    {
        public float life = 0.8f;
        float t;
        SpriteRenderer sr;
        Vector3 baseScale;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            baseScale = transform.localScale;
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            if (sr != null) sr.color = new Color(1, 1, 1, 1f - k);
            transform.localScale = baseScale * (0.6f + k * 0.8f);
            if (t >= life) Destroy(gameObject);
        }
    }
}
