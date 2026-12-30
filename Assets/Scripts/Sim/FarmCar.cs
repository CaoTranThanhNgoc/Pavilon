using System.Collections;
using UnityEngine;

namespace PanPastry
{
    /// Xe đi lại giữa nhà hàng và Farm: đậu ở góc dưới trái sân trước quán và ở cuối đường đá trong Farm.
    /// Ông chủ đi tới chạm vào xe / bước vào vòng sáng cạnh xe (hoặc bấm vào xe) → lên xe ngay, xe chạy đi → chuyển cảnh → xe chạy vào bến bên kia, xuống xe.
    /// Chỉ có một chiếc: đang ở bên nào thì xe hiện ở bên đó.
    public class FarmCar : MonoBehaviour, IClickable
    {
        public static FarmCar Town { get; private set; }
        public static FarmCar Country { get; private set; }

        const float Scale = 0.55f, BaseY = -1.0f, Accel = 6f, MaxSpeed = 7f;

        bool atFarmSide, blocked, armed, driving;
        float exitX, entryX, dust;
        Transform view, body;
        SpriteAnimator car;
        SpriteRenderer spot;
        WorldLabel label;
        BoxCollider2D box;

        GameState S => GameManager.I.S;
        bool Here => S.atFarm == atFarmSide;

        public Transform Body => body;
        /// Chỗ đứng để lên / xuống xe (toạ độ thế giới).
        public Vector2 Door => (Vector2)transform.position + Layout.CarDoorOffset;
        public Vector2 Park => transform.position;

        /// Đặt GameObject đúng chỗ đậu trước khi gọi.
        public void Build(bool farmSide)
        {
            atFarmSide = farmSide;
            if (farmSide) Country = this; else Town = this;
            var origin = farmSide ? Layout.FarmOrigin : Vector2.zero;
            exitX = origin.x + (farmSide ? Layout.FarmCarExitX : Layout.TownCarExitX);
            entryX = origin.x + (farmSide ? Layout.FarmCarEntryX : Layout.TownCarEntryX);

            box = Gfx.Collider(gameObject, new Vector2(2.6f, 2.2f));
            view = new GameObject("View").transform;
            view.SetParent(transform, false);
            spot = Gfx.Pic(view, "Spot", "UI_update/Artboard 49", Layout.CarDoorOffset + new Vector2(0, -0.25f), new Vector2(0.9f, 0.45f), -980, new Color(1f, 0.85f, 0.3f));
            body = new GameObject("Body").transform;
            body.SetParent(view, false);
            if (Art.Anim("Car01") != null)
            {
                car = SpriteAnimator.Create(body, "Car", Vector2.zero, Scale, 0);
                car.Play("Car01");
                car.Speed = 0f;
            }
            else Gfx.Box(body, "Car", Vector2.zero, new Vector2(2.2f, 1.2f), new Color(0.15f, 0.75f, 0.7f), Order(0f));

            label = WorldLabel.Create(view, "Label", new Vector2(0, 1.3f), WorldLabel.SizeArea, 3.6f, 3000);
            label.gameObject.AddComponent<LocWorldLabel>().key = farmSide ? "farm.travel_back" : "farm.travel_to";
            Sync();
        }

        void OnDestroy()
        {
            if (Town == this) Town = null;
            if (Country == this) Country = null;
        }

        /// Lớp vẽ theo chân xe (Farm xếp lớp theo toạ độ cục bộ).
        int Order(float dy)
        {
            float y = transform.position.y - (atFarmSide ? Layout.FarmOrigin.y : 0f) + BaseY + dy;
            return Gfx.SortY(y, atFarmSide ? 0 : Layout.PeopleBias);
        }

        /// Phần gầm xe (vật cản).
        Rect BodyRect => new Rect(Park + new Vector2(-1.2f, -0.85f), new Vector2(2.3f, 1.05f));

        void Sync()
        {
            bool show = Here && (atFarmSide || S.farmUnlocked);
            if (view.gameObject.activeSelf != show) view.gameObject.SetActive(show);
            box.enabled = show && !driving;
            if ((show || atFarmSide) && !blocked) // xe ở Farm: luôn chừa chỗ đậu (nhân công đi vòng qua)
            {
                // thân xe là vật cản (chỉ phần gầm: vẫn đi được phía sau xe)
                blocked = true;
                Nav.AddObstacle(BodyRect);
            }
            if (car != null) car.Order = Order(0f);
        }

        void Update()
        {
            Sync();
            var o = Owner.I;
            bool idle = view.gameObject.activeSelf && !driving && o != null && !o.Traveling;
            label.gameObject.SetActive(idle);
            spot.enabled = idle;
            if (!idle) return;

            spot.color = new Color(1f, 0.85f, 0.3f, 0.5f + Mathf.Sin(Time.time * 4f) * 0.2f);
            Vector2 p = o.transform.position;
            var r = BodyRect;
            Vector2 toCar = new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax)) - p; // tới điểm gần nhất trên thân xe
            float d = Vector2.Distance(p, Door);
            if (d > 0.95f && toCar.magnitude > 0.7f) armed = true; // vừa xuống xe: phải bước ra rồi quay lại mới tính là muốn đi
            // bước vào vòng sáng, hoặc đi đụng vào thân xe (đang đẩy cần về phía xe, chỉ đi ngang qua thì không tính)
            bool bump = toCar.magnitude < 0.4f && Joystick.Value.magnitude > 0.3f && Vector2.Dot(Joystick.Value.normalized, toCar.normalized) > 0.6f;
            if (armed && (d < 0.6f || bump) && !Hud.I.SheetOpen) Use();
        }

        public void OnClick() => Use();

        void Use()
        {
            var o = Owner.I;
            if (o == null || o.Traveling || !Here) return;
            armed = false;
            if (!atFarmSide) o.GoToFarm();
            else if (S.farmJob >= 0) Hud.I.OpenSheet(FarmLeaveSheet.I); // đang làm thuê: xin vắng mặt / nghỉ việc / ở lại
            else o.LeaveFarm();
        }

        /// Xe nhún khi có người bước lên / xuống.
        public IEnumerator Bounce()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.28f)
            {
                float k = Mathf.Sin(t * Mathf.PI);
                body.localScale = new Vector3(1f + 0.05f * k, 1f - 0.09f * k, 1f);
                yield return null;
            }
            body.localScale = Vector3.one;
        }

        /// Quay đầu xe (thu hẹp bề ngang rồi mở ra hướng kia).
        public IEnumerator Turn(bool faceLeft)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.32f)
            {
                if (t >= 0.5f && car != null) car.Flip = faceLeft;
                body.localScale = new Vector3(Mathf.Max(0.12f, Mathf.Abs(1f - 2f * t)), 1f, 1f);
                yield return null;
            }
            if (car != null) car.Flip = faceLeft;
            body.localScale = Vector3.one;
        }

        // ----- chạy đi -----
        float speed;

        public void StartLeaving()
        {
            driving = true;
            speed = 0f;
            if (car != null) car.Flip = false;
        }

        /// Chạy thêm một khung hình về phía đường; true khi đã tới chỗ nên chuyển cảnh.
        public bool StepOut()
        {
            speed = Mathf.Min(MaxSpeed, speed + Accel * Time.deltaTime);
            Move(body.position.x + speed * Time.deltaTime, speed);
            return body.position.x >= exitX;
        }

        /// Xe này về lại chỗ đậu (gọi khi màn hình đang bị cửa gỗ che).
        public void ResetToPark()
        {
            driving = false;
            speed = 0f;
            body.localPosition = Vector3.zero;
            body.localScale = Vector3.one;
            if (car != null) { car.Flip = false; car.Speed = 0f; }
        }

        // ----- chạy vào bến -----
        public void StartArriving()
        {
            driving = true;
            armed = false;
            if (car != null) car.Flip = true;
            body.position = new Vector3(entryX, transform.position.y, 0);
            Sync();
        }

        public IEnumerator DriveIn()
        {
            const float Time0 = 1.7f;
            float len = entryX - Park.x;
            for (float t = 0; t < 1f; t += Time.deltaTime / Time0)
            {
                float left = (1f - t) * (1f - t); // chậm dần rồi dừng
                Move(Park.x + len * left, 2f * len * (1f - t) / Time0);
                yield return null;
            }
            ResetToPark();
            if (car != null) car.Flip = true; // vừa chạy vào: đầu xe còn hướng trái, xuống xe rồi mới quay đầu
        }

        void Move(float x, float v)
        {
            // thân xe rung nhẹ theo tốc độ + khói bụi sau bánh
            float shake = Mathf.Abs(Mathf.Sin(Time.time * 26f)) * 0.025f * Mathf.Clamp01(v / 2f);
            body.position = new Vector3(x, transform.position.y + shake, 0);
            if (car != null) car.Speed = Mathf.Clamp(v / 4f, 0f, 1.6f);
            dust -= Time.deltaTime;
            if (dust > 0 || v < 0.8f) return;
            dust = 0.09f;
            float back = car != null && car.Renderer.flipX ? 1.1f : -1.1f;
            var p = (Vector2)body.position + new Vector2(back, -0.75f + Random.Range(-0.08f, 0.08f));
            var puff = Gfx.Box(null, "CarDust", p, new Vector2(0.26f, 0.26f), new Color(0.95f, 0.92f, 0.85f, 0.6f), Order(0f) + 1, true);
            Tween.Go(puff.transform, p + new Vector2(Mathf.Sign(back) * Random.Range(0.2f, 0.6f), Random.Range(0.1f, 0.4f)), 0.6f, 0.05f, 2.2f);
            puff.gameObject.AddComponent<FadeOut>().life = 0.6f;
        }
    }
}
