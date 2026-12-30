using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public enum CState { ToQueue, Queue, ToSeat, Reading, Calling, WaitingFood, Eating, Happy, Leaving }

    public class Customer : MonoBehaviour
    {
        const float Speed = 2.5f, Scale = 0.8f, HappyTime = 1f, AngryBelow = 0.3f;

        public CState State { get; private set; }
        public Cuisine Pref { get; private set; }
        public bool Vip { get; private set; }
        public Seat Seat { get; private set; }
        public bool WaiterClaimed;
        public int DrawOrder { get; private set; }
        public float CallTime { get; private set; }   // lúc bắt đầu gọi bồi bàn (ai gọi trước được nhận đơn trước)   // lớp vẽ hiện tại (bồi bàn đứng sát khách ngồi thì nằm sau lớp này)
        public List<Customer> Group { get; private set; }   // cả đoàn (khách lẻ: chỉ mình)
        public readonly List<OrderItem> Items = new List<OrderItem>();

        float patience, patienceMax, timer, seatedWait, jitter;
        bool inQueue;
        bool matched, angry;
        readonly List<Vector2> path = new List<Vector2>();
        string skin;

        SpriteAnimator anim;
        SpriteRenderer fallbackBody, bubbleBg, lureIcon;
        Bar patienceBar;
        TextMesh bubbleText;

        GameManager GM => GameManager.I;

        public float Urgency => patienceMax > 0 ? patience / patienceMax : 1f;

        public void Init(Cuisine pref, bool vip, List<Customer> group, int index)
        {
            Pref = pref;
            Vip = vip;
            Group = group;
            // Xuất hiện ở đầu vỉa hè, đi bộ xuống như người đi đường rồi rẽ vào cửa (đoàn đi nối đuôi nhau)
            transform.position = new Vector2(Layout.SidewalkLanes[Random.Range(0, 2)], Layout.StreetTopY + index * 0.7f);

            // Khẩu vị Việt: Customer01–04, Âu: 05–08, VIP: 09–10 (Docs mục 5.4)
            int n = vip ? Random.Range(9, 11) : pref == Cuisine.VN ? Random.Range(1, 5) : Random.Range(5, 9);
            skin = "Customer" + n.ToString("00") + "/";
            if (Art.Anim(skin + "StandAndWait") != null)
            {
                // Nhân vật trong khung gốc lệch trái ~15px: bù lại để ngồi đúng giữa ghế
                anim = SpriteAnimator.Create(transform, "Body", new Vector2(0.12f, 0), Scale, 0);
                anim.Play(skin + "StandAndWait");
            }
            else
            {
                var c = vip ? new Color(1f, 0.8f, 0.2f) : pref == Cuisine.VN ? new Color(0.9f, 0.35f, 0.3f) : new Color(0.3f, 0.5f, 0.9f);
                fallbackBody = Gfx.Box(transform, "Body", Vector2.zero, new Vector2(0.6f, 0.6f), c, 0, true);
            }

            patienceBar = new Bar(transform, new Vector2(0, 0.78f), 0.7f, 0.1f, Color.green, 3010);
            patienceBar.Visible = false;
            jitter = Random.Range(-0.2f, 0.2f);
            Nav.Movers.Add(this);
            bubbleBg = Gfx.Pic(transform, "Bubble", "Ui/Bubble_Background", new Vector2(0, 1.12f), new Vector2(0.5f, 0.5f), 3011, new Color(1, 1, 1, 0.9f));
            bubbleBg.enabled = false;
            bubbleText = Gfx.Text(transform, "BubbleText", new Vector2(0, 1.12f), "", 0.35f, UIKit.Ink, 3013);
            // Bong bóng món ăn khi còn ngoài phố: bị mùi thơm / món hot / biển hiệu thu hút
            var lure = GM.HotDish ?? GM.PickDish(pref);
            if (lure != null && index == 0)
            {
                lureIcon = Gfx.Food(transform, "Lure", lure, new Vector2(0, 1.12f), 0.36f, 3012);
                bubbleBg.enabled = true;
            }
            StartPatience(Balance.QueuePatience);
            State = CState.ToQueue;
        }

        void StartPatience(float baseValue)
        {
            patienceMax = baseValue * Balance.PatienceMult(GM.S.rating, GM.S.milestonesReached)
                * (Vip ? Balance.VipPatienceMult : 1f)
                * (GM.InRush ? Balance.RushPatienceMult : 1f);
            patience = patienceMax;
        }

        // Khu hàng chờ thoáng: đi thẳng
        public void SetQueueTarget(Vector2 p)
        {
            path.Clear();
            Vector2 pos = transform.position;
            // Còn ngoài phố: đi xuống tới lối giữa hiên, theo lối đó vào cửa (không xuyên bàn ngoài trời)
            if (pos.x > Layout.PatioEnd && pos.y > Layout.OutsideAisleY + 0.02f) path.Add(new Vector2(pos.x, Layout.OutsideAisleY));
            if (pos.x > Layout.DoorOutside.x + 0.05f) path.Add(new Vector2(Layout.DoorOutside.x, Layout.OutsideAisleY));
            if (pos.x > Layout.DoorInside.x + 0.05f) path.Add(Layout.DoorInside);
            path.Add(p);
        }

        public void AssignSeat(Seat s)
        {
            Seat = s;
            s.occupant = this;
            path.Clear();
            var route = Nav.RouteAny(transform.position, new Vector2(s.pos.x, s.aisleY), jitter);
            path.AddRange(route);
            path.Add(s.pos);
            State = CState.ToSeat;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (State)
            {
                case CState.ToQueue:
                case CState.Queue:
                    State = Move(dt) ? CState.Queue : CState.ToQueue;
                    // Chỉ bắt đầu sốt ruột khi đã vào hàng chờ trong quán
                    if (State == CState.Queue) inQueue = true;
                    if (inQueue) TickPatience(dt);
                    break;
                case CState.ToSeat:
                    if (Move(dt)) { State = CState.Reading; timer = Balance.ReadMenuTime; }
                    break;
                case CState.Reading:
                    timer -= dt;
                    if (timer <= 0)
                    {
                        State = CState.Calling;
                        CallTime = Time.time;
                        AudioManager.PlayAt("call_waiter", transform.position, 0.45f, 0.3f);
                        StartPatience(Balance.SeatPatience);
                        seatedWait = 0;
                    }
                    break;
                case CState.Calling:
                case CState.WaitingFood:
                    seatedWait += dt;
                    TickPatience(dt);
                    break;
                case CState.Eating:
                    timer -= dt;
                    if (timer <= 0) { Pay(); State = CState.Happy; timer = HappyTime; }
                    break;
                case CState.Happy:
                    timer -= dt;
                    if (timer <= 0) Leave(false);
                    break;
                case CState.Leaving:
                    if (Move(dt)) Destroy(gameObject);
                    break;
            }
            UpdateVisuals();
        }

        // Đi lần lượt qua các điểm của lộ trình (theo lối đi giữa các dãy bàn)
        void OnDestroy() => Nav.Movers.Remove(this);

        bool Move(float dt)
        {
            // Ngoài phố đi thong thả như người đi đường, vào trong quán thì đi bình thường
            float step = (transform.position.x > Layout.PatioEnd ? Layout.WalkSpeed * 1.2f : Speed) * dt;
            while (path.Count > 0)
            {
                Vector2 pos = transform.position, next = path[0];
                Vector2 d = next - pos;
                float dist = d.magnitude;
                if (dist < 0.02f) { transform.position = next; path.RemoveAt(0); continue; }
                // Né người phía trước: chậm lại + bước sang phải một chút
                var side = Nav.Avoid(this, pos, d / dist, out float slow);
                transform.position = Vector2.MoveTowards(pos, next, step * slow) + side * (step * 0.5f);
                return false;
            }
            return true;
        }

        void TickPatience(float dt)
        {
            patience -= dt;
            if (patience <= 0) Leave(true);
        }

        /// Gọi khi bồi bàn tới nhận đơn.
        public void TakeOrder()
        {
            if (State != CState.Calling) return;
            GenerateOrder();
            foreach (var it in Items) OrderSystem.I.Add(it);
            State = CState.WaitingFood;
        }

        void GenerateOrder()
        {
            // Mỗi khách 1 món để vừa thẻ món 4 ô của bàn 4 chỗ (VIP gọi thêm 1 món loại ẩm thực còn lại)
            int count = Vip ? 2 : 1;
            var main = GM.PickDish(Pref);
            matched = main.cuisine == Pref;
            Items.Add(new OrderItem { dish = main, owner = this });

            for (int i = 1; i < count; i++)
            {
                // VIP gọi cả hai loại ẩm thực trong một đơn
                var pref = Vip ? (Pref == Cuisine.VN ? Cuisine.West : Cuisine.VN) : Pref;
                var d = GM.PickDish(pref);
                if (d != null) Items.Add(new OrderItem { dish = d, owner = this });
            }
        }

        static DishDef PickDish(Cuisine pref)
        {
            var all = new List<DishDef>();
            var preferred = new List<DishDef>();
            foreach (var d in DishDB.All)
            {
                if (!GameManager.I.IsUnlocked(d)) continue;
                all.Add(d);
                if (d.cuisine == pref) preferred.Add(d);
            }
            if (all.Count == 0) return null;
            var pool = preferred.Count > 0 && Random.value < Balance.PreferMatchChance ? preferred : all;
            return pool[Random.Range(0, pool.Count)];
        }

        public void OnServed(OrderItem item)
        {
            if (State != CState.WaitingFood) { item.state = ItemState.Canceled; return; } // đã rời bàn: bỏ món
            item.state = ItemState.Served;
            AudioManager.PlayAt("serve", transform.position, 0.5f, 0.12f);
            foreach (var it in Items) if (it.state != ItemState.Served) return;
            State = CState.Eating;
            timer = Balance.EatTime;
        }

        void Pay()
        {
            double total = 0;
            foreach (var it in Items) total += it.dish.price * Balance.PriceMult(GM.S.GetLevel(it.dish.id));
            if (Vip) total *= Balance.VipPayMult;
            bool fast = seatedWait <= patienceMax * Balance.TipFastFraction;
            if (matched && fast) total *= 1 + Balance.TipRate;
            GM.Earn(total, transform.position + Vector3.up * 0.6f);
            AudioManager.PlayAt("pay", transform.position, 0.7f, 0.1f);
            if (matched && fast) AudioManager.PlayAt("tip", transform.position, 0.5f, 0.2f);
            GM.CustomerSatisfied(fast && matched);
            Ranking.OnServed(GM.S, fast && matched, seatedWait);
        }

        public void Leave(bool isAngry)
        {
            if (State == CState.Leaving) return;
            angry = isAngry;
            if (isAngry)
            {
                foreach (var it in Items)
                    if (it.state != ItemState.Served) it.state = ItemState.Canceled;
                GM.CustomerLeftAngry();
                Ranking.OnAngry(GM.S);
                AudioManager.PlayAt("angry", transform.position, 0.6f, 0.3f);
                FloatingText.Spawn(transform.position + Vector3.up * 0.7f, ">:(", new Color(1f, 0.35f, 0.25f), 0.5f);
            }
            path.Clear();
            if (Seat != null)
            {
                path.Add(new Vector2(Seat.pos.x, Seat.aisleY));
                path.AddRange(Nav.RouteAny(new Vector2(Seat.pos.x, Seat.aisleY), Layout.DoorOutside, jitter));
                Seat.occupant = null;
                Seat = null;
            }
            else if (transform.position.x < Layout.RestaurantEnd)
            {
                path.Add(Layout.DoorInside);
                path.Add(Layout.DoorOutside);
            }
            // Ra hiên theo lối giữa rồi hoà vào dòng người đi xuống cuối phố
            float lane = Layout.SidewalkLanes[Random.Range(0, Layout.SidewalkLanes.Length)];
            path.Add(new Vector2(Layout.DoorOutside.x, Layout.OutsideAisleY));
            path.Add(new Vector2(lane, Layout.OutsideAisleY));
            path.Add(new Vector2(lane, Layout.StreetBottomY));
            Hall.I.RemoveFromQueue(this);
            State = CState.Leaving;
        }

        string AnimKey()
        {
            bool seated = State >= CState.Reading && State <= CState.Happy;
            if (seated && Seat != null && Seat.backView) return "BackViewAnim01";
            switch (State)
            {
                case CState.Reading: return "ReadMenu";
                case CState.Calling: return Urgency < AngryBelow ? "Angry01" : "CallWaiters";
                case CState.WaitingFood: return Urgency < AngryBelow ? "Angry01" : "Waiting For the Food01";
                case CState.Eating: return "Eat";
                case CState.Happy: return "Satisfied01";
                case CState.Leaving: return angry ? "StandAndAngry" : "StandAndWait";
                default: return Urgency < AngryBelow ? "StandAndAngry" : "StandAndWait";
            }
        }

        void UpdateVisuals()
        {
            // Người đang đi / đứng: vẽ trên mọi đồ vật (không bị bàn, tường, mái hiên che)
            int order = Gfx.SortY(transform.position.y, Layout.PeopleBias);
            // Khách giận đang bỏ về: vẽ trên mọi đồ vật để người chơi thấy rõ
            if (State == CState.Leaving && angry) order = 5000;
            // Ghế trên: vẽ đè lên bàn nhưng che phần thân dưới mép bàn (SpriteMask của bàn)
            // → trông như ngồi sau bàn, tay đặt trên mặt bàn.
            bool atTopSeat = Seat != null && !Seat.backView && State >= CState.Reading && State <= CState.Happy;
            bool seated = Seat != null && State >= CState.Reading && State <= CState.Happy;
            if (seated) order = Gfx.SortY(transform.position.y);
            if (atTopSeat) order = Gfx.SortY(Seat.tableY, 6);
            if (anim != null)
            {
                anim.Play(skin + AnimKey());
                anim.Order = order;
                DrawOrder = order;
                anim.Renderer.maskInteraction = atTopSeat ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
            }
            else fallbackBody.sortingOrder = order;

            bool waiting = (inQueue && (State == CState.ToQueue || State == CState.Queue)) || State == CState.Calling || State == CState.WaitingFood;
            patienceBar.Visible = waiting;
            if (waiting)
            {
                patienceBar.Set(Urgency);
                patienceBar.Color = Bar.PatienceColor(Urgency);
            }

            // Bong bóng "!" khi gọi bồi bàn. Món đã gọi hiện trên thẻ món cạnh bàn (HallTable).
            bool calling = State == CState.Calling;
            bool luring = lureIcon != null && State == CState.ToQueue && transform.position.x > Layout.RestaurantEnd;
            if (lureIcon != null) lureIcon.enabled = luring;
            bubbleBg.enabled = calling || luring;
            bubbleText.text = calling ? "!" : "";
        }
    }
}
