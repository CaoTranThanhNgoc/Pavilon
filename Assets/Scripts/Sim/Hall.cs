using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public class Seat
    {
        public Vector2 pos;
        public Vector2 waiterPos;
        public bool backView; // ghế phía dưới bàn: khách quay lưng về camera
        public float aisleY;  // lối đi ngang dùng để vào ghế
        public float tableY;
        public Customer occupant;
        public SpriteRenderer chairBack; // lưng ghế dưới, vẽ trước lưng khách

        public bool Seated => occupant != null && occupant.State >= CState.Reading && occupant.State <= CState.Happy;
    }

    /// Sảnh: sinh khách, xếp hàng, xếp chỗ ngồi, quản lý bàn.
    public class Hall : MonoBehaviour, ISelectable
    {
        public static Hall I { get; private set; }

        readonly List<Seat> seats = new List<Seat>();
        readonly List<Customer> queue = new List<Customer>();
        int builtTables;
        float spawnTimer = 2f;
        Transform ghost, ghostFurniture;
        WorldTag tableTag;

        GameState S => GameManager.I.S;
        public int QueueCount => queue.Count;
        public int SeatCount => seats.Count;
        public IReadOnlyList<Seat> Seats => seats;
        public int FreeSeatCount
        {
            get
            {
                int n = 0;
                foreach (var s in seats) if (s.occupant == null) n++;
                return n;
            }
        }

        public string Title => Loc.T("title.hall");
        public Zone Zone => Zone.Hall;

        void Awake() => I = this;

        public void Build()
        {
            // Vùng sàn sảnh (dưới dải bếp): chạm vào để mở bảng thêm bàn
            float w = Layout.RestaurantEnd - Layout.LineEnd, h = Layout.KitchenFloorY + Layout.HalfHeight;
            transform.position = new Vector2(Layout.LineEnd + w / 2f, Layout.KitchenFloorY - h / 2f);
            Gfx.Collider(gameObject, new Vector2(w, h));
            BuildGhostTable();
            SyncTables();
            GameManager.I.TablesChanged += SyncTables;
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.TablesChanged -= SyncTables;
        }

        /// Ghế bàn ngoài trời (khu hiên) cũng thuộc sảnh.
        public void AddSeats(List<Seat> more) => seats.AddRange(more);

        /// Nhịp khách hiện tại (giây/khách) sau khi tính thu hút.
        public float CurrentInterval => Balance.SpawnInterval(S.rating, S.milestonesReached, seats.Count) / GameManager.I.Attraction / GameClock.Demand(S);

        /// Còn khách trong quán (đang ngồi hoặc xếp hàng).
        public bool HasGuests
        {
            get
            {
                if (queue.Count > 0) return true;
                foreach (var s in seats) if (s.occupant != null) return true;
                return false;
            }
        }

        void SyncTables()
        {
            while (builtTables < S.tableCount && builtTables < Balance.MaxTables)
            {
                var t = new GameObject("Table").AddComponent<HallTable>();
                t.transform.SetParent(transform, false);
                t.Build(Layout.TableSlot(builtTables), seats, HallTable.StyleFor(builtTables));
                builtTables++;
            }
            // Bàn mờ ở ô kế tiếp + thẻ giá "Thêm bàn"
            ghost.gameObject.SetActive(builtTables < Balance.MaxTables);
            if (builtTables < Balance.MaxTables)
            {
                ghost.position = Layout.TableSlot(builtTables);
                RebuildGhostFurniture();
            }
        }

        void BuildGhostTable()
        {
            ghost = new GameObject("GhostTable").transform;
            ghost.SetParent(transform, false);
            tableTag = WorldTag.Create(ghost, "Price", new Vector2(0.3f, 0f), 1.6f);
            tableTag.Clicked = BuyTable;
        }

        // Hình mờ (trắng đen) của bàn kế tiếp đúng kiểu sẽ mua
        void RebuildGhostFurniture()
        {
            if (ghostFurniture != null) Destroy(ghostFurniture.gameObject);
            ghostFurniture = new GameObject("Furniture").transform;
            ghostFurniture.SetParent(ghost, false);
            var parts = HallTable.BuildFurniture(ghostFurniture, 0f, 900, HallTable.StyleFor(builtTables));
            var gray = Art.GrayMaterial;
            foreach (var sr in parts)
            {
                if (gray != null) sr.sharedMaterial = gray;
                sr.color = new Color(0.8f, 0.8f, 0.8f, 0.55f);
            }
        }

        void BuyTable()
        {
            if (S.tableCount >= Balance.MaxTables) return;
            if (!GameManager.I.TrySpend(Balance.TableCost(S.tableCount))) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            S.tableCount++;
            GameManager.I.NotifyTablesChanged();
        }

        void Update()
        {
            if (tableTag != null && ghost.gameObject.activeSelf)
            {
                double cost = Balance.TableCost(S.tableCount);
                tableTag.Set(Loc.T("ui.add_table"), Fmt.Num(cost), S.money >= cost);
            }
            spawnTimer -= Time.deltaTime * (GameManager.I.InRush ? Balance.RushSpawnMult : 1f);
            if (spawnTimer <= 0)
            {
                spawnTimer = CurrentInterval;
                if (queue.Count < Balance.QueueCap && GameManager.I.Taking) Spawn();
            }

            if (queue.Count > 0 && queue[0].State == CState.Queue)
            {
                var group = queue[0].Group;
                var free = FreeSeatsForGroup(group.Count);
                if (free != null)
                {
                    for (int i = 0; i < group.Count; i++)
                    {
                        queue.Remove(group[i]);
                        group[i].AssignSeat(free[i]);
                    }
                }
            }

            for (int i = 0; i < queue.Count; i++) queue[i].SetQueueTarget(Layout.QueueSlot(i));
        }

        void Spawn()
        {
            int size = Mathf.Min(Balance.GroupSize(S.rating), MaxTableSeats(), Balance.QueueCap - queue.Count);
            size = Mathf.Max(1, size);
            var pref = Random.value < 0.5f ? Cuisine.VN : Cuisine.West;
            var group = new List<Customer>();
            for (int i = 0; i < size; i++)
            {
                bool vip = size == 1 && S.rating >= Balance.VipMinRating && Random.value < Balance.VipChance;
                var c = new GameObject("Customer").AddComponent<Customer>();
                c.transform.SetParent(transform.parent, false);
                c.Init(pref, vip, group, i);
                group.Add(c);
                queue.Add(c);
            }
        }

        // Ghế cùng bàn: nhóm theo bàn (cùng hàng, gần nhau theo trục x)
        static bool SameTable(Seat a, Seat b) => Mathf.Approximately(a.tableY, b.tableY) && Mathf.Abs(a.pos.x - b.pos.x) < 1f;

        int MaxTableSeats()
        {
            int best = 1;
            foreach (var s in seats)
            {
                int n = 0;
                foreach (var o in seats) if (SameTable(s, o)) n++;
                best = Mathf.Max(best, n);
            }
            return best;
        }

        /// k ghế trống cùng một bàn (khách lẻ: ghế trống bất kỳ).
        /// Chia đều khách ra các bàn: chọn bàn đang ít người nhất (bằng nhau thì chọn ngẫu nhiên) còn đủ k ghế trống,
        /// thay vì luôn lấp bàn đầu tiên.
        List<Seat> FreeSeatsForGroup(int k)
        {
            List<Seat> best = null;
            int bestUsed = int.MaxValue, ties = 0;
            var seen = new List<Seat>();
            foreach (var s in seats)
            {
                if (seen.Exists(o => SameTable(o, s))) continue; // mỗi bàn xét một lần
                seen.Add(s);
                var free = new List<Seat>();
                int used = 0;
                foreach (var o in seats)
                {
                    if (!SameTable(s, o)) continue;
                    if (o.occupant == null) free.Add(o); else used++;
                }
                if (free.Count < k) continue;
                if (used < bestUsed) { bestUsed = used; best = free; ties = 1; }
                else if (used == bestUsed && Random.Range(0, ++ties) == 0) best = free;
            }
            return best?.GetRange(0, k);
        }

        public void RemoveFromQueue(Customer c) => queue.Remove(c);


        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.tables"),
                icon = Art.Sprite("Other Assets/TableSet2"),
                value = () => $"{S.tableCount} → {S.tableCount + 1}",
                cost = () => Balance.TableCost(S.tableCount),
                maxed = () => S.tableCount >= Balance.MaxTables,
                buy = () => { S.tableCount++; GameManager.I.NotifyTablesChanged(); }
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.arrivals"),
                value = () => Loc.F("ui.every", CurrentInterval.ToString("0.0"))
            });
        }
    }
}

namespace PanPastry
{
    /// Một bàn 2 chỗ theo bố cục ảnh tham khảo: khách trên nhìn thẳng (ngồi sau bàn),
    /// khách dưới quay lưng (ngồi ghế trước bàn), thẻ món dọc bên phải bàn.
    public class HallTable : MonoBehaviour
    {
        const int CardSlots = 4;
        const float IconSize = 0.5f;

        readonly List<Seat> mySeats = new List<Seat>();
        readonly SpriteRenderer[] icons = new SpriteRenderer[CardSlots];
        readonly DishDef[] iconDish = new DishDef[CardSlots];
        readonly List<OrderItem> shown = new List<OrderItem>();
        Vector2 cardPos;
        float slotGap;

        public const float SeatDX = 0.42f;
        public int SeatCount => mySeats.Count;

        /// Kiểu bàn: bàn rộng 4 chỗ hoặc bàn hẹp 2 chỗ, mỗi kiểu một màu + bộ ghế cùng tông.
        public struct Style
        {
            public string table, chairs;
            public bool wide;
            public float[] SeatXs => wide ? new[] { -SeatDX, SeatDX } : new[] { 0f };
            public float HalfWidth => wide ? 0.66f : 0.36f;
        }

        static readonly string[] WideTables = { "TableSet11", "TableSet1", "TableSet3", "TableSet5" };
        static readonly string[] NarrowTables = { "TableSet12", "TableSet2", "TableSet4", "TableSet6" };
        static readonly string[] ChairSets = { "F", "A", "D", "C" }; // xanh dương, nâu, cam, xanh lá

        /// Bàn thứ i: xen kẽ bàn 4 chỗ và 2 chỗ, đổi màu theo vòng.
        public static Style StyleFor(int i)
        {
            int c = i % WideTables.Length;
            bool wide = i % 3 != 1;
            return new Style { wide = wide, table = wide ? WideTables[c] : NarrowTables[c], chairs = ChairSets[c] };
        }

        public void Build(Vector2 p, List<Seat> hallSeats, Style style)
        {
            transform.position = p;
            int order = Gfx.SortY(p.y);
            var backs = new List<SpriteRenderer>();
            BuildFurniture(transform, p.y, order, style, backs);

            // Thẻ món: asset Bubble (thẻ trắng 4 ô) sát bên phải bàn, mỗi khách 1 món
            cardPos = new Vector2(style.HalfWidth + 0.78f, -0.05f);
            var card = Gfx.Prop(transform, "Card", "Other Assets/Bubble", cardPos, 2900, 0.8f,
                new Vector2(0.75f, 2.6f), new Color(1, 1, 1, 0.9f));
            slotGap = card.bounds.size.y / CardSlots;

            // Ghế trên vào từ lối đi phía trên, ghế dưới từ lối phía dưới; bồi bàn đứng ở lối dọc bên trái bàn
            bool row0 = p.y > Nav.AisleY[1];
            bool upper = p.y > Nav.AisleY[0]; // dãy bàn trên ngoài hiên
            float topAisle = upper ? Nav.AisleY[3] : row0 ? Nav.AisleY[0] : Nav.AisleY[1], botAisle = upper ? Nav.AisleY[0] : row0 ? Nav.AisleY[1] : Nav.AisleY[2];
            foreach (float dx in style.SeatXs)
            {
                mySeats.Add(new Seat { pos = p + new Vector2(dx, 1.0f), waiterPos = new Vector2(p.x - Nav.ColumnGap, p.y + 0.45f),
                    aisleY = topAisle, tableY = p.y });
                mySeats.Add(new Seat { pos = p + new Vector2(dx, -0.32f), waiterPos = new Vector2(p.x - Nav.ColumnGap, p.y - 0.45f),
                    backView = true, aisleY = botAisle, tableY = p.y, chairBack = backs[mySeats.Count / 2] });
            }
            hallSeats.AddRange(mySeats);

            // Vùng hiện hình của khách ghế trên: từ ngang tay (mặt bàn) trở lên
            var mask = new GameObject("TopSeatMask").AddComponent<SpriteMask>();
            mask.transform.SetParent(transform, false);
            const float cut = 0.55f, h = 2.4f;
            mask.transform.position = p + new Vector2(0, cut + h / 2f);
            mask.transform.localScale = new Vector3(style.HalfWidth * 2f + 2.4f, h, 1);
            mask.sprite = Gfx.Square;
            // chỉ tác động khách ngồi (không khoét lớp tối của màn hướng dẫn)
            mask.isCustomRangeActive = true;
            mask.backSortingOrder = -2000;
            mask.frontSortingOrder = 3000;

            // Khối vật cản của bàn: bàn + ghế trên/dưới + thẻ món
            Nav.AddObstacle(Rect.MinMaxRect(p.x - style.HalfWidth - 0.15f, p.y - 1.1f, p.x + cardPos.x + 0.45f, p.y + 0.8f));
        }

        /// Dùng chung cho bàn thật và bàn mờ "Thêm bàn".
        /// Ghế ráp từ 3 mảnh của một bộ: X-3 cho ghế trên (khách nhìn ra), X-1 + X-2 cho ghế dưới (khách quay mặt vào bàn).
        public static List<SpriteRenderer> BuildFurniture(Transform t, float y, int order, Style style, List<SpriteRenderer> backs = null)
        {
            var list = new List<SpriteRenderer>();
            var brown = new Color(0.5f, 0.35f, 0.2f);
            string set = "Other Assets/Chair" + style.chairs + "-";
            foreach (float dx in style.SeatXs)
            {
                // Ghế trên: lưng ghế X-3 phía sau bàn và sau khách, lộ trên mép bàn khi trống
                list.Add(Gfx.Prop(t, "ChairTop", set + "3", new Vector2(dx, 0.72f), order - 5, 1f, new Vector2(0.4f, 0.4f), brown));
                // Ghế dưới: khách ngồi trên mặt ghế X-1 (lộ chân ghế dưới người),
                // lưng ghế X-2 hiện đè lên phần lưng dưới của khách (nhìn từ phía sau)
                list.Add(Gfx.Prop(t, "ChairBottomSeat", set + "1", new Vector2(dx, -0.86f), Gfx.SortY(y - 0.32f, -3), 1.1f,
                    new Vector2(0.55f, 0.45f), brown));
                var back = Gfx.Prop(t, "ChairBottomBack", set + "2", new Vector2(dx, -0.58f), Gfx.SortY(y - 1.0f, 2), 1f,
                    new Vector2(0.4f, 0.4f), brown);
                list.Add(back);
                backs?.Add(back);
            }
            list.Add(Gfx.Prop(t, "Top", "Other Assets/" + style.table, Vector2.zero, order, 0.72f,
                style.wide ? new Vector2(1.6f, 1.3f) : new Vector2(0.75f, 1.3f), new Color(0.45f, 0.65f, 0.9f)));
            return list;
        }

        void Update()
        {
            // Món của cả bàn: món chưa lên thì mờ, đã lên thì rõ
            shown.Clear();
            foreach (var s in mySeats)
            {
                var c = s.occupant;
                if (c == null || (c.State != CState.WaitingFood && c.State != CState.Eating)) continue;
                foreach (var it in c.Items) if (shown.Count < CardSlots) shown.Add(it);
            }

            for (int i = 0; i < CardSlots; i++)
            {
                var d = i < shown.Count ? shown[i].dish : null;
                if (iconDish[i] != d)
                {
                    iconDish[i] = d;
                    if (icons[i] != null) Destroy(icons[i].gameObject);
                    icons[i] = d == null ? null
                        : Gfx.Food(transform, "Slot", d, cardPos + new Vector2(0, slotGap * (1.5f - i)), IconSize, 2905);
                }
                if (icons[i] != null)
                    icons[i].color = shown[i].state == ItemState.Served ? Color.white : new Color(1, 1, 1, 0.35f);
            }
        }
    }
}

namespace PanPastry
{
    /// Lối đi trong sảnh: 3 lối ngang (trên dãy 1, giữa 2 dãy, dưới dãy 2) và các lối dọc
    /// bên trái mỗi cột bàn + một lối dọc trước hàng chờ. Người đi theo lối, không xuyên bàn.
    public static class Nav
    {
        public static readonly float[] AisleY = { 1.25f, -2.1f, -5.25f, 4.6f }; // lối thứ 4 chỉ có ngoài hiên (trên dãy bàn trên)
        public const float ColumnGap = 1.2f;
        static readonly List<float> aisleX = new List<float>();

        static Nav()
        {
            for (int c = 0; c < Layout.TableColumns; c++) aisleX.Add(Layout.TableSlot(c).x - ColumnGap);
            aisleX.Add(65.2f);
            // Lối dọc ngoài hiên (bên trái mỗi cột bàn ngoài trời)
            for (int c = 0; c < 2; c++) aisleX.Add(Layout.PatioTableSlot(c).x - ColumnGap);
        }

        static bool Outside(Vector2 p) => p.x > Layout.RestaurantEnd;

        /// Như Route nhưng tự đi qua cửa khi điểm đầu và điểm cuối ở hai phía tường (trong sảnh / ngoài hiên).
        public static List<Vector2> RouteAny(Vector2 from, Vector2 to, float jitter = 0f)
        {
            if (Outside(from) == Outside(to)) return Route(from, NearestAisle(from), to, NearestAisle(to), jitter);
            Vector2 near = Outside(from) ? Layout.DoorOutside : Layout.DoorInside, far = Outside(from) ? Layout.DoorInside : Layout.DoorOutside;
            var list = Route(from, NearestAisle(from), near, NearestAisle(near), jitter);
            list.Add(far);
            list.AddRange(Route(far, NearestAisle(far), to, NearestAisle(to), jitter));
            return list;
        }

        // Vật cản trong sảnh (bàn + ghế + thẻ món, dải bếp, tường) để đi chéo mà không xuyên đồ vật
        static readonly List<Rect> obstacles = new List<Rect>();
        // Người đang di chuyển / đứng (khách chưa ngồi, bồi bàn) để né nhau
        public static readonly List<MonoBehaviour> Movers = new List<MonoBehaviour>();

        public static void ResetWorld()
        {
            obstacles.Clear();
            Movers.Clear();
            Waiter.All.Clear();
            float H = Layout.HalfHeight + 1f, wx = Layout.RestaurantEnd;
            obstacles.Add(Rect.MinMaxRect(Layout.LineEnd, Layout.KitchenFloorY - 0.15f, wx, H));          // dải bếp
            obstacles.Add(Rect.MinMaxRect(Layout.LineEnd - 0.3f, -H, Layout.LineEnd + 0.3f, H));          // vách trái
            obstacles.Add(Rect.MinMaxRect(wx - 0.25f, -H, wx + 0.25f, Layout.DoorY - Layout.DoorHalf + 0.15f)); // tường dưới cửa
            obstacles.Add(Rect.MinMaxRect(wx - 0.25f, Layout.DoorY + Layout.DoorHalf - 0.15f, wx + 0.25f, H)); // tường trên cửa
        }

        public static void AddObstacle(Rect r) => obstacles.Add(r);

        /// Điểm p (bán kính r) có chạm vật cản không — dùng cho ông chủ đi tự do bằng cần điều khiển.
        public static bool Blocked(Vector2 p, float r)
        {
            foreach (var o in obstacles)
                if (p.x > o.xMin - r && p.x < o.xMax + r && p.y > o.yMin - r && p.y < o.yMax + r) return true;
            return false;
        }

        /// Đoạn a→b không cắt vật cản nào (bỏ qua vật cản chứa chính điểm đầu / cuối, vd. ghế nằm trong khối bàn).
        public static bool Clear(Vector2 a, Vector2 b)
        {
            foreach (var r in obstacles)
            {
                if (r.Contains(a) || r.Contains(b)) continue;
                if (SegmentHitsRect(a, b, r)) return false;
            }
            return true;
        }

        static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r)
        {
            // lấy mẫu dọc đoạn thẳng — đủ chính xác cho vật cản to cỡ bàn
            int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.15f) + 1;
            for (int i = 0; i <= n; i++)
                if (r.Contains(Vector2.Lerp(a, b, i / (float)n))) return true;
            return false;
        }

        /// Đường theo lối đi rồi "kéo căng": bỏ các điểm gấp khúc khi đi thẳng/chéo được mà không xuyên vật cản.
        /// jitter: lệch nhẹ lối đi ngang cho mỗi người để không ai cũng đi trùng một đường.
        public static List<Vector2> Route(Vector2 from, float fromAisle, Vector2 to, float toAisle, float jitter = 0f)
        {
            var raw = Path(from, Jitter(fromAisle, jitter), to, Jitter(toAisle, jitter));
            var result = new List<Vector2>();
            Vector2 cur = from;
            int i = 0;
            while (i < raw.Count)
            {
                int far = i;
                for (int j = raw.Count - 1; j > i; j--)
                    if (Clear(cur, raw[j])) { far = j; break; }
                result.Add(raw[far]);
                cur = raw[far];
                i = far + 1;
            }
            return result;
        }

        static float Jitter(float aisle, float j) => Mathf.Approximately(aisle, AisleY[2]) ? aisle : aisle + j;

        /// Né người phía trước: trả về hướng né sang phải và hệ số chậm lại.
        public static Vector2 Avoid(MonoBehaviour self, Vector2 pos, Vector2 dir, out float slow)
        {
            slow = 1f;
            var side = Vector2.zero;
            foreach (var m in Movers)
            {
                if (m == null || m == self) continue;
                if (m is Customer c && c.State >= CState.Reading && c.State <= CState.Happy) continue; // đang ngồi
                Vector2 d = (Vector2)m.transform.position - pos;
                float dist = d.magnitude;
                if (dist < 0.001f || dist > 0.6f) continue;
                float ahead = Vector2.Dot(d / dist, dir);
                if (ahead < 0.3f) continue;
                slow = Mathf.Min(slow, Mathf.Lerp(0.3f, 1f, (dist - 0.25f) / 0.35f));
                side += new Vector2(dir.y, -dir.x) * (1f - dist / 0.6f);
            }
            return Vector2.ClampMagnitude(side, 1f);
        }

        public static float NearestAisle(Vector2 p)
        {
            float best = AisleY[0];
            for (int i = 0; i < (Outside(p) ? 4 : 3); i++)
                if (Mathf.Abs(p.y - AisleY[i]) < Mathf.Abs(p.y - best)) best = AisleY[i];
            return best;
        }

        static float NearestColumn(float x)
        {
            float best = aisleX[0];
            foreach (var v in aisleX) if (Mathf.Abs(x - v) < Mathf.Abs(x - best)) best = v;
            return best;
        }

        /// Lộ trình: lên lối ngang gần nhất → (đổi lối qua lối dọc nếu cần) → tới ngay trên/dưới đích → vào đích.
        public static List<Vector2> Path(Vector2 from, float fromAisle, Vector2 to, float toAisle)
        {
            var path = new List<Vector2>();
            // Điểm xuất phát nằm trên lối dọc (vd. cạnh bàn) thì đi dọc tới lối ngang trước
            path.Add(new Vector2(from.x, fromAisle));
            if (!Mathf.Approximately(fromAisle, toAisle))
            {
                float vx = NearestColumn((from.x + to.x) / 2f);
                path.Add(new Vector2(vx, fromAisle));
                path.Add(new Vector2(vx, toAisle));
            }
            path.Add(new Vector2(to.x, toAisle));
            path.Add(to);
            return path;
        }
    }
}
