using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Đường đi làm / tan ca của nhân viên nhà hàng: tới từ đầu vỉa hè như khách bộ hành, qua cửa vào quán; về thì ra cửa rồi đi xuống cuối phố.
    /// Đầu bếp đi thêm lối sau dãy quầy: vào từ đầu dải bếp bên phải (cạnh thùng rác).
    public static class Commute
    {
        const float StreetSpeed = 1.5f;
        const float KitchenDoorX = 54.6f, KitchenLaneY = 3.6f, KitchenFrontY = 1.45f;

        static bool InKitchen(Vector2 p) => p.x < Layout.RestaurantEnd && p.y > Layout.KitchenFloorY;

        public static float Lane(int k) => Layout.SidewalkLanes[k % Layout.SidewalkLanes.Length];

        /// Chỗ xuất hiện (ngoài khung hình, đầu vỉa hè); nhiều người vào ca cùng lúc thì nối đuôi nhau.
        public static Vector2 Start(int k, float back = 0f) => new Vector2(Lane(k), Layout.StreetTopY + (k / Layout.SidewalkLanes.Length) * 0.8f + back);

        /// Ngoài phố đi thong thả hơn trong quán.
        public static float Speed(Vector2 at, float hall) => at.x > Layout.PatioEnd ? Mathf.Min(StreetSpeed, hall) : hall;

        /// Phải ra khỏi nhà sớm bao nhiêu giờ game để tới chỗ làm đúng giờ vào ca.
        public static float Lead(Vector2 to, float hall)
        {
            float street = Layout.StreetTopY - Layout.OutsideAisleY, walk = Layout.SidewalkLanes[1] - to.x + Mathf.Abs(to.y - Layout.OutsideAisleY);
            if (InKitchen(to)) walk += 2f * Mathf.Max(0f, to.x - KitchenDoorX);
            return (street / StreetSpeed + walk / hall + 1f) / GameClock.HourSeconds;
        }

        /// Từ chỗ đang đứng (ngoài phố hoặc trong quán) vào tới chỗ làm.
        public static List<Vector2> WayIn(Vector2 from, Vector2 to, float jitter = 0f)
        {
            var way = new List<Vector2>();
            if (InKitchen(from) && InKitchen(to))
            {
                way.Add(new Vector2(from.x, KitchenLaneY));
                way.Add(new Vector2(to.x, KitchenLaneY));
                way.Add(to);
                return way;
            }
            if (from.x > Layout.PatioEnd)
            {
                from = new Vector2(from.x, Layout.OutsideAisleY); // theo vỉa hè tới lối vào cửa
                way.Add(from);
            }
            bool kitchen = InKitchen(to);
            way.AddRange(Nav.RouteAny(from, kitchen ? new Vector2(KitchenDoorX, KitchenFrontY) : to, jitter));
            if (kitchen)
            {
                way.Add(new Vector2(KitchenDoorX, KitchenLaneY));
                way.Add(new Vector2(to.x, KitchenLaneY));
                way.Add(to);
            }
            return way;
        }

        /// Từ chỗ đang đứng ra khỏi quán, xuống cuối phố (khuất khung hình).
        public static List<Vector2> WayOut(Vector2 from, float lane, float jitter = 0f)
        {
            var way = new List<Vector2>();
            if (from.x > Layout.PatioEnd)
            {
                way.Add(new Vector2(from.x, Layout.StreetBottomY));
                return way;
            }
            if (InKitchen(from))
            {
                if (Mathf.Abs(from.x - KitchenDoorX) > 0.1f)
                {
                    way.Add(new Vector2(from.x, KitchenLaneY));
                    way.Add(new Vector2(KitchenDoorX, KitchenLaneY));
                }
                from = new Vector2(KitchenDoorX, KitchenFrontY);
                way.Add(from);
            }
            way.AddRange(Nav.RouteAny(from, new Vector2(lane, Layout.OutsideAisleY), jitter));
            way.Add(new Vector2(lane, Layout.StreetBottomY));
            return way;
        }

        /// Lớp vẽ: đi sau dãy quầy bếp thì khuất sau quầy, ra sảnh thì như mọi người đi bộ khác.
        public static int Order(Vector2 p) =>
            InKitchen(p) && p.y > 2.6f ? Gfx.SortY(Layout.CounterSlot(0).y, -6) : Gfx.SortY(p.y, Layout.PeopleBias + 1);

        public static bool BehindCounters(Vector2 p) => InKitchen(p);
    }

    /// Một nhân viên đang trên đường đi làm hoặc đi về (đầu bếp, bồi bàn vừa nghỉ việc). Tới nơi thì gọi done rồi tự mất.
    public class Commuter : MonoBehaviour
    {
        public const float HallSpeed = 2.8f;

        readonly List<Vector2> way = new List<Vector2>();
        Action done;
        SpriteAnimator anim;
        bool chef;

        public static Commuter Create(Transform parent, Vector2 at, bool chef, float scale, Color tint)
        {
            var c = new GameObject(chef ? "ChefWalk" : "WaiterWalk").AddComponent<Commuter>();
            c.transform.SetParent(parent, false);
            c.transform.position = at;
            c.chef = chef;
            c.anim = SpriteAnimator.Create(c.transform, "Body", Vector2.zero, scale, Commute.Order(at));
            c.anim.Color = tint;
            c.anim.Play(chef ? "Chef/WaitForOrder1" : "Waiters/Idle");
            Nav.Movers.Add(c);
            return c;
        }

        /// Đi theo lộ trình mới (đang đi mà đổi ý thì quay lại từ chỗ đang đứng).
        public void Go(List<Vector2> path, Action arrived)
        {
            way.Clear();
            way.AddRange(path);
            done = arrived;
        }

        void OnDestroy() => Nav.Movers.Remove(this);

        void Update()
        {
            Vector2 pos = transform.position, cur = pos;
            float step = Commute.Speed(pos, HallSpeed) * Time.deltaTime;
            while (way.Count > 0 && step > 1e-5f)
            {
                float dist = Vector2.Distance(cur, way[0]);
                if (dist > step)
                {
                    float slow = 1f;
                    var side = Commute.BehindCounters(cur) ? Vector2.zero : Nav.Avoid(this, cur, (way[0] - cur) / dist, out slow);
                    cur = Vector2.MoveTowards(cur, way[0], step * slow) + side * (step * 0.5f);
                    break;
                }
                cur = way[0];
                step -= dist;
                way.RemoveAt(0);
            }
            transform.position = cur;
            Look(cur - pos);
            anim.Order = Commute.Order(cur);
            if (way.Count > 0) return;
            done?.Invoke();
            Destroy(gameObject);
        }

        void Look(Vector2 d)
        {
            if (d.sqrMagnitude < 1e-8f) return;
            bool sideways = Mathf.Abs(d.x) > Mathf.Abs(d.y);
            if (chef)
            {
                // đầu bếp chỉ có hình đứng: nhún nhẹ theo bước chân như người đi đường
                anim.transform.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * 11f)) * 0.05f, 0);
                if (sideways) anim.Flip = d.x < 0;
                return;
            }
            anim.Play(sideways ? "Waiters/Walk_Side" : d.y > 0 ? "Waiters/Walk_Back" : "Waiters/Walk_Front");
            anim.Flip = sideways && d.x < 0;
        }
    }
}
