using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PanPastry
{
    /// Cần điều khiển ảo cho ông chủ: kéo núm trong vòng tròn, buông ra là đứng lại.
    public class Joystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public static Vector2 Value { get; private set; }

        RectTransform area, knob;
        float radius;

        public static Joystick Create(RectTransform parent)
        {
            const float size = 230f, knobSize = 100f;
            // góc dưới trái: ngón cái trái điều khiển di chuyển (chuẩn game di động nằm ngang)
            var rt = UIKit.Rect(parent, "Joystick", new Vector2(0, 0), new Vector2(0, 0), new Vector2(90, 70), new Vector2(90 + size, 70 + size));
            // đế + núm: hình trong Materia/Joystick; đế hơi trong để vẫn thấy sàn phía dưới. Thiếu hình thì vẽ hình tròn cùng tông.
            var k = UIKit.Rect(rt, "Knob", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-knobSize / 2, -knobSize / 2), new Vector2(knobSize / 2, knobSize / 2));
            Sprite baseSp = Art.Sprite("Joystick/Joystick_Base"), knobSp = Art.Sprite("Joystick/Joystick_Knob");
            var bg = baseSp != null ? UIKit.Icon(rt, baseSp) : UIKit.Image(rt, Color.black, true);
            bg.color = baseSp != null ? new Color(1f, 1f, 1f, 0.6f) : new Color(0.05f, 0.05f, 0.05f, 0.55f);
            bg.raycastTarget = true;
            var ki = knobSp != null ? UIKit.Icon(k, knobSp) : UIKit.Image(k, new Color(0.3f, 0.3f, 0.3f), true);
            ki.raycastTarget = false;
            var j = rt.gameObject.AddComponent<Joystick>();
            j.area = rt;
            j.knob = k;
            j.radius = (size - knobSize) / 2f;
            return j;
        }

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var local)) return;
            var v = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = v;
            Value = v / radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            knob.anchoredPosition = Vector2.zero;
            Value = Vector2.zero;
        }

        void OnDisable() => Value = Vector2.zero;
    }
}
