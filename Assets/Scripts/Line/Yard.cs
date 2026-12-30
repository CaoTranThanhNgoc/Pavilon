using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Vựa thùng thô (góc trái): nhà kho nhỏ. Xe tải đậu dưới đổ cả chuyến vào vựa,
    /// thùng từ vựa được đẩy lên đầu tầng 1 theo nhịp băng. Nhà kho đổi hình theo cấp sức chứa.
    public class Yard : MonoBehaviour, ISelectable
    {
        public static Yard I { get; private set; }

        static readonly Vector2 HouseFit = new Vector2(1.9f, 1.9f);

        SpriteRenderer house;
        WorldLabel label;
        int shownLevel;
        float feedTimer;
        float pop;
        Vector3 houseScale;

        GameState S => GameManager.I.S;
        public int Cap => Balance.YardCap(S.truckCapLevel);
        public int Space => Mathf.Max(0, Cap - S.yardCrates);

        public string Title => Loc.T("title.trucks");
        public Zone Zone => Zone.Line;

        void Awake() => I = this;

        public void Build()
        {
            transform.position = Layout.YardHouse;
            Gfx.Collider(gameObject, new Vector2(2.1f, 2.4f), new Vector2(0, -0.1f));

            shownLevel = S.truckCapLevel;
            house = Gfx.Pic(transform, "House", Warehouse.SpriteFor(shownLevel), Vector2.zero, HouseFit,
                Gfx.SortY(transform.position.y), new Color(0.6f, 0.45f, 0.3f));
            houseScale = house.transform.localScale;

            label = WorldLabel.Create(transform, "Label", new Vector2(0, -1.12f), WorldLabel.SizeInfo, 3f, 3000);
        }

        /// Xe tải đổ thùng vào vựa; trả về số thùng nhận được. Thùng bay từ xe vào cửa kho cho sinh động.
        public int Receive(int count, Vector2? from = null)
        {
            int n = Mathf.Min(count, Space);
            S.yardCrates += n;
            if (n > 0) AudioManager.PlayAt("truck_drop", transform.position, 0.5f, 0.15f);
            if (from.HasValue && n > 0)
            {
                var sr = Gfx.Pic(null, "FlyCrate", "Objects_1/box_03", from.Value, new Vector2(0.44f, 0.44f), 3500, new Color(0.55f, 0.55f, 0.5f));
                Tween.Go(sr.transform, (Vector2)transform.position + new Vector2(0.1f, -0.5f), 0.5f, 1.0f, 0.5f);
            }
            return n;
        }

        void Update()
        {
            // Thùng từ vựa được đẩy lên đầu tầng 1 khi đầu băng trống (nhịp theo tốc độ băng)
            var conv = Conveyor.I;
            feedTimer -= Time.deltaTime;
            // Mỗi thùng được "gửi" cho máy đang thiếu nhiều nhất (ưu tiên máy xa) → máy cuối dây chuyền cũng có thùng
            if (feedTimer <= 0 && S.yardCrates > 0 && !conv.ReturnWaiting && conv.CanPlace(conv.Main, 0))
            {
                // Băng chạy liên tục: còn thùng là xuất. Có máy thiếu thì gửi riêng cho máy đó,
                // không thì thả tự do — hàng dư người chơi phải chia bằng các vòng xoay (về kho / quay vòng)
                var m = MachineSlot.PickRawTarget(conv);
                feedTimer = Balance.YardFeedInterval(S.yardFeedLevel);
                conv.RawIn.Add();
                var from = (Vector2)transform.position + new Vector2(0.2f, 0.5f);
                if (m != null) conv.SpawnRawFor(m.Slot, m.GrabS, from, 0.3f);
                else conv.Spawn(conv.Main, 0, Ingredient.Raw, 1, from, 0.3f);
                S.yardCrates--;
            }

            // Nâng sức vựa: đổi hình nhà kho + nảy + lấp lánh
            if (shownLevel != S.truckCapLevel)
            {
                shownLevel = S.truckCapLevel;
                var sp = Art.Sprite(Warehouse.SpriteFor(shownLevel));
                if (sp != null) { house.sprite = sp; Gfx.FitTo(house, HouseFit); houseScale = house.transform.localScale; }
                pop = 1f;
                Warehouse.Sparkle(transform.position);
                AudioManager.Play("jingle_levelup");
            }
            pop = Mathf.Max(0, pop - Time.deltaTime * 2.5f);
            house.transform.localScale = houseScale * (1f + Mathf.Sin(pop * Mathf.PI) * 0.25f);

            label.Set(Loc.F("ui.yard", S.yardCrates, Cap));
            label.Bg = S.yardCrates < Cap * 0.15f ? new Color(0.8f, 0.5f, 0.05f, 0.92f) : WorldLabel.DarkBg;
        }

        // Chạm vào vựa = mở bảng đội xe tải
        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.yard_feed"),
                icon = Art.Sprite("Objects_1/box_03"),
                iconColor = new Color(0.75f, 0.75f, 0.7f),
                value = () => Balance.YardFeedInterval(S.yardFeedLevel).ToString("0.00") + "s → " + Balance.YardFeedInterval(S.yardFeedLevel + 1).ToString("0.00") + "s",
                cost = () => Balance.YardFeedCost(S.yardFeedLevel),
                buy = () => S.yardFeedLevel++
            });
            FindAnyObjectByType<Truck>()?.GetOptions(list);
        }
    }
}
