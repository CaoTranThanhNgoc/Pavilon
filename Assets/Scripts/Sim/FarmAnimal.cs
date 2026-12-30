using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PanPastry
{
    /// Con vật đi lang thang trong chuồng — nhân vật PSD có xương của Happy Harvest + Animator (tham số "Speed": đứng / đi).
    /// animChild: tên object con mà các clip hoạt ảnh trỏ tới (bò, heo: "piggy"); null = Animator đặt thẳng lên hình (gà).
    public class FarmAnimal : MonoBehaviour
    {
        Rect area;
        Vector2 target;
        float speed, wait, baseScale;
        Animator animator;
        SortingGroup group;
        static readonly int SpeedId = Animator.StringToHash("Speed");

        /// 0.3 = con non … 1 = trưởng thành (vẽ nhỏ / to dần theo đó)
        public float Grow = 1f;

        public void Init(string psdKey, string ctrlKey, string animChild, float height, Rect pen, float moveSpeed)
        {
            area = pen;
            speed = moveSpeed * Random.Range(0.8f, 1.2f);
            transform.localPosition = RandomPoint();
            target = RandomPoint();
            wait = Random.Range(0f, 3f);
            group = gameObject.AddComponent<SortingGroup>();

            var prefab = Art.Obj<GameObject>(psdKey);
            if (prefab == null) { enabled = false; return; }
            var body = Instantiate(prefab, transform);
            body.transform.localPosition = Vector3.zero;
            if (!string.IsNullOrEmpty(animChild)) body.name = animChild;
            var host = string.IsNullOrEmpty(animChild) ? body : gameObject;
            animator = host.GetComponent<Animator>();
            if (animator == null) animator = host.AddComponent<Animator>(); // không dùng "??" với component Unity (null giả)
            animator.runtimeAnimatorController = Art.Obj<RuntimeAnimatorController>(ctrlKey);

            // co giãn theo chiều cao mong muốn (đo khung hình của các mảnh vẽ)
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in body.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            baseScale = b.size.y > 0.01f ? height / b.size.y : 1f;
            Apply(1f);
        }

        Vector2 RandomPoint() => new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));

        void Apply(float facing)
        {
            float s = baseScale * (0.55f + 0.45f * Mathf.Clamp01(Grow));
            transform.localScale = new Vector3(s * facing, s, 1);
        }

        float facing = 1f;

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 p = transform.localPosition;
            bool moving = false;
            if (wait > 0) wait -= dt;
            else
            {
                p = Vector2.MoveTowards(p, target, speed * dt);
                moving = true;
                if (Mathf.Abs(target.x - p.x) > 0.02f) facing = target.x > p.x ? 1f : -1f; // hình gốc quay mặt sang phải
                if ((p - target).sqrMagnitude < 0.0004f)
                {
                    wait = Random.Range(1.5f, 5f);
                    target = RandomPoint();
                }
                transform.localPosition = p;
            }
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat(SpeedId, moving ? 1f : 0f);
            group.sortingOrder = Gfx.SortY(p.y);
            Apply(facing);
        }

        /// Cá trong ao: bóng cá bơi lững lờ dưới nước, thỉnh thoảng làm gợn sóng tròn trên mặt nước.
        public static void AddPondFish(Transform parent, Rect water, int count, int order)
        {
            for (int i = 0; i < count; i++)
            {
                var f = new GameObject("Fish").AddComponent<PondFish>();
                f.transform.SetParent(parent, false);
                f.Init(water, order);
            }
        }
    }

    /// Cá bơi dưới hồ: hình cá mờ (như nhìn qua mặt nước) bơi lượn qua lại, thỉnh thoảng đớp mồi tạo vòng gợn.
    /// Chỗ câu có cá cắn câu → một con bơi tới ngay trước chỗ câu, quẫy tại đó; câu được thì con cá biến mất, lát sau con khác xuất hiện.
    public class PondFish : MonoBehaviour
    {
        static readonly List<PondFish> all = new List<PondFish>();

        SpriteRenderer body, ripple;
        Rect water;
        Vector2 target, hook;
        bool hooked;
        float speed, nextRipple, rippleT = -1f, hiddenUntil = -1f, phase;

        public void Init(Rect area, int order)
        {
            water = area;
            var sp = Farm.FishIcon;
            body = Farm.Put(transform, "Body", sp, Vector2.zero, order, new Color(0.2f, 0.3f, 0.5f));
            if (sp != null) { float s = Random.Range(0.42f, 0.6f) / sp.bounds.size.x; body.transform.localScale = new Vector3(s, s, 1); }
            body.transform.localPosition = new Vector3(0, -0.1f, 0);
            body.color = new Color(0.55f, 0.75f, 0.95f, 0.75f); // dưới nước: nhạt, hơi trong
            ripple = Gfx.Box(transform, "Ripple", Vector2.zero, Vector2.one * 0.2f, new Color(1f, 1f, 1f, 0f), order + 1, true);
            transform.localPosition = Point();
            target = Point();
            speed = Random.Range(0.35f, 0.7f);
            phase = Random.value * 6.28f;
            nextRipple = Time.time + Random.Range(2f, 9f);
            all.Add(this);
        }

        void OnDestroy() => all.Remove(this);

        /// Đã bơi tới điểm cắn câu.
        public bool AtHook => hooked && ((Vector2)transform.localPosition - hook).sqrMagnitude < 0.01f;

        Vector2 Point() => new Vector2(Random.Range(water.xMin, water.xMax), Random.Range(water.yMin, water.yMax));

        /// Gọi một con cá (cùng hồ, đang rảnh, gần nhất) bơi tới điểm cắn câu.
        public static PondFish Call(Vector2 at)
        {
            PondFish best = null;
            float bd = float.MaxValue;
            foreach (var f in all)
            {
                if (f == null || f.hooked || f.hiddenUntil > Time.time) continue;
                var r = f.water; r.xMin -= 3; r.xMax += 3; r.yMin -= 3; r.yMax += 3;
                if (!r.Contains(at)) continue; // chỉ cá trong cùng hồ
                float d = Vector2.Distance(f.transform.localPosition, at);
                if (d < bd) { bd = d; best = f; }
            }
            if (best != null) { best.hooked = true; best.hook = at; }
            return best;
        }

        /// Đã câu được: con cá biến mất, một lúc sau xuất hiện lại chỗ khác trong hồ.
        public void Catch()
        {
            hooked = false;
            hiddenUntil = Time.time + Random.Range(6f, 12f);
            body.enabled = false;
            rippleT = 0f; // vòng gợn lúc kéo cá lên
        }

        void Update()
        {
            float t = Time.time;
            Vector2 p = transform.localPosition;
            if (hiddenUntil > 0)
            {
                if (t < hiddenUntil) { UpdateRipple(); return; }
                hiddenUntil = -1f;
                p = Point();
                target = Point();
                body.enabled = true;
            }
            var goal = hooked ? hook : target;
            float sp = hooked ? speed * 1.8f : speed;
            var np = Vector2.MoveTowards(p, goal, sp * Time.deltaTime);
            if (np.x != p.x) body.flipX = np.x > p.x; // hình gốc quay đầu sang trái
            if (!hooked && (np - target).sqrMagnitude < 0.0025f) target = Point();
            transform.localPosition = np;
            // quẫy đuôi nhẹ khi bơi, quẫy mạnh khi cắn câu
            bool atHook = hooked && (np - hook).sqrMagnitude < 0.01f;
            float wig = atHook ? 14f : 5f;
            body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * (atHook ? 14f : 5f) + phase) * wig);
            if (atHook && rippleT < 0) rippleT = 0f; // cắn câu: gợn nước liên tục
            if (rippleT < 0 && t >= nextRipple) rippleT = 0f;
            UpdateRipple();
        }

        void UpdateRipple()
        {
            if (rippleT < 0) return;
            // vòng gợn lan rộng rồi mờ dần
            rippleT += Time.deltaTime;
            float k = rippleT / 1.2f;
            ripple.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.9f, k);
            ripple.color = new Color(1f, 1f, 1f, 0.35f * (1f - k));
            if (k >= 1f) { rippleT = -1f; ripple.color = new Color(1, 1, 1, 0); nextRipple = Time.time + Random.Range(4f, 12f); }
        }
    }
}