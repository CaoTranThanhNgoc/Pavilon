using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Bảng "Hướng dẫn": giải thích các chấm màu, thanh kiên nhẫn và ký hiệu trong game.
    public class GuideSelectable : ISelectable
    {
        public string Title => Loc.T("guide.title");
        public Zone Zone => Zone.Kitchen;

        static UpgradeOption Row(string key, Sprite icon, Color color) => new UpgradeOption
        {
            label = () => Loc.T(key),
            value = () => Loc.T(key + ".desc"),
            icon = icon,
            iconColor = color
        };

        public void GetOptions(List<UpgradeOption> list)
        {
            list.Add(Row("guide.green", Gfx.Circle, new Color(0.3f, 0.85f, 0.35f)));
            list.Add(Row("guide.yellow", Gfx.Circle, new Color(1f, 0.8f, 0.2f)));
            list.Add(Row("guide.red", Gfx.Circle, new Color(0.95f, 0.25f, 0.2f)));
            list.Add(Row("guide.patience", Gfx.Square, new Color(0.3f, 0.85f, 0.35f)));
            list.Add(Row("guide.call", Art.Anim("Customer01/CallWaiters")?.frames[0], Color.white));
            list.Add(Row("guide.buy", Art.Sprite("Ui/Btn_Green"), Color.white));
        }
    }
}
