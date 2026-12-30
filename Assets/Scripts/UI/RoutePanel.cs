using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng ngã rẽ (giống bảng "Crane" của game tham khảo): mỗi loại hàng một ô
    /// [hình] [tên] [mũi tên hướng] [Đổi] — Lên bếp → / Vào kho ↓ / Quay lại băng ↑ (thùng thô: về vựa).
    public class RoutePanel
    {
        const float W = 1130f, CellW = 512f, CellH = 100f, CellGap = 16f, Top = 152f;

        class Cell
        {
            public Ingredient ing;
            public Text name, button;
            public RectTransform arrow;
            public Image buttonImg;
        }

        readonly RectTransform panel;
        readonly Text title, hint;
        readonly List<Cell> cells = new List<Cell>();
        int junction;

        public bool IsOpen => panel.gameObject.activeSelf;

        public RoutePanel(Transform parent)
        {
            var all = IngredientDB.All;
            int rows = (all.Length + 1) / 2;
            float h = Top + rows * (CellH + CellGap) + 30f;
            panel = UIKit.Rect(parent, "RoutePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -h / 2 - 40), new Vector2(W / 2, h / 2 - 40));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);

            title = UIKit.Text(UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -92), new Vector2(-60, -22)),
                46, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);
            hint = UIKit.Text(UIKit.Rect(panel, "Hint", new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -130), new Vector2(-60, -94)),
                26, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.55f));

            for (int i = 0; i < all.Length; i++)
            {
                int col = i / rows, row = i % rows;
                float x0 = W / 2f - CellW - CellGap / 2f + col * (CellW + CellGap) - W / 2f;
                float y0 = -Top - row * (CellH + CellGap);
                cells.Add(BuildCell(all[i], x0, y0));
            }

            const float cs = 62f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";

            panel.gameObject.SetActive(false);
            UIKit.Backdrop(panel, Close); // nền tối phía sau bảng, chạm ra ngoài là đóng
        }

        Cell BuildCell(Ingredient ing, float x0, float y0)
        {
            var c = new Cell { ing = ing };
            var rt = UIKit.Rect(panel, "Cell", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0, y0 - CellH), new Vector2(x0 + CellW, y0));
            UIKit.SetSprite(UIKit.Image(rt, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);

            var iconBox = UIKit.Rect(rt, "IconBox", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -38), new Vector2(88, 38));
            UIKit.SetSprite(UIKit.Image(iconBox, new Color(0.85f, 0.65f, 0.4f)), "Ui/Bubble_Background", new Color(0.85f, 0.65f, 0.4f), UIKit.ThinRow);
            var icon = UIKit.Icon(UIKit.Rect(iconBox, "Icon", Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10)),
                Art.Sprite(IngredientDB.Icon(ing)));
            if (ing == Ingredient.Raw) icon.color = new Color(0.75f, 0.75f, 0.7f);

            c.name = UIKit.Text(UIKit.Rect(rt, "Name", new Vector2(0, 0), new Vector2(0, 1), new Vector2(104, 10), new Vector2(238, -10)),
                28, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold);

            c.arrow = UIKit.Rect(rt, "Arrow", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(250, -24), new Vector2(298, 24));
            UIKit.Icon(c.arrow, Art.Sprite(Roundabout.ArrowKey)).color = new Color(0.55f, 0.38f, 0.22f);

            var btn = UIKit.Rect(rt, "Change", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(314, -36), new Vector2(-16, 36));
            var b = UIKit.Button(btn, "Ui/Btn_Yellow", UIKit.Yellow, () => Cycle(c), out c.button, 26);
            c.buttonImg = (Image)b.targetGraphic;
            return c;
        }

        void Cycle(Cell c)
        {
            var conv = Conveyor.I;
            conv.SetRoute(junction, c.ing, conv.NextRoute(junction, c.ing));
            Refresh();
        }

        public void Open(int j)
        {
            junction = j;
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
            title.text = Loc.T(junction == Conveyor.JunctionTop ? "title.roundabout_top"
                : junction == Conveyor.JunctionKitchen ? "title.roundabout_kitchen" : "title.splitter");
            hint.text = Loc.T("ui.route_hint");
            var conv = Conveyor.I;
            foreach (var c in cells)
            {
                var r = conv.RouteOf(junction, c.ing);
                c.name.text = IngredientDB.Name(c.ing);
                c.button.text = Conveyor.RouteName(junction, r);
                // Mũi tên chỉ đúng hướng làn trên bản đồ: bếp → phải, kho ↓, quay lại ↑
                c.arrow.localRotation = Quaternion.Euler(0, 0, Conveyor.RouteAngle(junction, r));
                UIKit.SetSprite(c.buttonImg, r == Route.Store ? "Ui/Btn_Gray" : r == Route.Loop ? "Ui/Btn_Yellow" : "Ui/Btn_Green",
                    r == Route.Store ? UIKit.Gray : r == Route.Loop ? UIKit.Yellow : UIKit.Green);
            }
        }
    }
}
