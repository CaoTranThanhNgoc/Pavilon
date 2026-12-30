using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng nâng cấp dạng bottom sheet: thế giới vẫn chạy phía sau, luôn hiện trước → sau (Docs mục 7.2).
    public class UpgradeSheet
    {
        const float RowHeight = 78f, RowGap = 10f, HeaderHeight = 86f, Side = 30f, Pad = 28f, SlideSpeed = 14f;

        class Row
        {
            public RectTransform rt;
            public Text label, value, btnText;
            public Button btn;
            public Image btnImg, icon;
            public UpgradeOption opt;
        }

        readonly RectTransform panel;
        readonly Text title;
        readonly List<Row> rows = new List<Row>();
        readonly List<UpgradeOption> options = new List<UpgradeOption>();
        ISelectable current;
        float height, shown;

        public bool IsOpen => current != null;
        public ISelectable Current => current;

        public UpgradeSheet(Transform parent)
        {
            panel = UIKit.Rect(parent, "UpgradeSheet", new Vector2(0.12f, 0), new Vector2(0.88f, 0), Vector2.zero, Vector2.zero);
            panel.pivot = new Vector2(0.5f, 0);
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);

            var head = UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(Side + 8, -HeaderHeight + 10), new Vector2(-120, -14));
            title = UIKit.Text(head, 38, TextAnchor.MiddleLeft, UIKit.Parchment, FontStyle.Bold);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);

            // Đường kẻ mảnh ngăn tiêu đề và nội dung
            var line = UIKit.Rect(panel, "Divider", new Vector2(0, 1), new Vector2(1, 1), new Vector2(Side, -HeaderHeight + 4), new Vector2(-Side, -HeaderHeight + 7));
            UIKit.Image(line, new Color(1f, 0.9f, 0.7f, 0.25f));

            // Nút X đè lên góc trên phải: phần lớn nằm trong khung, nhô ra ngoài một chút
            const float closeSize = 62f, closeIn = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-closeSize / 2f - closeIn, -closeSize / 2f - closeIn), new Vector2(closeSize / 2f - closeIn, closeSize / 2f - closeIn));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true; // nút tròn không bị méo
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";

            panel.gameObject.SetActive(false);
            UIKit.Backdrop(panel, Close); // nền tối phía sau bảng, chạm ra ngoài là đóng
        }

        public void Open(ISelectable s)
        {
            current = s;
            options.Clear();
            s.GetOptions(options);
            while (rows.Count < options.Count) rows.Add(MakeRow(rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].rt.gameObject.SetActive(i < options.Count);
                if (i < options.Count)
                {
                    rows[i].opt = options[i];
                    rows[i].icon.sprite = options[i].icon;
                    rows[i].icon.color = options[i].iconColor;
                    rows[i].icon.enabled = options[i].icon != null;
                }
            }
            height = HeaderHeight + options.Count * (RowHeight + RowGap) - RowGap + Pad;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);
            if (!panel.gameObject.activeSelf) shown = 0;
            panel.gameObject.SetActive(true);
            Tick();
        }

        public void Close()
        {
            current = null;
            panel.gameObject.SetActive(false);
        }

        Row MakeRow(int index)
        {
            var r = new Row();
            float top = -HeaderHeight - 6 - index * (RowHeight + RowGap);
            r.rt = UIKit.Rect(panel, "Row", new Vector2(0, 1), new Vector2(1, 1), new Vector2(Side, top - RowHeight), new Vector2(-Side, top));
            UIKit.SetSprite(UIKit.Image(r.rt, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            // Viền thẻ mảnh: lề trong đều 14px; icon vuông theo chiều cao ruột thẻ
            const float inset = 14f, iconSize = RowHeight - 2 * inset - 4;
            r.icon = UIKit.Icon(UIKit.Rect(r.rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(inset + 4, -iconSize / 2), new Vector2(inset + 4 + iconSize, iconSize / 2)), null);
            float textLeft = inset + 4 + iconSize + 14;
            r.label = UIKit.Text(UIKit.Rect(r.rt, "Label", new Vector2(0, 0), new Vector2(0.36f, 1), new Vector2(textLeft, inset), new Vector2(-14, -inset)),
                28, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold);
            r.value = UIKit.Text(UIKit.Rect(r.rt, "Value", new Vector2(0.36f, 0), new Vector2(0.73f, 1), new Vector2(14, inset), new Vector2(-16, -inset)),
                26, TextAnchor.MiddleLeft, new Color(0.35f, 0.25f, 0.18f));
            // Cỡ chữ cố định cho MỌI dòng (nhãn 26, mô tả 22): câu dài thì xuống 2 dòng, không co chữ → các dòng đều nhau
            FitText(r.label, UIKit.SizeBody);
            FitText(r.value, UIKit.SizeSmall);
            UIKit.Body(r.value); // mô tả: font chữ dài
            var btnRt = UIKit.Rect(r.rt, "Buy", new Vector2(0.73f, 0), new Vector2(1, 1), new Vector2(8, 10), new Vector2(-14, -10));
            r.btn = UIKit.Button(btnRt, "Ui/Btn_Green", UIKit.Green, () => OnClick(r), out r.btnText);
            r.btnImg = (Image)r.btn.targetGraphic;
            return r;
        }

        static void FitText(Text t, int size)
        {
            // bỏ bộ tự co một dòng của UIKit.Text (nó làm mỗi dòng một cỡ chữ)
            var fit = t.GetComponent<AutoFitText>();
            if (fit != null) UnityEngine.Object.Destroy(fit);
            t.fontSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            t.lineSpacing = 0.9f;
        }

        void OnClick(Row r)
        {
            var o = r.opt;
            if (o?.cost == null || o.buy == null) return;
            if (!string.IsNullOrEmpty(o.locked?.Invoke()) || (o.maxed != null && o.maxed())) return;
            // nút miễn phí (đi, xem, ký hợp đồng...) luôn bấm được, kể cả khi đang âm tiền
            if (o.cost() > 0 && !GameManager.I.TrySpend(o.cost()))
            {
                Hud.I.Toast(Loc.T("ui.not_enough"));
                return;
            }
            AudioManager.Play(o.cost() <= 0 ? "ui_toggle" : "ui_buy", 0.8f);
            o.buy();
            if (current != null) Open(current); // dựng lại (vd. thực đơn đổi danh sách); nút tự đóng bảng thì thôi
        }

        public void Tick()
        {
            if (current == null) return;
            shown = Mathf.Lerp(shown, 1f, 1f - Mathf.Exp(-SlideSpeed * Time.unscaledDeltaTime));
            panel.anchoredPosition = new Vector2(0, -height * (1f - shown));

            title.text = current.Title;
            double money = GameManager.I.S.money;
            for (int i = 0; i < options.Count; i++)
            {
                var r = rows[i];
                var o = r.opt;
                r.label.text = o.label?.Invoke() ?? "";
                r.value.text = o.value?.Invoke() ?? "";

                bool hasButton = o.cost != null && o.buy != null;
                r.btn.gameObject.SetActive(hasButton);
                // không có nút: mô tả kéo dài sang hết bên phải để nằm 1 hàng
                r.value.rectTransform.anchorMax = new Vector2(hasButton ? 0.73f : 1f, 1);
                if (!hasButton) continue;

                string lockReason = o.locked?.Invoke();
                if (o.maxed != null && o.maxed())
                {
                    r.btnText.text = o.buttonText != null ? o.buttonText() : Loc.T("ui.max");
                    UIKit.SetSprite(r.btnImg, "Ui/Btn_Gray", UIKit.Gray);
                }
                else if (!string.IsNullOrEmpty(lockReason))
                {
                    r.btnText.text = lockReason;
                    UIKit.SetSprite(r.btnImg, "Ui/Btn_Gray", UIKit.Gray);
                }
                else
                {
                    double c = o.cost();
                    r.btnText.text = o.buttonText != null ? o.buttonText() : Fmt.Num(c);
                    bool ok = c <= 0 || money >= c;
                    UIKit.SetSprite(r.btnImg, ok ? "Ui/Btn_Green" : "Ui/Btn_Gray", ok ? UIKit.Green : UIKit.Gray);
                }
            }
        }
    }
}
