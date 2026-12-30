using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Ông chủ — nhân vật người chơi điều khiển bằng cần điều khiển trên màn hình.
    /// Đi tới đâu làm việc ở đó:
    ///   • Đứng ở vòng sáng trước quầy chưa có đầu bếp → tự nấu món đang chờ.
    ///   • Đứng ở khay trước quầy có món xong → bưng lên (tối đa 2 món).
    ///   • Đứng cạnh bàn có khách gọi (!) → nhận đơn cả bàn; đang bưng món của bàn đó → đặt món.
    ///   • Món đơn online → mang tới quầy lễ tân.
    /// Khi chưa đủ tiền thuê đầu bếp / bồi bàn, người chơi tự làm mọi thứ, rồi thuê dần người phụ.
    public class Owner : MonoBehaviour
    {
        public static Owner I { get; private set; }

        const float Radius = 0.25f, Scale = 0.8f;
        readonly List<OrderItem> carrying = new List<OrderItem>();
        readonly List<SpriteRenderer> plates = new List<SpriteRenderer>();
        readonly List<DishDef> plateDish = new List<DishDef>();
        SpriteAnimator anim;
        SpriteRenderer crown;
        Bar bar;
        Vector2 moveDir;
        bool moving;
        float orderTimer;

        void Awake() => I = this;

        public void Build()
        {
            var s0 = GameManager.I.S;
            transform.position = s0.atFarm ? Layout.FarmToWorld(Layout.FarmGate) : Layout.OwnerStart;
            if (Art.Anim("Waiters/Idle") != null)
            {
                anim = SpriteAnimator.Create(transform, "Body", Vector2.zero, Scale, 0);
                anim.Play("Waiters/Idle");
                anim.Color = new Color(1f, 0.88f, 0.7f); // áo màu kem để khác bồi bàn
            }
            // Vương miện đội sát đỉnh đầu (chồng nhẹ lên tóc)
            crown = Gfx.Pic(transform, "Crown", UIKit.CrownIcon, new Vector2(0.03f, 0.52f), new Vector2(0.32f, 0.27f), 0, Color.yellow);
            bar = new Bar(transform, new Vector2(0, 1.3f), 0.7f, 0.1f, new Color(1f, 0.8f, 0.2f), 3010);
            bar.Visible = false;
            for (int i = 0; i < Balance.OwnerCarry; i++)
            {
                plates.Add(null);
                plateDish.Add(null);
            }
            Nav.Movers.Add(this);
            if (s0.atFarm || s0.farmOwned) Farm.I?.EnsureBuilt(); // dựng Farm sau cùng: lỗi ở Farm không làm ông chủ dựng dở
        }

        void OnDestroy() => Nav.Movers.Remove(this);

        // Chỉ điều khiển bằng cần điều khiển trên màn hình (không dùng bàn phím WASD / mũi tên)
        Vector2 InputDir() => Vector2.ClampMagnitude(Joystick.Value, 1f);

        void Update()
        {
            float dt = Time.deltaTime;
            if (traveling) { UpdateVisuals(); return; } // đang đi xe: coroutine Trip điều khiển
            var dir = InputDir();
            moving = dir.sqrMagnitude > 0.01f && dt > 0;
            if (moving)
            {
                moveDir = dir;
                Vector2 p = transform.position, step = dir * Balance.OwnerSpeed * dt;
                // đi trượt theo từng trục để men theo bàn ghế, tường, mép lối đi
                Vector2 nx = p + new Vector2(step.x, 0);
                if (CanStand(nx)) p = nx;
                Vector2 ny = p + new Vector2(0, step.y);
                if (CanStand(ny)) p = ny;
                transform.position = p;
                CameraController.I?.Follow(transform); // camera bám theo, giữ ông chủ ở giữa màn hình
            }
            if (GameManager.I.S.atFarm)
            {
                // Ở Farm: làm việc theo vị trí đã xin (nếu có)
                float v = Farm.I != null ? Farm.I.Work(transform.position, dt) : -1f;
                if (bar == null) return;
                bar.Visible = v >= 0;
                if (v >= 0) bar.Set(v);
            }
            else Work(dt);
            UpdateVisuals();
        }

        // Vùng được đi: bản đồ nhà hàng (sảnh + hiên) hoặc bản đồ Farm (toạ độ cục bộ, không leo lên bờ cỏ phía trên)
        static readonly Rect HallArea = Rect.MinMaxRect(Layout.LineEnd + 0.6f, -Layout.HalfHeight + 0.3f, Layout.PatioEnd - 0.3f, Layout.WaiterRowY + 0.1f);
        static readonly Rect PatioArea = Rect.MinMaxRect(Layout.RestaurantEnd + 0.3f, -Layout.HalfHeight + 0.3f, Layout.PatioEnd - 0.3f, Layout.HalfHeight - 0.6f); // ngoài hiên: đi được tới dãy bàn trên
        static readonly Rect FarmArea = Rect.MinMaxRect(Layout.FarmX0 + 1.8f, Layout.FarmY0 + 1.3f, Layout.FarmX1 - 0.3f, Layout.FarmLedgeY + 0.1f);
        bool traveling;

        bool CanStand(Vector2 p)
        {
            bool farm = GameManager.I.S.atFarm;
            if (farm ? !FarmArea.Contains(Layout.WorldToFarm(p)) : !HallArea.Contains(p) && !PatioArea.Contains(p)) return false;
            if (farm && Farm.OwnerInWater(Layout.WorldToFarm(p))) return false; // không bước xuống hồ / ao
            return !Nav.Blocked(p, Radius);
        }

        // ----- đi lại giữa nhà hàng và Farm bằng xe (FarmCar) -----
        // đi bộ tới xe → lên xe → xe chạy ra → cửa gỗ khép, đổi bản đồ → xe chạy vào bến bên kia → xuống xe
        bool riding; // đang ngồi trong xe: ẩn nhân vật
        public bool Traveling => traveling;

        public void GoToFarm()
        {
            var s = GameManager.I.S;
            if (s.atFarm || traveling || Farm.I == null) return;
            s.farmUnlocked = true;
            StartCoroutine(Trip(true));
        }

        /// arrived khác null: về ngay không đi xe (màn Hướng dẫn cần đứng ở nhà hàng).
        public void LeaveFarm(System.Action arrived = null)
        {
            var s = GameManager.I.S;
            if (!s.atFarm || traveling) return;
            if (arrived == null) { StartCoroutine(Trip(false)); return; }
            traveling = true;
            Hud.I.Travel(Loc.T("farm.travel_back"), toFarm: false, mid: () =>
            {
                s.atFarm = false;
                transform.position = Layout.OwnerStart;
                CameraController.I?.Follow(transform, true);
                traveling = false;
                arrived();
            });
        }

        System.Collections.IEnumerator Trip(bool toFarm)
        {
            var s = GameManager.I.S;
            traveling = true;
            bar.Visible = false;
            DropCarried();
            var from = toFarm ? FarmCar.Town : FarmCar.Country;
            if (from != null)
            {
                // đứng sát xe thì nhảy lên luôn; bấm vào xe từ xa thì chạy nhanh tới (tối đa ~0.8 giây)
                if (Vector2.Distance(transform.position, from.Park) > 2.6f) yield return WalkTo(from.Door, !toFarm);
                // bước lên xe
                Vector2 door = transform.position, seat = from.Park + new Vector2(0.55f, -0.1f);
                AudioManager.Play("ui_step", 0.7f);
                yield return Hop(door, seat);
                riding = true;
                moving = false;
                AudioManager.Play("ui_toggle", 0.7f); // cửa xe "cạch"
                yield return from.Bounce();
                CameraController.I?.Follow(from.Body);
                AudioManager.Play("truck_drop", 0.5f);
                from.StartLeaving();
                while (!from.StepOut()) { transform.position = from.Body.position; yield return null; }
            }
            // cửa gỗ khép lại trong lúc xe vẫn chạy
            bool swapped = false;
            FarmCar to = null;
            while (Hud.I.TravelBusy) yield return null;
            Hud.I.Travel(Loc.T(toFarm ? "farm.travel_to" : "farm.travel_back"), () =>
            {
                if (toFarm) Farm.I.EnsureBuilt();
                s.atFarm = toFarm;
                from?.ResetToPark();
                to = toFarm ? FarmCar.Country : FarmCar.Town;
                riding = to != null;
                transform.position = to != null ? to.Park : toFarm ? Layout.FarmToWorld(Layout.FarmGate) : Layout.OwnerStart;
                to?.StartArriving();
                CameraController.I?.Follow(transform, true);
                swapped = true;
            }, toFarm);
            while (!swapped)
            {
                if (from != null) { from.StepOut(); transform.position = from.Body.position; }
                yield return null;
            }
            if (to != null)
            {
                yield return new WaitForSeconds(0.7f); // chờ cửa gỗ bắt đầu mở
                yield return to.DriveIn();
                yield return to.Bounce();
                AudioManager.Play("ui_toggle", 0.7f);
                riding = false;
                moveDir = Vector2.right;
                yield return Hop(to.Park + new Vector2(-0.3f, -0.1f), to.Door);
                moving = false;
                StartCoroutine(to.Turn(false)); // quay đầu xe, sẵn sàng cho chuyến sau
            }
            traveling = false;
            if (toFarm) Hud.I.Toast(Loc.T(s.farmOwned ? "farm.arrive_owner" : s.farmJob >= 0 ? "farm.arrive_work" : "farm.arrive"));
        }

        /// Tự đi bộ tới xe (ở xa thì đi nhanh hơn để không phải chờ lâu).
        System.Collections.IEnumerator WalkTo(Vector2 target, bool farm)
        {
            var path = new List<Vector2>();
            Vector2 p = transform.position;
            if (!farm) path.AddRange(Nav.RouteAny(p, target));
            else if (Vector2.Distance(p, target) > 2f)
            {
                // ở Farm: men theo đường đá tới xe, vòng qua hồ / rào / nhà
                foreach (var q in FarmPath.Find(Layout.WorldToFarm(p), Layout.WorldToFarm(target), true)) path.Add(Layout.FarmToWorld(q));
            }
            path.Add(target);
            float len = 0f;
            Vector2 last = p;
            foreach (var q in path) { len += Vector2.Distance(last, q); last = q; }
            float speed = Mathf.Max(Balance.OwnerSpeed * 1.5f, len / 0.8f);
            CameraController.I?.Follow(transform);
            while (path.Count > 0)
            {
                Vector2 cur = transform.position, next = Vector2.MoveTowards(cur, path[0], speed * Time.deltaTime);
                if ((path[0] - cur).sqrMagnitude > 0.0001f) moveDir = (path[0] - cur).normalized;
                moving = true;
                transform.position = next;
                if ((next - path[0]).sqrMagnitude < 0.0004f) path.RemoveAt(0);
                else yield return null;
            }
            moving = false;
        }

        /// Nhảy một bước nhỏ lên / xuống xe.
        System.Collections.IEnumerator Hop(Vector2 a, Vector2 b)
        {
            moving = true;
            moveDir = b - a;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                transform.position = Vector2.Lerp(a, b, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 0.35f);
                yield return null;
            }
            transform.position = b;
        }

        // món đang bưng để lại khay cho bồi bàn
        void DropCarried()
        {
            foreach (var it in carrying)
                if (it.state == ItemState.Carried) { it.state = ItemState.Ready; it.claimed = false; }
            carrying.Clear();
        }

        bool Near(Vector2 target, float extra = 0f) => Vector2.Distance(transform.position, target) < Balance.OwnerReach + extra;

        void Work(float dt)
        {
            float barValue = -1f;

            // 1) Tự nấu ở quầy chưa có đầu bếp
            foreach (var c in World.I.Counters)
            {
                if (c.HasChef || !Near(Layout.CounterPickup(c.Dish.slot))) continue;
                c.OwnerHere();
            }

            // 2) Bưng món đã xong ở khay (món của khách gọi trước lấy trước).
            //    Ông chủ được lấy cả món bồi bàn đã nhận mà chưa tới lấy — bồi bàn đó tự bỏ việc và tìm việc khác.
            while (carrying.Count < Balance.OwnerCarry)
            {
                OrderItem best = null;
                foreach (var it in OrderSystem.I.Items)
                    if (it.state == ItemState.Ready && it.OwnerWaiting && Near(it.pickupPos, 0.3f)
                        && (best == null || it.orderTime < best.orderTime)) best = it;
                if (best == null) break;
                best.claimed = true;
                best.state = ItemState.Carried;
                carrying.Add(best);
                AudioManager.Play("ui_click", 0.5f);
            }

            // 3) Đặt món cho đúng khách / mang đơn online ra quầy lễ tân
            for (int i = carrying.Count - 1; i >= 0; i--)
            {
                var it = carrying[i];
                if (!it.OwnerWaiting)
                {
                    it.state = ItemState.Canceled; // khách đã bỏ về / shipper đã đi
                    carrying.RemoveAt(i);
                    continue;
                }
                bool there = it.Delivery ? Near(Layout.DeliveryWaiterPos, 0.3f)
                    : it.owner.Seat != null && (Near(it.owner.Seat.waiterPos) || Near(it.owner.Seat.pos, 0.2f));
                if (!there) continue;
                carrying.RemoveAt(i);
                if (it.Delivery) DeliveryHub.I.OnDelivered(it);
                else it.owner.OnServed(it);
            }

            // 4) Nhận đơn: đứng cạnh bàn có khách đang gọi một chút là nhận đơn cả bàn
            //    (kể cả bàn bồi bàn đang trên đường tới — ông chủ nhận trước thì bồi bàn bỏ qua)
            Seat calling = null;
            foreach (var seat in Hall.I.Seats)
            {
                var c = seat.occupant;
                if (c == null || c.State != CState.Calling) continue;
                if (Near(seat.waiterPos) || Near(seat.pos, 0.2f)) { calling = seat; break; }
            }
            if (calling != null)
            {
                orderTimer += dt;
                barValue = orderTimer / Balance.OwnerOrderTime;
                if (orderTimer >= Balance.OwnerOrderTime)
                {
                    orderTimer = 0;
                    foreach (var seat in Hall.I.Seats)
                    {
                        var c = seat.occupant;
                        if (c != null && c.State == CState.Calling && SameTable(seat, calling))
                        {
                            c.WaiterClaimed = true;
                            c.TakeOrder();
                        }
                    }
                    AudioManager.Play("ui_buy", 0.5f);
                }
            }
            else orderTimer = 0;

            bar.Visible = barValue >= 0;
            if (barValue >= 0) bar.Set(Mathf.Clamp01(barValue));
        }

        static bool SameTable(Seat a, Seat b) => Mathf.Approximately(a.tableY, b.tableY) && Mathf.Abs(a.pos.x - b.pos.x) < 1f;

        string AnimKey()
        {
            bool carry = carrying.Count > 0;
            if (!moving) return carry ? "Waiters/Walk_FrontW1Plates" : "Waiters/Idle";
            if (Mathf.Abs(moveDir.x) > Mathf.Abs(moveDir.y)) return carry ? "Waiters/Walk_SideWPlate" : "Waiters/Walk_Side";
            if (moveDir.y > 0) return carry ? "Waiters/Walk_BackWplates" : "Waiters/Walk_Back";
            return carry ? "Waiters/Walk_FrontW1Plates" : "Waiters/Walk_Front";
        }

        void UpdateVisuals()
        {
            // ở Farm: xếp lớp theo toạ độ cục bộ của bản đồ Farm (đồ vật Farm cũng vẽ theo toạ độ cục bộ)
            float sy = GameManager.I.S.atFarm ? Layout.WorldToFarm(transform.position).y : transform.position.y;
            int order = Gfx.SortY(sy, GameManager.I.S.atFarm ? 2 : Layout.PeopleBias + 2);
            // Như bồi bàn: đứng sát khách đang ngồi thì khách được vẽ đè lên
            Vector2 me = transform.position;
            foreach (var seat in Hall.I.Seats)
            {
                var c = seat.occupant;
                if (c == null || !seat.Seated) continue;
                Vector2 d = (Vector2)c.transform.position - me;
                if (Mathf.Abs(d.x) < 0.8f && d.y > -1.5f && d.y < 1.3f) order = Mathf.Min(order, c.DrawOrder - 3);
            }
            // ở Farm, bước vào cửa nhà / kho: ẩn hẳn nhân vật (như đã vào trong), chỉ còn thanh tiến độ nếu đang làm
            bool hidden = riding || GameManager.I.S.atFarm && Farm.I != null && Farm.I.Indoors(transform.position);
            if (anim != null && anim.gameObject.activeSelf == hidden) anim.gameObject.SetActive(!hidden);
            if (crown != null) crown.enabled = !hidden;
            foreach (var pl in plates) if (pl != null) pl.enabled = !hidden;
            if (anim != null)
            {
                anim.Play(AnimKey());
                if (moving && Mathf.Abs(moveDir.x) > 0.1f) anim.Flip = moveDir.x < 0;
                anim.Order = order;
            }
            crown.sortingOrder = order + 1;
            for (int i = 0; i < plates.Count; i++)
            {
                var d = i < carrying.Count ? carrying[i].dish : null;
                if (plateDish[i] != d)
                {
                    plateDish[i] = d;
                    if (plates[i] != null) Destroy(plates[i].gameObject);
                    plates[i] = d == null ? null : Gfx.Food(transform, "Plate", d, new Vector2(-0.2f + i * 0.4f, 0.95f), 0.34f, order + 2);
                }
                if (plates[i] != null) plates[i].sortingOrder = order + 2;
            }
        }
    }
}
