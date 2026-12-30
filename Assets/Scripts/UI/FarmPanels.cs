using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Ô dạng thẻ có hình minh hoạ lớn (dùng cho các bảng lưới của Farm): hình · tên · dòng trạng thái · nút.
    public class FarmTile
    {
        public readonly RectTransform rt;
        public readonly Image bg, pic, badge;
        public readonly Text name, sub, btnText;
        public readonly Image btnImg;
        readonly RectTransform picRt, nameRt, subRt, btnRt, badgeRt;
        public Action onClick;

        public FarmTile(Transform parent)
        {
            rt = UIKit.Rect(parent, "Tile", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            bg = UIKit.Image(rt, Color.white);
            UIKit.SetSprite(bg, UIKit.RowSprite, CardPanel.Parch);
            picRt = UIKit.Rect(rt, "Pic", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            pic = UIKit.Icon(picRt, null);
            nameRt = UIKit.Rect(rt, "Name", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            name = UIKit.Text(nameRt, UIKit.SizeBody, TextAnchor.MiddleCenter, UIKit.Ink);
            subRt = UIKit.Rect(rt, "Sub", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            sub = UIKit.Text(subRt, UIKit.SizeSmall, TextAnchor.MiddleCenter, CardPanel.Soft);
            btnRt = UIKit.Rect(rt, "Btn", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero);
            var b = UIKit.Button(btnRt, "Ui/Btn_Green", UIKit.Green, () => onClick?.Invoke(), out var t, 30);
            btnText = t;
            btnImg = (Image)b.targetGraphic;
            badgeRt = UIKit.Rect(rt, "Badge", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-54, -54), new Vector2(-8, -8));
            UIKit.Round(UIKit.Image(badgeRt, Color.white), new Color(1f, 0.98f, 0.92f), 23f);
            badge = UIKit.Icon(UIKit.Rect(badgeRt, "I", Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3)), null);
            badgeRt.gameObject.SetActive(false);
        }

        /// Phần chữ + nút + các khoảng cách trong ô: chiều cao ô = Body + chiều cao hình.
        public const float Body = 14 + 12 + 34 + 4 + 28 + 16 + BtnH + 14, BtnH = 54;

        /// Đặt vị trí / kích thước và chia các phần: hình · 12 · tên · 4 · dòng phụ · 16 · nút · 14 (ô cao hơn thì phần dư nằm trên nút).
        public void Layout(float x, float y, float w, float h, float picH)
        {
            rt.gameObject.SetActive(true);
            rt.offsetMin = new Vector2(x, -y - h);
            rt.offsetMax = new Vector2(x + w, -y);
            picRt.offsetMin = new Vector2(14, -14 - picH);
            picRt.offsetMax = new Vector2(-14, -14);
            float ny = 14 + picH + 12;
            nameRt.offsetMin = new Vector2(14, -ny - 34);
            nameRt.offsetMax = new Vector2(-14, -ny);
            subRt.offsetMin = new Vector2(14, -ny - 66);
            subRt.offsetMax = new Vector2(-14, -ny - 38);
            btnRt.offsetMin = new Vector2(14, 14);
            btnRt.offsetMax = new Vector2(-14, 14 + BtnH);
        }

        public void Button(string text, string sprite, Color fallback)
        {
            btnRt.gameObject.SetActive(text != null);
            if (text == null) return;
            btnText.text = text;
            UIKit.SetSprite(btnImg, sprite, fallback, UIKit.ThinButton);
        }

        public void Badge(Sprite s)
        {
            badgeRt.gameObject.SetActive(s != null);
            badge.sprite = s;
            badge.enabled = s != null;
        }

        public void Hide() => rt.gameObject.SetActive(false);

        /// Đồng bộ cỡ chữ cả lưới: tên (và dòng phụ) mọi ô cùng một cỡ — cỡ lớn nhất mà chữ dài nhất vẫn nằm gọn một dòng.
        public static void FitGroup(FarmTile[] tiles)
        {
            Fit(tiles, t => t.name, UIKit.SizeBody, 18);
            Fit(tiles, t => t.sub, UIKit.SizeSmall, 15);
        }

        static void Fit(FarmTile[] tiles, Func<FarmTile, Text> pick, int max, int min)
        {
            int size = max;
            foreach (var t in tiles)
            {
                var tx = pick(t);
                if (!t.rt.gameObject.activeSelf || string.IsNullOrEmpty(tx.text)) continue;
                var fit = tx.GetComponent<AutoFitText>();
                if (fit != null) fit.enabled = false;
                tx.horizontalOverflow = HorizontalWrapMode.Overflow;
                float w = ((RectTransform)tx.transform).rect.width;
                if (w <= 0) continue;
                tx.fontSize = size;
                while (size > min && tx.preferredWidth > w) tx.fontSize = --size;
            }
            foreach (var t in tiles) pick(t).fontSize = size;
        }
    }

    /// Khu vực Farm dạng lưới, chia nhóm (Trồng trọt · Chăn nuôi · Vườn & gỗ): mỗi khu một ô có hình minh hoạ lớn.
    /// Khu khoá: hình mờ + nút giá mở khoá; khu đã mở: tồn kho + nút "Vào" (mở bảng của khu).
    public class FarmZonesPanel : CardPanel
    {
        const float Pad = 46f, TileW = 214f, PicH = 60f, TileH = FarmTile.Body + PicH, Gap = 16f, W = 2 * Pad + 5 * TileW + 4 * Gap;
        readonly Text title;
        readonly Text[] headers = new Text[3];
        readonly FarmTile[] tiles = new FarmTile[FarmZones.Count];

        public FarmZonesPanel(Transform parent) : base(parent, "FarmZonesPanel")
        {
            title = Title("Title");
            for (int g = 0; g < 3; g++) headers[g] = UIKit.Text(R("Group"), UIKit.SizeHeading, TextAnchor.MiddleLeft, Gold);
            for (int z = 0; z < FarmZones.Count; z++)
            {
                int zone = z;
                tiles[z] = new FarmTile(panel) { onClick = () => Click(zone) };
            }
        }

        void Click(int z)
        {
            if (FarmZones.Locked(z))
            {
                if (!FarmZones.TryUnlock(z)) return;
                AudioManager.Play("ui_buy", 0.8f);
            }
            Close();
            Hud.I.OpenSheet(FarmZoneSheet.Of(z));
        }

        protected override void Rebuild()
        {
            title.text = Loc.T("farm.zones");
            // gọn chiều cao để cả bảng (kể cả nút đóng) nằm trong màn hình
            Place((RectTransform)title.transform, Pad, 22, W - 2 * Pad - 60, 60);
            float y = 86;
            for (int g = 0; g < FarmZones.Groups.Length; g++)
            {
                headers[g].text = Loc.T(FarmZones.GroupKeys[g]);
                Place((RectTransform)headers[g].transform, Pad + 4, y, W - 2 * Pad, 36);
                y += 42;
                var list = FarmZones.Groups[g];
                for (int i = 0; i < list.Length; i++)
                    tiles[list[i]].Layout(Pad + i * (TileW + Gap), y, TileW, TileH, PicH);
                y += TileH + 14;
            }
            SetSize(W, y + 18);
            Tick();
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            var s = GameManager.I.S;
            for (int z = 0; z < FarmZones.Count; z++)
            {
                var t = tiles[z];
                bool locked = FarmZones.Locked(z);
                t.pic.sprite = FarmZones.Picture(z);
                t.pic.enabled = t.pic.sprite != null;
                t.pic.color = locked ? new Color(0.35f, 0.3f, 0.28f, 0.75f) : Color.white; // khu khoá: hình tối
                t.bg.color = locked ? new Color(0.9f, 0.85f, 0.76f) : Parch;
                t.name.text = FarmZones.Name(z);
                t.sub.text = locked ? "" : FarmZones.StockText(z); // khoá: hình xám + nút giá là đủ hiểu
                int w = FarmWorkers.At(z);
                t.Badge(w >= 0 ? FarmWorkers.Portrait(w) : null);
                if (locked)
                {
                    double p = FarmZones.UnlockPrice[z];
                    bool ok = s.money >= p;
                    t.Button(Fmt.Num(p), ok ? "Ui/Btn_Green" : "Ui/Btn_Gray", ok ? UIKit.Green : UIKit.Gray);
                }
                else t.Button(Loc.T("farm.zone_enter"), "Ui/Btn_Yellow", UIKit.Yellow);
            }
            FarmTile.FitGroup(tiles);
        }
    }

    /// Bảng một khu: trái = thẻ người đang làm (thuê / đổi người);
    /// phải = thẻ hàng: ruộng có 3 loại cây (chọn loại trồng, gói hạt giống, tự mua, nâng cấp);
    /// chuồng = mua con vật + nâng cấp; vườn hoa / bãi củi = gói hàng, tự mua, nâng cấp.
    public class FarmZonePanel : CardPanel
    {
        const float Pad = 46f, LeftW = 270f, CardW = 326f, CardH = 480f, Gap = 18f, Top = 108f;
        int zone;
        readonly Text title, workerName, workerInfo, workerBtnText;
        readonly Image workerPic, workerBtnImg;
        readonly RectTransform workerRt;
        readonly List<GoodCard> goods = new List<GoodCard>();

        /// Thẻ một loại hàng: nút chọn (chỉ ruộng) · hình · tên · cấp + giá bán · tồn kho · hàng nút mua (tối đa 3) · nâng cấp.
        class GoodCard
        {
            public RectTransform rt, pickRt, picRt;
            public Image bg, pic, seed, pickImg, upImg;
            public Text name, level, have, pickText, upText;
            public readonly Text[] cap = new Text[3], btn = new Text[3];
            public readonly Image[] btnImg = new Image[3];
            public readonly RectTransform[] btnRt = new RectTransform[3], capRt = new RectTransform[3];
            public Action pick, up;
            public readonly Action[] buy = new Action[3];
        }

        public FarmZonePanel(Transform parent) : base(parent, "FarmZonePanel")
        {
            title = Title("Title");
            workerRt = R("Worker");
            UIKit.SetSprite(UIKit.Image(workerRt, Color.white), UIKit.RowSprite, Parch);
            workerPic = UIKit.Icon(UIKit.Rect(workerRt, "Pic", new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -258), new Vector2(-20, -22)), null);
            workerName = UIKit.Text(UIKit.Rect(workerRt, "N", new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -314), new Vector2(-14, -276)), UIKit.SizeHeading, TextAnchor.MiddleCenter, UIKit.Ink);
            workerInfo = UIKit.Text(UIKit.Rect(workerRt, "I", new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -348), new Vector2(-14, -320)), UIKit.SizeSmall, TextAnchor.MiddleCenter, Soft);
            var wb = UIKit.Rect(workerRt, "Btn", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 16), new Vector2(-16, 74));
            workerBtnImg = (Image)UIKit.Button(wb, "Ui/Btn_Green", UIKit.Green, PickWorker, out workerBtnText, 30).targetGraphic;
        }

        public void Open(int z)
        {
            zone = z;
            Open();
        }

        void PickWorker()
        {
            Close();
            Hud.I.OpenWorkerPick(zone, () => Hud.I.OpenSheet(FarmZoneSheet.Of(zone)));
        }

        static void Pin(RectTransform rt, float y0, float y1, float x0 = 10, float x1 = 10)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(x0, -y1);
            rt.offsetMax = new Vector2(-x1, -y0);
        }

        GoodCard GoodAt(int i)
        {
            while (goods.Count <= i)
            {
                var c = new GoodCard();
                int k = goods.Count;
                c.rt = R("Good");
                c.bg = UIKit.Image(c.rt, Color.white);
                UIKit.SetSprite(c.bg, UIKit.RowSprite, Parch);
                c.picRt = UIKit.Rect(c.rt, "Pic", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                c.pic = UIKit.Icon(c.picRt, null);
                c.seed = UIKit.Icon(UIKit.Rect(c.rt, "Seed", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -164), new Vector2(74, -108)), null);
                c.name = UIKit.Text(UIKit.Rect(c.rt, "Name", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), UIKit.SizeHeading, TextAnchor.MiddleCenter, UIKit.Ink);
                c.level = UIKit.Text(UIKit.Rect(c.rt, "Lv", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), UIKit.SizeSmall, TextAnchor.MiddleCenter, new Color(0.2f, 0.5f, 0.22f));
                c.have = UIKit.Text(UIKit.Rect(c.rt, "Have", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), UIKit.SizeSmall, TextAnchor.MiddleCenter, Soft);
                for (int b = 0; b < 3; b++)
                {
                    int bi = b;
                    c.capRt[b] = UIKit.Rect(c.rt, "Cap", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    c.cap[b] = UIKit.Text(c.capRt[b], UIKit.SizeSmall, TextAnchor.MiddleCenter, UIKit.Ink);
                    c.btnRt[b] = UIKit.Rect(c.rt, "Buy", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    c.btnImg[b] = (Image)UIKit.Button(c.btnRt[b], "Ui/Btn_Green", UIKit.Green, () => goods[k].buy[bi]?.Invoke(), out c.btn[b], 30).targetGraphic;
                    // nút hẹp: lề chữ hẹp hơn nút thường, cỡ chữ 3 nút như nhau
                    var lr = (RectTransform)c.btn[b].transform;
                    lr.offsetMin = new Vector2(10, lr.offsetMin.y);
                    lr.offsetMax = new Vector2(-10, lr.offsetMax.y);
                    c.btn[b].GetComponent<AutoFitText>().maxSize = 24;
                }
                var ur = UIKit.Rect(c.rt, "Up", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 16), new Vector2(-16, 74));
                c.upImg = (Image)UIKit.Button(ur, "Ui/Btn_Yellow", UIKit.Yellow, () => goods[k].up?.Invoke(), out c.upText, 30).targetGraphic;
                c.pickRt = UIKit.Rect(c.rt, "Pick", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                Pin(c.pickRt, 16, 70, 16, 16);
                c.pickImg = (Image)UIKit.Button(c.pickRt, "Ui/Btn_Green", UIKit.Green, () => goods[k].pick?.Invoke(), out c.pickText, 30).targetGraphic;
                goods.Add(c);
            }
            return goods[i];
        }

        /// Xếp m nút mua trên một hàng (chú thích nhỏ phía trên mỗi nút).
        static void Row(GoodCard c, int m)
        {
            const float L = 16f, G = 12f;
            float w = (CardW - 2 * L - (m - 1) * G) / m;
            for (int b = 0; b < 3; b++)
            {
                bool on = b < m;
                c.btnRt[b].gameObject.SetActive(on);
                c.capRt[b].gameObject.SetActive(on);
                if (!on) continue;
                float x = L + b * (w + G);
                foreach (var rt in new[] { c.capRt[b], c.btnRt[b] }) { rt.anchorMin = rt.anchorMax = new Vector2(0, 1); }
                c.capRt[b].offsetMin = new Vector2(x, -314); c.capRt[b].offsetMax = new Vector2(x + w, -286);
                c.btnRt[b].offsetMin = new Vector2(x, -374); c.btnRt[b].offsetMax = new Vector2(x + w, -320);
            }
        }

        static bool Pay(double cost)
        {
            if (cost <= 0) return true;
            if (!GameManager.I.TrySpendFarm(cost)) { Hud.I.Toast(Loc.T("ui.not_enough")); return false; }
            AudioManager.Play("ui_buy", 0.8f);
            return true;
        }

        protected override void Rebuild()
        {
            var kind = FarmZones.KindOf(zone);
            int n = kind == FarmZones.Kind.Crops ? FarmGoods.CropCount : 1;
            float rx = Pad + LeftW + Gap;
            float W = rx + n * CardW + (n - 1) * Gap + Pad;
            title.text = FarmZones.Name(zone);
            Place((RectTransform)title.transform, Pad, 26, W - 2 * Pad - 60, 60);
            Place(workerRt, Pad, Top, LeftW, CardH);
            for (int i = 0; i < n; i++)
            {
                var c = GoodAt(i);
                Place(c.rt, rx + i * (CardW + Gap), Top, CardW, CardH);
                bool crop = kind == FarmZones.Kind.Crops;
                // ruộng: hàng nút "Chọn" trên cùng; khu khác: hình to hơn
                c.pickRt.gameObject.SetActive(crop);
                Pin(c.picRt, crop ? 84 : 20, 164, 60, 60);
                Pin((RectTransform)c.name.transform, 174, 210);
                Pin((RectTransform)c.level.transform, 214, 240);
                Pin((RectTransform)c.have.transform, 244, 270);
                BindGood(c, kind, i);
            }
            for (int i = n; i < goods.Count; i++) goods[i].rt.gameObject.SetActive(false);
            SetSize(W, Top + CardH + 40);
            Tick();
        }

        void BindGood(GoodCard c, FarmZones.Kind kind, int i)
        {
            int z = zone;
            c.pick = null;
            c.buy[0] = c.buy[1] = c.buy[2] = null;
            int g = kind == FarmZones.Kind.Crops ? i : FarmZones.GoodOf(z);
            c.up = () =>
            {
                if (FarmGoods.Maxed(g) || !Pay(FarmGoods.UpgradeCost(g))) return;
                FarmGoods.Upgrade(g);
                Rebuild();
            };
            Action toggleAuto = () => { FarmGoods.SetAuto(g, !FarmGoods.Auto(g)); AudioManager.Play("ui_toggle", 0.8f); Rebuild(); };
            switch (kind)
            {
                case FarmZones.Kind.Crops:
                    c.pick = () => { FarmGoods.SetCrop(z, i); AudioManager.Play("ui_toggle", 0.8f); Rebuild(); };
                    for (int b = 0; b < 2; b++)
                    {
                        int amount = b == 0 ? 10 : 30;
                        c.buy[b] = () => { if (Pay(FarmGoods.PackPrice(i, amount))) { FarmGoods.AddSeeds(i, amount); Rebuild(); } };
                    }
                    c.buy[2] = toggleAuto;
                    break;
                case FarmZones.Kind.Animals:
                    int a = FarmZones.AnimalOf(z), max = FarmZones.MaxAnimals[a];
                    c.buy[0] = () => { if (FarmZones.Animals(z) < max && Pay(FarmZones.AnimalPrice[a])) { FarmZones.Add(z, 1); Rebuild(); } };
                    c.buy[1] = () =>
                    {
                        int need = max - FarmZones.Animals(z);
                        if (need > 0 && Pay(FarmZones.AnimalPrice[a] * need)) { FarmZones.Add(z, need); Rebuild(); }
                    };
                    break;
                default:
                    var packs = FarmZones.Packs(z);
                    for (int b = 0; b < 2 && b < packs.Length; b++)
                    {
                        var p = packs[b];
                        c.buy[b] = () => { if (Pay(p.price)) { FarmZones.Add(z, p.amount); Rebuild(); } };
                    }
                    c.buy[2] = toggleAuto;
                    break;
            }
        }

        static void SetBtn(Image img, Text t, string text, bool ok, string okSprite = "Ui/Btn_Green")
        {
            t.text = text;
            UIKit.SetSprite(img, ok ? okSprite : "Ui/Btn_Gray", ok ? (okSprite == "Ui/Btn_Yellow" ? UIKit.Yellow : UIKit.Green) : UIKit.Gray, UIKit.ThinButton);
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            var s = GameManager.I.S;
            var kind = FarmZones.KindOf(zone);

            int w = FarmWorkers.At(zone);
            workerPic.sprite = FarmWorkers.Portrait(w >= 0 ? w : 0);
            workerPic.enabled = workerPic.sprite != null;
            workerPic.color = w >= 0 ? Color.white : new Color(0.2f, 0.16f, 0.12f, 0.3f); // chưa có người: bóng mờ
            workerName.text = w >= 0 ? FarmWorkers.Name(w) : "";
            workerInfo.text = w >= 0 ? Crew.Summary(s, Crew.FarmId(w)) : "";
            SetBtn(workerBtnImg, workerBtnText, Loc.T(w >= 0 ? "farm.w_change" : "farm.w_hire"), true);

            int n = kind == FarmZones.Kind.Crops ? FarmGoods.CropCount : 1;
            for (int i = 0; i < n && i < goods.Count; i++)
            {
                var c = goods[i];
                bool crop = kind == FarmZones.Kind.Crops;
                int g = crop ? i : FarmZones.GoodOf(zone);
                bool chosen = crop && FarmGoods.CropOf(zone) == i;
                c.bg.color = chosen ? new Color(0.88f, 0.97f, 0.82f) : Parch;
                c.pic.sprite = crop ? FarmGoods.CropPicture(i) : FarmZones.Picture(zone);
                c.pic.enabled = c.pic.sprite != null;
                c.seed.sprite = crop ? FarmGoods.SeedBag(i) : null;
                c.seed.enabled = c.seed.sprite != null;
                c.name.text = FarmGoods.Name(g);
                c.level.text = Loc.F("farm.g_level", FarmGoods.Level(g), Fmt.Price(FarmGoods.Value(g)));
                if (crop) SetBtn(c.pickImg, c.pickText, Loc.T(chosen ? "farm.g_planting" : "farm.g_pick"), !chosen);

                switch (kind)
                {
                    case FarmZones.Kind.Crops:
                        c.have.text = Loc.F("farm.g_seeds", FarmGoods.Seeds(i));
                        Row(c, 3);
                        for (int b = 0; b < 2; b++)
                        {
                            int amount = b == 0 ? 10 : 30;
                            double p = FarmGoods.PackPrice(i, amount);
                            c.cap[b].text = Loc.F("farm.pack_seeds", amount);
                            SetBtn(c.btnImg[b], c.btn[b], Fmt.Num(p), s.money >= p);
                        }
                        break;
                    case FarmZones.Kind.Animals:
                    {
                        int a = FarmZones.AnimalOf(zone), max = FarmZones.MaxAnimals[a], have = FarmZones.Animals(zone);
                        c.have.text = Loc.F("farm.zone_animals", have, max);
                        if (have >= max)
                        {
                            // chuồng đầy: một nút xám duy nhất, không lặp chữ
                            Row(c, 1);
                            c.cap[0].text = "";
                            SetBtn(c.btnImg[0], c.btn[0], Loc.T("farm.full"), false);
                        }
                        else
                        {
                            Row(c, 2);
                            double one = FarmZones.AnimalPrice[a], fill = one * (max - have);
                            c.cap[0].text = Loc.T("farm.pack_one");
                            c.cap[1].text = Loc.F("farm.pack_fill_val", max - have);
                            SetBtn(c.btnImg[0], c.btn[0], Fmt.Num(one), s.money >= one);
                            SetBtn(c.btnImg[1], c.btn[1], Fmt.Num(fill), s.money >= fill);
                        }
                        break;
                    }
                    default:
                    {
                        c.have.text = FarmZones.StockText(zone);
                        var packs = FarmZones.Packs(zone);
                        string key = kind == FarmZones.Kind.Flowers ? "farm.pack_flowers" : "farm.pack_logs";
                        Row(c, 3);
                        for (int b = 0; b < 2; b++)
                        {
                            c.cap[b].text = Loc.F(key, packs[b].amount);
                            SetBtn(c.btnImg[b], c.btn[b], Fmt.Num(packs[b].price), s.money >= packs[b].price);
                        }
                        break;
                    }
                }
                if (kind != FarmZones.Kind.Animals)
                {
                    // gói thứ ba: tự mua gói nhỏ khi hết (bật / tắt)
                    bool on = FarmGoods.Auto(g);
                    c.cap[2].text = Loc.T("farm.auto");
                    SetBtn(c.btnImg[2], c.btn[2], Loc.T(on ? "farm.on" : "farm.off"), on);
                }
                bool maxed = FarmGoods.Maxed(g);
                double uc = FarmGoods.UpgradeCost(g);
                SetBtn(c.upImg, c.upText, maxed ? Loc.T("ui.max") : Loc.F("farm.g_up", Fmt.Num(uc)), !maxed && s.money >= uc, "Ui/Btn_Yellow");
            }
        }
    }

    /// Kho nông sản Farm: thu hoạch xong nằm ở đây, chủ Farm tự chọn bán từng loại hoặc bán hết.
    public class FarmStorePanel : CardPanel
    {
        const float Pad = 46f, TileW = 230f, PicH = 100f, TileH = FarmTile.Body + PicH, Gap = 18f, W = 2 * Pad + 4 * TileW + 3 * Gap;
        readonly Text title, sellAllText;
        readonly Image sellAllImg;
        readonly RectTransform sellAllRt;
        readonly FarmTile[] tiles = new FarmTile[FarmGoods.Count];

        public FarmStorePanel(Transform parent) : base(parent, "FarmStorePanel")
        {
            title = Title("Title");
            sellAllRt = R("SellAll");
            sellAllImg = (Image)UIKit.Button(sellAllRt, "Ui/Btn_Yellow", UIKit.Yellow, () => Sell(-1), out sellAllText, 30).targetGraphic;
            for (int g = 0; g < FarmGoods.Count; g++)
            {
                int k = g;
                tiles[g] = new FarmTile(panel) { onClick = () => Sell(k) };
            }
        }

        void Sell(int g)
        {
            double got = FarmGoods.Sell(g, Layout.FarmToWorld(Layout.PackingTable) + Vector2.up * 3f);
            if (got > 0) Hud.I.Toast(Loc.F("farm.sold", Fmt.Price(got)));
            Tick();
        }

        protected override void Rebuild()
        {
            title.text = Loc.T("farm.store");
            Place((RectTransform)title.transform, Pad, 26, W - 2 * Pad - 380, 60);
            Place(sellAllRt, W - Pad - 300 - 50, 24, 300, 64);
            float y = 110;
            for (int g = 0; g < tiles.Length; g++)
            {
                int c = g % 4, r = g / 4;
                tiles[g].Layout(Pad + c * (TileW + Gap), y + r * (TileH + Gap), TileW, TileH, PicH);
            }
            SetSize(W, y + 2 * TileH + Gap + 40);
            Tick();
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            double all = FarmGoods.StoreValue;
            sellAllText.text = Loc.F("farm.sell_all", Fmt.Num(all));
            UIKit.SetSprite(sellAllImg, all > 0 ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", all > 0 ? UIKit.Yellow : UIKit.Gray, UIKit.ThinButton);
            for (int g = 0; g < tiles.Length; g++)
            {
                var t = tiles[g];
                int n = FarmGoods.Stored(g);
                t.pic.sprite = FarmGoods.ProductIcon(g);
                t.pic.enabled = t.pic.sprite != null;
                t.pic.color = n > 0 ? Color.white : new Color(1, 1, 1, 0.4f);
                t.name.text = FarmGoods.ProductName(g) + "  ×" + n;
                t.sub.text = Loc.F("farm.unit_price", Fmt.Price(FarmGoods.Value(g)));
                double v = n * FarmGoods.Value(g);
                t.Button(n > 0 ? Fmt.Num(v) : "0", n > 0 ? "Ui/Btn_Green" : "Ui/Btn_Gray", n > 0 ? UIKit.Green : UIKit.Gray);
            }
            FarmTile.FitGroup(tiles);
        }
    }

    /// Nhân công Farm dạng lưới: mỗi khu một ô (hình người đang làm hoặc hình khu), thuê / đổi người / cho nghỉ.
    public class FarmHandsPanel : CardPanel
    {
        const float Pad = 46f, TileW = 200f, PicH = 110f, TileH = FarmTile.Body + PicH, Gap = 18f, W = 2 * Pad + 6 * TileW + 5 * Gap;
        readonly Text title, total;
        readonly FarmTile[] tiles = new FarmTile[FarmZones.Count];
        readonly RectTransform[] fire = new RectTransform[FarmZones.Count];
        static readonly int[] Order = { 0, 1, 7, 8, 5, 11, 2, 3, 4, 9, 10, 6 };

        public FarmHandsPanel(Transform parent) : base(parent, "FarmHandsPanel")
        {
            title = Title("Title");
            total = UIKit.Text(R("Total"), UIKit.SizeBody, TextAnchor.MiddleRight, Gold);
            for (int i = 0; i < FarmZones.Count; i++)
            {
                int z = Order[i];
                tiles[i] = new FarmTile(panel) { onClick = () => Click(z) };
                // nút cho nghỉ (góc trên trái ô)
                fire[i] = UIKit.Rect(tiles[i].rt, "Fire", new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -56), new Vector2(56, -8));
                var fb = UIKit.Button(fire[i], UIKit.CloseIcon, UIKit.Red, () => { FarmEstate.Fire(z); Rebuild(); }, out var x, 30);
                ((Image)fb.targetGraphic).preserveAspect = true;
                x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            }
        }

        void Click(int z)
        {
            if (FarmZones.Locked(z)) { Hud.I.Toast(Loc.T("farm.zone_need")); return; }
            Close();
            Hud.I.OpenWorkerPick(z, () => Hud.I.OpenSheet(FarmHandsSheet.I));
        }

        protected override void Rebuild()
        {
            title.text = Loc.T("farm.hands_zones");
            Place((RectTransform)title.transform, Pad, 26, 700, 60);
            Place((RectTransform)total.transform, W - Pad - 420 - 70, 26, 420, 60);
            float y = 108;
            for (int i = 0; i < tiles.Length; i++)
            {
                int c = i % 6, r = i / 6;
                tiles[i].Layout(Pad + c * (TileW + Gap), y + r * (TileH + Gap), TileW, TileH, PicH);
            }
            SetSize(W, y + 2 * TileH + Gap + 44);
            Tick();
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            var s = GameManager.I.S;
            total.text = Loc.F("hr.team_day", Crew.FarmTeam(s).Count, Fmt.Price(Crew.FarmDay(s)));
            for (int i = 0; i < tiles.Length; i++)
            {
                int z = Order[i];
                var t = tiles[i];
                int w = FarmWorkers.At(z);
                bool locked = FarmZones.Locked(z);
                t.pic.sprite = w >= 0 ? FarmWorkers.Portrait(w) : FarmZones.Picture(z);
                t.pic.enabled = t.pic.sprite != null;
                t.pic.color = locked ? new Color(0.35f, 0.3f, 0.28f, 0.6f) : w >= 0 ? Color.white : new Color(1, 1, 1, 0.55f);
                t.bg.color = locked ? new Color(0.9f, 0.85f, 0.76f) : w >= 0 ? new Color(0.88f, 0.97f, 0.82f) : Parch;
                t.name.text = FarmZones.Name(z);
                t.sub.text = locked ? "" : w >= 0 ? FarmWorkers.Name(w) : Loc.T("farm.no_worker");
                t.Badge(w >= 0 ? FarmZones.Picture(z) : null);
                fire[i].gameObject.SetActive(w >= 0);
                if (locked) t.Button(null, null, Color.white);
                else t.Button(Loc.T(w >= 0 ? "farm.w_change" : "farm.w_hire"), w >= 0 ? "Ui/Btn_Yellow" : "Ui/Btn_Green", w >= 0 ? UIKit.Yellow : UIKit.Green);
            }
            FarmTile.FitGroup(tiles);
        }
    }

    /// Chọn người làm cho một khu: 10 người, mỗi người nhanh / chậm (sao), lương / phút và phí tuyển khác nhau.
    public class WorkerPickPanel : CardPanel
    {
        const float Pad = 46f, TileW = 226f, PicH = 130f, TileH = FarmTile.Body + PicH + 42f, Gap = 18f; // + hàng sao
        const float W = 2 * Pad + 5 * TileW + 4 * Gap;
        int zone;
        Action back;
        readonly Text title;
        readonly FarmTile[] tiles;
        readonly Image[][] stars;

        public WorkerPickPanel(Transform parent) : base(parent, "WorkerPickPanel")
        {
            title = Title("Title");
            int n = FarmWorkers.Count;
            tiles = new FarmTile[n];
            stars = new Image[n][];
            for (int i = 0; i < n; i++)
            {
                int w = i;
                tiles[i] = new FarmTile(panel) { onClick = () => Hire(w) };
                stars[i] = new Image[3];
                for (int k = 0; k < 3; k++)
                    stars[i][k] = UIKit.Icon(UIKit.Rect(tiles[i].rt, "Star", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-36 + k * 36 - 15, 84), new Vector2(-36 + k * 36 + 15, 114)), Art.Sprite(UIKit.StarIcon));
            }
        }

        public void Open(int z, Action onBack)
        {
            zone = z;
            back = onBack;
            Open();
        }

        void Hire(int w)
        {
            if (FarmWorkers.At(zone) == w) return;
            int have = FarmWorkers.ZonesOf(w).Count;
            if (have >= FarmWorkers.MaxZones) { Hud.I.Toast(Loc.F("farm.w_full", FarmWorkers.MaxZones)); return; }
            // người đang làm khu khác: giao thêm khu, không mất phí tuyển (lương +30%)
            if (have == 0 && !GameManager.I.TrySpendFarm(FarmWorkers.HireCost[w])) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            AudioManager.Play("ui_buy", 0.8f);
            FarmEstate.Hire(zone, w);
            Close();
            back?.Invoke();
        }

        protected override void Rebuild()
        {
            title.text = Loc.F("farm.pick_title", FarmZones.Name(zone));
            Place((RectTransform)title.transform, Pad, 26, W - 2 * Pad - 60, 60);
            float y = 108;
            for (int i = 0; i < tiles.Length; i++)
            {
                int c = i % 5, r = i / 5;
                tiles[i].Layout(Pad + c * (TileW + Gap), y + r * (TileH + Gap), TileW, TileH, PicH);
            }
            int rows = (tiles.Length + 4) / 5;
            SetSize(W, y + rows * TileH + (rows - 1) * Gap + 44);
            Tick();
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            var s = GameManager.I.S;
            int cur = FarmWorkers.At(zone);
            for (int i = 0; i < tiles.Length; i++)
            {
                var t = tiles[i];
                t.pic.sprite = FarmWorkers.Portrait(i);
                t.pic.enabled = t.pic.sprite != null;
                t.name.text = FarmWorkers.Name(i);
                int have = FarmWorkers.ZonesOf(i).Count;
                bool busy = have > 0 && cur != i;
                t.sub.text = busy ? Loc.F("farm.w_zones", have, FarmWorkers.MaxZones) : Loc.F("hr.per_shift", Fmt.Price(Economy.FarmPay(s, i)));
                t.sub.color = busy ? new Color(0.8f, 0.45f, 0.1f) : Soft;
                int st = FarmWorkers.Stars(i);
                for (int k = 0; k < 3; k++) stars[i][k].color = k < st ? Color.white : new Color(0.3f, 0.25f, 0.2f, 0.3f);
                t.bg.color = cur == i ? new Color(0.88f, 0.97f, 0.82f) : Parch;
                if (cur == i) t.Button(Loc.T("farm.w_current"), "Ui/Btn_Gray", UIKit.Gray);
                else if (busy)
                {
                    bool room = have < FarmWorkers.MaxZones;
                    t.Button(Loc.T(room ? "farm.w_add" : "farm.w_max"), room ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", room ? UIKit.Yellow : UIKit.Gray);
                }
                else
                {
                    double c = FarmWorkers.HireCost[i];
                    bool ok = s.money >= c;
                    t.Button(Fmt.Num(c), ok ? "Ui/Btn_Green" : "Ui/Btn_Gray", ok ? UIKit.Green : UIKit.Gray);
                }
            }
            FarmTile.FitGroup(tiles);
        }
    }
}
