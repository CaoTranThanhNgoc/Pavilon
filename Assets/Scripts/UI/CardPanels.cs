using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Thẻ hành động (theo bản phác): thẻ giấy bo tròn — icon trái, tên đậm + mô tả nhỏ, nút phải.
    /// Hiện một UpgradeOption (giữ nguyên logic: giá, khoá, đã đạt tối đa, chữ trên nút).
    public class OptionCard
    {
        public readonly RectTransform rt;
        readonly Image icon, btnImg, bg;
        readonly Text label, value, btnText;
        readonly Button btn;
        readonly RectTransform btnRt;
        UpgradeOption opt;
        readonly Action changed;

        public OptionCard(Transform parent, Action onChanged)
        {
            changed = onChanged;
            rt = UIKit.Rect(parent, "Card", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            bg = UIKit.Image(rt, Color.white);
            UIKit.SetSprite(bg, UIKit.RowSprite, CardPanel.Parch);
            icon = UIKit.Icon(UIKit.Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -38), new Vector2(92, 38)), null);
            label = UIKit.Text(UIKit.Rect(rt, "Label", new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(110, 2), new Vector2(-210, -10)), 30, TextAnchor.LowerLeft, UIKit.Ink);
            value = UIKit.Body(UIKit.Text(UIKit.Rect(rt, "Value", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(110, 10), new Vector2(-210, -5)), 23, TextAnchor.UpperLeft, CardPanel.Soft));
            btnRt = UIKit.Rect(rt, "Btn", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-184, -38), new Vector2(-16, 38));
            btn = UIKit.Button(btnRt, "Ui/Btn_Green", UIKit.Green, OnClick, out btnText, 28);
            btnImg = (Image)btn.targetGraphic;
        }

        /// Đổi màu nền thẻ (vd. thẻ vàng nổi bật "Mua lại Farm").
        public void Tint(Color c) => bg.color = c;

        public void Bind(UpgradeOption o)
        {
            opt = o;
            icon.sprite = o.icon;
            icon.color = o.iconColor;
            icon.enabled = o.icon != null;
            Tick();
        }

        public void Tick()
        {
            if (opt == null) return;
            label.text = opt.label?.Invoke() ?? "";
            value.text = opt.value?.Invoke() ?? "";
            bool has = opt.cost != null && opt.buy != null;
            btnRt.gameObject.SetActive(has);
            if (!has) return;
            string lockReason = opt.locked?.Invoke();
            if (opt.maxed != null && opt.maxed())
            {
                btnText.text = opt.buttonText != null ? opt.buttonText() : Loc.T("ui.max");
                UIKit.SetSprite(btnImg, "Ui/Btn_Gray", UIKit.Gray);
            }
            else if (!string.IsNullOrEmpty(lockReason))
            {
                btnText.text = lockReason;
                UIKit.SetSprite(btnImg, "Ui/Btn_Gray", UIKit.Gray);
            }
            else
            {
                double c = opt.cost();
                btnText.text = opt.buttonText != null ? opt.buttonText() : Fmt.Num(c);
                bool ok = c <= 0 || GameManager.I.S.money >= c;
                UIKit.SetSprite(btnImg, ok ? "Ui/Btn_Green" : "Ui/Btn_Gray", ok ? UIKit.Green : UIKit.Gray);
            }
        }

        void OnClick()
        {
            var o = opt;
            if (o?.cost == null || o.buy == null) return;
            if (!string.IsNullOrEmpty(o.locked?.Invoke()) || (o.maxed != null && o.maxed())) return;
            if (o.cost() > 0 && !GameManager.I.TrySpend(o.cost())) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            AudioManager.Play(o.cost() <= 0 ? "ui_toggle" : "ui_buy", 0.8f);
            o.buy();
            changed?.Invoke();
        }
    }

    /// Khung chung cho bảng dạng thẻ: khung gỗ giữa màn hình (không phủ nền tối), nút đóng, chặn bấm xuyên.
    public abstract class CardPanel
    {
        public static readonly Color Parch = new Color(1f, 0.95f, 0.84f), Soft = new Color(0.54f, 0.39f, 0.25f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.54f);

        protected readonly RectTransform root, panel;
        protected readonly List<OptionCard> cards = new List<OptionCard>();
        protected readonly List<UpgradeOption> options = new List<UpgradeOption>();

        public bool IsOpen => root.gameObject.activeSelf;

        protected CardPanel(Transform parent, string name)
        {
            root = UIKit.Fill(parent, name);
            UIKit.DimFill(root); // nền tối mờ phủ kín màn hình: tập trung vào bảng
            panel = UIKit.Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500, -300), new Vector2(500, 300));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);
            const float cs = 66f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            root.gameObject.SetActive(false);
        }

        protected void SetSize(float w, float h)
        {
            panel.offsetMin = new Vector2(-w / 2, -h / 2);
            panel.offsetMax = new Vector2(w / 2, h / 2);
        }

        /// Ô neo góc trên-trái của khung.
        protected RectTransform R(string name) => UIKit.Rect(panel, name, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);

        protected static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.gameObject.SetActive(true);
            rt.offsetMin = new Vector2(x, -y - h);
            rt.offsetMax = new Vector2(x + w, -y);
        }

        protected Text Title(string name)
        {
            var t = UIKit.Text(R(name), 44, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.86f));
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0.23f, 0.14f, 0.08f, 0.9f);
            return t;
        }

        /// Thẻ thứ i (tạo thêm khi cần).
        protected OptionCard Card(int i)
        {
            while (cards.Count <= i) cards.Add(new OptionCard(panel, Rebuild));
            return cards[i];
        }

        protected void HideCardsFrom(int i)
        {
            for (int k = i; k < cards.Count; k++) cards[k].rt.gameObject.SetActive(false);
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Rebuild();
        }

        public void Close() => root.gameObject.SetActive(false);

        /// Dựng lại theo trạng thái hiện tại (sau mỗi lần bấm).
        protected abstract void Rebuild();

        public virtual void Tick()
        {
            if (!IsOpen) return;
            foreach (var c in cards) if (c.rt.gameObject.activeSelf) c.Tick();
        }
    }

    /// Ngân hàng (theo bản phác): trái = tình trạng (xanh / vàng / đỏ) + chi phí cố định tách 4 mục; phải = các thẻ hành động.
    public class BankPanel : CardPanel
    {
        const float W = 1180f, Pad = 46f, LeftW = 400f;
        readonly Text title, stateText, stateSub, costTitle, costTotal;
        readonly RectTransform stateRt, costRt;
        readonly Image stateBg, stateBubble;
        readonly Text[] costLines = new Text[4];
        GameState S => GameManager.I.S;

        public BankPanel(Transform parent) : base(parent, "BankPanel")
        {
            title = Title("Title");
            stateRt = R("State");
            stateBg = UIKit.Image(stateRt, Color.white);
            UIKit.SetSprite(stateBg, UIKit.RowSprite, Parch);
            var bub = UIKit.Rect(stateRt, "Bubble", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, -38), new Vector2(94, 38));
            stateBubble = UIKit.Image(bub, UIKit.Green, true);
            UIKit.Icon(UIKit.Rect(bub, "I", Vector2.zero, Vector2.one, new Vector2(12, 12), new Vector2(-12, -12)), Art.Sprite(UIKit.StarIcon));
            stateText = UIKit.Text(UIKit.Rect(stateRt, "T", new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(112, 2), new Vector2(-16, -10)), 36, TextAnchor.LowerLeft, UIKit.Ink);
            stateSub = UIKit.Text(UIKit.Rect(stateRt, "S", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(112, 10), new Vector2(-16, -5)), 22, TextAnchor.UpperLeft, Soft);

            costRt = R("Cost");
            UIKit.SetSprite(UIKit.Image(costRt, Color.white), UIKit.RowSprite, Parch);
            costTitle = UIKit.Text(UIKit.Rect(costRt, "T", new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(18, -56), new Vector2(0, -12)), 26, TextAnchor.MiddleLeft, UIKit.Ink);
            costTotal = UIKit.Text(UIKit.Rect(costRt, "Total", new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -56), new Vector2(-18, -12)), 26, TextAnchor.MiddleRight, new Color(0.75f, 0.22f, 0.16f));
            Sprite[] icons = { Art.Anim("Waiters/Idle")?.frames[0], Art.Sprite(UIKit.ShopIcon), Art.Sprite(UIKit.SpeedIcon), FarmWorkers.Portrait(3) }; // lương nhân công Farm: hình người làm thuê
            for (int i = 0; i < 4; i++)
            {
                int c = i % 2, r = i / 2;
                var cell = UIKit.Rect(costRt, "Item", new Vector2(c * 0.5f, 1), new Vector2(c * 0.5f + 0.5f, 1), new Vector2(18, -114 - r * 54), new Vector2(-10, -68 - r * 54));
                UIKit.Icon(UIKit.Rect(cell, "I", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -20), new Vector2(40, 20)), icons[i]);
                costLines[i] = UIKit.Text(UIKit.Rect(cell, "T", Vector2.zero, Vector2.one, new Vector2(46, 0), Vector2.zero), 22, TextAnchor.MiddleLeft, Soft);
            }
        }

        protected override void Rebuild()
        {
            options.Clear();
            Bank.I.GetOptions(options);
            // tiêu đề trên cùng; dưới là 2 cột cao bằng nhau: trái (tình trạng + chi phí), phải (các thẻ hành động)
            const float Top = 110f, CardH = 120f, Gap = 16f;
            title.text = Loc.T("bank.title");
            Place((RectTransform)title.transform, Pad, 32, W - 2 * Pad - 60, 60);
            float rx = Pad + LeftW + 24, rw = W - Pad - rx, y = Top;
            int n = 0;
            for (int i = 2; i < options.Count; i++)
            {
                var c = Card(n++);
                c.Bind(options[i]);
                c.Tint(Parch);
                Place(c.rt, rx, y, rw, CardH);
                y += CardH + Gap;
            }
            HideCardsFrom(n);
            float bottom = Mathf.Max(y - Gap, Top + 2 * CardH + Gap + 150f);
            // cột trái: ô tình trạng cao bằng 1 thẻ, ô chi phí lấp phần còn lại → đáy 2 cột thẳng hàng
            Place(stateRt, Pad, Top, LeftW, CardH);
            Place(costRt, Pad, Top + CardH + Gap, LeftW, bottom - (Top + CardH + Gap));
            SetSize(W, bottom + 40);
            Tick();
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            base.Tick();
            var s = S;
            bool bankrupt = Economy.Bankrupt(s), minus = !bankrupt && s.money < 0, weak = minus || Economy.Struggling(s);
            stateText.text = Loc.T(bankrupt ? "bank.st_bankrupt" : minus ? "bank.st_minus" : weak ? "bank.st_weak" : "bank.st_ok");
            stateSub.text = Loc.T(bankrupt ? (s.farmOwned ? "bank.st_bankrupt_sub_owner" : "bank.st_bankrupt_sub") : weak ? "bank.st_weak_sub" : "bank.st_ok_sub");
            if (minus) stateSub.text = Loc.F("bank.st_minus_sub", Mathf.CeilToInt(Economy.DebtHoursLeft(s)));
            stateBg.color = bankrupt ? new Color(1f, 0.86f, 0.82f) : weak ? new Color(1f, 0.93f, 0.7f) : new Color(0.89f, 0.97f, 0.85f);
            stateBubble.color = bankrupt ? UIKit.Red : weak ? UIKit.Yellow : UIKit.Green;
            stateText.color = bankrupt ? new Color(0.7f, 0.2f, 0.15f) : weak ? new Color(0.6f, 0.4f, 0.05f) : new Color(0.18f, 0.48f, 0.2f);
            costTitle.text = Loc.T("bank.upkeep");
            costTotal.text = "-" + Loc.F("hr.per_day", Fmt.Price(bankrupt ? 0 : Economy.DayCost(s)));
            costLines[0].text = Loc.F("bank.c_staff", Fmt.Price(Crew.ChefsDay(s) + Crew.WaitersDay(s)));
            costLines[1].text = Loc.F("bank.c_rent", Fmt.Price(Economy.Rent(s)));
            costLines[2].text = Loc.F("bank.c_power", Fmt.Price(Economy.Power(s)));
            costLines[3].text = Loc.F("bank.c_farm", Fmt.Price(Economy.FarmDay(s)));
        }
    }

    /// Văn phòng Farm (theo bản phác): trái = nhà Farm + thanh uy tín; phải = 3 thẻ hợp đồng chọn 1 chạm,
    /// thẻ vàng "Mua lại Farm" (hoặc "Farm của bạn" + quản lý nông dân), các thẻ khác khi cần (mở lại quán, trạng thái việc),
    /// hàng nút lớn dưới cùng (bảng lương, xin việc / nghỉ, về nhà hàng).
    public class FarmOfficePanel : CardPanel
    {
        const float W = 1240f, Pad = 46f, LeftW = 330f, ContractH = 244f, BigPic = 150f, BigH = FarmTile.Body + BigPic;
        readonly Text title, repTitle, repValue, repNote, contractTitle;
        readonly RectTransform house, repRt, repFill, contractLabel;
        readonly RectTransform[] contract = new RectTransform[3];
        readonly Image[] contractBg = new Image[3];
        readonly Text[] contractName = new Text[3], contractVal = new Text[3];
        readonly GameObject[] contractTag = new GameObject[3];
        readonly Image[] contractBtnImg = new Image[3];
        readonly Text[] contractBtnText = new Text[3];
        readonly List<(RectTransform rt, Image img, Text text, Image icon)> bottom = new List<(RectTransform, Image, Text, Image)>();
        readonly List<UpgradeOption> bottomOpts = new List<UpgradeOption>();
        // chủ Farm: các thẻ lớn thành ô có hình minh hoạ lớn, xếp ngang
        readonly List<FarmTile> bigTiles = new List<FarmTile>();
        readonly List<UpgradeOption> bigOpts = new List<UpgradeOption>();
        GameState S => GameManager.I.S;

        void ClickBig(int i)
        {
            var o = i < bigOpts.Count ? bigOpts[i] : null;
            if (o?.buy == null || o.cost == null) return;
            if (!string.IsNullOrEmpty(o.locked?.Invoke()) || (o.maxed != null && o.maxed())) return;
            if (o.cost() > 0 && !GameManager.I.TrySpend(o.cost())) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            AudioManager.Play(o.cost() <= 0 ? "ui_toggle" : "ui_buy", 0.8f);
            o.buy();
            if (IsOpen) Rebuild();
        }

        public FarmOfficePanel(Transform parent) : base(parent, "FarmOfficePanel")
        {
            title = Title("Title");
            house = R("House");
            UIKit.Icon(house, Farm.HH("Farmhouse"));
            repRt = R("Rep");
            UIKit.SetSprite(UIKit.Image(repRt, Color.white), UIKit.RowSprite, Parch);
            repTitle = UIKit.Text(UIKit.Rect(repRt, "T", new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(18, -50), new Vector2(0, -10)), 26, TextAnchor.MiddleLeft, UIKit.Ink);
            repValue = UIKit.Text(UIKit.Rect(repRt, "V", new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(-18, -10)), 26, TextAnchor.MiddleRight, UIKit.Ink);
            var bar = UIKit.Rect(repRt, "Bar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -84), new Vector2(-18, -58));
            UIKit.Round(UIKit.Image(bar, Color.white), new Color(0.66f, 0.46f, 0.29f), 13f);
            var track = UIKit.Rect(bar, "Track", Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            UIKit.Round(UIKit.Image(track, Color.white), new Color(0.23f, 0.14f, 0.08f), 10f);
            var inner = UIKit.Rect(track, "In", Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            repFill = UIKit.Rect(inner, "Fill", Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            UIKit.Round(UIKit.Image(repFill, Color.white), new Color(0.99f, 0.74f, 0.18f), 8f);
            repNote = UIKit.Text(UIKit.Rect(repRt, "N", new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 10), new Vector2(-18, 46)), 21, TextAnchor.MiddleLeft, Soft);

            contractLabel = R("ContractLabel");
            contractTitle = UIKit.Text(contractLabel, 28, TextAnchor.MiddleLeft, Gold);
            for (int i = 0; i < 3; i++)
            {
                int ci = i;
                var rt = R("Contract");
                contract[i] = rt;
                contractBg[i] = UIKit.Image(rt, Color.white);
                UIKit.SetSprite(contractBg[i], UIKit.RowSprite, Parch);
                UIKit.Icon(UIKit.Rect(rt, "Crate", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-30, -74), new Vector2(30, -16)), Art.Sprite("Objects_1/box_03"));
                contractName[i] = UIKit.Text(UIKit.Rect(rt, "N", new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -120), new Vector2(-12, -84)), 26, TextAnchor.MiddleCenter, UIKit.Ink);
                contractVal[i] = UIKit.Text(UIKit.Rect(rt, "V", new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -152), new Vector2(-12, -124)), 20, TextAnchor.MiddleCenter, Soft);
                // nút Ký (hợp đồng khác) / Huỷ (hợp đồng đang dùng → về hợp đồng thường)
                var br = UIKit.Rect(rt, "Btn", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 16), new Vector2(-16, 72));
                var bb = UIKit.Button(br, "Ui/Btn_Green", UIKit.Green, () => PickContract(ci), out contractBtnText[i], 26);
                contractBtnImg[i] = (Image)bb.targetGraphic;
                contractTag[i] = null;
            }
        }

        /// Bấm nút trên thẻ hợp đồng: thẻ khác → Ký; thẻ đang dùng (trừ hợp đồng thường) → Huỷ, quay về hợp đồng thường.
        void PickContract(int i)
        {
            if (!S.atFarm) { Hud.I.Toast(Loc.T("farm.need_visit")); return; }
            if (S.contract == i)
            {
                if (i == 0) return; // hợp đồng thường là mặc định, không huỷ
                AudioManager.Play("ui_toggle", 0.8f);
                S.contract = 0;
                Hud.I.Toast(Loc.F("farm.contract_cancel", Loc.T(Economy.ContractKeys[i])));
                Rebuild();
                return;
            }
            AudioManager.Play("ui_buy", 0.8f);
            S.contract = i;
            Hud.I.Toast(Loc.F("farm.contract_set", Loc.T(Economy.ContractKeys[i])));
            Rebuild();
        }

        /// Nút lớn dưới cùng từ một UpgradeOption (icon + chữ trên nút).
        void BottomButton(int i, UpgradeOption o, string sprite, Color fallback)
        {
            while (bottom.Count <= i)
            {
                int k = bottom.Count;
                var rt = R("Action");
                var btn = UIKit.Button(rt, "Ui/Btn_Green", UIKit.Green, () => ClickBottom(k), out var t, 28);
                var lr = (RectTransform)t.transform;
                lr.offsetMin = new Vector2(76, lr.offsetMin.y);
                lr.offsetMax = new Vector2(-22, lr.offsetMax.y);
                var ic = UIKit.Icon(UIKit.Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, -22), new Vector2(62, 22)), null);
                bottom.Add((rt, (Image)btn.targetGraphic, t, ic));
            }
            var e = bottom[i];
            while (bottomOpts.Count <= i) bottomOpts.Add(null);
            bottomOpts[i] = o;
            UIKit.SetSprite(e.img, sprite, fallback, UIKit.ThinButton);
            e.icon.sprite = o.icon;
            e.icon.color = o.iconColor;
            e.icon.enabled = o.icon != null;
            e.text.text = (o.shortLabel ?? o.label)?.Invoke() ?? "";
        }

        void ClickBottom(int i)
        {
            var o = i < bottomOpts.Count ? bottomOpts[i] : null;
            if (o?.buy == null) return;
            if (!string.IsNullOrEmpty(o.locked?.Invoke())) { Hud.I.Toast(o.locked()); return; }
            AudioManager.Play("ui_toggle", 0.8f);
            o.buy();
            if (IsOpen) Rebuild();
        }

        protected override void Rebuild()
        {
            options.Clear();
            var office = Farm.I != null ? Farm.I.Office : null;
            if (office == null) { Close(); return; }
            office.GetOptions(options);

            // ----- trái -----
            title.text = Loc.T("farm.office");
            // tiêu đề chiếm cả hàng trên cùng (không đè lên chữ "Hợp đồng nhập thùng")
            Place((RectTransform)title.transform, Pad, 30, W - 2 * Pad - 60, 60);
            Place(house, Pad + 30, 150, LeftW - 60, 240);
            Place(repRt, Pad, 404, LeftW, 104);
            bool owned = S.farmOwned;
            repRt.gameObject.SetActive(!owned); // chủ Farm: không còn thương lượng giá thùng

            // ----- phải -----
            float rx = Pad + LeftW + 30, rw = W - Pad - rx, y = 104;
            // hợp đồng nhập thùng: chỉ khi chưa là chủ Farm
            contractLabel.gameObject.SetActive(!owned);
            for (int i = 0; i < 3; i++) contract[i].gameObject.SetActive(!owned);
            contractTitle.text = Loc.T("farm.contracts");
            if (!owned) { Place(contractLabel, rx, y, rw, 40); y += 48; }
            float cw = (rw - 2 * 14) / 3f;
            for (int i = 0; i < (owned ? 0 : 3); i++)
            {
                Place(contract[i], rx + i * (cw + 14), y, cw, ContractH);
                bool on = S.contract == i;
                // thẻ đang dùng khác hẳn các thẻ còn lại: nền xanh nhạt; nút Huỷ (đỏ) / Mặc định (xám); thẻ khác: nút Ký (xanh)
                contractBg[i].color = on ? new Color(0.86f, 0.96f, 0.8f) : Parch;
                contractBtnText[i].text = Loc.T(on ? (i == 0 ? "farm.c_default" : "farm.c_cancel") : "farm.c_sign");
                UIKit.SetSprite(contractBtnImg[i], on ? (i == 0 ? "Ui/Btn_Gray" : "Ui/Btn_Red") : "Ui/Btn_Green", on ? (i == 0 ? UIKit.Gray : UIKit.Red) : UIKit.Green, UIKit.ThinButton);
                contractName[i].text = Loc.T(Economy.ContractShort[i]);
                contractVal[i].text = Loc.F("farm.contract_short", Fmt.Price(Economy.ContractPrice[i] * (1.0 - 0.15 * Mathf.Clamp(S.farmRep, 0, 100) / 100.0)), Economy.ContractInterval[i].ToString("0.0"));
            }
            if (!owned) y += ContractH + 18;

            // thẻ nổi bật: mua lại Farm / Farm của bạn / mở lại quán
            int n = 0;
            var bottomList = new List<UpgradeOption>();
            bigOpts.Clear();
            foreach (var o in options)
            {
                if (o.label == null) continue;
                if (IsCard(o) && owned) bigOpts.Add(o);
                else if (IsCard(o)) { var c = Card(n++); c.Bind(o); c.Tint(IsGold(o) ? new Color(1f, 0.95f, 0.75f) : Parch); Place(c.rt, rx, y, rw, 116); y += 116 + 16; }
                else if (o.buy != null && IsBottom(o)) bottomList.Add(o);
            }
            HideCardsFrom(n);
            // chủ Farm: ô lớn xếp ngang (Khu vực Farm · Nhân công · …)
            while (bigTiles.Count < bigOpts.Count)
            {
                int k = bigTiles.Count;
                bigTiles.Add(new FarmTile(panel) { onClick = () => ClickBig(k) });
            }
            float tw = bigOpts.Count > 0 ? (rw - (bigOpts.Count - 1) * 16) / bigOpts.Count : rw;
            for (int i = 0; i < bigTiles.Count; i++)
            {
                if (i >= bigOpts.Count) { bigTiles[i].Hide(); continue; }
                bigTiles[i].Layout(rx + i * (tw + 16), y, tw, BigH, BigPic);
                bigTiles[i].pic.sprite = bigOpts[i].icon;
                bigTiles[i].pic.enabled = bigOpts[i].icon != null;
                bigTiles[i].bg.color = IsGold(bigOpts[i]) ? new Color(1f, 0.95f, 0.75f) : Parch;
            }
            if (bigOpts.Count > 0) y += BigH + 12;

            // hàng nút dưới cùng
            float by = owned ? Mathf.Max(y + 10, 404f) : Mathf.Max(y + 6, 530f); // chủ Farm: bỏ khoảng trống thừa dưới các ô
            int m = Mathf.Min(bottomList.Count, 4);
            float bw = m > 0 ? (rw - (m - 1) * 14) / m : rw;
            for (int i = 0; i < bottom.Count; i++) bottom[i].rt.gameObject.SetActive(false);
            for (int i = 0; i < m; i++)
            {
                var o = bottomList[i];
                bool back = o == options[options.Count - 1] && S.atFarm && S.farmJob < 0;
                BottomButton(i, o, i == 0 ? "Ui/Btn_Yellow" : back ? "Ui/Btn_Gray" : "Ui/Btn_Green", i == 0 ? UIKit.Yellow : back ? UIKit.Gray : UIKit.Green);
                Place(bottom[i].rt, rx + i * (bw + 14), by, bw, 84);
            }
            float h = by + 84 + 36;
            SetSize(W, h);
            Tick();
        }

        // Thẻ lớn: mua / sở hữu Farm, mở lại quán, trạng thái việc làm. Nút dưới: bảng lương, xin việc, nghỉ phép, nghỉ việc, đi / về.
        static bool IsCard(UpgradeOption o) => o.tag == "card";
        static bool IsGold(UpgradeOption o) => o.tag == "card" && o.gold;
        static bool IsBottom(UpgradeOption o) => o.tag == "button";

        public override void Tick()
        {
            if (!IsOpen) return;
            base.Tick();
            for (int i = 0; i < bigOpts.Count && i < bigTiles.Count; i++)
            {
                var o = bigOpts[i];
                var t = bigTiles[i];
                t.name.text = o.label?.Invoke() ?? "";
                t.sub.text = o.value?.Invoke() ?? "";
                bool has = o.cost != null && o.buy != null;
                if (!has) { t.Button(null, null, Color.white); continue; }
                double c = o.cost();
                bool ok = c <= 0 || S.money >= c;
                t.Button(o.buttonText != null ? o.buttonText() : Fmt.Num(c), ok ? "Ui/Btn_Green" : "Ui/Btn_Gray", ok ? UIKit.Green : UIKit.Gray);
            }
            repTitle.text = "★ " + Loc.T("farm.rep");
            repValue.text = Mathf.RoundToInt(S.farmRep) + " / 100";
            repFill.anchorMax = new Vector2(Mathf.Clamp01(S.farmRep / 100f), 1);
            repNote.text = ""; // bỏ ghi chú dài dòng
        }
    }

    /// Bảng nhân công Farm (khi đã mua Farm): Hud mở FarmHandsPanel (lưới các khu, chọn người làm).
    public class FarmHandsSheet : ISelectable
    {
        public static readonly FarmHandsSheet I = new FarmHandsSheet();
        public string Title => Loc.T("farm.hands_zones");
        public Zone Zone => Zone.Line;
        public void GetOptions(List<UpgradeOption> list) { }
    }
}