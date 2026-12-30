using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Đoàn xe tải thuê: chạy tới bến, thả thùng thô xen kẽ lên đầu 2 làn băng rồi chạy đi.
    /// Thuê thêm xe → chuyến tới dày hơn; nâng tốc độ xe; nâng số thùng mỗi chuyến.
    public class Truck : MonoBehaviour, ISelectable
    {
        enum St { Waiting, In, Unload, Out }

        const float CarScale = 0.55f, DropInterval = 0.12f;

        St state = St.Waiting;
        float timer = 2f, dropTimer;
        int toDrop;
        Transform body;
        SpriteAnimator car;

        GameState S => GameManager.I.S;
        const string WearId = "truck";
        double RepairCost => 60 + 20 * S.truckCount;
        WorldTag repairTag;

        public string Title => Loc.T("title.trucks");
        public Zone Zone => Zone.Line;

        public void Build()
        {
            transform.position = Layout.TruckPark;
            Gfx.Collider(gameObject, new Vector2(3.0f, 2.4f));

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.position = Layout.TruckOff;
            if (Art.Anim("Car01") != null)
            {
                car = SpriteAnimator.Create(body, "Car", Vector2.zero, CarScale, Gfx.SortY(Layout.TruckPark.y));
                car.Play("Car01");
            }
            else
            {
                Gfx.Box(body, "Cargo", new Vector2(-0.35f, 0), new Vector2(1.7f, 1.0f), new Color(0.6f, 0.4f, 0.25f), 5);
                Gfx.Box(body, "Cab", new Vector2(0.85f, -0.1f), new Vector2(0.7f, 0.8f), new Color(0.15f, 0.75f, 0.7f), 5);
            }
            // xe chạy lâu bị hỏng: nằm ở bến chờ sửa
            repairTag = WorldTag.Create(transform, "Repair", new Vector2(0, 1.5f), 1.6f);
            repairTag.Clicked = () => Wear.Repair(S, WearId, RepairCost);
            repairTag.Visible = false;
        }

        bool holdWarned;

        void Update()
        {
            float dt = Time.deltaTime;
            float speed = Balance.TruckDriveSpeed(S.truckSpeedLevel);
            switch (state)
            {
                case St.Waiting:
                    if (S.truckPaused || Wear.Broken(S, WearId) || GameClock.Night(S)) break; // đêm xe nghỉ
                    timer -= dt;
                    if (timer > 0) break;
                    // Hết tiền (không đủ trả 1 thùng): xe nằm chờ ở Farm, có tiền lại mới chạy
                    if (S.money < Economy.CratePrice(S))
                    {
                        if (!holdWarned) { holdWarned = true; Hud.I.Toast(Loc.T("warn.truck_hold"), Zone.Line); }
                        break;
                    }
                    holdWarned = false;
                    state = St.In;
                    break;
                case St.In:
                    if (car != null) car.Flip = false;
                    if (Drive(Layout.TruckPark, speed, dt)) { state = St.Unload; toDrop = Balance.TruckCrates(S.truckCapLevel); dropTimer = 0; }
                    break;
                case St.Unload:
                    dropTimer -= dt;
                    if (toDrop <= 0) { state = St.Out; break; }
                    if (dropTimer > 0) break;
                    // Đổ thùng xuống vựa (vựa đầy thì xe chở phần còn lại về)
                    if (Yard.I == null || Yard.I.Space <= 0) { toDrop = 0; break; }
                    // Trả tiền nhập thùng theo giá hợp đồng với Farm; thiếu tiền thì chỉ nhận số thùng đủ tiền
                    // (không trả được chuyến nào → mất uy tín với Farm)
                    double price = Economy.CratePrice(S);
                    int afford = price <= 0 ? int.MaxValue : S.money > 0 ? (int)(S.money / price) : 0; // chủ Farm: thùng miễn phí
                    int want = Mathf.Min(Mathf.Min(4, toDrop), Mathf.Min(afford, Yard.I.Space));
                    if (want <= 0)
                    {
                        if (afford <= 0)
                        {
                            Hud.I.Toast(Loc.T("warn.crate_money"), Zone.Line);
                            Economy.OnDeliveryMissed(S);
                        }
                        toDrop = 0;
                        break;
                    }
                    if (price > 0 && GameManager.I.TrySpend(want * price, true)) Ledger.Add(Ledger.RestOut, want * price);
                    Economy.OnDeliveryPaid(S);
                    int got = Yard.I.Receive(want, (Vector2)body.position + new Vector2(0.3f, 0.4f));
                    toDrop -= Mathf.Max(1, got);
                    dropTimer = DropInterval;
                    FloatingText.Spawn(Layout.YardHouse + new Vector2(-0.35f, 1.1f), "+" + got, new Color(0.95f, 0.8f, 0.5f), 0.32f);
                    if (price > 0) FloatingText.Spawn((Vector2)body.position + new Vector2(0, 1.0f), "-" + Fmt.Price(want * price), new Color(1f, 0.4f, 0.3f), 0.38f);
                    break;
                case St.Out:
                    if (car != null) car.Flip = true;
                    if (Drive(Layout.TruckOff, speed, dt))
                    {
                        state = St.Waiting;
                        float travel = 2f * Vector2.Distance(Layout.TruckOff, Layout.TruckPark) / speed;
                        timer = Mathf.Max(0.5f, Balance.TruckInterval(S.truckSpeedLevel, S.truckCount) * Economy.TruckIntervalMult(S) - travel);
                    }
                    break;
            }
            if (car != null) car.Speed = state == St.In || state == St.Out ? 1f : 0f;
            if (state == St.In || state == St.Out) Wear.Work(S, WearId, dt, Loc.T("title.trucks"));
            bool broken = Wear.Broken(S, WearId);
            repairTag.Visible = broken;
            if (broken) repairTag.Set(Loc.T("repair.tag"), Fmt.Num(RepairCost), S.money >= RepairCost);
        }

        bool Drive(Vector2 target, float speed, float dt)
        {
            body.position = Vector2.MoveTowards(body.position, target, speed * dt);
            return Vector2.Distance(body.position, target) < 0.01f;
        }

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.truck_order"),
                icon = Art.Sprite("Objects_1/box_03"),
                iconColor = new Color(0.75f, 0.75f, 0.7f),
                value = () => Loc.T(S.truckPaused ? "ui.paused" : "ui.auto") + " · " + Loc.F("ui.crate_cost", Fmt.Price(Economy.CratePrice(S))),
                cost = () => 0,
                buttonText = () => Loc.T(S.truckPaused ? "ui.resume" : "ui.pause"),
                buy = () => S.truckPaused = !S.truckPaused
            });
            list.Add(Wear.Option(S, WearId, () => RepairCost));
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.hire_truck"),
                icon = Art.Anim("Car01")?.frames[0],
                value = () => $"{S.truckCount} → {S.truckCount + 1}",
                cost = () => Balance.TruckHireCost(S.truckCount),
                maxed = () => S.truckCount >= Balance.MaxTrucks,
                buy = () => S.truckCount++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.truck_speed"),
                icon = Art.Sprite(UIKit.SpeedIcon),
                value = () => Loc.F("ui.every", Balance.TruckInterval(S.truckSpeedLevel, S.truckCount).ToString("0.0")) + " → "
                              + Balance.TruckInterval(S.truckSpeedLevel + 1, S.truckCount).ToString("0.0") + "s",
                cost = () => Balance.TruckSpeedCost(S.truckSpeedLevel),
                buy = () => S.truckSpeedLevel++
            });
            list.Add(new UpgradeOption
            {
                label = () => Loc.T("ui.yard_cap"),
                icon = Art.Sprite("Objects_1/box_03"),
                value = () => $"{Balance.TruckCrates(S.truckCapLevel)} → {Balance.TruckCrates(S.truckCapLevel + 1)} · "
                              + $"{Balance.YardCap(S.truckCapLevel)} → {Balance.YardCap(S.truckCapLevel + 1)}",
                cost = () => Balance.TruckCapCost(S.truckCapLevel),
                buy = () => S.truckCapLevel++
            });
        }
    }
}
