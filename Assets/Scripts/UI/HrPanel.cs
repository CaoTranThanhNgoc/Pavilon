using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Dấu hiệu mở bảng Nhân sự ở đúng thẻ: lịch nhà hàng · lịch Farm · lương.
    public class HrSheet : ISelectable
    {
        public static readonly HrSheet Rest = new HrSheet(0), Farm = new HrSheet(1), Pay = new HrSheet(2);
        public readonly int tab;
        HrSheet(int t) { tab = t; }
        public string Title => Loc.T("hr.title");
        public Zone Zone => Zone.Hall;
        public void GetOptions(List<UpgradeOption> list) { }
    }

    /// Quản lý nhân sự — một bảng duy nhất, 3 thẻ:
    /// • Nhà hàng / Nông trại: lịch làm mỗi ngày, mỗi người một hàng, chạm ô để xếp hoặc bỏ ca.
    /// • Lương: kỳ trả lương, chi phí mỗi ngày, đơn xin tăng lương.
    public class HrPanel : CardPanel
    {
        const float W = 1500f, Pad = 46f, Top = 104f, RowH = 82f, RowGap = 10f, HeadH = 78f;
        const float NameW = 410f, CellX = Pad + NameW + 14f, CellW = 190f, CellGap = 10f, HoursX = CellX + 3 * (CellW + CellGap) + 4f;
        const int PageRows = 6;
        static readonly Color Bad = new Color(0.75f, 0.22f, 0.16f), Good = new Color(0.2f, 0.55f, 0.2f);
        static readonly float FootY = Top + HeadH + 10f + PageRows * (RowH + RowGap) + 6f, H = FootY + 64f + 36f;

        int tab, page;
        GameState S => GameManager.I.S;
        bool Farm => tab == 1;

        readonly Text title, foot, pageText, zonesText;
        readonly RectTransform[] tabRt = new RectTransform[3];
        readonly Image[] tabImg = new Image[3];
        readonly Text[] tabText = new Text[3];
        readonly RectTransform prev, next, zones;
        readonly Button prevBtn, nextBtn;
        readonly Text prevText, nextText;

        // đầu cột
        readonly RectTransform[] head = new RectTransform[3];
        readonly Image[] headBg = new Image[3];
        readonly Text[] headTime = new Text[3], headCover = new Text[3];
        readonly Text headName, headHours, headPay;

        class Row
        {
            public RectTransform rt;
            public Image pic;
            public Text name, sub, hours, pay;
            public readonly RectTransform[] cell = new RectTransform[3];
            public readonly Image[] cellImg = new Image[3];
            public readonly Text[] cellText = new Text[3];
            public RectTransform zoneBox;
            public readonly Image[] zonePic = new Image[FarmWorkers.MaxZones];
            public string id;
        }
        readonly Row[] rows = new Row[PageRows];

        // thẻ lương
        readonly RectTransform payBox, askBox, allBtn;
        readonly Text payTitle, payDue, askTitle, askEmpty, allText;
        readonly RectTransform[] mode = new RectTransform[3];
        readonly Image[] modeImg = new Image[3];
        readonly Text[] modeText = new Text[3], modeNote = new Text[3];
        const int Costs = 6, Asks = 5;
        readonly Text[] costName = new Text[Costs], costVal = new Text[Costs];
        class Ask { public RectTransform rt; public Image pic; public Text name, sub, yes, no; public string id; }
        readonly Ask[] asks = new Ask[Asks];

        static Text In(RectTransform p, float x, float y, float w, float h, int size, TextAnchor a, Color c) =>
            UIKit.Text(UIKit.Rect(p, "T", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y - h), new Vector2(x + w, -y)), size, a, c);

        static RectTransform Box(RectTransform p, float x, float y, float w, float h) =>
            UIKit.Rect(p, "B", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y - h), new Vector2(x + w, -y));

        public HrPanel(Transform parent) : base(parent, "HrPanel")
        {
            title = Title("Title");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                tabRt[i] = R("Tab");
                tabImg[i] = (Image)UIKit.Button(tabRt[i], "Ui/Btn_Gray", UIKit.Gray, () => { tab = k; page = 0; AudioManager.Play("ui_tab", 0.6f); Rebuild(); }, out tabText[i], 30).targetGraphic;
            }

            // ----- lịch làm -----
            headName = UIKit.Text(R("HName"), UIKit.SizeBody, TextAnchor.MiddleLeft, Gold);
            headHours = UIKit.Text(R("HHours"), UIKit.SizeBody, TextAnchor.MiddleCenter, Gold);
            headPay = UIKit.Text(R("HPay"), UIKit.SizeBody, TextAnchor.MiddleCenter, Gold);
            for (int i = 0; i < 3; i++)
            {
                head[i] = R("Head");
                headBg[i] = UIKit.Round(UIKit.Image(head[i], Color.white), new Color(0, 0, 0, 0.22f), 14f);
                headTime[i] = UIKit.Text(UIKit.Rect(head[i], "T", new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(10, -2), new Vector2(-10, -6)), UIKit.SizeBody, TextAnchor.MiddleCenter, Color.white);
                headCover[i] = UIKit.Text(UIKit.Rect(head[i], "C", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(10, 6), new Vector2(-10, 0)), UIKit.SizeSmall, TextAnchor.MiddleCenter, Gold);
            }
            for (int i = 0; i < PageRows; i++)
            {
                var r = rows[i] = new Row();
                r.rt = R("Row");
                UIKit.SetSprite(UIKit.Image(r.rt, Color.white), UIKit.RowSprite, Parch);
                r.pic = UIKit.Icon(Box(r.rt, 16, 9, 64, 64), null);
                r.name = In(r.rt, 92, 10, NameW - 100, 32, UIKit.SizeBody, TextAnchor.MiddleLeft, UIKit.Ink);
                r.sub = In(r.rt, 92, 45, NameW - 100, 26, UIKit.SizeSmall, TextAnchor.MiddleLeft, Soft);
                for (int k = 0; k < 3; k++)
                {
                    int bit = k;
                    r.cell[k] = Box(r.rt, CellX - Pad + k * (CellW + CellGap), 13, CellW, RowH - 26);
                    r.cellImg[k] = (Image)UIKit.Button(r.cell[k], "Ui/Btn_Gray", UIKit.Gray, () => { Crew.Toggle(S, r.id, bit); AudioManager.Play("ui_toggle", 0.7f); Tick(); }, out r.cellText[k], 26).targetGraphic;
                }
                // Farm: cột thứ ba là các khu người này làm (chạm để phân khu)
                r.zoneBox = Box(r.rt, CellX - Pad + 2 * (CellW + CellGap), 7, CellW, RowH - 14);
                var zb = r.zoneBox.gameObject.AddComponent<Button>();
                zb.targetGraphic = UIKit.Image(r.zoneBox, new Color(0, 0, 0, 0));
                zb.onClick.AddListener(OpenZones);
                for (int k = 0; k < r.zonePic.Length; k++) r.zonePic[k] = UIKit.Icon(Box(r.zoneBox, 5 + k * 62, 6, 56, 56), null);
                r.hours = In(r.rt, HoursX - Pad, 8, 110, RowH - 16, UIKit.SizeBody, TextAnchor.MiddleCenter, UIKit.Ink);
                r.pay = In(r.rt, HoursX - Pad + 116, 8, 128, RowH - 16, UIKit.SizeHeading, TextAnchor.MiddleCenter, UIKit.Ink);
                var fire = Box(r.rt, W - 2 * Pad - 64, 17, 48, 48);
                var fb = UIKit.Button(fire, UIKit.CloseIcon, UIKit.Red, () => { Crew.Fire(S, r.id); Rebuild(); }, out var x, 30);
                ((Image)fb.targetGraphic).preserveAspect = true;
                x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            }
            foot = UIKit.Text(R("Foot"), UIKit.SizeHeading, TextAnchor.MiddleRight, Gold);
            prev = R("Prev");
            prevBtn = PageButton(prev, "<", -1, out prevText);
            next = R("Next");
            nextBtn = PageButton(next, ">", 1, out nextText);
            pageText = UIKit.Text(R("Page"), UIKit.SizeBody, TextAnchor.MiddleCenter, Gold);
            zones = R("Zones");
            UIKit.Button(zones, "Ui/Btn_Green", UIKit.Green, OpenZones, out zonesText, 30);

            // ----- lương -----
            payBox = R("Pay");
            UIKit.SetSprite(UIKit.Image(payBox, Color.white), UIKit.RowSprite, Parch);
            payTitle = In(payBox, 24, 16, 600, 40, UIKit.SizeHeading, TextAnchor.MiddleLeft, UIKit.Ink);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                mode[i] = Box(payBox, 24 + i * 208, 66, 196, 60);
                modeImg[i] = (Image)UIKit.Button(mode[i], "Ui/Btn_Gray", UIKit.Gray, () => { S.payMode = k; AudioManager.Play("ui_toggle", 0.7f); Tick(); }, out modeText[i], 28).targetGraphic;
                modeNote[i] = In(payBox, 24 + i * 208, 136, 196, 26, UIKit.SizeSmall, TextAnchor.MiddleCenter, Soft);
            }
            payDue = In(payBox, 24, 180, 612, 34, UIKit.SizeBody, TextAnchor.MiddleLeft, Bad);
            for (int i = 0; i < Costs; i++)
            {
                float y = 236 + i * 58;
                UIKit.Image(Box(payBox, 24, y - 4, 612, 2), new Color(0.54f, 0.39f, 0.25f, 0.2f));
                costName[i] = In(payBox, 24, y, 380, 50, i == Costs - 1 ? UIKit.SizeHeading : UIKit.SizeBody, TextAnchor.MiddleLeft, UIKit.Ink);
                costVal[i] = In(payBox, 400, y, 236, 50, i == Costs - 1 ? UIKit.SizeHeading : UIKit.SizeBody, TextAnchor.MiddleRight, i == Costs - 1 ? Bad : UIKit.Ink);
            }

            askBox = R("Asks");
            askTitle = In(askBox, 6, 4, 420, 54, UIKit.SizeHeading, TextAnchor.MiddleLeft, Gold);
            allBtn = Box(askBox, 500, 0, 224, 58);
            UIKit.Button(allBtn, "Ui/Btn_Yellow", UIKit.Yellow, () => { foreach (var id in Crew.Asking(S)) Crew.Approve(S, id); AudioManager.Play("ui_buy", 0.8f); Rebuild(); }, out allText, 28);
            askEmpty = In(askBox, 6, 200, 718, 60, UIKit.SizeBody, TextAnchor.MiddleCenter, Gold);
            for (int i = 0; i < Asks; i++)
            {
                var a = asks[i] = new Ask();
                a.rt = Box(askBox, 0, 76 + i * 104, 724, 92);
                UIKit.SetSprite(UIKit.Image(a.rt, Color.white), UIKit.RowSprite, Parch);
                a.pic = UIKit.Icon(Box(a.rt, 16, 12, 68, 68), null);
                a.name = In(a.rt, 98, 12, 300, 34, UIKit.SizeBody, TextAnchor.MiddleLeft, UIKit.Ink);
                a.sub = In(a.rt, 98, 50, 290, 28, UIKit.SizeSmall, TextAnchor.MiddleLeft, Soft);
                UIKit.Button(Box(a.rt, 408, 17, 142, 58), "Ui/Btn_Green", UIKit.Green, () => { Crew.Approve(S, a.id); AudioManager.Play("ui_buy", 0.8f); Rebuild(); }, out a.yes, 28);
                UIKit.Button(Box(a.rt, 564, 17, 142, 58), "Ui/Btn_Red", UIKit.Red, () => { Crew.Refuse(S, a.id); Rebuild(); }, out a.no, 28);
            }
        }

        /// Nút lật trang nhỏ; lề chữ hẹp hơn nút thường cho vừa cỡ nút.
        Button PageButton(RectTransform rt, string mark, int step, out Text label)
        {
            var b = UIKit.Button(rt, "Ui/Btn_Yellow", UIKit.Yellow, () => { page += step; Rebuild(); }, out label, 30);
            var c = b.colors;
            c.disabledColor = Color.white; // màu xám lấy từ hình nút, không làm mờ thêm
            b.colors = c;
            var lr = (RectTransform)label.transform;
            lr.offsetMin = new Vector2(8, 9);
            lr.offsetMax = new Vector2(-8, -5);
            label.text = mark;
            return b;
        }

        /// Hết trang để lật: nút xám, không bấm được.
        static void SetPageButton(Button b, Text label, bool on)
        {
            b.interactable = on;
            UIKit.SetSprite((Image)b.targetGraphic, on ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", on ? UIKit.Yellow : UIKit.Gray, UIKit.ThinButton);
            label.color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }

        public void Open(int t)
        {
            tab = t == 1 && !S.farmOwned ? 0 : t;
            page = 0;
            Open();
        }

        void OpenZones() { Close(); Hud.I.OpenSheet(FarmHandsSheet.I); }

        List<string> Team => Farm ? Crew.FarmTeam(S) : Crew.Rest(S);

        protected override void Rebuild()
        {
            title.text = Loc.T("hr.title");
            Place((RectTransform)title.transform, Pad, 26, 440, 60);
            string[] keys = { "boss.tab_rest", "boss.tab_farm", "hr.tab_pay" };
            float x = 560;
            for (int i = 0; i < 3; i++)
            {
                bool show = i != 1 || S.farmOwned;
                tabRt[i].gameObject.SetActive(show);
                if (!show) continue;
                Place(tabRt[i], x, 26, 250, 58);
                x += 262;
                tabText[i].text = Loc.T(keys[i]);
                UIKit.SetSprite(tabImg[i], tab == i ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", tab == i ? UIKit.Yellow : UIKit.Gray, UIKit.ThinButton);
            }
            bool plan = tab < 2;
            foreach (var t in new[] { headName, headHours, headPay, foot, pageText }) t.gameObject.SetActive(plan);
            for (int i = 0; i < 3; i++) head[i].gameObject.SetActive(plan);
            foreach (var r in rows) r.rt.gameObject.SetActive(false);
            prev.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            zones.gameObject.SetActive(plan && Farm);
            payBox.gameObject.SetActive(!plan);
            askBox.gameObject.SetActive(!plan);
            if (plan) BuildPlan();
            else
            {
                float h = H - Top - 36f;
                Place(payBox, Pad, Top, 660, h);
                Place(askBox, Pad + 660 + 24, Top, 724, h);
            }
            SetSize(W, H);
            Tick();
        }

        void BuildPlan()
        {
            Place((RectTransform)headName.transform, Pad + 10, Top, NameW, HeadH);
            for (int k = 0; k < 3; k++) Place(head[k], CellX + k * (CellW + CellGap), Top, CellW, HeadH);
            Place((RectTransform)headHours.transform, HoursX, Top, 110, HeadH);
            Place((RectTransform)headPay.transform, HoursX + 116, Top, 128, HeadH);

            var team = Team;
            int pages = Mathf.Max(1, (team.Count + PageRows - 1) / PageRows);
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int i = 0; i < PageRows; i++)
            {
                int n = page * PageRows + i;
                if (n >= team.Count) continue;
                var r = rows[i];
                r.id = team[n];
                Place(r.rt, Pad, Top + HeadH + 10f + i * (RowH + RowGap), W - 2 * Pad, RowH);
            }
            if (pages > 1)
            {
                Place(prev, Pad, FootY + 6, 62, 48);
                Place((RectTransform)pageText.transform, Pad + 66, FootY, 80, 60);
                Place(next, Pad + 150, FootY + 6, 62, 48);
                SetPageButton(prevBtn, prevText, page > 0);
                SetPageButton(nextBtn, nextText, page < pages - 1);
            }
            pageText.text = pages > 1 ? (page + 1) + " / " + pages : "";
            if (Farm) { Place(zones, pages > 1 ? Pad + 236 : Pad, FootY, 260, 60); zonesText.text = Loc.T("hr.zones"); }
            Place((RectTransform)foot.transform, W - Pad - 860, FootY, 850, 60);
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            if (tab == 2) TickPay(); else TickPlan();
        }

        void TickPlan()
        {
            var team = Team;
            headName.text = team.Count == 0 ? Loc.T("hr.empty") : Loc.F("hr.count", team.Count);
            headHours.text = Loc.T("hr.hours");
            headPay.text = Loc.T("hr.pay_day");
            int shifts = Crew.ShiftCount(Farm);
            for (int k = 0; k < 3; k++)
            {
                bool on = k < shifts;
                headTime[k].text = on ? Crew.From(Farm, k) + ":00 – " + Crew.To(Farm, k) + ":00" : Loc.T("hr.zones_col");
                headCover[k].text = !on ? "" : Farm ? Loc.F("hr.cover_farm", Crew.Cover(S, team, k, false))
                    : Loc.F("hr.cover", Crew.Cover(S, team, k, true), Crew.Cover(S, team, k, false));
                headBg[k].color = on && Crew.ShiftNow(S, Farm, k) ? new Color(0.85f, 0.5f, 0.1f, 0.85f) : new Color(0, 0, 0, 0.22f); // ca đang diễn ra
            }
            foreach (var r in rows)
            {
                if (!r.rt.gameObject.activeSelf) continue;
                if (!team.Contains(r.id)) { Rebuild(); return; } // người này vừa nghỉ việc
                var e = Crew.Get(S, r.id);
                r.pic.sprite = Crew.Portrait(r.id);
                r.pic.enabled = r.pic.sprite != null;
                r.name.text = Crew.Name(r.id);
                r.sub.text = Loc.F("hr.per_shift", Fmt.Price(Crew.ShiftPay(S, r.id))) + (e.refusals > 0 ? " · " + Loc.T("hr.sulking") : "");
                r.sub.color = e.refusals > 0 ? Bad : Soft;
                for (int k = 0; k < 3; k++)
                {
                    bool has = k < shifts;
                    r.cell[k].gameObject.SetActive(has);
                    if (!has) continue;
                    bool on = (e.shifts & (1 << k)) != 0;
                    r.cellText[k].text = on ? Loc.T("hr.on") : "–";
                    UIKit.SetSprite(r.cellImg[k], on ? "Ui/Btn_Green" : "Ui/Btn_Gray", on ? UIKit.Green : UIKit.Gray, UIKit.ThinButton);
                }
                r.zoneBox.gameObject.SetActive(Farm);
                if (Farm)
                {
                    var z = FarmWorkers.ZonesOf(int.Parse(r.id.Substring(5)));
                    for (int k = 0; k < r.zonePic.Length; k++)
                    {
                        r.zonePic[k].sprite = k < z.Count ? FarmZones.Picture(z[k]) : null;
                        r.zonePic[k].enabled = r.zonePic[k].sprite != null;
                    }
                }
                int h = Crew.Hours(e.shifts, Farm), over = Mathf.Max(0, h - Crew.NormalHours);
                r.hours.text = h == 0 ? Loc.T("hr.off") : over > 0 ? h + "h (+" + over + ")" : h + "h";
                r.hours.color = over > 0 ? Bad : UIKit.Ink; // có tăng ca
                r.pay.text = Fmt.Price(Crew.DayPay(S, r.id));
            }
            foot.text = Loc.F(Farm ? "hr.foot_farm" : "hr.foot", Fmt.Price(Crew.DayPay(S, team)));
        }

        void TickPay()
        {
            var s = S;
            payTitle.text = Loc.T("hr.period");
            for (int i = 0; i < 3; i++)
            {
                bool on = Crew.Mode(s) == i;
                modeText[i].text = Loc.F("hr.days", Crew.PayDays[i]);
                modeNote[i].text = i == 0 ? Loc.T("hr.base_pay") : Loc.F("hr.plus_pay", Mathf.RoundToInt((float)((Crew.PayMult[i] - 1) * 100)));
                UIKit.SetSprite(modeImg[i], on ? "Ui/Btn_Green" : "Ui/Btn_Gray", on ? UIKit.Green : UIKit.Gray, UIKit.ThinButton);
            }
            int when = Math.Max(GameClock.Day(s), Economy.NextPayDay(s));
            payDue.text = Loc.F("hr.due", Fmt.Price(s.wagesDue), when);
            string[] n = { "boss.chefs", "boss.waiters", "boss.rent", "boss.power", "boss.tab_farm", "hr.total_day" };
            double[] v = { Crew.ChefsDay(s), Crew.WaitersDay(s), Economy.Rent(s), Economy.Power(s), Economy.FarmDay(s), Economy.DayCost(s) };
            for (int i = 0; i < Costs; i++)
            {
                costName[i].text = Loc.T(n[i]);
                costVal[i].text = Fmt.Price(v[i]);
            }

            var list = Crew.Asking(s);
            askTitle.text = Loc.F("hr.asks", list.Count);
            allText.text = Loc.T("hr.approve_all");
            allBtn.gameObject.SetActive(list.Count > 1);
            askEmpty.text = list.Count == 0 ? Loc.T("hr.no_asks") : "";
            for (int i = 0; i < Asks; i++)
            {
                var a = asks[i];
                a.rt.gameObject.SetActive(i < list.Count);
                if (i >= list.Count) continue;
                a.id = list[i];
                var e = Crew.Get(s, a.id);
                a.pic.sprite = Crew.Portrait(a.id);
                a.pic.enabled = a.pic.sprite != null;
                a.name.text = Crew.Name(a.id);
                a.sub.text = Loc.F("hr.ask_val", Fmt.Price(Crew.ShiftPay(s, a.id, e.raises)), Fmt.Price(Crew.ShiftPay(s, a.id, e.raises + 1)))
                    + (e.refusals == 0 ? "" : " · " + (e.refusals >= Crew.RefusalsToQuit - 1 ? Loc.T("hr.last_chance") : Loc.F("hr.refused_n", e.refusals)));
                a.sub.color = e.refusals > 0 ? Bad : Soft;
                a.yes.text = Loc.T("hr.approve");
                a.no.text = Loc.T("hr.refuse");
            }
        }
    }

    /// Báo cáo cuối ngày (tự hiện sau 0:00): thu, chi từng khoản, lời / lỗ; ngủ tới sáng hoặc thức tiếp.
    public class DayReportPanel : CardPanel
    {
        const float W = 760f, Pad = 50f;
        const int Lines = 6;
        int day;
        readonly Text title, sleepText, stayText;
        readonly RectTransform box, sleep, stay;
        readonly Text[] name = new Text[Lines], val = new Text[Lines];
        static readonly string[] Keys = { "day.rest_in", "day.farm_in", "day.goods", "day.wages", "day.bills", "day.profit" };

        public DayReportPanel(Transform parent) : base(parent, "DayReport")
        {
            title = Title("Title");
            box = R("Box");
            UIKit.SetSprite(UIKit.Image(box, Color.white), UIKit.RowSprite, Parch);
            for (int i = 0; i < Lines; i++)
            {
                bool last = i == Lines - 1;
                float y = 16 + i * 58;
                if (i > 0) UIKit.Image(UIKit.Rect(box, "L", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -y - 1), new Vector2(-24, -y + 1)), new Color(0.54f, 0.39f, 0.25f, 0.2f));
                name[i] = UIKit.Text(UIKit.Rect(box, "N", new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(26, -y - 54), new Vector2(0, -y - 4)), last ? UIKit.SizeTitle : UIKit.SizeBody, TextAnchor.MiddleLeft, UIKit.Ink);
                val[i] = UIKit.Text(UIKit.Rect(box, "V", new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -y - 54), new Vector2(-26, -y - 4)), last ? UIKit.SizeTitle : UIKit.SizeBody, TextAnchor.MiddleRight, UIKit.Ink);
            }
            sleep = R("Sleep");
            UIKit.Button(sleep, "Ui/Btn_Yellow", UIKit.Yellow, () => { Close(); if (GameClock.CanSleep(GameManager.I.S)) Hud.I.Sleep(); }, out sleepText, 30);
            stay = R("Stay");
            UIKit.Button(stay, "Ui/Btn_Gray", UIKit.Gray, Close, out stayText, 30);
        }

        protected override void Rebuild()
        {
            var s = GameManager.I.S;
            if (s.reportDay > 0) day = s.reportDay;
            title.text = Loc.F("day.title", day);
            s.reportDay = 0; // đã xem
            Place((RectTransform)title.transform, Pad, 28, W - 2 * Pad - 50, 60);
            Place(box, Pad, 104, W - 2 * Pad, 32 + Lines * 58);
            double L(int c) => Ledger.Last(s, c);
            double wages = L(Ledger.RestWage) + L(Ledger.FarmWage), bills = L(Ledger.RestBill) + L(Ledger.FarmBill), goods = L(Ledger.RestOut) + L(Ledger.FarmOut);
            double profit = L(Ledger.RestIn) + L(Ledger.FarmIn) - wages - bills - goods;
            double[] v = { L(Ledger.RestIn), L(Ledger.FarmIn), -goods, -wages, -bills, profit };
            for (int i = 0; i < Lines; i++)
            {
                name[i].text = Loc.T(i == 3 ? (s.paidWages > 0 ? "day.wages_paid" : "day.wages") : Keys[i]);
                val[i].text = (v[i] < -0.05 ? "−" : i == Lines - 1 && v[i] > 0.05 ? "+" : "") + Fmt.Price(Math.Abs(v[i]));
            }
            var good = new Color(0.2f, 0.55f, 0.2f);
            var bad = new Color(0.75f, 0.22f, 0.16f);
            val[Lines - 1].color = profit >= 0 ? good : bad;
            float y = 104 + 32 + Lines * 58 + 20, bw = (W - 2 * Pad - 16) / 2f;
            Place(sleep, Pad, y, bw, 76);
            Place(stay, Pad + bw + 16, y, bw, 76);
            sleepText.text = Loc.T("ui.sleep");
            stayText.text = Loc.T("day.stay");
            SetSize(W, y + 76 + 40);
        }

        public override void Tick() { }
    }
}
