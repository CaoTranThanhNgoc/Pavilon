using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Việc chăm sóc ở Farm: ông chủ (đang làm thuê) đứng đúng chỗ thì làm việc chỗ đó cần.
    public enum CareAction { None, Plant, Water, Harvest, Feed, Collect, Fish, Weed, Sell, Pick, Chop } // thêm mới luôn ở cuối (nhiệm vụ lưu theo số)

    /// Chỗ cần chăm sóc (luống rau / chuồng). Toạ độ cục bộ của bản đồ Farm.
    public abstract class CareSpot : MonoBehaviour
    {
        public Vector2 Pos { get; protected set; }
        /// Khu của Farm chứa chỗ này (FarmZones; -1 = không thuộc khu nào: câu cá, cỏ dại, chợ).
        public int farmZone = -1;
        public abstract CareAction Needed { get; }
        public abstract bool InReach(Vector2 local);
        public abstract void Do();

        public virtual float ActionTime => Needed == CareAction.Harvest || Needed == CareAction.Collect ? 0.9f : 0.7f;
        public virtual double Wage => Farm.WageOf(Needed);
        /// Nông sản mà việc này làm ra (chủ Farm: cho vào kho, tự đem bán). -1 = việc không ra nông sản.
        public virtual int GoodFor(CareAction a) => -1;

        // ----- bong bóng việc cần làm (giọt nước / hạt giống / rổ thu hoạch...) -----
        SpriteRenderer bubble, bubbleIcon;
        CareAction shownAction = (CareAction)(-1);

        protected void MakeBubble(Vector2 at)
        {
            // chỉ hiện hình việc cần làm (không nền ô vuông), nhún nhẹ trên đầu chỗ cần làm
            bubbleIcon = Farm.Put(transform, "Need", null, at, 3001, Color.clear);
            bubble = bubbleIcon;
            bubbleIcon.drawMode = SpriteDrawMode.Simple;
            bubbleIcon.color = Color.white; // ô tạm tạo bằng màu trong suốt: phải bật lại màu thì mới thấy hình
        }

        protected abstract Sprite IconFor(CareAction a);

        protected void UpdateBubble()
        {
            if (bubble == null) return;
            var a = Needed;
            if (a != shownAction)
            {
                shownAction = a;
                bubble.gameObject.SetActive(a != CareAction.None);
                bubbleIcon.gameObject.SetActive(a != CareAction.None);
                var sp = IconFor(a);
                bubbleIcon.sprite = sp;
                bubbleIcon.enabled = sp != null;
                if (sp != null)
                {
                    float s = 0.6f / Mathf.Max(sp.bounds.size.x, sp.bounds.size.y);
                    bubbleIcon.transform.localScale = new Vector3(s, s, 1);
                }
            }
            if (a != CareAction.None)
            {
                float bob = Mathf.Sin(Time.time * 3f + Pos.x) * 0.05f;
                bubble.transform.localPosition = bubbleIcon.transform.localPosition = BubbleAt + new Vector2(0, bob);
            }
        }

        protected Vector2 BubbleAt;
    }

    /// Luống rau: Trống → gieo hạt → khát nước → tưới (đất sẫm lại) → lớn dần qua từng giai đoạn → khát nước lần 2 → tưới → chín → thu hoạch → Trống.
    public class CropPlot : CareSpot
    {
        public const float StepTime = 30f; // thời gian lớn qua mỗi giai đoạn (cây lớn từ từ: ~2 phút từ gieo tới chín)
        enum St { Empty, Thirsty, Growing, Ripe }

        St st;
        int stage;       // 0 = hạt vừa gieo … stages.Length-1 = chín
        float t;
        Sprite[] stages;
        Sprite seedIcon;
        System.Action<bool> setWet;
        readonly List<SpriteRenderer> plants = new List<SpriteRenderer>();
        float height;
        int crop = -1;   // loại cây đang trên luống (FarmGoods: bắp / lúa mì / cà rốt)
        float StepLen => StepTime / FarmGoods.GrowSpeed[Mathf.Max(0, crop)];

        int Last => stages.Length - 1;
        int MidWater => Mathf.Max(1, Last / 2); // giai đoạn giữa: cây khát nước lần 2

        public void Init(Vector2 pos, int cropKind, System.Action<bool> wet, int seed)
        {
            Pos = pos;
            setWet = wet;
            transform.localPosition = Vector3.zero;
            SetCrop(cropKind);
            BubbleAt = pos + new Vector2(0, 1.25f);
            MakeBubble(BubbleAt);
            // khởi đầu đa dạng cho ruộng trông "đang sống": có luống trống, đang lớn, đã chín
            var rng = new System.Random(seed);
            switch (rng.Next(4))
            {
                case 0: st = St.Empty; break;
                case 1: st = St.Thirsty; stage = rng.Next(2) == 0 ? 0 : MidWater; break;
                case 2: st = St.Growing; stage = rng.Next(Last); t = (float)rng.NextDouble() * StepLen; break;
                default: st = St.Ripe; stage = Last; break;
            }
            Refresh();
        }

        // chủ Farm: khu khoá thì không có việc; luống trống chỉ gieo được khi còn hạt giống
        public override CareAction Needed =>
            FarmZones.Locked(farmZone) ? CareAction.None
            : st == St.Empty ? (FarmZones.HasStock(farmZone) ? CareAction.Plant : CareAction.None)
            : st == St.Thirsty ? CareAction.Water : st == St.Ripe ? CareAction.Harvest : CareAction.None;

        public override bool InReach(Vector2 local) => Mathf.Abs(local.x - Pos.x) < 1.25f && Mathf.Abs(local.y - Pos.y) < 1.2f;

        /// Đổi loại cây trên luống (vẽ lại các cây): bắp / lúa mì mọc theo hàng, cà rốt từng củ.
        void SetCrop(int c)
        {
            if (c == crop) return;
            crop = c;
            var art = FarmGoods.CropArt[c];
            stages = new Sprite[art.stages.Length];
            for (int k = 0; k < stages.Length; k++) stages[k] = Farm.HH(art.stages[k]);
            seedIcon = Farm.HH(art.seed);
            height = art.row ? 1.15f : 0.62f;
            stage = Mathf.Min(stage, Last);
            foreach (var p in plants) if (p != null) Destroy(p.gameObject);
            plants.Clear();
            Vector2[] offs = art.row
                ? new[] { new Vector2(0, 0.15f), new Vector2(0, -0.75f) }
                : new[] { new Vector2(-0.5f, 0.2f), new Vector2(0.5f, 0.2f), new Vector2(-0.5f, -0.6f), new Vector2(0.5f, -0.6f) };
            foreach (var o in offs)
            {
                var at = Pos + o;
                plants.Add(Farm.Put(transform, "Crop", stages[Last], at, Gfx.SortY(at.y), Color.green));
            }
        }

        public override int GoodFor(CareAction a) => a == CareAction.Harvest ? crop : -1;

        public override void Do()
        {
            switch (st)
            {
                case St.Empty:
                    // chủ Farm: gieo đúng loại cây đã chọn cho ruộng, tốn 1 hạt giống loại đó
                    if (GameManager.I.S.farmOwned && farmZone >= 0) SetCrop(FarmGoods.CropOf(farmZone));
                    if (!FarmZones.Take(farmZone)) return;
                    st = St.Thirsty; stage = 0; break;
                case St.Thirsty: st = St.Growing; t = 0; break;            // tưới → lớn tiếp
                case St.Ripe: st = St.Empty; stage = 0; break;             // thu hoạch → luống trống
            }
            Refresh();
        }

        protected override Sprite IconFor(CareAction a) =>
            a == CareAction.Plant ? (GameManager.I.S.farmOwned && farmZone >= 0 ? FarmGoods.SeedBag(FarmGoods.CropOf(farmZone)) : seedIcon)
            : a == CareAction.Water ? Farm.WaterIcon : a == CareAction.Harvest ? FarmGoods.CropPicture(crop) : null;

        void Update()
        {
            // Farm vừa mua về: khu khoá thì ruộng trống trơn
            if (st != St.Empty && FarmZones.Locked(farmZone)) { st = St.Empty; stage = 0; t = 0; Refresh(); }
            if (st == St.Growing)
            {
                t += Time.deltaTime;
                if (t >= StepLen)
                {
                    t = 0;
                    stage++;
                    if (stage >= Last) { stage = Last; st = St.Ripe; }
                    else if (stage == MidWater) st = St.Thirsty;        // giữa chừng lại khát nước
                    Refresh();
                }
                float k = Mathf.Clamp01(t / StepLen);
                foreach (var p in plants) Scale(p, 0.92f + 0.08f * k, 1f);
            }
            else if (st == St.Ripe)
            {
                float bob = 1f + Mathf.Abs(Mathf.Sin(Time.time * 3f + Pos.x)) * 0.04f;
                foreach (var p in plants) Scale(p, bob, 1f);
            }
            UpdateBubble();
        }

        void Scale(SpriteRenderer p, float sy, float sx)
        {
            if (p.sprite == null) return;
            float s = height / Mathf.Max(0.01f, stages[Last].bounds.size.y); // cùng tỉ lệ cho mọi giai đoạn (cây nhỏ thì hình nhỏ)
            p.transform.localScale = new Vector3(s * sx, s * sy, 1);
        }

        void Refresh()
        {
            bool empty = st == St.Empty;
            setWet?.Invoke(st == St.Growing || st == St.Ripe);
            foreach (var p in plants)
            {
                p.enabled = !empty;
                if (!empty && stages[stage] != null) p.sprite = stages[stage];
                Scale(p, 1f, 1f);
                p.color = st == St.Thirsty ? new Color(0.88f, 0.88f, 0.72f) : Color.white; // khát nước: lá hơi úa
            }
        }
    }
    /// Chuồng: Đói → cho ăn → con vật lớn dần (con non) / làm ra sản phẩm → thu → lại đói.
    public class AnimalPen : CareSpot
    {
        public const float CycleTime = 75f; // mỗi lần cho ăn: hơn 1 phút sau mới có sản phẩm
        enum St { Hungry, Fed, Ready }

        St st;
        float t, growth;   // growth: 0.3 con non … 1 trưởng thành (chỉ con trưởng thành mới làm ra sản phẩm)
        Vector2 half;
        Sprite product;
        SpriteRenderer feedTrough;
        readonly List<FarmAnimal> animals = new List<FarmAnimal>();

        public void Init(Vector2 center, Vector2 size, Sprite productIcon, SpriteRenderer trough, List<FarmAnimal> herd, Vector2 bubbleAt, int seed)
        {
            Pos = center;
            half = size / 2f;
            product = productIcon;
            feedTrough = trough;
            animals.AddRange(herd);
            BubbleAt = bubbleAt;
            MakeBubble(bubbleAt);
            var rng = new System.Random(seed);
            growth = 0.3f + 0.7f * (float)rng.NextDouble();
            if (growth > 0.85f) growth = 1f;
            st = (St)rng.Next(3);
            if (st == St.Ready && growth < 1f) st = St.Fed;
            t = (float)rng.NextDouble() * CycleTime;
            Refresh();
        }

        int herdShown = -1; // số con đang hiện (chủ Farm mua thêm / chuồng khoá thì đổi)
        int Herd => FarmZones.Animals(farmZone, animals.Count);

        public override CareAction Needed => Herd <= 0 ? CareAction.None : st == St.Hungry ? CareAction.Feed : st == St.Ready ? CareAction.Collect : CareAction.None;

        /// Hiện đúng số con đang có; chuồng vừa có con đầu tiên thì là con non, đói.
        void SyncHerd()
        {
            int n = Herd;
            if (n == herdShown) return;
            if (n > 0 && herdShown == 0) { growth = 0.3f; st = St.Hungry; t = 0; }
            if (n == 0) { st = St.Hungry; t = 0; }
            herdShown = n;
            for (int k = 0; k < animals.Count; k++) if (animals[k] != null) animals[k].gameObject.SetActive(k < n);
            Refresh();
        }

        // phải vào trong chuồng (qua cổng) mới cho ăn / thu được
        public override bool InReach(Vector2 local) => Mathf.Abs(local.x - Pos.x) < half.x && Mathf.Abs(local.y - Pos.y) < half.y;

        public override void Do()
        {
            if (st == St.Hungry) { st = St.Fed; t = 0; }
            else if (st == St.Ready) st = St.Hungry;
            Refresh();
        }

        protected override Sprite IconFor(CareAction a) => a == CareAction.Feed ? Farm.FeedIcon : a == CareAction.Collect ? product : null;

        public override int GoodFor(CareAction a) => a == CareAction.Collect && farmZone >= 0 ? FarmGoods.Chicken + FarmZones.AnimalOf(farmZone) : -1;

        void Update()
        {
            SyncHerd();
            if (st == St.Fed)
            {
                t += Time.deltaTime;
                if (growth < 1f) growth = Mathf.Min(1f, growth + Time.deltaTime / (CycleTime * 3f)); // con non lớn dần khi được ăn
                // ít con thì lâu mới đủ sản phẩm (chuồng đầy = nhanh nhất)
                float cycle = CycleTime * animals.Count / Mathf.Max(1, Herd);
                if (t >= cycle)
                {
                    st = growth >= 1f ? St.Ready : St.Hungry; // chưa lớn hẳn: ăn hết lại đói, chưa làm ra sản phẩm
                    Refresh();
                }
                foreach (var a in animals) a.Grow = growth;
            }
            UpdateBubble();
        }

        void Refresh()
        {
            if (feedTrough != null) feedTrough.color = st == St.Hungry ? new Color(1, 1, 1, 0.35f) : Color.white; // máng trống / đầy
            foreach (var a in animals) a.Grow = growth;
        }
    }

    /// Bến câu cá (khúc gỗ sát bờ hồ): cá cắn câu thì hiện bong bóng → đứng tại bến giữ yên một lúc là câu được.
    public class FishingSpot : CareSpot
    {
        float nextBite;
        bool biting;

        public void Init(Vector2 pos, Vector2 bubbleAt)
        {
            Pos = pos;
            BubbleAt = bubbleAt;
            MakeBubble(bubbleAt);
            nextBite = Time.time + Random.Range(5f, 15f);
        }

        // hiện bong bóng / câu được khi cá đã bơi tới ngay trước chỗ câu
        public override CareAction Needed => biting && (fish == null || fish.AtHook) ? CareAction.Fish : CareAction.None;
        public override float ActionTime => 2.2f;
        public override bool InReach(Vector2 local) => Vector2.Distance(local, Pos) < 0.55f;
        public override void Do()
        {
            biting = false;
            nextBite = Time.time + Random.Range(15f, 30f);
            if (fish != null) { fish.Catch(); fish = null; } // kéo cá lên
        }

        PondFish fish;
        Vector2 BitePoint => Pos + new Vector2(0, -1.25f); // mặt nước ngay trước chỗ câu
        // không hiện icon cá bay phía trên: con cá thật bơi tới trước chỗ câu, quẫy và gợn nước là đủ báo hiệu
        protected override Sprite IconFor(CareAction a) => null;

        void Update()
        {
            // cá cắn câu: gọi một con trong hồ bơi tới ngay trước chỗ câu (hồ hết cá rảnh thì đợi thêm)
            if (!biting && Time.time >= nextBite)
            {
                fish = PondFish.Call(BitePoint);
                if (fish != null) biting = true;
                else nextBite = Time.time + 3f;
            }
            UpdateBubble();
        }
    }

    /// Cỏ dại mọc lan trên đồng: nhổ đi (nhận chút tiền) rồi một lúc sau mọc lại ở chỗ khác.
    public class WeedSpot : CareSpot
    {
        SpriteRenderer sr;
        System.Func<Vector2> nextPlace;
        float regrow = -1f;

        public void Init(Sprite weed, System.Func<Vector2> place)
        {
            nextPlace = place;
            Pos = place();
            sr = Farm.Put(transform, "Weed", weed, Vector2.zero, 0, new Color(0.3f, 0.5f, 0.2f));
            float s = 0.55f / Mathf.Max(0.01f, weed != null ? weed.bounds.size.y : 1f);
            sr.transform.localScale = new Vector3(s, s, 1);
            sr.color = new Color(0.62f, 0.75f, 0.45f); // cỏ dại úa, khác cỏ trang trí
            BubbleAt = new Vector2(0, 0.8f);
            Place();
        }

        void Place()
        {
            transform.localPosition = Pos;
            sr.sortingOrder = Gfx.SortY(Pos.y);
            gameObject.SetActive(true);
        }

        public bool Visible => regrow < 0;
        public override CareAction Needed => regrow < 0 ? CareAction.Weed : CareAction.None;
        public override float ActionTime => 0.6f;
        public override bool InReach(Vector2 local) => regrow < 0 && Vector2.Distance(local, Pos) < 0.75f;
        public override void Do()
        {
            regrow = Random.Range(40f, 90f);
            sr.enabled = false;
        }
        protected override Sprite IconFor(CareAction a) => null;

        void Update()
        {
            if (regrow < 0) return;
            regrow -= Time.deltaTime;
            if (regrow > 0) return;
            regrow = -1f;
            Pos = nextPlace();
            sr.enabled = true;
            Place();
        }
    }

    /// Luống hoa ở vườn hoa: nụ lớn dần (~50 giây) → nở → hái (cho vào giỏ, bán ở chợ) → lại thành nụ.
    public class FlowerSpot : CareSpot
    {
        public const float GrowTime = 50f;
        SpriteRenderer sr;
        float grow;
        float fullScale;

        public void Init(Vector2 pos, Sprite flower, float height, int seed)
        {
            Pos = pos;
            transform.localPosition = Vector3.zero;
            sr = Farm.Put(transform, "Flower", flower, pos, Gfx.SortY(pos.y), new Color(0.9f, 0.5f, 0.6f));
            fullScale = height / Mathf.Max(0.01f, flower != null ? flower.bounds.size.y : 1f);
            sr.flipX = seed % 2 == 0;
            grow = new System.Random(seed).Next(3) == 0 ? 0f : GrowTime * (float)new System.Random(seed * 7).NextDouble();
            BubbleAt = pos + new Vector2(0, height + 0.45f);
            MakeBubble(BubbleAt);
            Refresh();
        }

        bool planted = true; // chủ Farm: hái xong phải gieo hạt hoa mới (tự gieo khi còn hạt)
        bool Bloom => grow >= GrowTime;
        public override CareAction Needed => planted && Bloom && !FarmZones.Locked(farmZone) ? CareAction.Pick : CareAction.None;
        public override float ActionTime => 0.6f;
        public override bool InReach(Vector2 local) => Vector2.Distance(local, Pos) < 0.8f;
        public override void Do() { grow = 0; if (GameManager.I.S.farmOwned) planted = false; Refresh(); }
        protected override Sprite IconFor(CareAction a) => a == CareAction.Pick ? sr.sprite : null;
        public override int GoodFor(CareAction a) => a == CareAction.Pick ? FarmGoods.Flower : -1;

        void Refresh()
        {
            // nụ: nhỏ, xanh nhạt; nở: to, đủ màu
            float k = Mathf.Clamp01(grow / GrowTime);
            float s = fullScale * Mathf.Lerp(0.35f, 1f, k);
            sr.transform.localScale = new Vector3(s, s, 1);
            sr.color = Color.Lerp(new Color(0.55f, 0.8f, 0.45f), Color.white, k * k);
        }

        void Update()
        {
            if (FarmZones.Locked(farmZone)) { if (planted) { planted = false; grow = 0; } }
            else if (!planted && FarmZones.Take(farmZone)) { planted = true; grow = 0; Refresh(); }
            if (!planted && !GameManager.I.S.farmOwned) { planted = true; grow = 0; }
            sr.enabled = planted;
            if (planted && !Bloom) { grow += Time.deltaTime; Refresh(); }
            UpdateBubble();
        }
    }

    /// Thớt chẻ củi ở bãi củi: thỉnh thoảng có khúc gỗ mới chở tới → chẻ thành củi (nhận lương), đống củi cao dần.
    public class WoodSpot : CareSpot
    {
        SpriteRenderer log;
        readonly System.Collections.Generic.List<SpriteRenderer> pile = new System.Collections.Generic.List<SpriteRenderer>();
        float next;
        bool ready;
        int chopped;

        public void Init(Vector2 pos, Sprite stump, Sprite logSprite, Sprite pileSprite)
        {
            Pos = pos;
            transform.localPosition = Vector3.zero;
            var st = Farm.Put(transform, "Stump", stump, pos, Gfx.SortY(pos.y), new Color(0.5f, 0.35f, 0.2f));
            if (stump != null) { float s = 0.55f / stump.bounds.size.y; st.transform.localScale = new Vector3(s, s, 1); }
            log = Farm.Put(transform, "Log", logSprite, pos + new Vector2(0.55f, -0.05f), Gfx.SortY(pos.y - 0.06f), new Color(0.55f, 0.38f, 0.2f));
            if (logSprite != null) { float s = 0.32f / logSprite.bounds.size.y; log.transform.localScale = new Vector3(s, s, 1); }
            // đống củi bên cạnh (tối đa 4 khúc, chẻ thêm thì đống cao lên rồi được chở đi)
            for (int i = 0; i < 4; i++)
            {
                var at = pos + new Vector2(-0.75f + (i % 2) * 0.28f, 0.05f + (i / 2) * 0.16f);
                var p = Farm.Put(transform, "Pile", pileSprite, at, Gfx.SortY(pos.y + 0.1f) + i, new Color(0.55f, 0.38f, 0.2f));
                if (pileSprite != null) { float s = 0.2f / pileSprite.bounds.size.y; p.transform.localScale = new Vector3(s, s, 1); }
                p.enabled = false;
                pile.Add(p);
            }
            ready = Random.value < 0.6f;
            next = Time.time + Random.Range(10f, 25f);
            BubbleAt = pos + new Vector2(0, 1.1f);
            MakeBubble(BubbleAt);
            Refresh();
        }

        public override CareAction Needed => ready ? CareAction.Chop : CareAction.None;
        public override float ActionTime => 1.4f;
        public override bool InReach(Vector2 local) => Vector2.Distance(local, Pos) < 0.9f;
        public override void Do()
        {
            ready = false;
            chopped = (chopped + 1) % 5;
            next = Time.time + Random.Range(20f, 40f);
            Refresh();
        }
        protected override Sprite IconFor(CareAction a) => a == CareAction.Chop ? log.sprite : null;
        public override int GoodFor(CareAction a) => a == CareAction.Chop ? FarmGoods.Wood : -1;

        void Refresh()
        {
            log.enabled = ready;
            for (int i = 0; i < pile.Count; i++) pile[i].enabled = i < chopped;
        }

        void Update()
        {
            if (ready && FarmZones.Locked(farmZone)) { ready = false; Refresh(); }
            if (!ready && Time.time >= next)
            {
                // chủ Farm: mỗi khúc gỗ chở tới lấy từ kho gỗ đã mua; hết gỗ thì chờ
                if (FarmZones.Take(farmZone)) { ready = true; Refresh(); }
                else next = Time.time + 2f;
            }
            UpdateBubble();
        }
    }

    /// Sạp chợ nông sản: mang giỏ nông sản (thu hoạch / thu ở chuồng) tới đây bán.
    public class MarketSpot : CareSpot
    {
        public void Init(Vector2 pos, Vector2 bubbleAt)
        {
            Pos = pos;
            BubbleAt = bubbleAt;
            MakeBubble(bubbleAt);
        }

        public override CareAction Needed => GameManager.I.S.farmBasket > 0 ? CareAction.Sell : CareAction.None;
        public override float ActionTime => 1.0f;
        public override double Wage => Farm.WageSell * GameManager.I.S.farmBasket;
        public override bool InReach(Vector2 local) => Vector2.Distance(local, Pos) < 1.3f;
        public override void Do() => GameManager.I.S.farmBasket = 0;
        protected override Sprite IconFor(CareAction a) => a == CareAction.Sell ? Farm.HH("Sprite_Basket") : null;

        void Update() => UpdateBubble();
    }

    /// Nhiệm vụ Farm: luôn có 3 việc (vd. "Thu hoạch 6 lần", "Câu 2 con cá"); làm đủ → thưởng thêm vào lương, đổi nhiệm vụ mới.
    public static class FarmQuests
    {
        static readonly CareAction[] Kinds =
            { CareAction.Harvest, CareAction.Water, CareAction.Plant, CareAction.Feed, CareAction.Collect, CareAction.Fish, CareAction.Weed, CareAction.Sell, CareAction.Pick, CareAction.Chop };
        static readonly int[] MinCount = { 4, 4, 4, 3, 2, 2, 4, 1, 3, 2 };
        static readonly int[] MaxCount = { 8, 8, 8, 6, 4, 3, 8, 2, 6, 4 };
        static readonly double[] RewardEach = { 0.8, 0.5, 0.5, 0.6, 1.2, 2.0, 0.4, 3.0, 0.6, 1.0 };
        public const int Slots = 3;

        static GameState S => GameManager.I.S;

        /// farmQuests: mỗi nhiệm vụ 3 số (loại, cần, đã làm).
        static void Ensure()
        {
            var q = S.farmQuests;
            while (q.Count < Slots * 3) Roll(q.Count / 3);
        }

        static void Roll(int slot)
        {
            var q = S.farmQuests;
            int k;
            do { k = Random.Range(0, Kinds.Length); } while (Has(k, slot));
            int need = Random.Range(MinCount[k], MaxCount[k] + 1);
            if (q.Count < (slot + 1) * 3) { q.Add(k); q.Add(need); q.Add(0); }
            else { q[slot * 3] = k; q[slot * 3 + 1] = need; q[slot * 3 + 2] = 0; }
        }

        static bool Has(int kind, int except)
        {
            var q = S.farmQuests;
            for (int i = 0; i + 2 < q.Count; i += 3) if (i / 3 != except && q[i] == kind) return true;
            return false;
        }

        public static int Count { get { Ensure(); return Slots; } }
        public static CareAction Kind(int i) { Ensure(); return Kinds[S.farmQuests[i * 3]]; }
        public static int Need(int i) { Ensure(); return S.farmQuests[i * 3 + 1]; }
        public static int Done(int i) { Ensure(); return S.farmQuests[i * 3 + 2]; }
        public static double Reward(int i) { Ensure(); return RewardEach[S.farmQuests[i * 3]] * S.farmQuests[i * 3 + 1] + 2; }

        /// Vừa làm xong một việc ở Farm.
        public static void Report(CareAction a)
        {
            Ensure();
            var q = S.farmQuests;
            for (int i = 0; i < Slots; i++)
            {
                if (Kinds[q[i * 3]] != a) continue;
                q[i * 3 + 2]++;
                if (q[i * 3 + 2] < q[i * 3 + 1]) continue;
                double r = Reward(i);
                S.farmWageOwed += r;
                Hud.I.Toast(Loc.F("quest.done", Label(i), Fmt.Price(r)));
                AudioManager.Play("pay");
                Roll(i);
            }
        }

        public static string Label(int i) => Loc.F("quest." + Kind(i).ToString().ToLower(), Need(i));
    }

    /// Bảng nhiệm vụ ở Farm (chạm để xem).
    public class FarmQuestBoard : MonoBehaviour, ISelectable
    {
        public string Title => Loc.T("quest.title");
        public Zone Zone => Zone.Line;

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("job.pay_title"),
                icon = Art.Sprite(UIKit.CoinIcon),
                value = () => Loc.F("job.pay_hint", Mathf.RoundToInt((float)((FarmJob.Mult - 1) * 100))),
                cost = () => 0,
                buttonText = () => Loc.T("loan.open_btn"),
                buy = () => { Hud.I.CloseSheet(); Hud.I.OpenJobPopup(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("quest.basket"),
                icon = Farm.HH("Sprite_Basket"),
                value = () => Loc.F("quest.basket_val", GameManager.I.S.farmBasket)
            });
            for (int i = 0; i < FarmQuests.Count; i++)
            {
                int k = i;
                list.Add(new UpgradeOption
                {
                    label = () => FarmQuests.Label(k),
                    icon = Farm.QuestIcon(FarmQuests.Kind(k)),
                    value = () => Loc.F("quest.progress", FarmQuests.Done(k), FarmQuests.Need(k), Fmt.Price(FarmQuests.Reward(k)))
                });
            }
            if (GameManager.I.S.farmJob < 0)
                list.Add(new UpgradeOption { label = () => Loc.T("quest.need_job"), icon = Art.Sprite(UIKit.NotesIcon), value = () => Loc.T("quest.need_job_hint") });
        }
    }}
