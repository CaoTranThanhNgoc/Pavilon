using System;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Sổ quản lý của ông chủ (bấm chân dung góc trên trái) — theo bản phác:
    /// • Đầu trang: chân dung, tên quán, 2 nhãn (cột mốc, sao); bên phải thanh vàng "doanh thu tới mốc tiếp".
    /// • 5 thẻ số: Tiền mặt · Thu / phút · Chi / phút · Lời / lỗ (nền hồng khi lỗ, xanh khi lời) · Điểm hạng (nền vàng).
    /// • 2 thẻ giấy: Khách hàng (4 dòng) · Chi phí mỗi phút (4 dòng, ghi số người × lương).
    /// • Ô lời khuyên có hình nhân viên + nút Ngân hàng.
    public class BossPanel
    {
        const int Rows = 4, Kpis = 5;
        const float PanelH = 880f;
        static readonly Color Ink = UIKit.Ink, Soft = new Color(0.54f, 0.39f, 0.25f);
        static readonly Color Good = new Color(0.2f, 0.55f, 0.2f), Bad = new Color(0.75f, 0.22f, 0.16f);
        static readonly Color Parch = new Color(1f, 0.95f, 0.84f);

        readonly RectTransform root;
        readonly Text title, chipMile, chipStar, mileLabel, mileValue, tip, bankText, hrText;
        readonly RectTransform mileFill;
        readonly Image[] kpiBg = new Image[Kpis];
        readonly Text[] kpiVal = new Text[Kpis], kpiLbl = new Text[Kpis];
        readonly Text[] secTitle = new Text[2];
        readonly Text[,] rowLbl = new Text[2, Rows], rowSub = new Text[2, Rows], rowVal = new Text[2, Rows];
        readonly Image[,] rowIco = new Image[2, Rows];
        readonly Image[] kpiIco = new Image[Kpis];
        readonly RectTransform[] kpiRt = new RectTransform[Kpis], secRt = new RectTransform[2];
        // đã mua Farm: 2 nhánh sổ — Nhà hàng / Farm
        readonly RectTransform tabsRt;
        readonly Image[] tabImg = new Image[2];
        readonly Text[] tabText = new Text[2];
        int tab;
        readonly Sprite[] restKpiIcons;
        readonly Sprite[][] restRowIcons;
        Sprite[] farmKpiIcons;
        Sprite[][] farmRowIcons;

        public bool IsOpen => root.gameObject.activeSelf;

        public BossPanel(Transform parent)
        {
            root = UIKit.Fill(parent, "BossPanel");
            UIKit.DimFill(root); // nền tối mờ phủ kín màn hình: tập trung vào bảng
            // bảng ôm vừa nội dung (cao cố định, canh giữa) thay vì kéo hết màn hình
            var panel = UIKit.Rect(root, "Panel", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(60, -PanelH / 2), new Vector2(-60, PanelH / 2));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);
            var body = UIKit.Rect(panel, "Body", Vector2.zero, Vector2.one, new Vector2(44, 34), new Vector2(-44, -30));

            // ----- đầu trang -----
            var head = UIKit.Rect(body, "Head", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -118), Vector2.zero);
            var ava = UIKit.Rect(head, "Avatar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -56), new Vector2(112, 56));
            UIKit.Image(ava, new Color(0.98f, 0.66f, 0.12f), true);
            UIKit.Image(UIKit.Rect(ava, "Core", Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6)), UIKit.Parchment, true);
            UIKit.Icon(UIKit.Rect(ava, "Face", Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -10)), Art.Anim("Waiters/Idle")?.frames[0]);
            title = UIKit.Text(UIKit.Rect(head, "Title", new Vector2(0, 0.5f), new Vector2(0.55f, 1), new Vector2(136, 0), new Vector2(0, -6)), 46, TextAnchor.LowerLeft, new Color(1f, 0.95f, 0.86f));
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.23f, 0.14f, 0.08f, 0.9f);
            chipMile = Chip(head, 136, out var mileIcon);
            mileIcon.sprite = Art.Sprite(UIKit.CrownIcon); mileIcon.enabled = mileIcon.sprite != null;
            chipStar = Chip(head, 136 + 250, out var starIcon);
            starIcon.sprite = Art.Sprite(UIKit.StarIcon); starIcon.enabled = starIcon.sprite != null;
            // tiến độ tới mốc tiếp: nhãn trái + số phải, thanh vàng bo tròn
            var mile = UIKit.Rect(head, "Milestone", new Vector2(0.6f, 0), new Vector2(1, 1), new Vector2(0, 14), new Vector2(-60, -14));
            mileLabel = UIKit.Text(UIKit.Rect(mile, "L", new Vector2(0, 0.5f), new Vector2(0.7f, 1), Vector2.zero, Vector2.zero), 24, TextAnchor.MiddleLeft, new Color(1f, 0.89f, 0.68f));
            mileValue = UIKit.Text(UIKit.Rect(mile, "V", new Vector2(0.6f, 0.5f), new Vector2(1, 1), Vector2.zero, Vector2.zero), 24, TextAnchor.MiddleRight, new Color(1f, 0.89f, 0.68f));
            var bar = UIKit.Rect(mile, "Bar", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(0, 6), new Vector2(0, -4));
            UIKit.Round(UIKit.Image(bar, Color.white), new Color(0.66f, 0.46f, 0.29f), 16f);
            var track = UIKit.Rect(bar, "Track", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            UIKit.Round(UIKit.Image(track, Color.white), new Color(0.23f, 0.14f, 0.08f), 12f);
            var inner = UIKit.Rect(track, "Inner", Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            mileFill = UIKit.Rect(inner, "Fill", Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            UIKit.Round(UIKit.Image(mileFill, Color.white), new Color(0.99f, 0.74f, 0.18f), 9f);

            // ----- 5 thẻ số -----
            Sprite[] kIcons = { Art.Sprite("Ui/MoneyIcon") ?? Art.Sprite(UIKit.CashIcon), Art.Sprite(UIKit.CoinIcon), Art.Sprite(UIKit.SpeedIcon), Art.Sprite(UIKit.StarIcon), Art.Sprite(UIKit.CrownIcon) };
            for (int i = 0; i < Kpis; i++)
            {
                const float g = 8f;
                var c = UIKit.Rect(body, "Kpi" + i, new Vector2(i / (float)Kpis, 1), new Vector2((i + 1) / (float)Kpis, 1),
                    new Vector2(i == 0 ? 0 : g, -280), new Vector2(i == Kpis - 1 ? 0 : -g, -136));
                kpiRt[i] = c;
                kpiBg[i] = UIKit.Image(c, Color.white);
                UIKit.SetSprite(kpiBg[i], UIKit.RowSprite, Parch);
                kpiIco[i] = UIKit.Icon(UIKit.Rect(c, "Icon", new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -70), new Vector2(70, -14)), kIcons[i]);
                kpiLbl[i] = UIKit.Text(UIKit.Rect(c, "Label", new Vector2(0, 1), new Vector2(1, 1), new Vector2(78, -66), new Vector2(-10, -18)), 24, TextAnchor.MiddleLeft, Soft);
                kpiVal[i] = UIKit.Text(UIKit.Rect(c, "Value", new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 10), new Vector2(-12, 70)), 52, TextAnchor.MiddleLeft, Ink);
            }

            // ----- 2 thẻ giấy chi tiết -----
            Sprite[][] rowIcons =
            {
                new[] { Art.Sprite(UIKit.StarIcon), Art.Anim("Customer01/Satisfied01")?.frames[0], Art.Sprite(UIKit.RibbonRed), Art.Sprite(UIKit.CrownIcon) },
                new[] { Art.Anim("Chef/WaitForOrder1")?.frames[0], Art.Anim("Waiters/Idle")?.frames[0], Art.Sprite(UIKit.ShopIcon), Art.Sprite(UIKit.SpeedIcon) },
            };
            restKpiIcons = kIcons;
            restRowIcons = rowIcons;

            for (int k = 0; k < 2; k++)
            {
                const float g = 8f;
                var sec = UIKit.Rect(body, "Section" + k, new Vector2(k * 0.5f, 0), new Vector2(k * 0.5f + 0.5f, 1),
                    new Vector2(k == 0 ? 0 : g, 136), new Vector2(k == 0 ? -g : 0, -296));
                secRt[k] = sec;
                UIKit.SetSprite(UIKit.Image(sec, Color.white), UIKit.RowSprite, Parch);
                secTitle[k] = UIKit.Text(UIKit.Rect(sec, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -54), new Vector2(-22, -8)), 30, TextAnchor.MiddleLeft, new Color(0.69f, 0.38f, 0.11f));
                var rows = UIKit.Rect(sec, "Rows", Vector2.zero, Vector2.one, new Vector2(18, 10), new Vector2(-18, -58));
                for (int r = 0; r < Rows; r++)
                {
                    var row = UIKit.Rect(rows, "Row" + r, new Vector2(0, 1 - (r + 1f) / Rows), new Vector2(1, 1 - (float)r / Rows), Vector2.zero, Vector2.zero);
                    if (r < Rows - 1) UIKit.Image(UIKit.Rect(row, "Line", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2)), new Color(0.54f, 0.39f, 0.25f, 0.2f));
                    rowIco[k, r] = UIKit.Icon(UIKit.Rect(row, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -22), new Vector2(44, 22)), rowIcons[k][r]);
                    rowLbl[k, r] = UIKit.Text(UIKit.Rect(row, "L", new Vector2(0, 0), new Vector2(0.45f, 1), new Vector2(56, 0), Vector2.zero), 27, TextAnchor.MiddleLeft, Ink);
                    rowSub[k, r] = UIKit.Text(UIKit.Rect(row, "S", new Vector2(0.4f, 0), new Vector2(0.75f, 1), Vector2.zero, Vector2.zero), 21, TextAnchor.MiddleLeft, Soft);
                    rowVal[k, r] = UIKit.Text(UIKit.Rect(row, "V", new Vector2(0.7f, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-4, 0)), 28, TextAnchor.MiddleRight, Ink);
                }
            }

            // ----- 2 thẻ nhánh (chỉ khi đã mua Farm): Nhà hàng | Farm -----
            tabsRt = UIKit.Rect(body, "Tabs", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -190), new Vector2(560, -132));
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                var tr = UIKit.Rect(tabsRt, "Tab" + i, new Vector2(i * 0.5f, 0), new Vector2(i * 0.5f + 0.5f, 1), new Vector2(i == 0 ? 0 : 6, 0), new Vector2(i == 0 ? -6 : 0, 0));
                tabImg[i] = (Image)UIKit.Button(tr, "Ui/Btn_Green", UIKit.Green, () => { tab = k; Refresh(); }, out tabText[i], 30).targetGraphic;
            }

            // ----- lời khuyên + nút Ngân hàng -----
            var tipBox = UIKit.Rect(body, "Tip", new Vector2(0, 0), new Vector2(0.58f, 0), Vector2.zero, new Vector2(-8, 120));
            UIKit.SetSprite(UIKit.Image(tipBox, Color.white), UIKit.RowSprite, new Color(1f, 0.97f, 0.9f));
            UIKit.Icon(UIKit.Rect(tipBox, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, -46), new Vector2(96, 46)), Art.Anim("Waiters/Idle")?.frames[0]);
            tip = UIKit.Text(UIKit.Rect(tipBox, "T", Vector2.zero, Vector2.one, new Vector2(106, 8), new Vector2(-20, -8)), 27, TextAnchor.MiddleLeft, Ink, FontStyle.Bold, true);
            var hr = UIKit.Rect(body, "Hr", new Vector2(0.58f, 0), new Vector2(0.79f, 0), new Vector2(8, 8), new Vector2(-8, 116));
            UIKit.Button(hr, "Ui/Btn_Green", UIKit.Green, () => { Close(); Hud.I.OpenSheet(tab == 1 ? HrSheet.Farm : HrSheet.Rest); }, out hrText, 32);
            var bank = UIKit.Rect(body, "Bank", new Vector2(0.79f, 0), new Vector2(1, 0), new Vector2(8, 8), new Vector2(0, 116));
            UIKit.Button(bank, "Ui/Btn_Yellow", UIKit.Yellow, () => { Close(); Hud.I.OpenSheet(Bank.I); }, out bankText, 32);

            const float cs = 70f, ci = 18f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x0, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x0.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            root.gameObject.SetActive(false);
        }

        /// Nhãn nhỏ dạng viên thuốc tối dưới tên quán (icon + chữ).
        static Text Chip(RectTransform head, float x, out Image icon)
        {
            var rt = UIKit.Rect(head, "Chip", new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(x, 10), new Vector2(x + 236, -6));
            UIKit.Round(UIKit.Image(rt, Color.white), new Color(0f, 0f, 0f, 0.25f), 20f);
            icon = UIKit.Icon(UIKit.Rect(rt, "I", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -16), new Vector2(40, 16)), null);
            return UIKit.Text(UIKit.Rect(rt, "T", Vector2.zero, Vector2.one, new Vector2(46, 2), new Vector2(-10, -2)), 22, TextAnchor.MiddleLeft, new Color(1f, 0.89f, 0.68f));
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Refresh();
        }

        public void Close() => root.gameObject.SetActive(false);

        void Row(int k, int r, string label, string sub, string value, Color? col = null)
        {
            rowLbl[k, r].text = label;
            rowSub[k, r].text = sub;
            rowVal[k, r].text = value;
            rowVal[k, r].color = col ?? Ink;
        }

        /// Gọi định kỳ khi đang mở (số liệu chạy theo thời gian thực).
        public void Refresh()
        {
            if (!IsOpen) return;
            var gm = GameManager.I;
            var s = gm.S;

            // đầu trang
            title.text = AccountManager.Clip(!AccountManager.LoggedIn ? Loc.T("acc.guest") : string.IsNullOrEmpty(s.shopName) ? Loc.T("shop.name") : s.shopName, 22);
            chipMile.text = Loc.F("boss.chip_mile", s.milestonesReached);
            chipStar.text = s.rating.ToString("0.0") + " / 5";
            double prev = gm.PrevMilestone, next = gm.NextMilestone;
            float prog = next > prev ? Mathf.Clamp01((float)((s.TotalRevenue - prev) / (next - prev))) : 1f;
            // thanh vàng: rộng tối thiểu bằng chiều cao để đầu bo tròn không bị vỡ khi còn ít
            var innerRt = (RectTransform)mileFill.parent;
            float w = innerRt.rect.width, h = innerRt.rect.height;
            float fw = prog <= 0.001f ? 0f : w > 0 ? Mathf.Max(h, prog * w) : 0f;
            mileFill.gameObject.SetActive(fw > 0f);
            mileFill.offsetMax = new Vector2(fw, 0);
            mileLabel.text = Loc.T("boss.mile_label");
            mileValue.text = Fmt.Num(s.TotalRevenue) + " / " + Fmt.Num(next);

            // có Farm: hiện 2 thẻ nhánh, dời các thẻ số xuống
            bool tabs = s.farmOwned;
            if (!tabs) tab = 0;
            if (tabs && farmKpiIcons == null)
            {
                var k = restKpiIcons;
                farmKpiIcons = new[] { k[0], k[1], k[2], k[3], FarmGoods.ProductIcon(FarmGoods.Wheat) ?? k[4] };
                farmRowIcons = new[]
                {
                    new[] { FarmZones.Picture(0), FarmWorkers.Portrait(3), FarmGoods.ProductIcon(FarmGoods.Corn), Art.Sprite(UIKit.CoinIcon) },
                    new[] { FarmWorkers.Portrait(0), Art.Sprite(UIKit.CashIcon), FarmGoods.SeedBag(0), Art.Sprite(UIKit.CrownIcon) },
                };
            }
            tabsRt.gameObject.SetActive(tabs);
            float shift = tabs ? 74f : 0f;
            for (int i = 0; i < Kpis; i++)
            {
                kpiRt[i].offsetMin = new Vector2(kpiRt[i].offsetMin.x, -280 - shift);
                kpiRt[i].offsetMax = new Vector2(kpiRt[i].offsetMax.x, -136 - shift);
                kpiIco[i].sprite = (tab == 1 ? farmKpiIcons : restKpiIcons)[i];
                kpiIco[i].enabled = kpiIco[i].sprite != null;
            }
            for (int k = 0; k < 2; k++)
            {
                secRt[k].offsetMax = new Vector2(secRt[k].offsetMax.x, -296 - shift);
                for (int r = 0; r < Rows; r++)
                {
                    rowIco[k, r].sprite = (tab == 1 ? farmRowIcons : restRowIcons)[k][r];
                    rowIco[k, r].enabled = rowIco[k, r].sprite != null;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                tabText[i].text = Loc.T(i == 0 ? "boss.tab_rest" : "boss.tab_farm");
                bool on = tab == i;
                UIKit.SetSprite(tabImg[i], on ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", on ? UIKit.Yellow : UIKit.Gray, UIKit.ThinButton);
            }
            if (tab == 1) { RefreshFarm(s); return; }

            // thẻ số (nhánh nhà hàng: chỉ thu / chi của nhà hàng)
            double rev = Ledger.Today(s, Ledger.RestIn);
            double cost = Ledger.Today(s, Ledger.RestWage) + Ledger.Today(s, Ledger.RestBill) + Ledger.Today(s, Ledger.RestOut), profit = rev - cost;
            kpiLbl[0].text = Loc.T("boss.cash");
            kpiVal[0].text = Fmt.Num(s.money);
            kpiVal[0].color = s.money < Economy.CratePrice(s) ? Bad : Ink;
            kpiLbl[1].text = Loc.T("boss.k_in");
            kpiVal[1].text = "+" + Fmt.Price(rev);
            kpiVal[1].color = Good;
            kpiLbl[2].text = Loc.T("boss.k_out");
            kpiVal[2].text = "−" + Fmt.Price(cost);
            kpiVal[2].color = Bad;
            kpiLbl[3].text = Loc.T("boss.k_profit");
            kpiVal[3].text = (profit >= 0 ? "+" : "−") + Fmt.Price(Math.Abs(profit));
            kpiVal[3].color = profit >= 0 ? Good : Bad;
            kpiBg[3].color = profit >= 0 ? new Color(0.89f, 0.97f, 0.85f) : new Color(1f, 0.88f, 0.84f);
            bool closed = Economy.Bankrupt(s);
            kpiLbl[4].text = Loc.T("boss.k_score");
            kpiVal[4].text = closed ? "—" : Fmt.Num(Ranking.Score(s));
            kpiVal[4].color = new Color(0.72f, 0.47f, 0.12f);
            kpiBg[4].color = new Color(1f, 0.95f, 0.77f);

            // khách hàng
            int served = s.servedCount, angry = s.angryCount;
            secTitle[0].text = Loc.T("boss.sec_customers");
            Row(0, 0, Loc.T("boss.rating"), "", s.rating.ToString("0.0") + " / 5", s.rating >= 4f ? Good : s.rating < 3f ? Bad : (Color?)null);
            Row(0, 1, Loc.T("boss.served_short"), "", Fmt.Num(served));
            Row(0, 2, Loc.T("boss.angry_short"), "", Fmt.Num(angry), angry > 0 && angry > (served + angry) * 0.15 ? Bad : (Color?)null);
            double q = Ranking.Quality(s);
            Row(0, 3, Loc.T("boss.quality_short"), "", "×" + q.ToString("0.00"), q >= 1.05 ? Good : q < 0.9 ? Bad : (Color?)null);

            // chi phí vận hành mỗi ngày với lịch làm + quy mô hiện tại
            secTitle[1].text = Loc.T("boss.sec_costs");
            Row(1, 0, Loc.T("boss.chefs"), s.chefs.Count + " " + Loc.T("boss.people"), Fmt.Price(Crew.ChefsDay(s)));
            Row(1, 1, Loc.T("boss.waiters"), s.waiterCount + " " + Loc.T("boss.people"), Fmt.Price(Crew.WaitersDay(s)));
            Row(1, 2, Loc.T("boss.rent"), s.tableCount + s.patioTables + " " + Loc.T("boss.tables_n"), Fmt.Price(Economy.Rent(s)));
            Row(1, 3, Loc.T("boss.power"), s.machines.Count + " + " + s.truckCount, Fmt.Price(Economy.Power(s)));

            // lời khuyên + nút
            tip.text = Loc.T(Advice(s, rev, GameClock.Hour(s) > 11f ? profit : 0, served + angry > 0 ? (double)angry / (served + angry) : 0));
            hrText.text = Loc.T("hr.short");
            bankText.text = Loc.T("bank.title");
        }

        /// Nhánh Farm: thu bán nông sản, chi lương nhân công + mua giống / vật nuôi / mở khu / nâng cấp.
        void RefreshFarm(GameState s)
        {
            double rev = Ledger.Today(s, Ledger.FarmIn), buys = Ledger.Today(s, Ledger.FarmOut);
            double cost = Ledger.Today(s, Ledger.FarmWage) + Ledger.Today(s, Ledger.FarmBill) + buys, profit = rev - cost;
            int hands = Crew.FarmTeam(s).Count;
            kpiLbl[0].text = Loc.T("boss.cash");
            kpiVal[0].text = Fmt.Num(s.money);
            kpiVal[0].color = Ink;
            kpiLbl[1].text = Loc.T("boss.f_in");
            kpiVal[1].text = "+" + Fmt.Price(rev);
            kpiVal[1].color = Good;
            kpiLbl[2].text = Loc.T("boss.f_out");
            kpiVal[2].text = "−" + Fmt.Price(cost);
            kpiVal[2].color = Bad;
            kpiLbl[3].text = Loc.T("boss.k_profit");
            kpiVal[3].text = (profit >= 0 ? "+" : "−") + Fmt.Price(Math.Abs(profit));
            kpiVal[3].color = profit >= 0 ? Good : Bad;
            kpiBg[3].color = profit >= 0 ? new Color(0.89f, 0.97f, 0.85f) : new Color(1f, 0.88f, 0.84f);
            kpiLbl[4].text = Loc.T("farm.store");
            kpiVal[4].text = Fmt.Num(FarmGoods.StoreValue);
            kpiVal[4].color = new Color(0.72f, 0.47f, 0.12f);
            kpiBg[4].color = new Color(1f, 0.95f, 0.77f);

            int open = 0;
            for (int z = 0; z < FarmZones.Count; z++) if (!FarmZones.Locked(z)) open++;
            secTitle[0].text = Loc.T("boss.sec_farm");
            Row(0, 0, Loc.T("boss.f_zones"), "", open + " / " + FarmZones.Count);
            Row(0, 1, Loc.T("boss.f_hands"), "", hands + " " + Loc.T("boss.people"));
            Row(0, 2, Loc.T("boss.f_store"), FarmGoods.StoredTotal + " " + Loc.T("boss.f_items"), Fmt.Num(FarmGoods.StoreValue));
            Row(0, 3, Loc.T("boss.f_earned"), "", Fmt.Num(s.farmEarned), Good);

            secTitle[1].text = Loc.T("boss.sec_farm_costs");
            Row(1, 0, Loc.T("boss.farmers"), hands + " " + Loc.T("boss.people"), Fmt.Price(Crew.FarmDay(s)));
            Row(1, 1, Loc.T("boss.f_land"), "", Fmt.Price(Economy.FarmLand(s)));
            Row(1, 2, Loc.T("boss.f_buys"), "", Fmt.Price(buys));
            double net = s.farmEarned - s.farmSpent;
            Row(1, 3, Loc.T("boss.f_net"), "", (net >= 0 ? "+" : "−") + Fmt.Num(Math.Abs(net)), net >= 0 ? Good : Bad);

            hrText.text = Loc.T("hr.short");
            tip.text = Loc.T(profit < 0 && rev <= 0 ? "boss.tip_farm_sell" : profit < 0 ? "boss.tip_farm_loss" : "boss.tip_farm_good");
            bankText.text = Loc.T("bank.title");
        }

        /// Lời khuyên quan trọng nhất theo tình hình hiện tại.
        static string Advice(GameState s, double rev, double profit, double angryRate)
        {
            if (Economy.Bankrupt(s)) return s.farmOwned ? "boss.tip_bankrupt_owner" : "boss.tip_bankrupt";
            if (s.money < 0) return "boss.tip_minus";
            if (Economy.Struggling(s)) return s.farmOwned ? "boss.tip_struggling_owner" : "boss.tip_struggling";
            if (s.shopClosed) return "boss.tip_closed";
            if (rev > 0 && profit < 0) return "boss.tip_loss";
            if (angryRate > 0.15) return "boss.tip_angry";
            if (s.loanBalance > 0) return "boss.tip_debt";
            if (s.rating < 3.5f) return "boss.tip_rating";
            return "boss.tip_good";
        }
    }
}
