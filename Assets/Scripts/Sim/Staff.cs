using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Quầy ra món + quản lý bồi bàn (thuê, nâng tốc độ).
    public class StaffDesk : MonoBehaviour, ISelectable
    {
        readonly List<Waiter> waiters = new List<Waiter>();
        WorldTag hireTag;
        SpriteAnimator hireFigure;
        WorldLabel hireCaption;
        bool figureGray, opened;
        /// Bồi bàn vừa cho nghỉ việc (để đúng người đó ra về); -1 = không rõ.
        public static int FiredIndex = -1;

        GameState S => GameManager.I.S;

        public string Title => Loc.T("title.staff");
        public Zone Zone => Zone.Hall;

        public void Build()
        {
            transform.position = Layout.StaffDesk;
            Gfx.Collider(gameObject, new Vector2(1.9f, 1.8f));
            int order = Gfx.SortY(Layout.StaffDesk.y);
            Gfx.Prop(transform, "Counter", "Other Assets/Dishes", Vector2.zero, order, 0.8f,
                new Vector2(1.7f, 1.1f), new Color(0.85f, 0.85f, 0.88f));
            // Chỗ thuê bồi bàn: hình bồi bàn đứng cạnh tủ lon đỏ — xám khi chưa thuê được, có màu khi thuê được
            var spot = new GameObject("HireSpot");
            spot.transform.SetParent(transform, false);
            spot.transform.position = Layout.HireSpot;
            spot.AddComponent<HireSpot>().desk = this;
            Gfx.Collider(spot, new Vector2(1.0f, 1.5f));
            hireFigure = SpriteAnimator.Create(spot.transform, "Figure", Vector2.zero, 0.8f, Gfx.SortY(Layout.HireSpot.y));
            hireFigure.Play("Waiters/Idle");
            hireCaption = WorldLabel.Create(spot.transform, "Caption", new Vector2(0, 0.95f), WorldLabel.SizeArea, 3.6f, 3000);
            hireTag = WorldTag.Create(spot.transform, "Price", new Vector2(0, -0.82f), 1.5f);
            hireTag.Clicked = Hire;
            SyncWaiters();
            opened = true;
            GameManager.I.StaffChanged += SyncWaiters;
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.StaffChanged -= SyncWaiters;
        }

        void SyncWaiters()
        {
            while (waiters.Count < S.waiterCount)
            {
                var w = new GameObject("Waiter").AddComponent<Waiter>();
                w.transform.SetParent(transform.parent, false);
                w.Index = waiters.Count;
                w.Build(Layout.WaiterHome + new Vector2(waiters.Count * 0.7f, 0), opened); // người mới thuê đi từ ngoài phố vào
                waiters.Add(w);
            }
            // cho nghỉ việc: người đó bỏ việc đang làm, đi ra khỏi quán (hồ sơ đã dồn số)
            while (waiters.Count > S.waiterCount)
            {
                int at = FiredIndex >= 0 && FiredIndex < waiters.Count ? FiredIndex : waiters.Count - 1;
                FiredIndex = -1;
                var gone = waiters[at];
                waiters.RemoveAt(at);
                if (gone == null) continue;
                gone.Release();
                gone.WalkOut();
                Destroy(gone.gameObject);
            }
            // Chỗ đứng chờ: người phục vụ trong quán xếp hàng ngang chia đều sảnh (lối đi sát dải bếp),
            // người phục vụ ngoài hiên đứng chờ ở góc hiên cạnh cửa
            int n = waiters.Count;
            var inside = new List<Waiter>();
            int outside = 0;
            for (int k = 0; k < n; k++)
            {
                waiters[k].Index = k;
                if (waiters[k].ServeZone == 2) waiters[k].SetHome(Layout.PatioWaiterHome(outside++));
                else inside.Add(waiters[k]);
            }
            for (int k = 0; k < inside.Count; k++)
            {
                float x = Layout.WaiterRowX0 + (k + 0.5f) * (Layout.WaiterRowX1 - Layout.WaiterRowX0) / inside.Count;
                inside[k].SetHome(new Vector2(x, Layout.WaiterRowY));
            }
        }

        string MilestoneLock => Loc.F("ui.at_milestone", Fmt.Num(Balance.MilestoneValue(Balance.HireUnlockMilestones - 1)));

        void Update()
        {
            bool maxed = S.waiterCount >= Balance.MaxWaiters;
            hireTag.Visible = !maxed;
            hireFigure.gameObject.SetActive(!maxed);
            if (maxed) { hireCaption.Set(""); return; }

            double cost = Balance.WaiterHireCost(S.waiterCount);
            bool allowed = GameManager.I.HireUnlocked;
            bool canHire = allowed && S.money >= cost;
            hireTag.Set("", Fmt.Num(cost), canHire);
            hireCaption.Set(!allowed ? MilestoneLock : Loc.F("ui.staff_label", S.waiterCount));
            SetFigureGray(!canHire);
        }

        void SetFigureGray(bool gray)
        {
            if (figureGray == gray) return;
            figureGray = gray;
            var mat = gray ? Art.GrayMaterial : Gfx.SpriteMat;
            if (mat != null) hireFigure.Renderer.sharedMaterial = mat;
            hireFigure.Color = gray ? new Color(0.85f, 0.85f, 0.85f, 0.8f) : Color.white;
            hireFigure.Speed = gray ? 0f : 1f;
        }

        public void Hire()
        {
            if (!GameManager.I.HireUnlocked) { Hud.I.Toast(MilestoneLock); return; }
            if (S.waiterCount >= Balance.MaxWaiters) return;
            if (!GameManager.I.TrySpend(Balance.WaiterHireCost(S.waiterCount))) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            S.waiterCount++;
            GameManager.I.NotifyStaffChanged();
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.waiters"),
                icon = Art.Anim("Waiters/Idle")?.frames[0],
                value = () => $"{S.waiterCount} → {S.waiterCount + 1}",
                cost = () => Balance.WaiterHireCost(S.waiterCount),
                locked = () => GameManager.I.HireUnlocked ? null
                    : Loc.F("ui.at_milestone", Fmt.Num(Balance.MilestoneValue(Balance.HireUnlockMilestones - 1))),
                maxed = () => S.waiterCount >= Balance.MaxWaiters,
                buy = () => { S.waiterCount++; GameManager.I.NotifyStaffChanged(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.walk_speed"),
                value = () =>
                {
                    int lv = S.waiterSpeedLevel;
                    string v = $"{Balance.WaiterSpeed(lv):0.0} → {Balance.WaiterSpeed(lv + 1):0.0}";
                    return lv < Balance.WaiterCarry2Level ? v + "  (" + Loc.F("ui.carry2", Balance.WaiterCarry2Level) + ")"
                        : v + "  (" + Loc.F("ui.carry", 3) + ")";
                },
                cost = () => Balance.WaiterSpeedCost(S.waiterSpeedLevel),
                buy = () => S.waiterSpeedLevel++
            });
            // lịch làm, lương, xét lương: một chỗ duy nhất
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("hr.title"),
                icon = Art.Sprite(UIKit.NotesIcon),
                value = () => Loc.F("hr.team_day", S.chefs.Count + S.waiterCount, Fmt.Price(Crew.ChefsDay(S) + Crew.WaitersDay(S))),
                cost = () => 0,
                buttonText = () => Loc.T("hr.open"),
                buy = () => Hud.I.OpenSheet(HrSheet.Rest)
            });
        }
    }

    /// Chạm vào hình bồi bàn cạnh tủ đỏ để thuê.
    public class HireSpot : MonoBehaviour, IClickable
    {
        public StaffDesk desk;
        public void OnClick() => desk.Hire();
    }

    /// Bồi bàn: ưu tiên bưng món cho khách đã gọi, gom món cùng bàn, rồi mới nhận đơn mới.
    /// Mỗi người phụ trách một khu bàn (chia đều), rảnh thì sang giúp khu khác.
    public class Waiter : MonoBehaviour, ISelectable
    {
        public static readonly List<Waiter> All = new List<Waiter>();
        public static int IdleCount()
        {
            int n = 0;
            foreach (var w in All) if (w != null && w.OnDuty && w.IsIdle) n++;
            return n;
        }

        public bool IsIdle => current == null && steps.Count == 0 && !arriving;

        /// Tới giờ phải có mặt: trong ca (ra khỏi nhà sớm cho kịp giờ); ca cuối nán lại tới khi phục vụ xong khách còn trong quán (tối đa ~2 giờ game sau 0:00).
        public bool Due
        {
            get
            {
                string id = Crew.WaiterId(Index);
                return Crew.OnShift(S, id) || Crew.Soon(S, id, Commute.Lead(home, Balance.WaiterSpeed(S.waiterSpeedLevel)) * (away ? 1f : 1.3f))
                    || (!away && !leaving && GameClock.Night(S) && Hall.I != null && Hall.I.HasGuests && Crew.JustOff(S, id, 2.4f));
            }
        }
        /// Đang có mặt trong quán và làm việc được.
        public bool OnDuty => !away && !arriving && !leaving && Due;

        bool away, arriving, leaving;                     // đã về (không ở quán) · đang đi bộ tới · đang đi về
        float lane;                                       // làn vỉa hè của người này
        readonly List<Customer> serving = new List<Customer>(); // khách đang trên đường tới nhận đơn
        static Vector2 Gate => new Vector2(Layout.DoorOutside.x, Layout.OutsideAisleY); // trước bậc thềm

        /// Khuất hẳn (đã đi hết phố) / xuất hiện ở đầu vỉa hè để đi làm.
        void SetAway(bool on)
        {
            if (away == on) return;
            away = on;
            leaving = false;
            arriving = !on;
            if (anim != null) anim.gameObject.SetActive(!on);
            else fallbackBody.enabled = !on;
            GetComponent<Collider2D>().enabled = !on;
            if (on) Nav.Movers.Remove(this);
            else
            {
                Nav.Movers.Add(this);
                transform.position = Commute.Start(Index, 0.4f); // lệch với đầu bếp vào cùng ca
                routeTarget = new Vector2(float.NaN, float.NaN);
            }
        }

        /// Nghỉ việc: một người đi bộ ra khỏi quán thay cho bồi bàn này (đối tượng này bị bỏ ngay sau đó).
        public void WalkOut()
        {
            if (away || anim == null) return;
            Vector2 p = transform.position;
            Commuter.Create(transform.parent, p, false, Scale, TierTint).Go(Commute.WayOut(p, lane, jitter), null);
        }

        /// Trả lại việc đang nhận dở (trước khi nghỉ việc) để người khác làm tiếp.
        public void Release()
        {
            foreach (var it in carrying) if (it.state == ItemState.Carried) it.state = ItemState.Ready;
            foreach (var it in carrying) it.claimed = false;
            if (steps.Count > 0 || current != null)
            {
                foreach (var it in picked) if (it.state == ItemState.Ready) it.claimed = false;
                foreach (var c in serving) if (c != null && c.State == CState.Calling) c.WaiterClaimed = false;
            }
            carrying.Clear();
            steps.Clear();
            current = null;
        }
        class Step
        {
            public Vector2 pos;
            public float wait;
            public float lookX = float.NaN; // đứng tại đây thì quay mặt về phía x này (bàn)
            public Func<bool> valid;
            public Action arrive;
        }

        readonly Queue<Step> steps = new Queue<Step>();
        readonly List<OrderItem> carrying = new List<OrderItem>();
        readonly List<OrderItem> picked = new List<OrderItem>();
        const float Scale = 0.8f;

        readonly List<SpriteRenderer> plates = new List<SpriteRenderer>();
        readonly List<DishDef> plateDish = new List<DishDef>();
        Step current;
        float waited;
        Vector2 home, moveDir;
        readonly List<Vector2> route = new List<Vector2>();
        Vector2 routeTarget = new Vector2(float.NaN, float.NaN);
        bool moving;
        SpriteAnimator anim;
        SpriteRenderer fallbackBody;

        GameState S => GameManager.I.S;

        float jitter;

        void OnDestroy()
        {
            Nav.Movers.Remove(this);
            All.Remove(this);
        }

        // Mọi bồi bàn dùng chung một bộ chỉ số → bảng nâng cấp giống hệt nhau
        public string Title => Loc.F("ui.waiter_n", Index + 1) + " · " + Loc.F("ui.level", S.waiterSpeedLevel);
        public Zone Zone => Zone.Hall;

        static readonly string[] ZoneKeys = { "ui.zone_all", "ui.zone_in", "ui.zone_out" };

        public void GetOptions(List<UpgradeOption> list)
        {
            // ca làm + lương mỗi ngày (bấm mở bảng Nhân sự)
            list.Add(Crew.Option(S, Crew.WaiterId(Index)));
            // Khu vực phục vụ riêng của người này: mọi nơi → trong quán → ngoài hiên
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.serve_zone"),
                icon = Art.Sprite(UIKit.MapIcon),
                value = () => Loc.T(ZoneKeys[ServeZone]),
                cost = () => 0,
                buttonText = () => Loc.T("ui.change"),
                buy = () =>
                {
                    while (S.waiterZones.Count <= Index) S.waiterZones.Add(0);
                    S.waiterZones[Index] = (S.waiterZones[Index] + 1) % ZoneKeys.Length;
                    GameManager.I.NotifyStaffChanged(); // xếp lại chỗ đứng chờ
                }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.walk_speed"),
                icon = Art.Anim("Waiters/Walk_Side")?.frames[0],
                value = () => $"{Balance.WaiterSpeed(S.waiterSpeedLevel):0.0} → {Balance.WaiterSpeed(S.waiterSpeedLevel + 1):0.0}",
                cost = () => Balance.WaiterSpeedCost(S.waiterSpeedLevel),
                buy = () => S.waiterSpeedLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.carry_label"),
                icon = Art.Anim("Waiters/Walk_FrontW2Plates")?.frames[0],
                value = () =>
                {
                    int now = Balance.WaiterCarry(S.waiterSpeedLevel);
                    return S.waiterSpeedLevel < Balance.WaiterCarry2Level
                        ? Loc.F("ui.carry", now) + "  (" + Loc.F("ui.carry2", Balance.WaiterCarry2Level) + ")"
                        : Loc.F("ui.carry", now);
                }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.waiters"),
                icon = Art.Anim("Waiters/Idle")?.frames[0],
                value = () => Loc.F("ui.staff_label", S.waiterCount)
            });
        }

        public void Build(Vector2 homePos, bool fresh)
        {
            home = homePos;
            lane = Commute.Lane(Index);
            jitter = UnityEngine.Random.Range(-0.15f, 0.15f);
            Nav.Movers.Add(this);
            All.Add(this);
            Gfx.Collider(gameObject, new Vector2(0.7f, 1.2f), new Vector2(0, 0.1f)); // chạm để mở bảng nâng cấp
            transform.position = homePos;
            if (Art.Anim("Waiters/Idle") != null)
            {
                anim = SpriteAnimator.Create(transform, "Body", Vector2.zero, Scale, 0);
                anim.Play("Waiters/Idle");
            }
            else fallbackBody = Gfx.Box(transform, "Body", Vector2.zero, new Vector2(0.55f, 0.55f), Color.white, 10, true);
            for (int i = 0; i < 3; i++)
            {
                plates.Add(null);
                plateDish.Add(null);
            }
            if (fresh || !Due) SetAway(true);
        }

        // Bồi bàn tái dùng một bộ sprite: đổi màu nhẹ theo cấp tốc độ (Docs mục 4)
        Color TierTint =>
            S.waiterSpeedLevel >= 25 ? new Color(1f, 0.93f, 0.7f)
            : S.waiterSpeedLevel >= Balance.WaiterCarry2Level ? new Color(0.85f, 0.93f, 1f)
            : Color.white;

        string AnimKey()
        {
            bool carry = carrying.Count > 0;
            if (!moving)
                return current != null && !float.IsNaN(current.lookX)
                    ? (carry ? "Waiters/Walk_SideWPlate" : "Waiters/GetOrders")
                    : "Waiters/Idle";
            if (Mathf.Abs(moveDir.x) > Mathf.Abs(moveDir.y))
                return carry ? "Waiters/Walk_SideWPlate" : "Waiters/Walk_Side";
            if (moveDir.y > 0) return carry ? "Waiters/Walk_BackWplates" : "Waiters/Walk_Back";
            return carry ? (carrying.Count > 1 ? "Waiters/Walk_FrontW2Plates" : "Waiters/Walk_FrontW1Plates") : "Waiters/Walk_Front";
        }

        void UpdateVisuals()
        {
            int order = Gfx.SortY(transform.position.y, Layout.PeopleBias + 1);
            // Đứng sát / phía sau khách đang ngồi: khách được vẽ đè lên bồi bàn (không đứng "trên đầu" khách)
            Vector2 me = transform.position;
            foreach (var seat in Hall.I.Seats)
            {
                var c = seat.occupant;
                if (c == null || !seat.Seated) continue;
                Vector2 d = (Vector2)c.transform.position - me;
                if (Mathf.Abs(d.x) < 0.8f && d.y > -1.5f && d.y < 1.3f)
                    order = Mathf.Min(order, c.DrawOrder - 3);
            }
            if (anim != null)
            {
                anim.Play(AnimKey());
                if (moving && Mathf.Abs(moveDir.x) > Mathf.Abs(moveDir.y)) anim.Flip = moveDir.x < 0;
                else if (!moving && current != null && !float.IsNaN(current.lookX)) anim.Flip = current.lookX < transform.position.x;
                anim.Order = order;
                anim.Color = TierTint;
            }
            else fallbackBody.sortingOrder = order;

            // Món đang bưng hiện nhỏ phía trên đầu
            for (int i = 0; i < plates.Count; i++)
            {
                var d = i < carrying.Count ? carrying[i].dish : null;
                if (plateDish[i] != d)
                {
                    plateDish[i] = d;
                    if (plates[i] != null) Destroy(plates[i].gameObject);
                    plates[i] = d == null ? null : Gfx.Food(transform, "Plate", d, new Vector2(-0.38f + i * 0.38f, 0.9f), 0.34f, 3005);
                }
                if (plates[i] != null) plates[i].sortingOrder = order + 2; // đĩa theo lớp của bồi bàn
            }
        }

        void Update()
        {
            bool duty = Due;
            if (away)
            {
                if (!duty) return;
                SetAway(false); // sắp vào ca: đi bộ từ đầu phố tới
            }
            if (leaving && duty)
            {
                // đang về thì được gọi lại: ở ngoài phố thì theo vỉa hè quay vào
                leaving = false;
                arriving = transform.position.x > Layout.PatioEnd;
            }
            if (arriving)
            {
                if (!duty || Walk(Gate, true)) arriving = false; // tới trước cửa: từ đây làm việc như thường
                UpdateVisuals();
                return;
            }
            // Việc đang làm không còn (ông chủ đã lấy món / đã nhận đơn bàn đó): bỏ ngay, tìm việc khác
            if (current != null && current.valid != null && !current.valid())
            {
                current = null;
                waited = 0;
            }
            if (current == null)
            {
                while (steps.Count > 0 && current == null)
                {
                    var s = steps.Dequeue();
                    if (s.valid == null || s.valid()) current = s;
                }
                if (current != null && !float.IsNaN(current.lookX)) current.pos = FreeSpot(current.pos);
                if (current == null && !duty)
                {
                    // hết ca và đã xong việc dở: ra cửa, đi theo vỉa hè về nhà
                    leaving = true;
                    if (Walk(new Vector2(lane, Layout.StreetBottomY), true)) { SetAway(true); return; }
                }
                else if (current == null && !PlanJob()) Walk(home);
            }

            if (current != null && Walk(current.pos))
            {
                waited += Time.deltaTime;
                if (waited >= current.wait)
                {
                    current.arrive?.Invoke();
                    current = null;
                    waited = 0;
                }
            }

            UpdateVisuals();
        }

        // Đi theo lối đi trong sảnh (Nav), không xuyên bàn
        // commute: đi làm / đi về theo vỉa hè (Commute)
        bool Walk(Vector2 target, bool commute = false)
        {
            Vector2 pos = transform.position;
            if (routeTarget != target)
            {
                routeTarget = target;
                route.Clear();
                if (Vector2.Distance(pos, target) > 0.01f)
                    route.AddRange(!commute ? Nav.RouteAny(pos, target, jitter) : leaving ? Commute.WayOut(pos, lane, jitter) : Commute.WayIn(pos, target, jitter));
            }
            float step = Commute.Speed(pos, Balance.WaiterSpeed(S.waiterSpeedLevel) * Crew.Pace(S, Crew.WaiterId(Index))) * Time.deltaTime;
            Vector2 cur = pos;
            // Chỉ đi tiếp sang điểm sau khi đã tới hẳn điểm trước; chưa tới thì dừng ở đây
            // (tránh lặp vô hạn khi quãng còn lại nhỏ hơn sai số số thực)
            while (route.Count > 0 && step > 1e-5f)
            {
                float dist = Vector2.Distance(cur, route[0]);
                if (dist > step)
                {
                    // Né người phía trước: chậm lại + bước sang phải một chút
                    var side = Nav.Avoid(this, cur, (route[0] - cur) / dist, out float slow);
                    cur = Vector2.MoveTowards(cur, route[0], step * slow) + side * (step * 0.5f);
                    break;
                }
                cur = route[0];
                step -= dist;
                route.RemoveAt(0);
            }
            moving = (cur - pos).sqrMagnitude > 1e-8f;
            if (moving) moveDir = cur - pos;
            transform.position = cur;
            return route.Count == 0;
        }

        readonly List<Customer> batch = new List<Customer>();

        /// Bồi bàn khác đang đứng / đang tới đúng chỗ này ở bàn thì lùi sang trái, không đứng chồng lên nhau.
        Vector2 FreeSpot(Vector2 pos)
        {
            for (int k = 0; k < 4; k++)
            {
                bool taken = false;
                foreach (var w in All)
                    if (w != null && w != this && w.current != null && Vector2.Distance(w.current.pos, pos) < 0.45f) taken = true;
                if (!taken) return pos;
                pos += new Vector2(-0.55f, 0);
            }
            return pos;
        }

        public void SetHome(Vector2 homePos) => home = homePos;

        static bool SameTable(Seat a, Seat b) => Mathf.Approximately(a.tableY, b.tableY) && Mathf.Abs(a.pos.x - b.pos.x) < 1f;

        static bool Deliverable(OrderItem it) =>
            it.state == ItemState.Ready && !it.claimed && it.OwnerWaiting && (it.Delivery || it.owner.Seat != null);

        static bool SameDrop(OrderItem a, OrderItem b) =>
            a.Delivery || b.Delivery ? a.Delivery && b.Delivery : SameTable(a.owner.Seat, b.owner.Seat);

        static Vector2 DropPos(OrderItem it) => it.Delivery ? Layout.DeliveryWaiterPos : it.owner.Seat.waiterPos;
        static float DropLookX(OrderItem it) => it.Delivery ? Layout.Reception.x : it.owner.Seat.pos.x;

        // ----- Khu vực phục vụ: 0 = mọi nơi, 1 = trong quán, 2 = ngoài hiên -----
        public int Index { get; set; }
        public int ServeZone => Index < S.waiterZones.Count ? S.waiterZones[Index] : 0;

        static bool Outdoor(Vector2 p) => p.x > Layout.RestaurantEnd;

        /// Có bồi bàn nào được phân riêng cho phía này (trong / ngoài) không — không ai thì ai cũng làm.
        static bool Covered(bool outdoor)
        {
            foreach (var w in All)
                if (w != null && (w.ServeZone == 0 || (w.ServeZone == 2) == outdoor) && w.OnDuty) return true;
            return false;
        }

        bool CanServe(Vector2 target)
        {
            bool outdoor = Outdoor(target);
            int z = ServeZone;
            return z == 0 || (z == 2) == outdoor || !Covered(outdoor);
        }

        // ----- Thứ tự ưu tiên: ai gọi trước làm trước; khách ngoài hiên (đi xa hơn) được cộng thêm ưu tiên -----
        const float OutdoorBoost = 6f, CloserBy = 1.5f;

        static float Priority(float since, Vector2 target) => since - (Outdoor(target) ? OutdoorBoost : 0f);
        static float Priority(OrderItem it) => Priority(it.orderTime, DropPos(it));
        static float Priority(Customer c) => Priority(c.CallTime, c.Seat.pos);

        /// Có bồi bàn rảnh khác cũng phục vụ được chỗ này và đứng gần hơn hẳn → nhường cho người đó.
        bool SomeoneCloser(Vector2 pickup, Vector2 target)
        {
            float mine = Vector2.Distance(transform.position, pickup);
            foreach (var w in All)
                if (w != null && w != this && w.IsIdle && w.OnDuty && w.CanServe(target) && Vector2.Distance(w.transform.position, pickup) < mine - CloserBy)
                    return true;
            return false;
        }

        bool PlanJob()
        {
            // 1) Món đã xong: bưng ngay, món của khách gọi sớm nhất trước (khách ngoài hiên được ưu tiên hơn)
            OrderItem best = null;
            float bestScore = float.MaxValue;
            foreach (var it in OrderSystem.I.Items)
            {
                if (!Deliverable(it) || !CanServe(DropPos(it))) continue;
                float sc = Priority(it);
                if (sc >= bestScore || SomeoneCloser(it.pickupPos, DropPos(it))) continue;
                bestScore = sc;
                best = it;
            }
            if (best != null)
            {
                picked.Clear();
                picked.Add(best);
                int cap = Balance.WaiterCarry(S.waiterSpeedLevel);
                // Gom thêm món cùng bàn (món bàn khác để bồi bàn rảnh khác lo)
                foreach (var it in OrderSystem.I.Items)
                {
                    if (picked.Count >= cap) break;
                    if (Deliverable(it) && !picked.Contains(it) && SameDrop(it, best)) picked.Add(it);
                }
                foreach (var it in picked) it.claimed = true;

                // Lấy món theo đường ngắn nhất, rồi giao theo thứ tự bàn gần nhất
                Vector2 at = transform.position;
                foreach (var item in NearestOrder(picked, at, it => it.pickupPos))
                {
                    var it2 = item;
                    steps.Enqueue(new Step
                    {
                        pos = it2.pickupPos, wait = 0.2f,
                        valid = () => it2.state == ItemState.Ready,
                        arrive = () => { if (it2.state == ItemState.Ready) { it2.state = ItemState.Carried; carrying.Add(it2); } }
                    });
                    at = it2.pickupPos;
                }
                foreach (var item in NearestOrder(picked, at, DropPos))
                {
                    var it2 = item;
                    steps.Enqueue(new Step
                    {
                        pos = DropPos(it2), wait = 0.3f, lookX = DropLookX(it2),
                        valid = () => carrying.Contains(it2) && it2.OwnerWaiting,
                        arrive = () =>
                        {
                            carrying.Remove(it2);
                            if (!it2.OwnerWaiting) it2.state = ItemState.Canceled; // khách đã rời bàn / shipper bỏ đi: món bỏ đi
                            else if (it2.Delivery) DeliveryHub.I.OnDelivered(it2);
                            else it2.owner.OnServed(it2);
                        }
                    });
                }
                steps.Enqueue(new Step { pos = home, valid = () => carrying.Count > 0, arrive = DropLeftovers });
                return true;
            }

            // 2) Chưa có món nào xong: nhận đơn của khách gọi sớm nhất, nhận luôn đơn cả bàn
            Customer bestC = null;
            bestScore = float.MaxValue;
            foreach (var seat in Hall.I.Seats)
            {
                var c = seat.occupant;
                if (c == null || c.State != CState.Calling || c.WaiterClaimed || !CanServe(seat.pos)) continue;
                float sc = Priority(c);
                if (sc >= bestScore || SomeoneCloser(seat.waiterPos, seat.pos)) continue;
                bestScore = sc;
                bestC = c;
            }
            if (bestC == null) return false;

            var group = new List<Customer>();
            foreach (var seat in Hall.I.Seats)
            {
                var c = seat.occupant;
                if (c != null && c.State == CState.Calling && !c.WaiterClaimed && SameTable(seat, bestC.Seat)) group.Add(c);
            }
            foreach (var c in group) c.WaiterClaimed = true;
            serving.Clear();
            serving.AddRange(group);
            steps.Enqueue(new Step
            {
                pos = bestC.Seat.waiterPos, wait = Balance.TakeOrderTime + 0.4f * (group.Count - 1), lookX = bestC.Seat.pos.x,
                valid = () => group.Exists(c => c != null && c.State == CState.Calling),
                arrive = () => { foreach (var c in group) if (c != null) c.TakeOrder(); }
            });
            return true;
        }

        // Sắp xếp theo kiểu "điểm gần nhất kế tiếp" để đi ít nhất
        static List<OrderItem> NearestOrder(List<OrderItem> items, Vector2 from, Func<OrderItem, Vector2> pos)
        {
            var left = new List<OrderItem>(items);
            var result = new List<OrderItem>();
            while (left.Count > 0)
            {
                int bi = 0;
                for (int k = 1; k < left.Count; k++)
                    if (Vector2.Distance(from, pos(left[k])) < Vector2.Distance(from, pos(left[bi]))) bi = k;
                from = pos(left[bi]);
                result.Add(left[bi]);
                left.RemoveAt(bi);
            }
            return result;
        }

        // Món mà khách đã bỏ về: bỏ đi.
        void DropLeftovers()
        {
            foreach (var it in carrying) it.state = ItemState.Canceled;
            carrying.Clear();
        }
    }
}
