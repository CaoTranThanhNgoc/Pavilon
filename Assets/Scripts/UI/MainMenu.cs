using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Màn hình menu (theo bản phác): nền sàn quán + quầy gỗ có món ăn bày phía dưới.
    /// • Trái: logo Pavilon lớn, nút Tiếp tục to nhất màn hình, dòng tiến độ nhỏ.
    /// • Phải: 4 ô icon 2×2 — Xếp hạng · Tài khoản · Hướng dẫn · Quy luật.
    /// • Góc trên trái: chân dung + tên quán (bấm mở Tài khoản). Góc trên phải: ngôn ngữ, nhạc, âm thanh.
    /// Mở lúc vào game và từ nút menu góc phải; trong lúc mở menu, thế giới tạm dừng.
    public class MainMenu
    {
        static readonly string[] Foods =
        {
            "Food_fast/1", "Food_fast/4", "Food_diff/16", "Food_Pastry/5", "Food_Pastry/13", "Food_fast/13", "Food_diff/11", "Food_Pastry/16", "Food_fast/2",
        };

        readonly RectTransform root, content;
        const string PolicyUrl = "https://pavilon-policy.vercel.app/privacy.html";

        readonly Text playText, nameText, quitText, policyText;
        readonly RectTransform playIcon, chip, policy;
        readonly Image flagImg;
        readonly Text[] tileText = new Text[4];
        readonly AccountPanel account;
        readonly LeaderboardPanel board;
        readonly Image musicImg, sfxImg;
        readonly Tutorial tutorial;

        public bool IsOpen => root.gameObject.activeSelf;

        public MainMenu(Transform parent, Tutorial tutorial)
        {
            this.tutorial = tutorial;
            root = UIKit.Fill(parent, "MainMenu");

            // Nền: tranh phong cảnh nông trại + quán, phủ kín màn hình (giữ tỉ lệ, cắt bớt mép thừa)
            var bg = UIKit.Image(root, new Color(0.98f, 0.8f, 0.6f));
            var paint = Art.Sprite("Logo/Background");
            if (paint != null)
            {
                bg.color = new Color(0.45f, 0.7f, 0.95f);
                var pic = UIKit.Icon(UIKit.Rect(root, "Paint", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), paint);
                pic.preserveAspect = false;
                var fit = pic.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = paint.rect.width / paint.rect.height;
            }
            else
            {
                var floor = Art.Sprite("Floor/15");
                if (floor != null)
                {
                    bg.sprite = floor;
                    bg.type = Image.Type.Tiled;
                    bg.pixelsPerUnitMultiplier = 0.5f;
                    bg.color = new Color(0.95f, 0.82f, 0.66f);
                }
            }

            // nội dung nằm trong vùng an toàn (không bị tai thỏ / góc bo che); nền vẫn phủ kín màn hình
            content = UIKit.Fill(root, "Content");

            var brown = new Color(0.42f, 0.26f, 0.14f);
            var dark = new Color(0.23f, 0.14f, 0.08f);
            var gold = new Color(0.98f, 0.66f, 0.12f);

            // ----- giữa dưới: nút Tiếp tục to nhất màn hình (nằm trên con đường lát đá của tranh nền) -----
            var play = UIKit.Rect(content, "Play", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-280, 148), new Vector2(280, 284));
            UIKit.Button(play, "Ui/Btn_Green", UIKit.Green, Play, out playText, 48);
            play.gameObject.AddComponent<MenuBob>().Init(0f, 3f);
            // icon ▶: vòng tròn trắng + tam giác xanh (không viền đen)
            playIcon = UIKit.Rect(play, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-34, -30), new Vector2(34, 38));
            UIKit.Image(playIcon, Color.white, true);
            UIKit.Icon(UIKit.Rect(playIcon, "Tri", Vector2.zero, Vector2.one, new Vector2(16, 14), new Vector2(-12, -14)), UIKit.Glyph("play")).color = new Color(0.3f, 0.62f, 0.2f);
            // dưới nút Chơi: nút Thoát game (nhỏ hơn, màu đỏ)
            var quit = UIKit.Rect(content, "Quit", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-170, 48), new Vector2(170, 124));
            UIKit.Button(quit, "Ui/Btn_Red", UIKit.Red, Quit, out quitText, 30);
            // góc dưới trái: chữ gạch chân mở trang chính sách (Google Play yêu cầu xem được ngay trong game, kể cả khi chơi khách)
            policy = UIKit.Rect(content, "Policy", new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 48), new Vector2(328, 124));
            var policyHit = UIKit.Image(policy, new Color(0, 0, 0, 0));
            var pb = policy.gameObject.AddComponent<Button>();
            pb.targetGraphic = policyHit;
            pb.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); Application.OpenURL(PolicyUrl + (Loc.Current == Lang.VI ? "?lang=vi" : "?lang=en")); });
            policyText = UIKit.Text(UIKit.Rect(policy, "Label", Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0)), UIKit.SizeBody, TextAnchor.MiddleLeft, Color.white);
            policyText.gameObject.AddComponent<Outline>().effectColor = dark;
            var line = UIKit.Image(UIKit.Rect(policy, "Underline", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(8, -22), new Vector2(-8, -19)), Color.white);
            line.raycastTarget = false;
            line.gameObject.AddComponent<Outline>().effectColor = dark;

            // ----- phải: 3 ô icon xếp dọc dưới cụm nút góc trên phải (không che giữa tranh) -----
            Action[] acts = { () => board.Open(), () => account.Open(), StartTutorial };
            Sprite[] icons = { Art.Sprite(UIKit.CrownIcon), Art.Sprite(UIKit.BadgeIcon), Art.Sprite(UIKit.MapIcon) };
            const float TS = 168f, TG = 18f, TTop = 150f;
            for (int i = 0; i < acts.Length; i++)
            {
                float y1 = -TTop - i * (TS + TG);
                var tile = UIKit.Rect(content, "Tile", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28 - TS, y1 - TS), new Vector2(-28, y1));
                // viền nâu ấm (không đen), mép dưới dày hơn chút để nổi
                var timg = UIKit.Round(UIKit.Image(tile, brown), new Color(0.72f, 0.5f, 0.3f), 26f);
                UIKit.Round(UIKit.Image(UIKit.Rect(tile, "Face", Vector2.zero, Vector2.one, new Vector2(4, 9), new Vector2(-4, -4)), UIKit.Parchment), new Color(1f, 0.94f, 0.82f), 22f).raycastTarget = false;
                var tb = tile.gameObject.AddComponent<Button>();
                tb.targetGraphic = timg;
                var act = acts[i];
                tb.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); act(); });
                UIKit.Icon(UIKit.Rect(tile, "Icon", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-43, -104), new Vector2(43, -18)), icons[i]);
                tileText[i] = UIKit.Text(UIKit.Rect(tile, "Label", new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 15), new Vector2(-14, 51)),
                    UIKit.SizeBody, TextAnchor.MiddleCenter, UIKit.Ink);
            }

            // ----- góc trên trái: viên thuốc tối viền vàng — chân dung + tên quán (mở Tài khoản) -----
            chip = UIKit.Rect(content, "Profile", new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -112), new Vector2(380, -32));
            var chipRing = UIKit.Round(UIKit.Image(chip, gold), gold, 40f);
            UIKit.Round(UIKit.Image(UIKit.Rect(chip, "Fill", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4)), dark), dark, 36f).raycastTarget = false;
            var cb = chip.gameObject.AddComponent<Button>();
            cb.targetGraphic = chipRing;
            cb.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); account.Open(); });
            var ava = UIKit.Rect(chip, "Avatar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -32), new Vector2(72, 32));
            UIKit.Image(ava, UIKit.Parchment, true);
            UIKit.Icon(UIKit.Rect(ava, "Face", Vector2.zero, Vector2.one, new Vector2(5, 2), new Vector2(-5, -5)), Art.Anim("Waiters/Idle")?.frames[0]);
            nameText = UIKit.Text(UIKit.Rect(chip, "Name", Vector2.zero, Vector2.one, new Vector2(84, 6), new Vector2(-24, -6)), 30, TextAnchor.MiddleLeft, UIKit.Parchment);

            // ----- góc trên phải: 3 nút tròn tối viền vàng — ngôn ngữ (quả địa cầu), nhạc, âm thanh -----
            const float RB = 88f, RG = 14f;
            // 3 nút cùng cỡ, cùng viền nâu: cờ ngôn ngữ · nhạc nền · âm thanh (hình nút của game, đổi hình khi bật / tắt)
            Image ImageButton(string name, int slot, Action onClick)
            {
                float x1 = -28 - slot * (RB + RG);
                var rr = UIKit.Rect(content, name, new Vector2(1, 1), new Vector2(1, 1), new Vector2(x1 - RB, -32 - RB), new Vector2(x1, -32));
                var hit = UIKit.Image(rr, new Color(0, 0, 0, 0), true);
                var b = rr.gameObject.AddComponent<Button>();
                b.targetGraphic = hit;
                b.onClick.AddListener(() => { AudioManager.Play("ui_toggle"); onClick(); });
                return hit;
            }
            var langHit = ImageButton("Lang", 2, () => { Loc.Toggle(); Refresh(); });
            flagImg = UIKit.FlagCircle(UIKit.Rect(langHit.rectTransform, "FlagBtn", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero));
            // hình nút có ~8% viền trong suốt mỗi bên → nới khung ra để vòng tròn thấy được đúng bằng nút cờ
            const float Pad = RB * 16f / 172f;
            Image Glyph(Image hit)
            {
                var g = UIKit.Icon(UIKit.Rect(hit.rectTransform, "Img", Vector2.zero, Vector2.one, new Vector2(-Pad, -Pad), new Vector2(Pad, Pad)), null);
                g.enabled = true;
                return g;
            }
            musicImg = Glyph(ImageButton("Music", 1, () => { AudioManager.I.SetMusic(!AudioManager.I.MusicOn); Refresh(); }));
            sfxImg = Glyph(ImageButton("Sfx", 0, () => { AudioManager.I.SetSfx(!AudioManager.I.SfxOn); Refresh(); }));
            account = new AccountPanel(parent);
            board = new LeaderboardPanel(parent);
            root.gameObject.SetActive(false);
        }
        static Text MenuButton(RectTransform panel, string name, string sprite, Color fallback, Sprite icon, ref float y, Action onClick)
        {
            var rt = UIKit.Rect(panel, name, new Vector2(0, 1), new Vector2(1, 1), new Vector2(50, y - 80), new Vector2(-50, y));
            UIKit.Button(rt, sprite, fallback, onClick, out var text, 34);
            var label = (RectTransform)text.transform;
            label.offsetMin = new Vector2(100, label.offsetMin.y);
            if (icon != null)
                UIKit.Icon(UIKit.Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, -30), new Vector2(82, 30)), icon);
            y -= 92f;
            return text;
        }

        const string SwitchOn = "UI_update/Artboard 42", SwitchOff = "UI_update/Artboard 45";

        public static void SetSwitch(Image img, bool on)
        {
            var sp = Art.Sprite(on ? SwitchOn : SwitchOff);
            img.sprite = sp;
            img.enabled = true;
            img.color = sp != null ? Color.white : (on ? UIKit.Green : UIKit.Gray);
        }

        /// Công tắc gạt: chữ bên trái, công tắc bên phải (bật: nền xanh núm phải; tắt: nền tối núm trái). Chạm cả hàng để đổi.
        public static Image Switch(RectTransform rt, Action onClick, out Text label)
        {
            var hit = UIKit.Image(rt, new Color(0, 0, 0, 0));
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.onClick.AddListener(() => { AudioManager.Play("ui_toggle"); onClick(); });
            label = UIKit.Text(UIKit.Rect(rt, "Label", Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-124, 0)),
                32, TextAnchor.MiddleLeft, UIKit.Parchment);
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.12f, 0.06f, 0.8f);
            var sw = UIKit.Icon(UIKit.Rect(rt, "Switch", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-118, -30), new Vector2(0, 30)),
                Art.Sprite(SwitchOn));
            return sw;
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            var safe = Hud.I != null ? Hud.I.SafeRoot : null;
            if (safe != null) { content.anchorMin = safe.anchorMin; content.anchorMax = safe.anchorMax; }
            Time.timeScale = 0f;
            Refresh();
        }

        public void Close()
        {
            root.gameObject.SetActive(false);
            Time.timeScale = 1f;
        }

        // Bấm Chơi / Hướng dẫn: màn tối dần, đóng menu, rồi sáng dần vào game (không đột ngột)
        static void Quit()
        {
            GameManager.I?.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Play() => Hud.I.Fade(() =>
        {
            Close();
            if (!GameManager.I.S.tutorialDone) BeginTutorial();
        });

        void StartTutorial() => Hud.I.Fade(() =>
        {
            Close();
            BeginTutorial();
        });

        /// Hướng dẫn chỉ đúng chỗ khi đang ở nhà hàng: đang ở Farm thì về nhà hàng trước (chuyển cảnh) rồi mới bắt đầu.
        void BeginTutorial()
        {
            if (GameManager.I.S.atFarm && Owner.I != null) Owner.I.LeaveFarm(() => tutorial.Begin());
            else tutorial.Begin();
        }


        void Refresh()
        {
            var s = GameManager.I.S;
            playText.text = Loc.T("menu.play");
            quitText.text = Loc.T("menu.quit");
            policyText.text = Loc.T("menu.policy");
            policy.offsetMax = new Vector2(28 + policyText.preferredWidth + 16, policy.offsetMax.y); // gạch chân vừa khít chữ
            // icon ▶ + chữ thành một cụm canh giữa nút
            float tw = Mathf.Min(playText.preferredWidth, 380f), gap = 20f, iw = 68f;
            float startX = -(iw + gap + tw) / 2f;
            playIcon.anchoredPosition = new Vector2(startX + iw / 2f, 4f);
            var lr = (RectTransform)playText.transform;
            lr.offsetMin = new Vector2(14 + iw + gap, lr.offsetMin.y);
            lr.offsetMax = new Vector2(-14, lr.offsetMax.y);
            nameText.text = AccountManager.Clip(!AccountManager.LoggedIn || string.IsNullOrEmpty(s.shopName) ? AccountManager.DisplayName : s.shopName, 18);
            // viên thuốc vừa khít tên
            chip.offsetMax = new Vector2(28 + Mathf.Clamp(84 + nameText.preferredWidth + 30, 220, 540), chip.offsetMax.y);
            tileText[0].text = Loc.T("menu.t_board");
            tileText[1].text = Loc.T("menu.t_account");
            tileText[2].text = Loc.T("menu.t_guide");
            var au = AudioManager.I;
            bool mOn = au == null || au.MusicOn, sOn = au == null || au.SfxOn;
            // bật / tắt: đổi hẳn hình icon (nốt nhạc xám gạch đỏ, loa có dấu × đỏ)
            // hình nút của game: vàng khi bật, xám có dấu × khi tắt
            musicImg.sprite = Art.Sprite(mOn ? "Logo/BtnMusic" : "Logo/BtnMusicOff") ?? UIKit.CartoonIcon(mOn ? "music" : "music_off");
            sfxImg.sprite = Art.Sprite(sOn ? "Logo/BtnSound" : "Logo/BtnSound Off") ?? UIKit.CartoonIcon(sOn ? "speaker" : "speaker_off");
            musicImg.color = sfxImg.color = Color.white;
            flagImg.sprite = UIKit.CurrentFlag;
            flagImg.enabled = flagImg.sprite != null;
        }
    }
    /// Nhún nhẹ cho hình minh hoạ (chạy cả khi game tạm dừng).
    public class MenuBob : MonoBehaviour
    {
        float phase, amp;
        Vector2 basePos;
        RectTransform rt;

        public void Init(float p, float a)
        {
            phase = p;
            amp = a;
        }

        void Start()
        {
            rt = (RectTransform)transform;
            basePos = rt.anchoredPosition;
        }

        void Update()
        {
            if (rt != null) rt.anchoredPosition = basePos + new Vector2(0, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f + phase)) * amp);
        }
    }

    /// Hướng dẫn chơi kiểu cầm tay chỉ việc: camera đưa tới đúng chỗ, phần còn lại của màn hình tối đi,
    /// chỉ chỗ cần chú ý sáng lên kèm mũi tên nhún. Khung lời dẫn tự né lên trên/xuống dưới để không che chỗ được chỉ.
    /// Bước nào cần chạm thì chạm đúng chỗ mới sang bước sau.
    public class Tutorial
    {
        class Step
        {
            public string key;
            public Func<Vector2?> world;
            public Func<RectTransform> ui;
            public bool tap;
            public float radius = 1.2f;
        }

        const float BoxW = 1240f, BoxH = 300f;
        readonly List<Step> steps = new List<Step>();
        readonly RectTransform box, uiArrow;
        readonly Text text, counter, nextText, hint;
        readonly GameObject nextBtn;
        Transform pointer, arrow, dim;
        SpriteMask hole;
        int index = -1;
        float tapDelay = -1f;
        bool boxAtBottom;

        public bool Active => index >= 0;

        public Tutorial(Transform parent, Func<RectTransform> openButton)
        {
            box = UIKit.Rect(parent, "Tutorial", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            UIKit.SetSprite(UIKit.Image(box, UIKit.Cream), UIKit.BannerSprite, UIKit.Cream, UIKit.ThinBanner);
            counter = UIKit.Text(UIKit.Rect(box, "Counter", new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -78), new Vector2(240, -30)),
                28, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.45f));
            text = UIKit.Text(UIKit.Rect(box, "Text", Vector2.zero, Vector2.one, new Vector2(48, 128), new Vector2(-48, -80)),
                32, TextAnchor.UpperLeft, UIKit.Parchment, FontStyle.Bold, true);
            hint = UIKit.Text(UIKit.Rect(box, "Hint", new Vector2(0, 0), new Vector2(1, 0), new Vector2(48, 40), new Vector2(-560, 108)),
                28, TextAnchor.MiddleLeft, new Color(1f, 0.78f, 0.3f));

            // Nút cách mép khung đều 40px
            var skip = UIKit.Rect(box, "Skip", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-500, 40), new Vector2(-290, 108));
            UIKit.Button(skip, "Ui/Btn_Gray", UIKit.Gray, End, out var skipText, 28);
            skipText.gameObject.AddComponent<LocText>().key = "tut.skip";
            var next = UIKit.Rect(box, "Next", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-250, 40), new Vector2(-40, 108));
            nextBtn = UIKit.Button(next, "Ui/Btn_Green", UIKit.Green, Next, out nextText, 28).gameObject;

            uiArrow = UIKit.Rect(parent, "TutArrow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-44, -44), new Vector2(44, 44));
            UIKit.Icon(uiArrow, Art.Sprite("Ui/65")).color = new Color(1f, 0.85f, 0.2f);
            uiArrow.gameObject.SetActive(false);
            box.gameObject.SetActive(false);

            Func<GameState> S = () => GameManager.I.S;
            Add("tut.intro");
            Add("tut.owner", () => Owner.I != null ? (Vector2)Owner.I.transform.position : Layout.OwnerStart, false, 1.1f);
            Add("tut.cook", () => Layout.CounterPickup(0), false, 1.0f);
            Add("tut.yard", () => Layout.YardHouse, true);
            Add("tut.truck", () => Layout.TruckPark);
            Add("tut.machine", () => Layout.MachineSlot(0), true);
            Add("tut.belt", () => new Vector2(12f, Layout.Row1Y), true, 0.7f);
            Add("tut.split", () => Layout.SplitPoint, true, 0.9f);
            Add("tut.kround", () => Layout.KitchenRoundabout, true, 0.9f);
            Add("tut.store", () => Layout.Warehouse, true, 1.4f);
            Add("tut.prices", () => Layout.PriceBoard, true, 1.9f);
            Add("tut.counter", () => Layout.CounterSlot(0), true);
            Add("tut.waiter", () => Layout.HireSpot);
            Add("tut.tables", () => Layout.TableSlot(Mathf.Min(S().tableCount, Balance.MaxTables - 1)), false, 1.5f);
            Add("tut.delivery", () => Layout.Reception, true);
            Add("tut.sign", () => Layout.SignBoard, true);
            Add("tut.hot", () => Layout.HotBoard);
            Add("tut.patio", () => Layout.PatioTableSlot(0), false, 1.6f);
            steps.Add(new Step { key = "tut.open", ui = openButton });
            Add("tut.done");

            Selection.Tapped += OnTap;
            Loc.Changed += RefreshText;
        }

        /// Gỡ đăng ký sự kiện tĩnh (khi dựng lại game sau đổi tài khoản).
        public void Dispose()
        {
            Selection.Tapped -= OnTap;
            Loc.Changed -= RefreshText;
        }

        void Add(string key, Func<Vector2> world = null, bool tap = false, float radius = 1.2f) =>
            steps.Add(new Step { key = key, world = world == null ? (Func<Vector2?>)null : () => world(), tap = tap, radius = radius });

        public void Begin()
        {
            Hud.I.CloseSheet();
            index = -1;
            box.gameObject.SetActive(true);
            box.SetAsLastSibling();
            if (pointer == null) BuildPointer();
            Next();
        }

        void BuildPointer()
        {
            pointer = new GameObject("TutorialPointer").transform;
            // Màn tối phủ thế giới, khoét một lỗ tròn sáng ở chỗ cần chú ý (SpriteMask chỉ tác động lớp tối)
            dim = Gfx.Box(null, "Dim", Vector2.zero, new Vector2(400f, 60f), new Color(0f, 0f, 0f, 0.62f), 6400).transform;
            var dimSr = dim.GetComponent<SpriteRenderer>();
            dimSr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            hole = new GameObject("Hole").AddComponent<SpriteMask>();
            hole.transform.SetParent(pointer, false);
            hole.sprite = Gfx.Circle;
            hole.isCustomRangeActive = true;
            hole.backSortingOrder = 6399;
            hole.frontSortingOrder = 6401;
            arrow = Gfx.Pic(pointer, "Arrow", "Ui/65", new Vector2(0, 1.3f), new Vector2(0.7f, 0.7f), 6501, Color.yellow).transform;
            arrow.GetComponent<SpriteRenderer>().color = new Color(1f, 0.82f, 0.15f);
            pointer.gameObject.AddComponent<TutorialPulse>().Bind(arrow);
        }

        void Next()
        {
            index++;
            if (index >= steps.Count) { End(); return; }
            Hud.I.CloseSheet(); // bảng thông tin của bước trước không được che mũi tên bước này
            AudioManager.Play("ui_step", 0.7f);
            var st = steps[index];
            nextBtn.SetActive(!st.tap);
            RefreshText();

            var wp = st.world?.Invoke();
            pointer.gameObject.SetActive(wp.HasValue);
            dim.gameObject.SetActive(wp.HasValue);
            if (wp.HasValue)
            {
                pointer.position = wp.Value;
                dim.position = new Vector3(wp.Value.x, 0, 0);
                hole.transform.localScale = Vector3.one * (st.radius * 2f);
                pointer.GetComponent<TutorialPulse>().baseY = st.radius + 0.35f;
                CameraController.I?.FocusX(wp.Value.x);
            }
            var ui = st.ui?.Invoke();
            uiArrow.gameObject.SetActive(ui != null);
            if (ui != null)
            {
                uiArrow.SetAsLastSibling();
                uiArrow.position = ui.position - new Vector3(0, ui.rect.height * ui.lossyScale.y * 0.5f + 60f * uiArrow.lossyScale.y, 0);
                uiArrow.localRotation = Quaternion.Euler(0, 0, 180f); // nút ở thanh trên: mũi tên chỉ lên
            }
            // Khung lời dẫn né chỗ được chỉ: chỗ chỉ nằm nửa trên màn hình (hoặc nút trên thanh trên) → khung xuống dưới
            boxAtBottom = ui != null || (wp.HasValue && Camera.main != null && Camera.main.WorldToViewportPoint(wp.Value).y > 0.48f);
            PlaceBox();
        }

        void RefreshText()
        {
            if (!Active || index >= steps.Count) return;
            var st = steps[index];
            counter.text = (index + 1) + " / " + steps.Count;
            text.text = Loc.T(st.key);
            hint.text = st.tap ? Loc.T("tut.tap_hint") : "";
            nextText.text = Loc.T(index == steps.Count - 1 ? "tut.finish" : "tut.next");
        }

        void PlaceBox()
        {
            if (boxAtBottom)
            {
                box.anchorMin = box.anchorMax = new Vector2(0.5f, 0);
                box.offsetMin = new Vector2(-BoxW / 2, 130);
                box.offsetMax = new Vector2(BoxW / 2, 130 + BoxH);
            }
            else
            {
                box.anchorMin = box.anchorMax = new Vector2(0.5f, 1);
                box.offsetMin = new Vector2(-BoxW / 2, -128 - BoxH);
                box.offsetMax = new Vector2(BoxW / 2, -128);
            }
        }

        void OnTap(Vector2 world)
        {
            if (!Active || index >= steps.Count) return;
            var st = steps[index];
            var wp = st.world?.Invoke();
            if (!st.tap || !wp.HasValue || Vector2.Distance(world, wp.Value) > st.radius) return;
            tapDelay = 0.6f; // để bảng vừa mở hiện ra một chút rồi mới sang bước sau
            pointer.gameObject.SetActive(false);
            dim.gameObject.SetActive(false);
        }

        /// Gọi mỗi khung hình từ Hud.
        public void Tick()
        {
            if (!Active) return;
            if (tapDelay > 0)
            {
                tapDelay -= Time.unscaledDeltaTime;
                if (tapDelay <= 0) { tapDelay = -1f; Next(); }
            }
            if (uiArrow.gameObject.activeSelf)
                uiArrow.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f);
        }

        void End()
        {
            index = -1;
            box.gameObject.SetActive(false);
            uiArrow.gameObject.SetActive(false);
            if (pointer != null) pointer.gameObject.SetActive(false);
            if (dim != null) dim.gameObject.SetActive(false);
            GameManager.I.S.tutorialDone = true;
        }
    }

    /// Mũi tên nhún của con trỏ hướng dẫn (chạy cả khi game tạm dừng).
    public class TutorialPulse : MonoBehaviour
    {
        Transform arrow;
        public float baseY = 1.3f;

        public void Bind(Transform a) => arrow = a;

        void Update()
        {
            if (arrow != null) arrow.localPosition = new Vector3(0, baseY + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 0.3f, 0);
        }
    }

    /// Chữ UI tự đổi theo ngôn ngữ.
    public class LocText : MonoBehaviour
    {
        public string key;
        Text t;

        void Start()
        {
            t = GetComponent<Text>();
            Loc.Changed += Refresh;
            Refresh();
        }

        void OnDestroy() => Loc.Changed -= Refresh;

        void Refresh()
        {
            if (t != null && !string.IsNullOrEmpty(key)) t.text = Loc.T(key);
        }
    }
}
