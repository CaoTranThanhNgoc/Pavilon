using System;
using UnityEngine;

namespace PanPastry
{
    /// Thẻ giá trong thế giới (nút "Mua" như game mẫu): nền nút xanh khi đủ tiền, xám khi chưa,
    /// icon tiền + số tiền, dòng chú thích phía trên. Chạm vào là làm ngay.
    public class WorldTag : MonoBehaviour, IClickable
    {
        const int Order = 3100;

        SpriteRenderer bg, icon;
        TextMesh text;
        WorldLabel caption;
        Sprite green, gray;
        Vector3 baseScale;
        bool affordable;
        float width, baseCharSize;
        public Action Clicked;

        public static WorldTag Create(Transform parent, string name, Vector2 localPos, float width = 1.6f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<WorldTag>();
            t.green = Art.Sprite("Ui/Btn_Green");
            t.gray = Art.Sprite("Ui/Btn_Gray");
            t.bg = Gfx.Pic(go.transform, "Bg", "Ui/Btn_Green", Vector2.zero, new Vector2(width, width), Order, UIKit.Green);
            if (t.bg.sprite != null && t.bg.sprite != Gfx.Square)
                t.bg.transform.localScale = new Vector3(width / t.bg.sprite.bounds.size.x, 0.62f / t.bg.sprite.bounds.size.y, 1);
            else t.bg.transform.localScale = new Vector3(width, 0.62f, 1);
            t.icon = Gfx.Pic(go.transform, "Icon", "Ui/MoneyIcon", new Vector2(-width / 2f + 0.3f, 0.03f), new Vector2(0.42f, 0.42f), Order + 1, UIKit.Yellow);
            t.text = Gfx.Text(go.transform, "Text", new Vector2(0.18f, 0.03f), "", 0.3f, Color.white, Order + 2);
            t.width = width;
            t.baseCharSize = t.text.characterSize;
            t.caption = WorldLabel.Create(go.transform, "Caption", new Vector2(0, 0.56f), WorldLabel.SizeArea, 3.6f, Order + 3);
            Gfx.Collider(go, new Vector2(width, 0.7f));
            t.baseScale = go.transform.localScale;
            return t;
        }

        /// label: số tiền hoặc lý do khoá; canAct: đủ điều kiện (đổi màu xanh/xám).
        public void Set(string caption, string label, bool canAct, bool showIcon = true)
        {
            this.caption.Set(caption);
            text.text = label;
            affordable = canAct;
            icon.enabled = showIcon;
            text.transform.localPosition = new Vector3(showIcon ? 0.18f : 0f, 0.03f, 0);
            // Co chữ khi dài hơn chỗ trống (tiếng Việt / tiếng Anh dài ngắn khác nhau)
            float room = width - (showIcon ? 0.95f : 0.5f); // lề hai bên: chữ không sát mép nút
            float w = WorldLabel.Measure(label, 0.3f);
            text.characterSize = w > room ? baseCharSize * room / w : baseCharSize;
            var sp = canAct ? green : gray;
            if (sp != null) bg.sprite = sp;
            else bg.color = canAct ? UIKit.Green : UIKit.Gray;
        }

        /// Đặt dòng chú thích ở chỗ khác (mặc định phía trên nút).
        public Vector2 CaptionPos { set => caption.transform.localPosition = value; }

        public bool Visible
        {
            set { if (gameObject.activeSelf != value) gameObject.SetActive(value); }
        }

        void Update()
        {
            // Nhịp nhẹ khi đủ tiền để mời gọi chạm
            float k = affordable ? 1f + Mathf.Sin(Time.time * 5f) * 0.035f : 1f;
            transform.localScale = baseScale * k;
        }

        public void OnClick() => Clicked?.Invoke();
    }
}
