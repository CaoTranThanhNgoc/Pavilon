using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng công thức của máy (giống thẻ trong game tham khảo):
    /// "#6 Bột" — [Lúa mì ×4] (+ [ô thứ 2]) → [Bột ×2] — ◀ Chọn ▶ — nâng Tốc độ / Sản lượng.
    public class RecipePanel
    {
        const float W = 880f, H = 650f;

        readonly RectTransform panel;
        readonly Text title, subtitle, chooseText, speedText, yieldText;
        readonly Image inAIcon, inBIcon, outIcon, chooseImg, speedImg, yieldImg;
        readonly Text inACount, inBCount, outCount, plus, inAName, inBName, outName, speedCost, yieldCost;
        readonly RectTransform inASlot, inBSlot, outSlot, plusRt, machineGroup, leftChevron;
        readonly Image machineImg;
        readonly Text timeText;
        MachineSlot machine;
        List<Recipe> recipes;
        int index;

        GameState S => GameManager.I.S;
        public bool IsOpen => machine != null;

        public RecipePanel(Transform parent)
        {
            panel = UIKit.Rect(parent, "RecipePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -H / 2 - 40), new Vector2(W / 2, H / 2 - 40));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);

            title = UIKit.Text(UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -96), new Vector2(-60, -22)),
                46, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);
            subtitle = UIKit.Text(UIKit.Rect(panel, "Sub", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -132), new Vector2(-60, -96)),
                26, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.55f));

            // Hàng công thức: ô vào A (+ ô vào B) → ô ra
            float y = 78f;
            inASlot = Slot("InA", -290, y, out inAIcon, out inACount, out inAName);
            plus = UIKit.Text(UIKit.Rect(panel, "Plus", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-205, y - 30), new Vector2(-155, y + 30)),
                48, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold);
            plus.text = "+";
            plusRt = plus.rectTransform;
            inBSlot = Slot("InB", -110, y, out inBIcon, out inBCount, out inBName);
            // Ở giữa: hình cỗ máy làm bước này + thời gian, mũi tên nhỏ dẫn vào/ra
            machineGroup = UIKit.Rect(panel, "Machine", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-80, y - 75), new Vector2(80, y + 75));
            machineImg = UIKit.Icon(UIKit.Rect(machineGroup, "Body", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-50, -104), new Vector2(50, -4)), null);
            timeText = UIKit.Text(UIKit.Rect(machineGroup, "Time", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -42), new Vector2(0, -6)), // cùng hàng với tên nguyên liệu
                UIKit.SizeBody, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold);
            leftChevron = UIKit.Rect(machineGroup, "In", new Vector2(0, 1), new Vector2(0, 1), new Vector2(-66, -74), new Vector2(-22, -40));
            UIKit.Icon(leftChevron, Art.Sprite(Roundabout.ArrowKey));
            UIKit.Icon(UIKit.Rect(machineGroup, "Out", new Vector2(1, 1), new Vector2(1, 1), new Vector2(22, -74), new Vector2(66, -40)), Art.Sprite(Roundabout.ArrowKey));
            outSlot = Slot("Out", 250, y, out outIcon, out outCount, out outName);

            // ◀ Chọn ▶
            float by = -120f;
            var prev = UIKit.Rect(panel, "Prev", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, by - 45), new Vector2(-230, by + 45));
            ArrowButton(prev, "Ui/LeftArrow", () => Step(-1));
            var choose = UIKit.Rect(panel, "Choose", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200, by - 45), new Vector2(200, by + 45));
            var cb = UIKit.Button(choose, "Ui/Btn_Green", UIKit.Green, Choose, out chooseText, 34);
            chooseImg = (Image)cb.targetGraphic;
            var next = UIKit.Rect(panel, "Next", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(230, by - 45), new Vector2(330, by + 45));
            ArrowButton(next, "Ui/RightArrow", () => Step(1));

            // Nâng cấp máy
            float uy = -238f;
            speedImg = UpgradeButton("Speed", -400, -12, uy, BuySpeed, out speedText, out speedCost);
            yieldImg = UpgradeButton("Yield", 12, 400, uy, BuyYield, out yieldText, out yieldCost);

            // Nút X đè góc trên phải
            const float cs = 62f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";

            panel.gameObject.SetActive(false);
            UIKit.Backdrop(panel, Close); // nền tối phía sau bảng, chạm ra ngoài là đóng
        }

        static void ArrowButton(RectTransform rt, string sprite, System.Action onClick)
        {
            var b = UIKit.Button(rt, sprite, UIKit.Yellow, onClick, out var label, 40);
            var img = (Image)b.targetGraphic;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            label.text = Art.Sprite(sprite) != null ? "" : (sprite.Contains("Left") ? "<" : ">");
        }

        /// Nút nâng cấp: tên + chỉ số bên trái, giá (icon xu) tách riêng bên phải — chữ không dồn cục.
        Image UpgradeButton(string name, float x0, float x1, float cy, System.Action onClick, out Text label, out Text cost)
        {
            var rt = UIKit.Rect(panel, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x0, cy - 42), new Vector2(x1, cy + 42));
            var img = (Image)UIKit.Button(rt, "Ui/Btn_Green", UIKit.Green, onClick, out label, 30).targetGraphic;
            var lr = (RectTransform)label.transform;
            lr.offsetMin = new Vector2(26, lr.offsetMin.y);
            lr.offsetMax = new Vector2(-138, lr.offsetMax.y);
            label.alignment = TextAnchor.MiddleLeft;
            // ô giá: nền tối mờ bo tròn + xu + số
            var pill = UIKit.Rect(rt, "Cost", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-122, -24), new Vector2(-20, 26));
            UIKit.Round(UIKit.Image(pill, Color.white), new Color(0f, 0f, 0f, 0.22f), 20f).raycastTarget = false;
            UIKit.Icon(UIKit.Rect(pill, "Coin", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, -16), new Vector2(38, 16)), Art.Sprite(UIKit.CoinIcon));
            cost = UIKit.Text(UIKit.Rect(pill, "T", Vector2.zero, Vector2.one, new Vector2(40, 0), new Vector2(-6, 0)), UIKit.SizeBody, TextAnchor.MiddleCenter, Color.white);
            cost.font = Gfx.DisplayFont;
            cost.fontStyle = FontStyle.Normal;
            return img;
        }

        /// Ô nguyên liệu: hình to + số lượng "×3" ở góc dưới phải; tên nằm dưới ô (không đè lên hình).
        RectTransform Slot(string name, float cx, float cy, out Image icon, out Text count, out Text label)
        {
            var rt = UIKit.Rect(panel, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cx - 75, cy - 75), new Vector2(cx + 75, cy + 75));
            UIKit.SetSprite(UIKit.Image(rt, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            icon = UIKit.Icon(UIKit.Rect(rt, "Icon", Vector2.zero, Vector2.one, new Vector2(20, 20), new Vector2(-20, -20)), null);
            count = UIKit.Text(UIKit.Rect(rt, "Count", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-84, 6), new Vector2(-10, 46)),
                UIKit.SizeHeading, TextAnchor.MiddleRight, Color.white, FontStyle.Bold);
            count.font = Gfx.DisplayFont;
            count.fontStyle = FontStyle.Normal;
            var ol = count.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.23f, 0.14f, 0.08f, 0.95f);
            ol.effectDistance = new Vector2(2, -2);
            label = UIKit.Text(UIKit.Rect(rt, "Name", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-110, -42), new Vector2(110, -6)),
                UIKit.SizeBody, TextAnchor.MiddleCenter, UIKit.Parchment);
            return rt;
        }

        public void Open(MachineSlot m)
        {
            machine = m;
            recipes = RecipeDB.OfTier(m.Tier);
            index = Mathf.Max(0, recipes.FindIndex(r => r.id == m.Entry.recipe));
            panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            machine = null;
            panel.gameObject.SetActive(false);
        }

        void Step(int d)
        {
            index = (index + d + recipes.Count) % recipes.Count;
            Refresh();
        }

        void Choose()
        {
            machine.SetRecipe(recipes[index].id);
            Refresh();
        }

        void BuySpeed()
        {
            var e = machine.Entry;
            if (!GameManager.I.TrySpend(Balance.MachineUpgradeCost(machine.Tier, e.level))) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            e.level++;
            Refresh();
        }

        void BuyYield()
        {
            var e = machine.Entry;
            if (!GameManager.I.TrySpend(Balance.YieldUpgradeCost(machine.Tier, e.yieldLevel))) { Hud.I.Toast(Loc.T("ui.not_enough")); return; }
            e.yieldLevel++;
            Refresh();
        }

        static void Place(RectTransform rt, float cx)
        {
            var p = rt.anchoredPosition;
            rt.anchoredPosition = new Vector2(cx, p.y);
        }

        static void SetIcon(Image img, Ingredient ing)
        {
            img.sprite = Art.Sprite(IngredientDB.Icon(ing));
            img.enabled = img.sprite != null;
            img.color = ing == Ingredient.Raw ? new Color(0.75f, 0.75f, 0.7f) : Color.white;
        }

        public void Tick()
        {
            if (machine != null) Refresh();
        }

        void Refresh()
        {
            var r = recipes[index];
            var e = machine.Entry;
            if (e == null) { Close(); return; }
            int mult = Balance.YieldMult(e.yieldLevel);
            title.text = r.Name;
            subtitle.text = Loc.T(machine.Tier == 1 ? "ui.tier1" : "ui.tier2") + " · " + Loc.F("ui.level", e.level)
                            + " · " + Balance.MachineTime(r, e.level).ToString("0.0") + "s";

            SetIcon(inAIcon, r.inA);
            inAName.text = IngredientDB.Name(r.inA);
            inACount.text = "×" + r.inACount;
            inBSlot.gameObject.SetActive(r.hasB);
            plus.enabled = r.hasB;
            // 1 đầu vào: [A] → máy → [Ra]; 2 đầu vào: [A] + [B] → máy → [Ra]
            Place(inASlot, r.hasB ? -310 : -240);
            Place(inBSlot, -135);
            Place(plusRt, -222);
            Place(machineGroup, r.hasB ? 50 : 0);
            Place(outSlot, r.hasB ? 265 : 240);
            leftChevron.gameObject.SetActive(!r.hasB);
            machineImg.sprite = Art.Sprite(machine.Tier == 1 ? "Objects_1/box_02" : "Objects_1/box_01");
            machineImg.enabled = machineImg.sprite != null;
            timeText.text = Balance.MachineTime(r, e.level).ToString("0.0") + "s";
            if (r.hasB)
            {
                SetIcon(inBIcon, r.inB);
                inBName.text = IngredientDB.Name(r.inB);
                inBCount.text = "×" + r.inBCount;
            }
            SetIcon(outIcon, r.output);
            outName.text = IngredientDB.Name(r.output);
            outCount.text = "×" + r.outCount * mult;

            bool current = e.recipe == r.id;
            chooseText.text = Loc.T(current ? "ui.making" : "ui.choose");
            UIKit.SetSprite(chooseImg, current ? "Ui/Btn_Gray" : "Ui/Btn_Green", current ? UIKit.Gray : UIKit.Green);

            double sc = Balance.MachineUpgradeCost(machine.Tier, e.level), yc = Balance.YieldUpgradeCost(machine.Tier, e.yieldLevel);
            speedText.text = Loc.T("ui.speed_short") + " " + Balance.MachineTime(r, e.level).ToString("0.0") + "→"
                             + Balance.MachineTime(r, e.level + 1).ToString("0.0") + "s";
            speedCost.text = Fmt.Num(sc);
            yieldText.text = Loc.T("ui.yield") + " ×" + mult + "→×" + mult * 2;
            yieldCost.text = Fmt.Num(yc);
            UIKit.SetSprite(speedImg, S.money >= sc ? "Ui/Btn_Green" : "Ui/Btn_Gray", S.money >= sc ? UIKit.Green : UIKit.Gray);
            UIKit.SetSprite(yieldImg, S.money >= yc ? "Ui/Btn_Green" : "Ui/Btn_Gray", S.money >= yc ? UIKit.Green : UIKit.Gray);
        }
    }
}
