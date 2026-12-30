using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Popup "Làm thuê ở Farm" (icon lương góc màn hình, hoặc "Bảng lương" ở văn phòng / bảng nhiệm vụ).
    /// Gọn trong một màn hình điện thoại, chỉ thông tin cần thiết:
    /// • 3 thẻ: Lương chờ lĩnh · Tay nghề (thanh lên bậc) · Cảnh cáo (3 dải ruy băng).
    /// • Lưới icon: mỗi việc một ô (hình + tên ngắn + tiền mỗi lần, đã cộng tay nghề).
    /// • 3 quy định một dòng: xin vắng mặt / bỏ ngang / làm chậm.
    public class JobPopup
    {
        const float W = 1120f, H = 834f;
        const int Cols = 6;
        static readonly CareAction[] Acts =
        {
            CareAction.Plant, CareAction.Water, CareAction.Harvest, CareAction.Feed, CareAction.Collect, CareAction.Fish,
            CareAction.Weed, CareAction.Pick, CareAction.Chop, CareAction.Sell, CareAction.None, // None = đóng thùng ở nhà kho
        };
        static readonly Color Soft = new Color(0.45f, 0.32f, 0.22f);

        readonly RectTransform root;
        readonly Text title, wageVal, wageLbl, levelVal, levelLbl, nextLbl, warnVal, warnLbl, payTitle, backText;
        readonly RectTransform barFill;
        readonly Image[] ribbons = new Image[FarmJob.MaxWarnings];
        readonly Text[] actName = new Text[Acts.Length], actWage = new Text[Acts.Length];
        readonly Text[] ruleText = new Text[3];

        public bool IsOpen => root.gameObject.activeSelf;

        public JobPopup(Transform parent)
        {
            root = UIKit.Fill(parent, "JobPopup");
            var hit = UIKit.DimFill(root); // nền tối mờ phủ kín màn hình, bấm ra ngoài là đóng
            var dimBtn = root.gameObject.AddComponent<Button>();
            dimBtn.targetGraphic = hit;
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(Close);

            var panel = UIKit.Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -H / 2), new Vector2(W / 2, H / 2));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // chặn bấm xuyên

            title = UIKit.Text(UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(90, -96), new Vector2(-90, -24)),
                48, TextAnchor.MiddleCenter, UIKit.Parchment);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);

            // ----- 3 thẻ trạng thái (ngang: icon trái, số + nhãn phải) -----
            const float pad = 44f, gap = 16f, cardH = 170f, cardTop = 108f;
            float cardW = (W - 2 * pad - 2 * gap) / 3f;
            RectTransform Card(int i, Sprite icon, out Text val, out Text lbl)
            {
                float x = pad + i * (cardW + gap);
                var c = UIKit.Rect(panel, "Card", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -cardTop - cardH), new Vector2(x + cardW, -cardTop));
                UIKit.SetSprite(UIKit.Image(c, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
                if (icon != null) UIKit.Icon(UIKit.Rect(c, "Icon", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -92), new Vector2(92, -18)), icon);
                val = UIKit.Text(UIKit.Rect(c, "Value", new Vector2(0, 1), new Vector2(1, 1), new Vector2(114, -82), new Vector2(-14, -16)),
                    46, TextAnchor.MiddleLeft, UIKit.Ink);
                lbl = UIKit.Text(UIKit.Rect(c, "Label", new Vector2(0, 1), new Vector2(1, 1), new Vector2(114, -122), new Vector2(-14, -86)),
                    26, TextAnchor.MiddleLeft, Soft);
                return c;
            }
            Card(0, Art.Sprite(UIKit.CoinIcon), out wageVal, out wageLbl);
            var lv = Card(1, Art.Sprite(UIKit.StarIcon), out levelVal, out levelLbl);
            var bar = UIKit.Rect(lv, "Bar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 16), new Vector2(-150, 36));
            UIKit.Image(bar, new Color(0.35f, 0.24f, 0.16f, 0.45f));
            barFill = UIKit.Rect(bar, "Fill", Vector2.zero, new Vector2(0, 1), new Vector2(3, 3), new Vector2(-3, -3));
            UIKit.Image(barFill, new Color(0.45f, 0.78f, 0.3f));
            nextLbl = UIKit.Text(UIKit.Rect(lv, "Next", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-144, 8), new Vector2(-12, 44)),
                22, TextAnchor.MiddleRight, Soft);
            var wc = Card(2, null, out warnVal, out warnLbl);
            for (int i = 0; i < ribbons.Length; i++)
            {
                float x = 10 + i * 28;
                ribbons[i] = UIKit.Icon(UIKit.Rect(wc, "Ribbon", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -96), new Vector2(x + 36, -20)), Art.Sprite(UIKit.RibbonRed));
            }

            // ----- bảng lương: lưới icon -----
            payTitle = UIKit.Text(UIKit.Rect(panel, "PayTitle", new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad + 6, -cardTop - cardH - 62), new Vector2(-pad, -cardTop - cardH - 14)),
                32, TextAnchor.MiddleLeft, new Color(1f, 0.8f, 0.35f));
            const float tileH = 164f, tileGap = 14f;
            float gridTop = cardTop + cardH + 66f;
            float tileW = (W - 2 * pad - (Cols - 1) * tileGap) / Cols;
            for (int i = 0; i < Acts.Length; i++)
            {
                int col = i % Cols, row = i / Cols;
                float x = pad + col * (tileW + tileGap), y = gridTop + row * (tileH + tileGap);
                var tile = UIKit.Rect(panel, "Pay", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y - tileH), new Vector2(x + tileW, -y));
                UIKit.SetSprite(UIKit.Image(tile, Color.white), UIKit.RowSprite, new Color(0.3f, 0.19f, 0.1f, 0.75f)); // khung bo tròn
                var a = Acts[i];
                UIKit.Icon(UIKit.Rect(tile, "Icon", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-28, -70), new Vector2(28, -14)),
                    a == CareAction.None ? Farm.HH("Sprite_Basket") : Farm.QuestIcon(a));
                actName[i] = UIKit.Text(UIKit.Rect(tile, "Name", new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 54), new Vector2(-12, 84)),
                    22, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.8f));
                actWage[i] = UIKit.Text(UIKit.Rect(tile, "Wage", new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 14), new Vector2(-10, 48)),
                    30, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.4f));
            }

            // (bỏ hàng 3 quy định: tránh dài dòng; số cảnh cáo đã có ở thẻ trên)
            float rulesTop = gridTop + 2 * tileH + tileGap + 18f;
            Sprite[] ruleIcons = { Art.Sprite(UIKit.MapIcon), Art.Sprite(UIKit.CloseIcon), Art.Sprite(UIKit.RibbonRed) };
            float ruleW = (W - 2 * pad - 2 * gap) / 3f;
            for (int i = 0; i < 0; i++)
            {
                float x = pad + i * (ruleW + gap);
                var r = UIKit.Rect(panel, "Rule", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -rulesTop - 76), new Vector2(x + ruleW, -rulesTop));
                UIKit.SetSprite(UIKit.Image(r, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
                UIKit.Icon(UIKit.Rect(r, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -24), new Vector2(60, 24)), ruleIcons[i]);
                ruleText[i] = UIKit.Text(UIKit.Rect(r, "T", Vector2.zero, Vector2.one, new Vector2(68, 6), new Vector2(-10, -6)),
                    24, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold, true);
            }

            var back = UIKit.Rect(panel, "Back", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 34), new Vector2(220, 118));
            UIKit.Button(back, "Ui/Btn_Green", UIKit.Green, Close, out backText, 34);

            const float cs = 66f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x0, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x0.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            root.gameObject.SetActive(false);
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Refresh();
        }

        public void Close() => root.gameObject.SetActive(false);

        public void Refresh()
        {
            if (!IsOpen) return;
            var s = GameManager.I.S;
            bool hired = s.farmJob >= 0;
            title.text = Loc.T(hired ? "job.popup_title" : "job.pay_title");
            wageVal.text = Fmt.Price(s.farmWageOwed);
            wageLbl.text = Loc.T("job.popup_wage");
            int bonus = Mathf.RoundToInt((float)((FarmJob.Mult - 1) * 100));
            levelVal.text = Loc.F("job.popup_level", FarmJob.Level);
            levelLbl.text = Loc.F("job.popup_bonus", bonus);
            bool max = FarmJob.Level >= FarmJob.MaxLevel;
            barFill.anchorMax = new Vector2(max ? 1f : 1f - FarmJob.TasksToNext / (float)FarmJob.TasksPerLevel, 1);
            nextLbl.text = max ? Loc.T("job.popup_max") : Loc.F("job.popup_next_short", FarmJob.TasksToNext);
            warnVal.text = s.farmWarnings + "/" + FarmJob.MaxWarnings;
            warnVal.color = s.farmWarnings > 0 ? new Color(0.8f, 0.2f, 0.15f) : UIKit.Ink;
            warnLbl.text = Loc.T("job.popup_warn");
            for (int i = 0; i < ribbons.Length; i++)
                ribbons[i].color = i < s.farmWarnings ? Color.white : new Color(0.3f, 0.2f, 0.15f, 0.25f);

            payTitle.text = Loc.T("job.popup_pay");
            for (int i = 0; i < Acts.Length; i++)
            {
                var a = Acts[i];
                actName[i].text = a == CareAction.None ? Loc.T("job.pack_short") : a == CareAction.Collect ? Loc.T("job.tile_collect") : a == CareAction.Sell ? Loc.T("job.tile_sell") : Loc.T("job.act_" + a.ToString().ToLower());
                double w = (a == CareAction.None ? Farm.WagePack : a == CareAction.Sell ? Farm.WageSell : Farm.WageOf(a)) * FarmJob.Mult;
                actWage[i].text = "+" + Fmt.Price(w) + (a == CareAction.Sell ? Loc.T("job.per_item") : "");
            }
            backText.text = Loc.T(hired ? "job.popup_back" : "ui.close_btn");
        }
    }
}
