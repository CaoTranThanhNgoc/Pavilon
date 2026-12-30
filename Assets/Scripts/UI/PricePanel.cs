using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng giá phóng to (chạm bảng giá cuối băng): 2 tab — Bảng giá (hình + tên + giá) và
    /// Công thức (hình đầu vào ×n (+ đầu vào 2) → hình đầu ra ×n).
    public class PricePanel
    {
        const float W = 1120f, H = 860f, CellW = 530f, CellH = 92f, CellGap = 12f, Top = 210f;

        readonly RectTransform panel, pricesPage, recipesPage;
        readonly Text title, tabPricesText, tabRecipesText;
        readonly Image tabPricesImg, tabRecipesImg;
        readonly List<Text> priceTexts = new List<Text>(), nameTexts = new List<Text>();
        readonly List<(Recipe r, Text oName)> recipeRows = new List<(Recipe, Text)>();
        bool showRecipes;

        public bool IsOpen => panel.gameObject.activeSelf;

        public PricePanel(Transform parent)
        {
            panel = UIKit.Rect(parent, "PricePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -H / 2 - 40), new Vector2(W / 2, H / 2 - 40));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);

            title = UIKit.Text(UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -92), new Vector2(-60, -22)),
                46, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);

            // Chọn trang: rãnh tối bo tròn, trang đang chọn là ô giấy sáng (theo bản phác)
            var track = UIKit.Rect(panel, "Tabs", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-290, -176), new Vector2(290, -108));
            UIKit.Round(UIKit.Image(track, Color.white), new Color(0.23f, 0.14f, 0.08f), 34f);
            tabPricesImg = Tab(track, 0, () => Show(false), out tabPricesText);
            tabRecipesImg = Tab(track, 1, () => Show(true), out tabRecipesText);

            pricesPage = UIKit.Fill(panel, "Prices");
            recipesPage = UIKit.Fill(panel, "Recipes");

            var all = IngredientDB.All;
            int rows = (all.Length + 1) / 2;
            for (int i = 0; i < all.Length; i++) BuildPriceCell(all[i], CellPos(i, rows));

            BuildRecipeCards();

            const float cs = 62f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";

            panel.gameObject.SetActive(false);
            UIKit.Backdrop(panel, Close);
        }

        static Image Tab(RectTransform track, int i, System.Action onClick, out Text label)
        {
            var rt = UIKit.Rect(track, "Tab", new Vector2(i * 0.5f, 0), new Vector2(i * 0.5f + 0.5f, 1), new Vector2(6, 6), new Vector2(-6, -6));
            var img = UIKit.Round(UIKit.Image(rt, Color.white), UIKit.Parchment, 28f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); onClick(); });
            label = UIKit.Text(UIKit.Fill(rt, "T"), 30, TextAnchor.MiddleCenter, UIKit.Ink);
            return img;
        }

        // ----- Công thức: 2 thẻ theo loại máy (tiêu đề có hình máy), không lặp hình máy ở từng dòng -----
        const float RowH = 80f, IconBox = 62f;

        void BuildRecipeCards()
        {
            var t1 = new List<Recipe>(); var t2 = new List<Recipe>();
            foreach (var r in RecipeDB.All) (r.tier == 1 ? t1 : t2).Add(r);
            float cw = (W - 2 * 46 - 22) / 2f;
            RecipeCard(46, cw, t1, "Objects_1/box_02", "ui.machine_prep", "ui.machine_prep_sub", new Color(0.18f, 0.44f, 0.66f), 1);
            RecipeCard(46 + cw + 22, cw, t2, "Objects_1/box_01", "ui.machine_cook", "ui.machine_cook_sub", new Color(0.7f, 0.23f, 0.16f), 1);
        }

        void RecipeCard(float x, float w, List<Recipe> list, string machine, string titleKey, string subKey, Color titleCol, int cols)
        {
            int rows = (list.Count + cols - 1) / cols;
            float h = 92 + rows * RowH + 16;
            var card = UIKit.Rect(recipesPage, "Card", new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -200 - h), new Vector2(x + w, -200));
            UIKit.SetSprite(UIKit.Image(card, Color.white), UIKit.RowSprite, new Color(1f, 0.95f, 0.84f));
            UIKit.Icon(UIKit.Rect(card, "Machine", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -78), new Vector2(82, -14)), Art.Sprite(machine));
            var t = UIKit.Text(UIKit.Rect(card, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(92, -56), new Vector2(-14, -12)), 30, TextAnchor.MiddleLeft, titleCol);
            t.gameObject.AddComponent<LocText>().key = titleKey;
            var st = UIKit.Text(UIKit.Rect(card, "Sub", new Vector2(0, 1), new Vector2(1, 1), new Vector2(92, -84), new Vector2(-14, -54)), 20, TextAnchor.MiddleLeft, new Color(0.54f, 0.39f, 0.25f));
            st.gameObject.AddComponent<LocText>().key = subKey;
            float colW = (w - 28) / cols;
            for (int i = 0; i < list.Count; i++)
            {
                int c = i % cols, r = i / cols;
                var row = UIKit.Rect(card, "Recipe", new Vector2(0, 1), new Vector2(0, 1), new Vector2(14 + c * colW, -92 - (r + 1) * RowH), new Vector2(14 + (c + 1) * colW, -92 - r * RowH));
                var rc = list[i];
                float px = 4;
                Box(row, rc.inA, px, rc.inACount); px += IconBox + 6;
                if (rc.hasB)
                {
                    var plus = UIKit.Text(UIKit.Rect(row, "Plus", new Vector2(0, 0), new Vector2(0, 1), new Vector2(px, 0), new Vector2(px + 24, 0)), 32, TextAnchor.MiddleCenter, UIKit.Ink);
                    plus.text = "+";
                    px += 26;
                    Box(row, rc.inB, px, rc.inBCount); px += IconBox + 6;
                }
                Chevron(row, px); px += 34;
                Box(row, rc.output, px, 0); px += IconBox + 8;
                var o = UIKit.Text(UIKit.Rect(row, "Name", new Vector2(0, 0), new Vector2(1, 1), new Vector2(px, 6), new Vector2(-12, -6)), 24, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold);
                recipeRows.Add((rc, o));
            }
        }

        /// Ô nguyên liệu: ô sáng bo tròn + hình + viên số lượng tối góc dưới phải.
        static void Box(RectTransform row, Ingredient ing, float x, int count)
        {
            var box = UIKit.Rect(row, "Item", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, -IconBox / 2), new Vector2(x + IconBox, IconBox / 2));
            UIKit.Round(UIKit.Image(box, Color.white), new Color(0.89f, 0.75f, 0.56f), 16f);
            UIKit.Round(UIKit.Image(UIKit.Rect(box, "Face", Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2)), Color.white), new Color(1f, 0.97f, 0.91f), 14f);
            var icon = UIKit.Icon(UIKit.Rect(box, "Icon", Vector2.zero, Vector2.one, new Vector2(9, 9), new Vector2(-9, -9)), Art.Sprite(IngredientDB.Icon(ing)));
            if (ing == Ingredient.Raw) icon.color = new Color(0.75f, 0.75f, 0.7f);
            if (count <= 0) return;
            var tag = UIKit.Rect(box, "Count", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, -10), new Vector2(10, 16));
            UIKit.Round(UIKit.Image(tag, Color.white), new Color(0.23f, 0.14f, 0.08f), 13f);
            UIKit.Text(UIKit.Fill(tag, "T"), 18, TextAnchor.MiddleCenter, Color.white).text = "×" + count;
        }

        static Vector2 CellPos(int i, int rows)
        {
            int col = i / rows, row = i % rows;
            return new Vector2(-CellW - CellGap / 2f + col * (CellW + CellGap), -Top - row * (CellH + CellGap));
        }

        RectTransform CellBg(RectTransform page, Vector2 p)
        {
            var rt = UIKit.Rect(page, "Cell", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(p.x, p.y - CellH), new Vector2(p.x + CellW, p.y));
            UIKit.SetSprite(UIKit.Image(rt, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            return rt;
        }

        // Ô hình nguyên liệu: nền thùng + hình + số lượng góc dưới phải
        static Text ItemIcon(RectTransform cell, Ingredient ing, float x, int count)
        {
            var box = UIKit.Rect(cell, "Item", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, -36), new Vector2(x + 72, 36));
            UIKit.SetSprite(UIKit.Image(box, new Color(0.85f, 0.65f, 0.4f)), "Ui/Bubble_Background", new Color(0.85f, 0.65f, 0.4f), UIKit.ThinRow);
            var icon = UIKit.Icon(UIKit.Rect(box, "Icon", Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -8)), Art.Sprite(IngredientDB.Icon(ing)));
            if (ing == Ingredient.Raw) icon.color = new Color(0.75f, 0.75f, 0.7f);
            if (count <= 0) return null;
            var n = UIKit.Text(UIKit.Rect(box, "Count", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -6), new Vector2(4, 30)),
                24, TextAnchor.LowerRight, Color.white, FontStyle.Bold);
            n.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.9f);
            n.text = "×" + count;
            return n;
        }

        void BuildPriceCell(Ingredient ing, Vector2 p)
        {
            var cell = CellBg(pricesPage, p);
            ItemIcon(cell, ing, 12, 0);
            nameTexts.Add(UIKit.Text(UIKit.Rect(cell, "Name", new Vector2(0, 0), new Vector2(0, 1), new Vector2(98, 10), new Vector2(300, -10)),
                30, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold));
            var price = UIKit.Text(UIKit.Rect(cell, "Price", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-190, 10), new Vector2(-66, -10)),
                32, TextAnchor.MiddleRight, new Color(0.2f, 0.45f, 0.15f), FontStyle.Bold);
            priceTexts.Add(price);
            UIKit.Icon(UIKit.Rect(cell, "Cash", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-60, -22), new Vector2(-14, 22)), Art.Sprite(UIKit.CashIcon));
        }

        void BuildRecipeCell(Recipe r, Vector2 p)
        {
            var cell = CellBg(recipesPage, p);
            ItemIcon(cell, r.inA, 14, r.inACount);
            if (r.hasB)
            {
                var plus = UIKit.Text(UIKit.Rect(cell, "Plus", new Vector2(0, 0), new Vector2(0, 1), new Vector2(88, 0), new Vector2(124, 0)),
                    40, TextAnchor.MiddleCenter, UIKit.Ink, FontStyle.Bold);
                plus.text = "+";
                ItemIcon(cell, r.inB, 124, r.inBCount);
            }
            float ax = r.hasB ? 212 : 120;
            // Máy sơ chế / chế biến làm bước này → mũi tên nhỏ → đầu ra
            var m = UIKit.Rect(cell, "Machine", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(ax + 4, -30), new Vector2(ax + 64, 30));
            var mi = UIKit.Icon(m, Art.Sprite(r.tier == 1 ? "Objects_1/box_02" : "Objects_1/box_01"));
            mi.color = Color.white;
            Chevron(cell, ax + 68);
            ItemIcon(cell, r.output, ax + 104, r.outCount);
            var o = UIKit.Text(UIKit.Rect(cell, "Name", new Vector2(0, 0), new Vector2(1, 1), new Vector2(ax + 184, 8), new Vector2(-12, -8)),
                26, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold);
            recipeRows.Add((r, o));
        }

        static void Chevron(RectTransform cell, float x)
        {
            UIKit.Icon(UIKit.Rect(cell, "Arrow", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x - 2, -13), new Vector2(x + 32, 13)),
                Art.Sprite(Roundabout.ArrowKey)).color = new Color(0.55f, 0.38f, 0.22f);
        }

        void Show(bool recipes)
        {
            showRecipes = recipes;
            Refresh();
        }

        public void Open()
        {
            panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Close() => panel.gameObject.SetActive(false);

        public void Tick()
        {
            if (IsOpen) Refresh();
        }

        void Refresh()
        {
            title.text = Loc.T("title.pricebook");
            tabPricesText.text = Loc.T("ui.tab_prices");
            tabRecipesText.text = Loc.T("ui.tab_recipes");
            // ô đang chọn: giấy sáng, chữ mực; ô còn lại: trong suốt, chữ nhạt
            tabPricesImg.color = showRecipes ? Color.clear : UIKit.Parchment;
            tabRecipesImg.color = showRecipes ? UIKit.Parchment : Color.clear;
            tabPricesText.color = showRecipes ? new Color(0.91f, 0.81f, 0.66f) : UIKit.Ink;
            tabRecipesText.color = showRecipes ? UIKit.Ink : new Color(0.91f, 0.81f, 0.66f);
            pricesPage.gameObject.SetActive(!showRecipes);
            recipesPage.gameObject.SetActive(showRecipes);

            var all = IngredientDB.All;
            for (int i = 0; i < all.Length; i++)
            {
                nameTexts[i].text = IngredientDB.Name(all[i]);
                priceTexts[i].text = Fmt.Price(Balance.IngredientPrice[(int)all[i]]);
            }
            foreach (var row in recipeRows) row.oName.text = IngredientDB.Name(row.r.output);
        }
    }
}
