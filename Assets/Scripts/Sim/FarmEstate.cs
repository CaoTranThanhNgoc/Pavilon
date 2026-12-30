using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Mua lại Farm: ông chủ nhà hàng thành chủ Farm.
    /// • Việc làm ở Farm (tự làm hoặc nhân công làm) thành doanh thu của quán (nhân OwnerMult so với lương làm thuê).
    /// • Nhập thùng thô rẻ hơn 30% (tự cung cấp). Nông sản thu được cho vào kho Farm, chủ tự đem bán.
    /// • Mở khoá từng khu (FarmZones), thuê người làm cho từng khu (FarmWorkers): tự làm việc trong khu, lương trả theo phút.
    public static class FarmEstate
    {
        public const double Price = 3000;
        public const double OwnerMult = 1.5;       // mỗi việc mang về = lương làm thuê × 1.5
        public const double CrateDiscount = 0.3;   // giảm giá thùng thô khi sở hữu Farm
        public const double HireCost = 150;        // phí tuyển một nhân công

        public static readonly string[] PostKeys = { "farm.post_fieldA", "farm.post_fieldB", "farm.post_chicken", "farm.post_cow", "farm.post_pig", "farm.post_garden", "farm.post_wood",
                                                     "farm.post_fieldC", "farm.post_fieldD", "farm.post_chicken2", "farm.post_cow2", "farm.post_garden2" };
        public static int Posts => PostKeys.Length;

        /// Vùng làm việc của từng khu (toạ độ cục bộ Farm): nhân công chỉ đi lại trong vùng này.
        public static Rect PostArea(int i)
        {
            switch (i)
            {
                case 0: return Rect.MinMaxRect(-20.2f, -0.6f, -12.8f, 3.4f);
                case 1: return Rect.MinMaxRect(-44.2f, -0.6f, -36.8f, 3.4f);
                case 7: return Rect.MinMaxRect(-66.2f, -0.6f, -58.8f, 3.4f);
                case 8: return Rect.MinMaxRect(-57.2f, -0.6f, -49.8f, 3.4f);
                case 2: case 3: case 4: case 9: case 10:
                    var p = Layout.Pen(FarmZones.PenOf(i)); var h = Layout.PenSize / 2f - new Vector2(0.45f, 0.4f);
                    return Rect.MinMaxRect(p.x - h.x, p.y - h.y, p.x + h.x, p.y + h.y);
                case 5: return Rect.MinMaxRect(-14.2f, -10.2f, -7.8f, -7.2f);
                case 11: return Rect.MinMaxRect(Layout.Garden2.xMin + 0.3f, Layout.Garden2.yMin + 0.6f, Layout.Garden2.xMax - 0.3f, Layout.Garden2.yMax - 0.6f);
                default: return Rect.MinMaxRect(-29f, 0.1f, -25.6f, 1.5f);
            }
        }

        static GameState S => GameManager.I.S;
        public static bool Owned => S.farmOwned;
        public static bool Hired(int post) => S.farmHands.Contains(post);
        public static int HandCount => S.farmHands.Count;

        /// Mua Farm (đã trừ tiền): đang làm thuê thì nghỉ việc và lĩnh đủ lương trước.
        public static void Buy()
        {
            if (S.farmOwned) return;
            if (S.farmJob >= 0) FarmJob.Quit();
            S.farmOwned = true;
            S.farmUnlocked = true;
            S.farmBasket = 0;
            S.contract = 0;          // chủ Farm tự cung cấp thùng thô: không còn ký hợp đồng
            S.farmZones.Clear();     // Farm mua về trống trơn: mở khoá từng khu rồi mua giống / vật nuôi
            S.farmStock.Clear();
            S.farmHands.Clear();
            Farm.I?.SyncHands();
            Hud.I?.Toast(Loc.T("farm.bought"));
            AudioManager.Play("jingle_milestone");
            GameManager.I.Save(true);
        }

        /// Thuê người w làm ở khu post (đã trừ phí tuyển). Khu đã có người thì đổi người.
        public static void Hire(int post, int w)
        {
            if (!S.farmOwned || FarmZones.Locked(post)) return;
            if (FarmWorkers.At(post) != w && FarmWorkers.ZonesOf(w).Count >= FarmWorkers.MaxZones) return; // đã nhận đủ khu
            if (!Hired(post)) S.farmHands.Add(post);
            FarmWorkers.Assign(post, w);
            Farm.I?.SyncHands();
            Hud.I?.Toast(Loc.F("farm.hand_hired", FarmWorkers.Name(w), Loc.T(PostKeys[post])));
            GameManager.I.Save(true);
        }

        public static void Fire(int post)
        {
            if (!S.farmHands.Remove(post)) return;
            FarmWorkers.Assign(post, -1);
            Farm.I?.SyncHands();
        }

        /// Kết quả một việc của chủ Farm / nhân công: ra nông sản → bay vào kho; gieo / tưới / cho ăn → không ra tiền;
        /// câu cá, nhổ cỏ → tiền ngay.
        public static void OwnerResult(CareAction act, int good, Vector2 world)
        {
            if (good >= 0)
            {
                FarmGoods.Store(good, 1);
                StoreFly.Spawn(FarmGoods.ProductIcon(good), world);
                AudioManager.Play("ui_click", 0.35f, 0.1f);
                return;
            }
            if (act == CareAction.Plant || act == CareAction.Water || act == CareAction.Feed || act == CareAction.None) return;
            GameManager.I.Earn(Income(act), world + Vector2.up * 0.4f, true);
            AudioManager.Play("pay", 0.4f, 0.1f);
        }

        /// Tiền một việc ở Farm mang về cho chủ Farm.
        public static double Income(CareAction a) =>
            (a == CareAction.None ? Farm.WagePack : a == CareAction.Sell ? Farm.WageSell : Farm.WageOf(a)) * OwnerMult;
    }

    /// Icon nông sản bay theo đường vòng từ chỗ thu hoạch vào cửa nhà kho Farm.
    public class StoreFly : MonoBehaviour
    {
        Vector3 from, to;
        float t;
        const float Dur = 0.85f;

        public static void Spawn(Sprite sp, Vector2 world)
        {
            if (sp == null) return;
            var go = new GameObject("StoreFly");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = 3200;
            if (Gfx.SpriteMat != null) sr.sharedMaterial = Gfx.SpriteMat;
            float s = 0.55f / Mathf.Max(0.01f, Mathf.Max(sp.bounds.size.x, sp.bounds.size.y));
            go.transform.localScale = new Vector3(s, s, 1);
            var f = go.AddComponent<StoreFly>();
            f.from = world;
            f.to = Layout.FarmToWorld(Layout.PackingTable + new Vector2(0, 1.3f));
            go.transform.position = world;
        }

        void Update()
        {
            t += Time.deltaTime / Dur;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
            var p = Vector3.Lerp(from, to, k);
            p.y += Mathf.Sin(k * Mathf.PI) * (1.2f + Vector3.Distance(from, to) * 0.08f); // bay vòng lên rồi rơi vào kho
            transform.position = p;
            if (t >= 1f)
            {
                FloatingText.Spawn((Vector2)to + Vector2.up * 0.4f, "+1", new Color(0.95f, 0.85f, 0.5f), 0.3f);
                Destroy(gameObject);
            }
        }
    }

    /// Nhân công Farm: một người làm một hoặc nhiều khu (khu đang đứng làm trước, hết việc mới sang khu khác); chỉ làm trong ca,
    /// hết ca thì cất hàng rồi theo đường đá ra cổng về nhà, vào ca thì từ cổng đi vào. Trong khu: thấy chỗ cần làm (gieo, tưới, thu hoạch, cho ăn, hái hoa, chẻ củi…) thì tới làm.
    /// Thu hoạch xong thì cầm theo; đủ 3 món (hoặc hết việc) thì tự đi theo đường đá về nhà kho cất hàng — lúc đó kho mới tăng.
    /// Chạm vào người làm để xem thông tin (tên, lương, thâm niên…).
    public class FarmHand : MonoBehaviour, IClickable
    {
        const int CarryMax = 3;
        readonly int[] carry = new int[FarmGoods.Count];
        int carried;
        readonly List<Vector2> route = new List<Vector2>();
        bool delivering;
        SpriteRenderer carryIcon;
        TextMesh carryText;

        public void OnClick() { if (Worker >= 0) Hud.I.OpenSheet(new WorkerInfoSheet(Worker, this)); }
        public int Carried => carried;

        /// Đi về kho: men theo đường đá, vòng qua hồ và rào (FarmPath) → vào cửa kho.
        void StartDelivery(Vector2 p)
        {
            delivering = true;
            target = null;
            work = 0;
            route.Clear();
            route.AddRange(FarmPath.Find(p, Layout.PackingTable + new Vector2(0, 0.35f)));
        }

        void Arrive(Vector2 p)
        {
            // tới kho: cất hết hàng đang cầm
            for (int g = 0; g < carry.Length; g++)
                if (carry[g] > 0) { FarmGoods.Store(g, carry[g]); carry[g] = 0; }
            FloatingText.Spawn(Layout.FarmToWorld(p) + Vector2.up * 1.3f, "+" + carried, new Color(0.95f, 0.85f, 0.5f), 0.32f);
            AudioManager.Play("ui_click", 0.35f, 0.1f);
            carried = 0;
            ShowCarry(-1);
            // quay lại khu làm việc (hết ca thì ra cổng về nhà)
            route.Clear();
            if (OnDuty) route.AddRange(FarmPath.Find(p, area.center));
            else GoHome(p);
        }

        // ----- ca làm -----
        // cổng ở cuối đường đá dưới (lối về nhà hàng); đi quá mép phải bản đồ là khuất hẳn
        static readonly Vector2 Gate = new Vector2(Layout.FarmX1 - 0.3f, Layout.PathY + 0.2f), Outside = Gate + new Vector2(1.4f, 0);
        bool away, goingHome, quit;
        /// Tới giờ phải có mặt: trong ca, hoặc sắp vào ca (ra khỏi nhà sớm cho kịp giờ).
        public bool OnDuty => !quit && Worker >= 0 && (Crew.OnShift(GameManager.I.S, Crew.FarmId(Worker)) || Crew.Soon(GameManager.I.S, Crew.FarmId(Worker), away ? Lead : 3f));
        float Lead => ((Mathf.Abs(Outside.x - area.center.x) + Mathf.Abs(Outside.y - area.center.y)) / (Speed * Mathf.Sqrt(speed)) + 1f) / GameClock.HourSeconds;

        void GoHome(Vector2 p)
        {
            goingHome = true;
            route.Clear();
            route.AddRange(FarmPath.Find(p, Gate));
            route.Add(Outside);
        }

        void SetAway(bool on)
        {
            away = on;
            goingHome = false;
            if (anim != null) anim.gameObject.SetActive(!on);
            else fallback.enabled = !on;
            GetComponent<Collider2D>().enabled = !on;
            bar.Visible = false;
            route.Clear();
            if (on) return;
            transform.localPosition = Outside;
            route.Add(Gate);
            route.AddRange(FarmPath.Find(Gate, area.center));
        }

        /// Nghỉ việc: hàng đang cầm vào kho, rồi đi bộ ra cổng.
        public void Quit()
        {
            Flush();
            ShowCarry(-1);
            quit = true;
            if (away) { Destroy(gameObject); return; }
            delivering = false;
            target = null;
            mine.Clear();
            GetComponent<Collider2D>().enabled = false;
            GoHome(transform.localPosition);
        }

        /// Cất ngay hàng đang cầm vào kho (khi cho nghỉ việc).
        public void Flush()
        {
            for (int g = 0; g < carry.Length; g++)
                if (carry[g] > 0) { FarmGoods.Store(g, carry[g]); carry[g] = 0; }
            carried = 0;
        }

        void ShowCarry(int good)
        {
            bool on = carried > 0;
            carryIcon.enabled = on;
            carryText.text = on && carried > 1 ? "×" + carried : "";
            if (good < 0) return;
            var sp = FarmGoods.ProductIcon(good);
            if (sp != null && carryIcon.sprite != sp)
            {
                carryIcon.sprite = sp;
                Gfx.FitTo(carryIcon, new Vector2(0.42f, 0.42f));
            }
        }
        const float Speed = 1.6f, Scale = 0.72f, SlowFactor = 1.6f, BodyHeight = 1.05f;
        public int Worker { get; private set; }
        string idleKey = "Waiters/Idle", sideKey = "Waiters/Walk_Side", frontKey = "Waiters/Walk_Front", backKey = "Waiters/Walk_Back";
        bool faceLeft, canWalk = true;
        float speed = 1f, hop;

        Rect area;
        SpriteAnimator anim;
        SpriteRenderer fallback;
        Bar bar;
        CareSpot target;
        float work, idleTimer;
        Vector2 wanderTo;
        /// Việc của mình: từng chỗ + khu chứa nó.
        readonly List<(CareSpot sp, Rect zone)> mine = new List<(CareSpot, Rect)>();

        /// Giao (lại) các khu cho người này.
        public void SetZones(IEnumerable<CareSpot> allSpots)
        {
            mine.Clear();
            var zones = FarmWorkers.ZonesOf(Worker);
            bool keep = false;
            foreach (var z in zones)
            {
                var a = FarmEstate.PostArea(z);
                if (a == area) keep = true;
                foreach (var sp in allSpots)
                    if (sp != null && a.Overlaps(new Rect(sp.Pos - Vector2.one * 0.6f, Vector2.one * 1.2f)) && !(sp is FishingSpot) && !(sp is MarketSpot) && !(sp is WeedSpot))
                        mine.Add((sp, a));
            }
            if (keep || zones.Count == 0) return;
            area = FarmEstate.PostArea(zones[0]); // khu đang đứng không còn của mình: sang khu khác
            target = null;
            if (anim != null || fallback != null) MoveTo(area.center);
        }

        void MoveTo(Vector2 to)
        {
            if (delivering || away || goingHome) return; // đang đi cất hàng / đang nghỉ / đang về: xong sẽ tự về khu mới
            route.Clear();
            route.AddRange(FarmPath.Find(transform.localPosition, to));
        }

        public void Init(int worker, IEnumerable<CareSpot> allSpots, bool fresh)
        {
            Worker = worker;
            if (Worker >= 0) speed = FarmWorkers.Speed[Worker];
            SetZones(allSpots);
            transform.localPosition = area.center;
            wanderTo = area.center;
            // hình người được thuê (Materia/Worker); người không có hoạt ảnh đi bộ thì nhún nhảy khi di chuyển
            string wk = Worker >= 0 ? "Worker/" + FarmWorkers.Art[Worker] : null;
            var idle = wk != null ? Art.Anim(wk + "/Idle") : null;
            if (idle != null && idle.frames.Length > 0 && idle.frames[0] != null)
            {
                idleKey = wk + "/Idle";
                canWalk = Art.Anim(wk + "/Walk_Side") != null;
                sideKey = canWalk ? wk + "/Walk_Side" : idleKey;
                frontKey = canWalk ? wk + "/Walk_Front" : idleKey;
                backKey = canWalk ? wk + "/Walk_Back" : idleKey;
                faceLeft = true; // hình đi ngang của bộ Worker quay mặt sang trái
                float fh = idle.frames[0].bounds.size.y;
                float s = BodyHeight / (0.79f * fh);
                anim = SpriteAnimator.Create(transform, "Body", new Vector2(0, 0.42f * fh * s), s, 0);
                anim.Play(idleKey);
            }
            else if (Art.Anim("Waiters/Idle") != null)
            {
                anim = SpriteAnimator.Create(transform, "Body", Vector2.zero, Scale, 0);
                anim.Play("Waiters/Idle");
                anim.Color = new Color(0.78f, 0.95f, 0.72f); // áo xanh lá: nhân công Farm
            }
            else fallback = Gfx.Box(transform, "Body", new Vector2(0, 0.4f), new Vector2(0.5f, 0.8f), new Color(0.5f, 0.75f, 0.4f), 0, true);
            bar = new Bar(transform, new Vector2(0, 1.2f), 0.6f, 0.09f, new Color(0.55f, 0.9f, 0.4f), 3010);
            bar.Visible = false;
            // hàng đang cầm: icon nông sản trên đầu + số lượng
            carryIcon = Gfx.Pic(transform, "Carry", null, new Vector2(0, 1.45f), new Vector2(0.42f, 0.42f), 3011, Color.white);
            carryIcon.enabled = false;
            carryText = Gfx.Text(transform, "CarryN", new Vector2(0.32f, 1.38f), "", 0.2f, Color.white, 3012);
            Gfx.Collider(gameObject, new Vector2(0.8f, 1.3f), new Vector2(0, 0.6f)); // chạm để xem thông tin
            away = true;
            if (!fresh && OnDuty) away = false; // mở game giữa ca: đã ở khu làm việc
            else SetAway(true);
        }

        Vector2 Clamp(Vector2 p) => new Vector2(Mathf.Clamp(p.x, area.xMin, area.xMax), Mathf.Clamp(p.y, area.yMin, area.yMax));

        /// Việc gần nhất trong khu đang đứng; khu này hết việc thì lấy việc gần nhất ở khu khác của mình.
        CareSpot FindWork(Vector2 me, out Rect zone)
        {
            CareSpot best = null;
            zone = area;
            float bd = float.MaxValue;
            foreach (var (sp, a) in mine)
            {
                if (sp == null || sp.Needed == CareAction.None) continue;
                float d = Vector2.Distance(me, sp.Pos) + (a == area ? 0f : 200f);
                if (d < bd) { bd = d; best = sp; zone = a; }
            }
            return best;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 p = transform.localPosition;
            string key = idleKey;
            bool working = false;

            bool duty = OnDuty;
            if (away)
            {
                if (!duty) return;
                SetAway(false); // vào ca: từ cổng đi vào khu
                p = transform.localPosition;
            }
            if (goingHome && duty) { goingHome = false; MoveTo(area.center); } // đang về thì được gọi lại
            if (route.Count > 0)
            {
                // đang đi về kho / quay lại khu: theo các điểm trên đường đá
                var w = route[0];
                var dd = w - p;
                float step = Speed * Mathf.Sqrt(speed) * dt;
                if (dd.magnitude <= step)
                {
                    p = w;
                    route.RemoveAt(0);
                    if (route.Count == 0 && delivering) { delivering = false; Arrive(p); }
                    else if (route.Count == 0 && goingHome)
                    {
                        if (quit) Destroy(gameObject); else SetAway(true);
                        return;
                    }
                }
                else p += dd.normalized * step;
                transform.localPosition = p;
                if (Mathf.Abs(dd.x) >= Mathf.Abs(dd.y)) { key = sideKey; if (anim != null) anim.Flip = faceLeft ? dd.x > 0 : dd.x < 0; }
                else key = dd.y > 0 ? backKey : frontKey;
                hop += dt * 12f;
                bar.Visible = false;
                Finish(p, key);
                return;
            }

            if (!duty)
            {
                // hết ca: cất hàng đang cầm rồi ra cổng về nhà
                target = null;
                work = 0;
                bar.Visible = false;
                if (carried > 0) { StartDelivery(p); return; }
                GoHome(p);
                return;
            }
            if (target == null || target.Needed == CareAction.None)
            {
                target = FindWork(p, out var zone);
                work = 0;
                if (target != null && zone != area)
                {
                    // sang khu khác: hàng đang cầm thì cất trước, rồi đi theo đường đá
                    if (carried > 0) { StartDelivery(p); return; }
                    area = zone;
                    MoveTo(Clamp(target.Pos + new Vector2(0, -0.35f)));
                    if (route.Count > 0) return;
                }
            }
            // cầm đủ hàng, hoặc hết việc mà đang cầm hàng → đi cất vào kho
            if (carried >= CarryMax || (carried > 0 && target == null)) { StartDelivery(p); return; }

            Vector2 goal;
            if (target != null)
            {
                goal = Clamp(target.Pos + new Vector2(0, -0.35f));
                if (target.InReach(p) && Vector2.Distance(p, goal) < 0.9f)
                {
                    // tới nơi: làm việc (thanh tiến độ), xong thì cộng doanh thu
                    goal = p;
                    working = true;
                    work += dt;
                    float need = target.ActionTime * SlowFactor / (speed * Crew.Pace(GameManager.I.S, Crew.FarmId(Worker)));
                    bar.Visible = true;
                    bar.Set(work / need);
                    if (work >= need)
                    {
                        var act = target.Needed;
                        int good = target.GoodFor(act);
                        target.Do();
                        if (good >= 0)
                        {
                            // nông sản: cầm theo, về kho mới cất (không bay vào kho như chủ tự làm)
                            carry[good]++;
                            carried++;
                            ShowCarry(good);
                        }
                        else FarmEstate.OwnerResult(act, good, Layout.FarmToWorld(p) + Vector2.up * 0.8f);
                        AudioManager.Play("ui_click", 0.25f, 0.1f);
                        target = null;
                        work = 0;
                        bar.Visible = false;
                    }
                }
            }
            else
            {
                // rảnh: đi dạo chậm trong khu chờ việc
                idleTimer -= dt;
                if (idleTimer <= 0)
                {
                    idleTimer = Random.Range(3f, 6f);
                    wanderTo = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
                }
                goal = wanderTo;
            }
            if (!working) bar.Visible = false;

            var d = goal - p;
            if (!working && d.magnitude > 0.05f)
            {
                p += Vector2.ClampMagnitude(d, Speed * Mathf.Sqrt(speed) * (target != null ? 1f : 0.5f) * dt);
                transform.localPosition = p;
                if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) { key = sideKey; if (anim != null) anim.Flip = faceLeft ? d.x > 0 : d.x < 0; }
                else key = d.y > 0 ? backKey : frontKey;
                hop += dt * 12f;
            }
            else hop = 0;
            Finish(p, key);
        }

        void Finish(Vector2 p, string key)
        {
            // người chỉ có hình đứng: nhún nhảy nhẹ khi di chuyển cho đỡ "trượt"
            if (anim != null && !canWalk) anim.Renderer.transform.parent.localScale = new Vector3(1f, 1f + Mathf.Abs(Mathf.Sin(hop)) * 0.06f, 1f);
            int order = Gfx.SortY(p.y, 2);
            if (anim != null) { anim.Play(key); anim.Order = order; }
            else if (fallback != null) fallback.sortingOrder = order;
        }
    }
}
