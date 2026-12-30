using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng xếp hạng, mọi số tự cập nhật mỗi giây khi đang mở. Hai tab:
    /// • Tổng quan: danh sách người chơi thật (máy chủ) + nhà hàng đối thủ + chính bạn, xếp theo giá trị (Ranking).
    ///   Người chơi thật luôn được hiện (kể cả ngoài top); quán đang phá sản không hiện cho tới khi mở lại.
    /// • Biểu đồ: đường giá trị của quán bạn (xanh = đang tăng, đỏ = đang giảm) cùng hai đối thủ đứng ngay trên và ngay dưới.
    /// Dòng của bạn luôn ghim dưới cùng.
    public class LeaderboardPanel
    {
        const int Top = 50;
        const float RowH = 64f, Refetch = 60f;

        class Row { public Text rank, name, score; public Image bg; }
        class Legend { public RectTransform rt; public Image dot; public Text name, pct; }
        struct Item { public string name; public double score; public bool me, real; }

        readonly RectTransform root, content, listView, chartView;
        readonly Text title, meRank, meName, meScore;
        readonly Text[] tabText = new Text[2];
        readonly Image[] tabImg = new Image[2];
        readonly List<Row> rows = new List<Row>();
        List<CloudEntry> players;
        bool chartTab;
        float fetchAt;

        public LeaderboardPanel(Transform parent)
        {
            root = UIKit.Fill(parent, "Leaderboard");
            UIKit.DimFill(root); // nền tối mờ phủ kín màn hình: tập trung vào bảng
            const float W = 1180f, H = 960f;
            var panel = UIKit.Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -H / 2), new Vector2(W / 2, H / 2));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);

            title = UIKit.Text(UIKit.Rect(panel, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(90, -100), new Vector2(-90, -28)),
                50, TextAnchor.MiddleCenter, UIKit.Parchment);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);

            for (int i = 0; i < 2; i++)
            {
                bool chart = i == 1;
                float x = chart ? 10f : -300f;
                var t = UIKit.Rect(panel, "Tab" + i, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -180), new Vector2(x + 290, -108));
                tabImg[i] = (Image)UIKit.Button(t, "Ui/Btn_Gray", UIKit.Gray, () => Show(chart), out tabText[i], 32).targetGraphic;
            }

            // Danh sách cuộn
            listView = UIKit.Rect(panel, "View", Vector2.zero, Vector2.one, new Vector2(48, 150), new Vector2(-48, -196));
            UIKit.SetSprite(UIKit.Image(listView, Color.white), UIKit.RowSprite, new Color(0.3f, 0.19f, 0.1f, 0.4f)); // khung bo tròn
            listView.gameObject.AddComponent<RectMask2D>();
            content = UIKit.Rect(listView, "Content", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1);
            var scroll = listView.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            chartView = UIKit.Rect(panel, "Chart", Vector2.zero, Vector2.one, new Vector2(48, 150), new Vector2(-48, -196));
            BuildChart();

            // Dòng của bạn: ghim dưới cùng
            var me = UIKit.Rect(panel, "Me", new Vector2(0, 0), new Vector2(1, 0), new Vector2(48, 50), new Vector2(-48, 134));
            UIKit.SetSprite(UIKit.Image(me, UIKit.Yellow), "Ui/Btn_Yellow", UIKit.Yellow, UIKit.ThinButton);
            meRank = UIKit.Text(UIKit.Rect(me, "Rank", new Vector2(0, 0), new Vector2(0, 1), new Vector2(20, 6), new Vector2(170, -6)),
                36, TextAnchor.MiddleLeft, new Color(0.4f, 0.15f, 0.03f));
            meName = UIKit.Text(UIKit.Rect(me, "Name", new Vector2(0, 0), new Vector2(1, 1), new Vector2(180, 6), new Vector2(-300, -6)),
                32, TextAnchor.MiddleLeft, new Color(0.4f, 0.15f, 0.03f));
            meScore = UIKit.Text(UIKit.Rect(me, "Score", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-290, 6), new Vector2(-24, -6)),
                34, TextAnchor.MiddleRight, new Color(0.4f, 0.15f, 0.03f));

            const float cs = 62f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x0, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x0.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            root.gameObject.AddComponent<UiTick>().call = Refresh;
            root.gameObject.SetActive(false);
        }

        Row MakeRow(int i)
        {
            var rt = UIKit.Rect(content, "Row", new Vector2(0, 1), new Vector2(1, 1), new Vector2(6, -(i + 1) * RowH + 4), new Vector2(-6, -i * RowH - 4));
            var r = new Row { bg = UIKit.Image(rt, UIKit.Parchment) };
            UIKit.SetSprite(r.bg, UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            r.rank = UIKit.Text(UIKit.Rect(rt, "Rank", new Vector2(0, 0), new Vector2(0, 1), new Vector2(18, 4), new Vector2(150, -4)), 30, TextAnchor.MiddleLeft, UIKit.Ink);
            r.name = UIKit.Text(UIKit.Rect(rt, "Name", new Vector2(0, 0), new Vector2(1, 1), new Vector2(160, 4), new Vector2(-290, -4)), 28, TextAnchor.MiddleLeft, UIKit.Ink);
            r.score = UIKit.Text(UIKit.Rect(rt, "Score", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-280, 4), new Vector2(-20, -4)), 30, TextAnchor.MiddleRight, UIKit.Ink);
            return r;
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            players = null;
            fetchAt = 0f;
            Show(chartTab);
        }

        void Close() => root.gameObject.SetActive(false);
        bool IsOpen => root != null && root.gameObject.activeSelf;

        void Show(bool chart)
        {
            chartTab = chart;
            title.text = Loc.T("lb.title");
            for (int i = 0; i < 2; i++)
            {
                bool on = chart == (i == 1);
                tabText[i].text = Loc.T(i == 0 ? "lb.total" : "lb.chart");
                UIKit.SetSprite(tabImg[i], on ? "Ui/Btn_Yellow" : "Ui/Btn_Gray", on ? UIKit.Yellow : UIKit.Gray);
            }
            listView.gameObject.SetActive(!chart);
            chartView.gameObject.SetActive(chart);
            Refresh();
        }

        /// Mỗi giây: tính lại giá trị mọi quán, xếp lại hạng, vẽ lại biểu đồ. Mỗi phút: gửi điểm và tải người chơi thật.
        void Refresh()
        {
            if (Time.unscaledTime >= fetchAt)
            {
                fetchAt = Time.unscaledTime + Refetch;
                Fetch();
            }
            RefreshList();
            if (chartTab) RefreshChart();
        }

        /// Có mạng thì lặng lẽ bổ sung người chơi thật khi tải xong (lỗi chỉ ghi Console, giữ danh sách cũ).
        void Fetch()
        {
            if (!AccountManager.Cloud) return;
            Action load = () =>
            {
                if (!IsOpen || !AccountManager.BoardOnline) return;
                Ranking.Submit(GameManager.I.S, true); // gửi điểm mới nhất, chờ chút cho máy chủ ghi xong rồi mới tải bảng
                new GameObject("LbWait").AddComponent<DelayCall>().Init(1.2f, () =>
                {
                    if (!IsOpen) return;
                    CloudBridge.Impl.FetchBoard(Ranking.Board, Top, (list, me, err) => { if (err == null) players = list; });
                });
            };
            // khách chưa vào phiên ẩn danh thì vào trước, rồi tải bảng chung (mọi tài khoản + khách)
            if (AccountManager.BoardOnline) load();
            else AccountManager.EnsureGuest(_ => load());
        }

        void RefreshList()
        {
            var s = GameManager.I.S;
            double myScore = Ranking.Score(s), now = Rivals.Now;
            var items = new List<Item>();
            bool closed = Economy.Bankrupt(s);
            for (int i = 0; i < Rivals.Count; i++) items.Add(new Item { name = Rivals.Name(i), score = Rivals.Score(i, now) });
            if (players != null)
                foreach (var p in players)
                    if (!p.isMe) items.Add(new Item { name = p.name, score = p.score, real = true });
            if (!closed) items.Add(new Item { name = Ranking.DisplayName, score = myScore, me = true, real = true });
            // bằng điểm: người chơi thật đứng trên đối thủ
            items.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : b.real.CompareTo(a.real));

            meName.text = Ranking.DisplayName;
            meRank.text = closed ? "—" : (items.FindIndex(i => i.me) + 1).ToString();
            meScore.text = closed ? Loc.T("lb.closed") : Fmt.Full(myScore);
            if (chartTab) return;

            // top 50 + mọi người chơi thật xếp ngoài top (ưu tiên hiện người thật)
            int shown = 0;
            for (int k = 0; k < items.Count; k++)
            {
                var it = items[k];
                if (k >= Top && !it.real) continue;
                if (shown == rows.Count) rows.Add(MakeRow(shown));
                var r = rows[shown++];
                r.bg.gameObject.SetActive(true);
                r.rank.text = (k + 1).ToString();
                r.name.text = it.me ? it.name + " (" + Loc.T("lb.you_tag") + ")" : it.name; // người thật và đối thủ trông như nhau
                r.score.text = Fmt.Full(it.score);
                // bạn: vàng · top 3: kem · còn lại: như nhau
                r.bg.color = it.me ? new Color(1f, 0.85f, 0.4f) : k < 3 ? new Color(1f, 0.95f, 0.8f) : Color.white;
            }
            for (int i = shown; i < rows.Count; i++) rows[i].bg.gameObject.SetActive(false);
            content.sizeDelta = new Vector2(0, shown * RowH);
        }

        // ----- biểu đồ -----
        const int GridMax = 8, MinSteps = 18; // cửa sổ ngắn nhất 3 phút, dài nhất Ranking.LogMax mốc (30 phút)
        const float PlotLeft = 26f, PlotRight = 150f, PlotTop = 78f, PlotBottom = 56f;
        static readonly Color Up = new Color(0.16f, 0.6f, 0.25f), Down = new Color(0.84f, 0.22f, 0.16f), Soft = new Color(0.54f, 0.39f, 0.25f);
        static readonly Color[] RivalCol = { new Color(0.2f, 0.45f, 0.75f), new Color(0.58f, 0.36f, 0.68f) };
        readonly Legend[] legend = new Legend[3];
        readonly RectTransform[] grid = new RectTransform[GridMax];
        readonly Text[] gridText = new Text[GridMax];
        LineChart chart;
        Text fromText, nowText;

        void BuildChart()
        {
            UIKit.SetSprite(UIKit.Image(chartView, Color.white), UIKit.RowSprite, UIKit.Parchment);
            for (int i = 0; i < 3; i++)
            {
                var rt = UIKit.Rect(chartView, "Legend" + i, new Vector2(i / 3f, 1), new Vector2((i + 1) / 3f, 1), new Vector2(i == 0 ? 26 : 10, -62), new Vector2(-10, -20));
                var l = legend[i] = new Legend { rt = rt };
                l.dot = UIKit.Image(UIKit.Rect(rt, "Dot", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -9), new Vector2(18, 9)), Color.white, true);
                l.name = UIKit.Text(UIKit.Rect(rt, "Name", Vector2.zero, Vector2.one, new Vector2(28, 0), new Vector2(-92, 0)), 26, TextAnchor.MiddleLeft, UIKit.Ink);
                l.pct = UIKit.Text(UIKit.Rect(rt, "Pct", new Vector2(1, 0), Vector2.one, new Vector2(-90, 0), Vector2.zero), 26, TextAnchor.MiddleLeft, UIKit.Ink);
            }
            var plot = UIKit.Rect(chartView, "Plot", Vector2.zero, Vector2.one, new Vector2(PlotLeft, PlotBottom), new Vector2(-PlotRight, -PlotTop));
            for (int i = 0; i < GridMax; i++)
            {
                grid[i] = UIKit.Rect(plot, "Grid", Vector2.zero, new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1));
                UIKit.Image(grid[i], new Color(Soft.r, Soft.g, Soft.b, 0.22f)).raycastTarget = false;
                gridText[i] = UIKit.Text(UIKit.Rect(grid[i], "V", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(14, -16), new Vector2(PlotRight - 16, 16)), 22, TextAnchor.MiddleLeft, Soft);
            }
            chart = UIKit.Rect(plot, "Lines", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<LineChart>();
            chart.raycastTarget = false;
            fromText = UIKit.Text(UIKit.Rect(chartView, "From", Vector2.zero, new Vector2(0.5f, 0), new Vector2(PlotLeft, 14), new Vector2(0, 46)), 22, TextAnchor.MiddleLeft, Soft);
            nowText = UIKit.Text(UIKit.Rect(chartView, "Now", new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-PlotRight, 46)), 22, TextAnchor.MiddleRight, Soft);
        }

        void RefreshChart()
        {
            var s = GameManager.I.S;
            double now = Rivals.Now, mine = Ranking.Score(s);
            int steps = Mathf.Clamp(s.scoreLog.Count, MinSteps, Ranking.LogMax);

            // quán của bạn: các mốc đã ghi trong lúc chơi + giá trị ngay lúc này; đối thủ: tính lại đúng khoảng thời gian đó
            var val = new List<double>[3];
            var at = new List<float>[3];
            var who = new[] { Ranking.DisplayName, null, null };
            for (int k = 0; k < 3; k++) { val[k] = new List<double>(); at[k] = new List<float>(); }
            int n = s.scoreLog.Count;
            for (int i = 0; i < n; i++)
            {
                float x = 1f - (n - 1 - i + Ranking.SinceLog) / steps;
                if (x < 0f) continue;
                at[0].Add(x);
                val[0].Add(s.scoreLog[i]);
            }
            at[0].Add(1f);
            val[0].Add(mine);

            // đối thủ ngay trên và ngay dưới; cách quá xa thì bỏ (đường của bạn sẽ bị ép dẹt)
            int above = -1, below = -1;
            double hi = double.MaxValue, lo = -1;
            for (int i = 0; i < Rivals.Count; i++)
            {
                double v = Rivals.Score(i, now);
                if (v > mine && v < hi && v < mine * 1.6) { hi = v; above = i; }
                if (v <= mine && v > lo && v > mine * 0.6) { lo = v; below = i; }
            }
            for (int k = 1; k < 3; k++)
            {
                int id = k == 1 ? above : below;
                if (id < 0) continue;
                who[k] = Rivals.Name(id);
                double first = Math.Floor(now / Ranking.LogEvery) * Ranking.LogEvery;
                for (int i = steps; i >= 0; i--)
                {
                    double t = first - i * Ranking.LogEvery;
                    float x = 1f - (float)((now - t) / (steps * Ranking.LogEvery));
                    if (x < 0f) continue;
                    at[k].Add(x);
                    val[k].Add(Rivals.Score(id, t));
                }
                at[k].Add(1f);
                val[k].Add(Rivals.Score(id, now));
            }

            double min = double.MaxValue, max = double.MinValue;
            foreach (var l in val) foreach (var v in l) { min = Math.Min(min, v); max = Math.Max(max, v); }
            double span = Math.Max(max - min, Math.Max(20, max * 0.04)), mid = (max + min) / 2;
            min = Math.Max(0, mid - span * 0.58);
            max = min + span * 1.16;

            chart.Clear();
            for (int k = 2; k >= 0; k--)
            {
                legend[k].rt.gameObject.SetActive(who[k] != null);
                if (who[k] == null) continue;
                var pts = new List<Vector2>();
                for (int i = 0; i < val[k].Count; i++) pts.Add(new Vector2(at[k][i], (float)((val[k][i] - min) / (max - min))));
                double open = val[k][0], last = val[k][val[k].Count - 1], pct = open > 0 ? (last - open) / open * 100 : 0;
                var trend = last >= open ? Up : Down;
                var col = k == 0 ? trend : RivalCol[k - 1];
                chart.Add(pts, col, k == 0 ? 6f : 3f, k == 0);
                legend[k].dot.color = col;
                legend[k].name.text = AccountManager.Clip(who[k], 20);
                legend[k].pct.text = (last >= open ? "+" : "−") + Math.Min(999, Math.Abs(pct)).ToString("0.0") + "%";
                legend[k].pct.color = trend;
            }

            // vạch ngang ở các số tròn, giá trị ghi bên phải
            double raw = (max - min) / 4, p10 = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / p10;
            double step = Math.Max(1, (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * p10), g = Math.Ceiling(min / step) * step;
            for (int i = 0; i < GridMax; i++, g += step)
            {
                bool on = g <= max;
                grid[i].gameObject.SetActive(on);
                if (!on) continue;
                float y = (float)((g - min) / (max - min));
                grid[i].anchorMin = new Vector2(0, y);
                grid[i].anchorMax = new Vector2(1, y);
                gridText[i].text = Fmt.Full(g);
            }
            fromText.text = Loc.F("lb.ago", Mathf.RoundToInt(steps * Ranking.LogEvery / 60f));
            nowText.text = Loc.T("lb.now");
        }
    }
}
