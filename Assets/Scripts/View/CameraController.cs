using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PanPastry
{
    /// Kéo ngang có quán tính, chụm 2 ngón để zoom, chạm để chọn (Docs mục 7.1).
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        // Kéo tay (tách riêng với chế độ bám nhân vật): bám đúng ngón tay, buông ra trượt quán tính như lúc đầu
        const float TapMaxMove = 15f, TapMaxTime = 0.45f, MinSize = 4.2f, Friction = 6f, FocusSpeed = 8f;

        public static CameraController I { get; private set; }

        Camera cam;
        bool pressing, dragging, pressOverUI, pinching;
        Vector2 pressPos, lastPos, velocity;
        float pressTime, pinchStartDist, pinchStartSize;
        float? focusX;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        void Awake()
        {
            I = this;
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Layout.HalfHeight;
            transform.position = new Vector3(0, 0, -10);
            Clamp();
        }

        public void Focus(Zone z)
        {
            follow = null;
            focusX = Layout.ZoneCenter(z);
            if (farmView) { farmView = false; var p = transform.position; p.y = 0; transform.position = p; } // từ Farm nhìn sang nhà hàng
        }

        public void FocusX(float x)
        {
            follow = null;
            focusX = x;
        }

        /// Camera đang xem bản đồ Farm (giới hạn kéo / bám theo dùng khung Farm) hay bản đồ nhà hàng.
        bool farmView;

        // ----- Bám theo nhân vật: giữ nhân vật ở giữa màn hình, lướt mượt (SmoothDamp) -----
        const float FollowSmooth = 0.18f;
        Transform follow;
        Vector2 followVel;

        public void Follow(Transform t, bool snap = false)
        {
            farmView = t.position.y < Layout.FarmOrigin.y / 2f;
            if (snap)
            {
                transform.position = new Vector3(t.position.x, t.position.y, -10);
                followVel = Vector2.zero;
                Clamp();
            }
            if (follow == t) return;
            follow = t;
            focusX = null;
            velocity = Vector2.zero;
        }

        // Chạy sau khi nhân vật đã di chuyển trong khung hình → không bị trễ một nhịp (giựt)
        void LateUpdate()
        {
            if (follow == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector2 cur = transform.position, target = follow.position;
            var next = Vector2.SmoothDamp(cur, target, ref followVel, FollowSmooth, Mathf.Infinity, dt);
            transform.position = new Vector3(next.x, next.y, -10);
            Clamp();
        }

        /// Chừa phần trên màn hình cho thanh HUD cố định (tỉ lệ 0..1 chiều cao màn hình).
        public void SetTopInset(float fraction)
        {
            cam.rect = new Rect(0, 0, 1, Mathf.Clamp01(1f - fraction));
            Clamp();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (HandlePinch()) return;

            var p = Pointer.current;
            if (p != null)
            {
                Vector2 pos = p.position.ReadValue();
                if (p.press.wasPressedThisFrame)
                {
                    pressing = true;
                    dragging = false;
                    pressPos = lastPos = pos;
                    pressTime = Time.unscaledTime;
                    pressOverUI = IsOverUI(pos);
                    velocity = Vector2.zero;
                    if (!pressOverUI) focusX = null;
                }
                else if (pressing && p.press.isPressed && !pressOverUI)
                {
                    if (!dragging && (pos - pressPos).magnitude > TapMaxMove) dragging = true;
                    if (dragging)
                    {
                        follow = null; // tự kéo màn hình: thôi bám theo ông chủ (đi tiếp thì bám lại)
                        float k = 2f * cam.orthographicSize / cam.pixelHeight;
                        Vector2 d = (pos - lastPos) * k;
                        transform.position -= (Vector3)d;
                        if (dt > 0) velocity = Vector2.Lerp(velocity, -d / dt, 0.5f);
                    }
                    lastPos = pos;
                }

                if (pressing && p.press.wasReleasedThisFrame)
                {
                    pressing = false;
                    if (!pressOverUI && !dragging && Time.unscaledTime - pressTime < TapMaxTime)
                        Selection.Select(cam.ScreenToWorldPoint(pos));
                }
            }

            // Đang giữ một nút UI (vd. cần điều khiển) không tính là kéo màn hình: camera vẫn lướt theo bình thường
            if (!pressing || pressOverUI)
            {
                if (follow != null) { }
                else if (focusX.HasValue)
                {
                    var t = transform.position;
                    t.x = Mathf.Lerp(t.x, focusX.Value, 1f - Mathf.Exp(-FocusSpeed * dt));
                    transform.position = t;
                    if (Mathf.Abs(t.x - focusX.Value) < 0.02f) focusX = null;
                }
                else if (velocity.sqrMagnitude > 0.0001f)
                {
                    transform.position += (Vector3)(velocity * dt);
                    velocity = Vector2.Lerp(velocity, Vector2.zero, 1f - Mathf.Exp(-Friction * dt));
                }
            }
            Clamp();
        }

        bool HandlePinch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return false;
            Vector2 a = default, b = default;
            int n = 0;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (n == 0) a = t.position.ReadValue(); else b = t.position.ReadValue();
                if (++n == 2) break;
            }
            if (n < 2) { pinching = false; return false; }

            float dist = Vector2.Distance(a, b);
            if (!pinching)
            {
                pinching = true;
                pressing = false;
                pinchStartDist = Mathf.Max(1f, dist);
                pinchStartSize = cam.orthographicSize;
            }
            cam.orthographicSize = Mathf.Clamp(pinchStartSize * pinchStartDist / Mathf.Max(1f, dist), MinSize, Layout.HalfHeight);
            Clamp();
            return true;
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, uiHits);
            return uiHits.Count > 0;
        }

        void Clamp()
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            var p = transform.position;
            if (farmView) { ClampTo(Layout.FarmView, halfW, halfH); return; }
            float minX = Layout.WorldMinX;
            p.x = Layout.WorldWidth - minX > halfW * 2f ? Mathf.Clamp(p.x, minX + halfW, Layout.WorldWidth - halfW) : (minX + Layout.WorldWidth) / 2f;
            float maxY = Layout.HalfHeight - halfH;
            p.y = Mathf.Clamp(p.y, -maxY, maxY);
            p.z = -10;
            transform.position = p;
        }

        void ClampTo(Rect r, float halfW, float halfH)
        {
            var p = transform.position;
            p.x = r.width > halfW * 2f ? Mathf.Clamp(p.x, r.xMin + halfW, r.xMax - halfW) : r.center.x;
            p.y = r.height > halfH * 2f ? Mathf.Clamp(p.y, r.yMin + halfH, r.yMax - halfH) : r.center.y;
            p.z = -10;
            transform.position = p;
        }
    }
}
