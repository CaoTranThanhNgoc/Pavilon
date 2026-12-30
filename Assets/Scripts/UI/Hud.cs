using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PanPastry
{
    /// HUD màn ngang: thanh trên cố định (tiền, mốc doanh thu, đánh giá, cao điểm), tab khu dưới trái,
    /// toast cảnh báo nút thắt (chạm để tới chỗ đó), bottom sheet nâng cấp (Docs mục 7).
    public class Hud : MonoBehaviour
    {
        const float ToastTime = 3.5f, WarnInterval = 2f, WarnCooldown = 20f;

        public static Hud I { get; private set; }

        RectTransform safeRoot;
        Rect lastSafe;
        Text moneyText, ratingText, rushText, debtText;
        RectTransform moneyRoot;
        double pendingSpend;
        float spendTimer;
        Text openText, clockText, dayText, askText;
        Image openImg, clockIcon;
        RectTransform canvasRoot, topBarBg;
        float lastInset = -1;
        Image rushBg;

        RectTransform toastRt;
        Text toastText;
        UnityEngine.UI.Image toastIcon;
        CanvasGroup toastGroup;
        float toastTimer;
        Zone? toastZone;
        readonly Queue<KeyValuePair<string, Zone?>> toastQueue = new Queue<KeyValuePair<string, Zone?>>();

        UpgradeSheet sheet;
        RecipePanel recipe;
        RoutePanel route;
        PricePanel prices;
        MainMenu menu;
        CanvasScaler scaler;
        Joystick joystick;
        BossPanel boss;
        Tutorial tutorial;
        float refreshTimer, warnTimer;
        readonly bool[] zoneWarn = new bool[3];
        readonly Dictionary<string, float> warnLast = new Dictionary<string, float>();

        static readonly string[] ZoneKeys = { "zone.line", "zone.kitchen", "zone.hall" };

        void Awake() => I = this;

        void OnDestroy()
        {
            tutorial?.Dispose();
            Economy.BecameBankrupt -= OnBankrupt;
        }

        void OnBankrupt()
        {
            // Phá sản: nhà hàng đóng cửa, nhân viên nghỉ không lương; mở khu Farm để đi làm thuê gây vốn
            AudioManager.Play("angry");
            // Nhân viên nghỉ việc → dựng lại nhà hàng (không còn đầu bếp / bồi bàn), mở bảng Ngân hàng
            AccountManager.RebuildWorld(Loc.F("bank.bankrupt_toast", Economy.LastQuitStaff, Fmt.Price(Economy.LastFinalWages)), Bank.I);
        }

        void Start()
        {
            Build();
            if (!string.IsNullOrEmpty(GameManager.I.StartupMessage)) Toast(GameManager.I.StartupMessage);
            if (!string.IsNullOrEmpty(PendingUi.Notice)) { Toast(PendingUi.Notice); PendingUi.Notice = null; }
            if (PendingUi.Any)
            {
                // vừa dựng lại thế giới (phá sản / thanh lý): vào thẳng game, báo và mở bảng đã hẹn
                if (!string.IsNullOrEmpty(PendingUi.Toast)) Toast(PendingUi.Toast, Zone.Hall);
                if (PendingUi.Sheet != null) OpenSheet(PendingUi.Sheet);
                PendingUi.Toast = null;
                PendingUi.Sheet = null;
            }
            else menu.Open(); // vào game là màn hình menu

            // lần đầu mở game: màn Loading (tranh từ đen dần có màu); dựng lại thế giới: sáng dần từ màn đen
            if (!LoadingScreen.Shown) LoadingScreen.Show(canvasRoot);
            else ScreenFader.Get(canvasRoot).FadeIn();
        }

        /// Chuyển cảnh nhẹ nhàng: tối dần → chạy mid → sáng dần.
        public void Fade(System.Action mid) => ScreenFader.Get(canvasRoot).Fade(mid);

        void Build()
        {
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            this.scaler = scaler;
            canvasGo.AddComponent<GraphicRaycaster>();

            canvasRoot = (RectTransform)canvasGo.transform;
            safeRoot = UIKit.Fill(canvasGo.transform, "SafeArea");
            ApplySafeArea();

            BuildTopBar();
            BuildToast();
            BuildJobPill();
            joystick = Joystick.Create(safeRoot); // cần điều khiển ông chủ (dưới các bảng)
            sheet = new UpgradeSheet(safeRoot);
            recipe = new RecipePanel(safeRoot);
            route = new RoutePanel(safeRoot);
            prices = new PricePanel(safeRoot);
            tutorial = new Tutorial(safeRoot, () => openImg.rectTransform);
            boss = new BossPanel(safeRoot);
            bankPanel = new BankPanel(safeRoot);
            officePanel = new FarmOfficePanel(safeRoot);
            zonesPanel = new FarmZonesPanel(safeRoot);
            zonePanel = new FarmZonePanel(safeRoot);
            handsPanel = new FarmHandsPanel(safeRoot);
            pickPanel = new WorkerPickPanel(safeRoot);
            storePanel = new FarmStorePanel(safeRoot);
            hrPanel = new HrPanel(safeRoot);
            reportPanel = new DayReportPanel(safeRoot);
            menu = new MainMenu(canvasRoot, tutorial);
        }

        public const float TopBarHeight = 112f;
        /// Vùng an toàn của màn hình (tránh tai thỏ / góc bo) cho các màn hình phủ toàn bộ như menu.
        public RectTransform SafeRoot => safeRoot;

        void BuildTopBar()
        {
            // Nền thanh trên phủ kín cả phần tai thỏ; thế giới chỉ vẽ phía dưới thanh này (camera inset)
            topBarBg = UIKit.Rect(canvasRoot, "TopBarBg", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -TopBarHeight), Vector2.zero);
            UIKit.Image(topBarBg, new Color(0.24f, 0.15f, 0.09f, 1f));
            topBarBg.SetAsFirstSibling(); // nằm dưới nội dung thanh trên
            var line = UIKit.Rect(topBarBg, "Line", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -5), Vector2.zero);
            UIKit.Image(line, new Color(0.98f, 0.66f, 0.12f));

            var bar = UIKit.Rect(safeRoot, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -TopBarHeight), Vector2.zero);

            // Chân dung ông chủ (góc trái): mở Sổ quản lý — doanh thu, chi phí, khách, nhân sự
            var ava = UIKit.Rect(bar, "Boss", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -46), new Vector2(108, 46));
            var ring = UIKit.Image(ava, new Color(0.98f, 0.66f, 0.12f), true);
            UIKit.Image(UIKit.Rect(ava, "Core", Vector2.zero, Vector2.one, new Vector2(5, 5), new Vector2(-5, -5)), UIKit.Parchment, true);
            UIKit.Icon(UIKit.Rect(ava, "Face", Vector2.zero, Vector2.one, new Vector2(12, 6), new Vector2(-12, -8)), Art.Anim("Waiters/Idle")?.frames[0]);
            var bossBtn = ava.gameObject.AddComponent<Button>();
            bossBtn.targetGraphic = ring;
            bossBtn.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); CloseSheet(); boss.Open(); });

            // Tiền + thu nhập/phút
            var money = Pill(bar, "Money", 124, 360);
            UIKit.Icon(UIKit.Rect(money, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, -40), new Vector2(90, 40)), Art.Sprite(UIKit.CashIcon) ?? Art.Sprite("Ui/MoneyIcon"));
            moneyText = UIKit.Text(UIKit.Rect(money, "Text", Vector2.zero, Vector2.one, new Vector2(98, 22), new Vector2(-10, 0)),
                46, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
            // Dòng nhỏ dưới số tiền: chi phí/phút, nợ ngân hàng, cảnh báo phá sản
            debtText = UIKit.Text(UIKit.Rect(money, "Debt", new Vector2(0, 0), new Vector2(1, 0), new Vector2(98, -2), new Vector2(-10, 30)),
                22, TextAnchor.MiddleLeft, new Color(1f, 0.7f, 0.6f), FontStyle.Bold);
            moneyRoot = money;
            // Chạm ô tiền: mở Ngân hàng (nợ, vay, chi phí)
            var moneyHit = UIKit.Image(money, new Color(0, 0, 0, 0));
            var mb = money.gameObject.AddComponent<Button>();
            mb.targetGraphic = moneyHit;
            mb.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); OpenSheet(Bank.I); });
            Economy.BecameBankrupt += OnBankrupt;

            // Đánh giá ngay cạnh ô tiền
            var rating = Pill(bar, "Rating", 500, 210);
            // Huy hiệu vàng (asset UI) + mặt khách hài lòng nằm trên
            UIKit.Icon(UIKit.Rect(rating, "Badge", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, -42), new Vector2(88, 42)), Art.Sprite(UIKit.BadgeIcon));
            UIKit.Icon(UIKit.Rect(rating, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -32), new Vector2(80, 36)),
                Art.Anim("Customer01/Satisfied01")?.frames[0]);
            ratingText = UIKit.Text(UIKit.Rect(rating, "Text", Vector2.zero, Vector2.one, new Vector2(88, 0), new Vector2(-8, 0)),
                38, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);

            // Đồng hồ trong game (mặt trời / trăng · giờ · ngày): chạm để mở bảng Nhân sự; chấm đỏ = có người xin tăng lương
            var clock = Pill(bar, "Clock", 726, 236);
            clockIcon = UIKit.Icon(UIKit.Rect(clock, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, -40), new Vector2(82, 40)), Art.Sprite("Ui/Clock_Sun"));
            clockText = UIKit.Text(UIKit.Rect(clock, "Time", new Vector2(0, 0), new Vector2(1, 1), new Vector2(92, 28), new Vector2(-4, 0)), 38, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
            dayText = UIKit.Text(UIKit.Rect(clock, "Day", new Vector2(0, 0), new Vector2(1, 0), new Vector2(92, 0), new Vector2(-4, 32)), 22, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.6f), FontStyle.Bold);
            var askRt = UIKit.Rect(clock, "Ask", new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -36), new Vector2(92, 0));
            UIKit.Image(askRt, UIKit.Red, true);
            askText = UIKit.Text(UIKit.Fill(askRt, "N"), 22, TextAnchor.MiddleCenter, Color.white);
            var clockBtn = clock.gameObject.AddComponent<Button>();
            clockBtn.targetGraphic = UIKit.Image(clock, new Color(0, 0, 0, 0));
            clockBtn.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); OpenSheet(askText.transform.parent.gameObject.activeSelf ? HrSheet.Pay : GameManager.I.S.atFarm && GameManager.I.S.farmOwned ? HrSheet.Farm : HrSheet.Rest); });

            // Nhạc nền / âm thanh: chỉnh trong màn hình menu (thanh trên gọn, không chồng chữ trên máy màn hình hẹp)

            // Cao điểm + mở/đóng cửa bên phải (đổi ngôn ngữ chỉ có ở màn hình menu)
            var rush = UIKit.Rect(bar, "Rush", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-574, 16), new Vector2(-324, -16));

            var open = UIKit.Rect(bar, "Open", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-314, 16), new Vector2(-124, -16));
            openImg = (Image)UIKit.Button(open, "Ui/Btn_Green", UIKit.Green, ToggleShop, out openText, 30).targetGraphic;
            // Nền bo góc giống các nút khác; chỉ hiện khi đang cao điểm
            rushBg = UIKit.Image(rush, UIKit.Red);
            UIKit.SetSprite(rushBg, "Ui/Btn_Red", UIKit.Red, UIKit.ThinButton);
            rushText = UIKit.Text(UIKit.Fill(rush, "Text"), 32, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);

            // Nút menu: góc trên phải (vị trí quen thuộc của nút cài đặt / tạm dừng, xa vùng ngón cái)
            var help = UIKit.Rect(bar, "Menu", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-104, -38), new Vector2(-28, 38));
            var menuBtn = UIKit.Button(help, "Ui/Btn_Menu", UIKit.Green, () => { if (Owner.I != null && Owner.I.Traveling) return; CloseSheet(); Fade(menu.Open); }, out var helpText, 40);
            var menuImg = (UnityEngine.UI.Image)menuBtn.targetGraphic;
            menuImg.type = UnityEngine.UI.Image.Type.Simple;
            menuImg.preserveAspect = true;
            helpText.text = Art.Sprite("Ui/Btn_Menu") != null ? "" : "≡";
        }

        static RectTransform Pill(RectTransform bar, string name, float x, float width)
        {
            var rt = UIKit.Rect(bar, name, new Vector2(0, 0), new Vector2(0, 1), new Vector2(x, 12), new Vector2(x + width, -12));
            return rt;
        }

        void BuildToast()
        {
            // Thông báo dạng ruy-băng ghép từ asset TitleBox (trái + giữa co giãn + phải) kèm icon theo khu
            toastRt = UIKit.Rect(safeRoot, "Toast", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-470, -230), new Vector2(470, -136));
            var midImg = UIKit.Image(toastRt, UIKit.Wood);
            UIKit.SetSprite(midImg, UIKit.BannerSprite, UIKit.Wood, UIKit.ThinBanner);
            var btn = toastRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = midImg;
            btn.onClick.AddListener(OnToastClick);
            toastIcon = UIKit.Icon(UIKit.Rect(toastRt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, -40), new Vector2(106, 40)), null);
            toastText = UIKit.Text(UIKit.Rect(toastRt, "Text", Vector2.zero, Vector2.one, new Vector2(116, 10), new Vector2(-36, -10)),
                30, TextAnchor.MiddleCenter, UIKit.Parchment, FontStyle.Bold, true);
            var outline = toastText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.4f, 0.1f, 0.02f, 0.8f);
            outline.effectDistance = new Vector2(2, -2);
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastRt.gameObject.SetActive(false);
        }

        void Update()
        {
            ApplySafeArea();
            sheet.Tick();
            recipe.Tick();
            route.Tick();
            prices.Tick();
            bankPanel.Tick();
            officePanel.Tick();
            zonesPanel.Tick();
            zonePanel.Tick();
            handsPanel.Tick();
            pickPanel.Tick();
            storePanel.Tick();
            hrPanel.Tick();
            tutorial.Tick();
            CheckReport();

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0) { refreshTimer = 0.15f; RefreshTexts(); }

            warnTimer -= Time.deltaTime;
            if (warnTimer <= 0) { warnTimer = WarnInterval; CheckBottlenecks(); }

            UpdateToast();
            UpdateSpend();
        }

        /// Báo cáo cuối ngày: tự hiện sau 0:00 khi khách đã về hết và không có bảng nào đang mở.
        void CheckReport()
        {
            var s = GameManager.I.S;
            if (s.reportDay <= 0 || SheetOpen || boss.IsOpen || MenuOpen || tutorial.Active || doorBusy || (Owner.I != null && Owner.I.Traveling)) return;
            if (GameClock.Night(s) && GameClock.Hour(s) < 1.5f && Hall.I != null && Hall.I.HasGuests) return;
            reportPanel.Open();
        }

        /// Ngủ tới 6:00 (màn hình tối dần rồi sáng lại).
        public void Sleep()
        {
            CloseSheet();
            boss.Close();
            Fade(() => { GameClock.Sleep(GameManager.I.S); GameManager.I.Save(); RefreshTexts(); });
        }

        void RefreshClock()
        {
            var s = GameManager.I.S;
            float h = GameClock.Hour(s);
            clockText.text = GameClock.Text(h);
            dayText.text = Loc.F("clock.day", GameClock.Day(s));
            bool day = h >= 6f && h < 18f;
            var icon = Art.Sprite(day ? "Ui/Clock_Sun" : "Ui/Clock_Moon"); // hai hình cùng khung vuông, phần vẽ cao bằng nhau
            if (clockIcon.sprite != icon) { clockIcon.sprite = icon; clockIcon.enabled = icon != null; }
            int asks = 0;
            foreach (var e in s.staff) if (e.asking) asks++;
            askText.transform.parent.gameObject.SetActive(asks > 0);
            askText.text = asks.ToString();
        }

        /// Tiền vừa chi (nhập thùng, nâng cấp...): cộng dồn rồi hiện "-3.6" đỏ dưới ô tiền.
        public void MoneySpend(double amount)
        {
            pendingSpend += amount;
            if (spendTimer <= 0) spendTimer = 0.25f;
        }

        void UpdateSpend()
        {
            if (spendTimer <= 0 || moneyRoot == null) return;
            spendTimer -= Time.unscaledDeltaTime;
            if (spendTimer > 0) return;
            var rt = UIKit.Rect(moneyRoot, "Spend", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-150, -40), new Vector2(-8, 4));
            var t = UIKit.Text(rt, 30, TextAnchor.MiddleRight, new Color(1f, 0.42f, 0.35f), FontStyle.Bold);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.05f, 0.03f, 0.9f);
            t.text = "-" + Fmt.Price(pendingSpend);
            rt.gameObject.AddComponent<UIFloat>();
            pendingSpend = 0;
        }

        /// Mở khoá Farm khi đạt cột mốc (người chơi giỏi cũng được thương lượng hợp đồng thùng thô).
        void CheckFarmUnlock()
        {
            var s = GameManager.I.S;
            if (!s.farmUnlocked && s.milestonesReached >= Economy.FarmUnlockMilestone)
            {
                s.farmUnlocked = true;
                Toast(Loc.T("farm.unlocked"));
                AudioManager.Play("pay");
            }
            else if (!s.farmUnlocked && (Economy.Struggling(s) || s.loanBalance > 0))
            {
                // thiếu vốn / đang nợ: mở ô Farm để đi làm thuê kiếm tiền thay vì vay
                s.farmUnlocked = true;
                Toast(Loc.T("farm.unlocked_work"));
                AudioManager.Play("pay");
            }
        }

        // ----- Chuyển cảnh "cửa gỗ": 2 cánh cửa gỗ khép lại → tấm bảng (icon + chữ) bật ra → đổi bản đồ → cửa mở ra cảnh mới -----
        RectTransform doorL, doorR, doorSign, doorBlock;
        Image doorIcon;
        Text doorText;
        bool doorBusy;
        public bool TravelBusy => doorBusy;

        static Sprite plankSprite;
        /// Ván gỗ dọc (tạo sẵn, lát lặp): các tấm ván màu lệch nhau chút, khe tối giữa các tấm, vân gỗ nhẹ.
        static Sprite Planks
        {
            get
            {
                if (plankSprite != null) return plankSprite;
                const int N = 128, Board = 32;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var px = new Color32[N * N];
                Color[] tones = { new Color(0.56f, 0.36f, 0.2f), new Color(0.6f, 0.39f, 0.22f), new Color(0.53f, 0.34f, 0.19f), new Color(0.58f, 0.38f, 0.21f) };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int bi = x / Board, bx = x % Board;
                        var c = tones[bi % tones.Length];
                        float grain = Mathf.PerlinNoise(x * 0.08f + bi * 7f, y * 0.012f) * 0.12f - 0.06f;
                        c = new Color(c.r + grain, c.g + grain * 0.8f, c.b + grain * 0.6f);
                        if (bx < 3) c *= 0.55f;                       // khe giữa 2 tấm ván
                        else if (bx < 5) c *= 1.12f;                  // mép sáng
                        px[y * N + x] = new Color(c.r, c.g, c.b, 1f);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                plankSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                return plankSprite;
            }
        }

        RectTransform Door(bool left)
        {
            var rt = UIKit.Rect(canvasRoot, left ? "DoorL" : "DoorR", new Vector2(left ? 0 : 0.5f, 0), new Vector2(left ? 0.5f : 1, 1), Vector2.zero, Vector2.zero);
            var img = UIKit.Image(rt, Color.white);
            img.sprite = Planks;
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 0.8f;
            // mép trong tối (2 cánh khép khít ở giữa) + 2 đai sắt ngang
            UIKit.Image(UIKit.Rect(rt, "Edge", new Vector2(left ? 1 : 0, 0), new Vector2(left ? 1 : 0, 1), new Vector2(left ? -12 : 0, 0), new Vector2(left ? 0 : 12, 0)), new Color(0.23f, 0.14f, 0.08f));
            foreach (float y in new[] { 0.22f, 0.78f })
            {
                var band = UIKit.Rect(rt, "Band", new Vector2(0, y), new Vector2(1, y), new Vector2(0, -14), new Vector2(0, 14));
                UIKit.Image(band, new Color(0.3f, 0.27f, 0.26f));
                for (int k = 1; k <= 3; k++) // đinh tán
                {
                    float x = left ? k * 0.25f : 1f - k * 0.25f;
                    UIKit.Image(UIKit.Rect(band, "Rivet", new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(-6, -6), new Vector2(6, 6)), new Color(0.62f, 0.6f, 0.58f), true);
                }
            }
            return rt;
        }

        void BuildDoors()
        {
            doorBlock = UIKit.Fill(canvasRoot, "DoorBlock");
            var block = UIKit.Image(doorBlock, new Color(0, 0, 0, 0)); // chặn bấm trong lúc chuyển cảnh
            doorL = Door(true);
            doorR = Door(false);
            doorSign = UIKit.Rect(canvasRoot, "DoorSign", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -80), new Vector2(330, 80));
            UIKit.Round(UIKit.Image(doorSign, Color.white), new Color(0.23f, 0.14f, 0.08f), 30f);
            UIKit.Round(UIKit.Image(UIKit.Rect(doorSign, "Face", Vector2.zero, Vector2.one, new Vector2(7, 7), new Vector2(-7, -7)), Color.white), UIKit.Parchment, 24f);
            doorIcon = UIKit.Icon(UIKit.Rect(doorSign, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, -54), new Vector2(142, 54)), null);
            doorText = UIKit.Text(UIKit.Rect(doorSign, "Text", Vector2.zero, Vector2.one, new Vector2(160, 10), new Vector2(-30, -10)), 46, TextAnchor.MiddleCenter, UIKit.Ink);
            SetDoors(0f);
            doorBlock.gameObject.SetActive(false);
        }

        /// k = 0: cửa mở hẳn (ngoài màn hình) · 1: khép kín giữa màn hình.
        void SetDoors(float k)
        {
            float w = canvasRoot.rect.width / 2f + 20f;
            float off = -(1f - k) * w;
            doorL.offsetMin = new Vector2(off, 0); doorL.offsetMax = new Vector2(off, 0);
            doorR.offsetMin = new Vector2(-off, 0); doorR.offsetMax = new Vector2(-off, 0);
            doorL.gameObject.SetActive(k > 0.001f);
            doorR.gameObject.SetActive(k > 0.001f);
        }

        /// toFarm: tấm bảng hiện icon bó lúa (đi Farm) hay cửa hàng (về nhà hàng).
        public void Travel(string caption, System.Action mid, bool toFarm = true)
        {
            if (doorL == null) BuildDoors();
            if (doorBusy) return;
            doorText.text = caption;
            doorIcon.sprite = toFarm ? Art.Sprite(IngredientDB.Icon(Ingredient.Wheat)) : Art.Sprite(UIKit.ShopIcon);
            doorIcon.enabled = doorIcon.sprite != null;
            doorBlock.SetAsLastSibling();
            doorL.SetAsLastSibling();
            doorR.SetAsLastSibling();
            doorSign.SetAsLastSibling();
            StartCoroutine(TravelRoutine(mid));
        }

        static float EaseInOut(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
        static float EaseBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

        System.Collections.IEnumerator TravelRoutine(System.Action mid)
        {
            doorBusy = true;
            doorBlock.gameObject.SetActive(true);
            doorSign.localScale = Vector3.zero;
            AudioManager.Play("ui_open", 0.6f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.45f) { SetDoors(EaseInOut(t)); yield return null; }
            SetDoors(1f);
            AudioManager.Play("ui_toggle", 0.7f); // cửa khép "cạch"
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.28f) { doorSign.localScale = Vector3.one * EaseBack(Mathf.Clamp01(t)); yield return null; }
            doorSign.localScale = Vector3.one;
            mid?.Invoke(); // đổi bản đồ khi cửa đang khép
            yield return new WaitForSecondsRealtime(0.55f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.18f) { doorSign.localScale = Vector3.one * (1f - t); yield return null; }
            doorSign.localScale = Vector3.zero;
            AudioManager.Play("ui_open", 0.5f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.45f) { SetDoors(1f - EaseInOut(t)); yield return null; }
            SetDoors(0f);
            doorBlock.gameObject.SetActive(false);
            doorBusy = false;
        }
        void ToggleShop()
        {
            var s = GameManager.I.S;
            if (GameClock.CanSleep(s)) { AudioManager.Play("ui_toggle"); Sleep(); return; }
            if (Economy.Bankrupt(s)) { Toast(Loc.T("bank.closed_bankrupt"), Zone.Hall); OpenSheet(Bank.I); return; }
            s.shopClosed = !s.shopClosed;
            AudioManager.Play("ui_toggle");
            Toast(Loc.T(s.shopClosed ? "ui.shop_closed_toast" : "ui.shop_open_toast"), Zone.Hall);
            RefreshTexts();
        }

        void RefreshTexts()
        {
            var gm = GameManager.I;
            var s = gm.S;
            moneyText.text = Fmt.Num(s.money);
            moneyText.color = s.money < 0 ? new Color(1f, 0.45f, 0.4f) : Color.white;
            debtText.text = Economy.Bankrupt(s) ? Loc.T("bank.bankrupt_short")
                : s.money < 0 ? Loc.F("bank.minus_short", Mathf.CeilToInt(Economy.DebtHoursLeft(s)))
                : Economy.Struggling(s) ? Loc.T("bank.warn_short")
                : s.loanBalance > 0 ? Loc.F("bank.debt_short", Fmt.Num(s.loanBalance))
                : Loc.F("bank.upkeep_short", Fmt.Price(Economy.DayCost(s)));
            RefreshClock();
            ratingText.text = s.rating.ToString("0.0") + "/5";


            rushText.text = !gm.Taking ? "" : gm.InRush ? Loc.F("rush.now", Fmt.Time(GameClock.RushLeft(s))) : Loc.F("rush.in", GameClock.Text(GameClock.NextRush(s)));
            rushBg.enabled = gm.InRush;

            boss.Refresh();
            // Nút hiện trạng thái hiện tại: xanh "Đang mở" / đỏ "Đã đóng" — chạm để đổi
            // Ban đêm không còn việc: nút này thành "Ngủ tới 6:00"
            bool sleep = GameClock.CanSleep(s);
            openText.text = Loc.T(sleep ? "ui.sleep" : s.shopClosed ? "ui.shop_closed" : "ui.shop_open");
            UIKit.SetSprite(openImg, sleep ? "Ui/Btn_Yellow" : s.shopClosed ? "Ui/Btn_Red" : "Ui/Btn_Green", sleep ? UIKit.Yellow : s.shopClosed ? UIKit.Red : UIKit.Green);
            RefreshJobPill();
            CheckFarmUnlock();
        }

        // Phát hiện nút thắt theo thời gian thực (Docs mục 6.5).
        void CheckBottlenecks()
        {
            var orders = OrderSystem.I;
            if (orders == null) return;
            var s = GameManager.I.S;
            for (int i = 0; i < 3; i++) zoneWarn[i] = false;

            bool starving = false;
            if (World.I != null) foreach (var c in World.I.Counters) starving |= c.Starving;
            Warn("warn.no_ingredient", Zone.Line, starving);
            Warn("warn.kitchen_jam", Zone.Kitchen, orders.CountPending() >= 5);
            Warn("warn.store_full", Zone.Line, Warehouse.I != null && Warehouse.I.Full);
            // Chỉ cảnh báo khi thật sự thiếu: món chờ mà không còn bồi bàn rảnh; hàng chờ dài mà hết ghế trống
            Warn("warn.need_waiter", Zone.Hall, orders.CountReadyUnclaimed() >= 3 && Waiter.IdleCount() == 0);
            // có khách mà cả quán không ai trong ca phục vụ
            Warn("warn.no_chef", Zone.Hall, s.chefs.Count > 0 && GameManager.I.Taking && !s.chefs.Exists(d => Crew.OnShift(s, "chef:" + d)));
            Warn("warn.no_shift", Zone.Hall, s.waiterCount > 0 && GameManager.I.Taking && Waiter.All.TrueForAll(w => w == null || !w.Due));
            Warn("warn.need_tables", Zone.Hall, Hall.I != null && Hall.I.QueueCount >= Balance.QueueCap - 1 && Hall.I.FreeSeatCount == 0);
        }

        void Warn(string key, Zone zone, bool active)
        {
            if (!active) return;
            zoneWarn[(int)zone] = true;
            if (warnLast.TryGetValue(key, out var t) && Time.time - t < WarnCooldown) return;
            warnLast[key] = Time.time;
            Toast("! " + Loc.T(key), zone);
        }

        public bool MenuOpen => menu != null && menu.IsOpen;
        public bool SheetOpen => (sheet != null && sheet.IsOpen) || (bankPanel != null && bankPanel.IsOpen) || (officePanel != null && officePanel.IsOpen)
            || (zonesPanel != null && (zonesPanel.IsOpen || zonePanel.IsOpen || handsPanel.IsOpen || pickPanel.IsOpen || storePanel.IsOpen || hrPanel.IsOpen || reportPanel.IsOpen));
        HrPanel hrPanel;
        DayReportPanel reportPanel;
        BankPanel bankPanel;
        FarmOfficePanel officePanel;
        FarmZonesPanel zonesPanel;
        FarmZonePanel zonePanel;
        FarmHandsPanel handsPanel;
        WorkerPickPanel pickPanel;
        FarmStorePanel storePanel;

        void CloseFarmPanels()
        {
            zonesPanel.Close();
            zonePanel.Close();
            handsPanel.Close();
            pickPanel.Close();
            storePanel.Close();
            hrPanel.Close();
            reportPanel.Close();
        }

        /// Bảng chọn người làm cho một khu Farm; back: mở lại bảng trước khi thuê xong.
        public void OpenWorkerPick(int zone, System.Action back)
        {
            CloseSheet();
            pickPanel.Open(zone, back);
            AudioManager.Play("ui_open", 0.6f);
        }

        // ----- Icon làm thuê ở Farm (góc trái, dưới thanh trên): bấm vào mở popup Lương / Tay nghề / Cảnh cáo -----
        RectTransform jobPill, jobNudge;
        Image jobRing;
        Text jobWage, jobBadge, jobIdle;
        JobPopup jobPopup;
        public bool JobPopupOpen => jobPopup != null && jobPopup.IsOpen;
        /// Mở bảng lương / trạng thái làm thuê ở Farm.
        public void OpenJobPopup() => jobPopup?.Open();

        void BuildJobPill()
        {
            const float S = 112f;
            jobPill = UIKit.Rect(safeRoot, "JobIcon", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -TopBarHeight - 14 - S), new Vector2(18 + S, -TopBarHeight - 14));
            // vòng cam (đỏ nhấp nháy khi đang bỏ việc) + lõi gỗ tối + icon túi tiền
            jobRing = UIKit.Image(jobPill, new Color(0.98f, 0.66f, 0.12f), true);
            UIKit.Image(UIKit.Rect(jobPill, "Core", Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6)), new Color(0.24f, 0.14f, 0.08f), true);
            UIKit.Icon(UIKit.Rect(jobPill, "Icon", Vector2.zero, Vector2.one, new Vector2(20, 26), new Vector2(-20, -14)), Art.Sprite(UIKit.CoinIcon));
            // nhãn lương chờ lĩnh dưới icon
            var tag = UIKit.Rect(jobPill, "Wage", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-62, -22), new Vector2(62, 20));
            UIKit.SetSprite(UIKit.Image(tag, new Color(0.24f, 0.14f, 0.08f)), UIKit.RowSprite, new Color(0.24f, 0.14f, 0.08f), UIKit.ThinRow);
            tag.GetComponent<Image>().color = new Color(0.36f, 0.22f, 0.12f);
            jobWage = UIKit.Text(UIKit.Rect(tag, "T", Vector2.zero, Vector2.one, new Vector2(6, 2), new Vector2(-6, -2)), 28, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f));
            // chấm đỏ số cảnh cáo (góc trên phải)
            var badge = UIKit.Rect(jobPill, "Warn", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(14, 14));
            UIKit.Image(badge, UIKit.Red, true);
            jobBadge = UIKit.Text(UIKit.Fill(badge, "T"), 28, TextAnchor.MiddleCenter, Color.white);
            // nhắc ngắn bên phải icon khi đang bỏ việc lâu
            jobNudge = UIKit.Rect(jobPill, "Nudge", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(16, -32), new Vector2(456, 32));
            UIKit.SetSprite(UIKit.Image(jobNudge, new Color(0.55f, 0.12f, 0.08f, 0.92f)), UIKit.RowSprite, new Color(0.55f, 0.12f, 0.08f, 0.92f), UIKit.ThinRow);
            jobNudge.GetComponent<Image>().color = new Color(1f, 0.55f, 0.5f);
            jobIdle = UIKit.Text(UIKit.Rect(jobNudge, "T", Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4)), 28, TextAnchor.MiddleCenter, Color.white);
            jobIdle.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.05f, 0.02f, 0.9f);

            var btn = jobPill.gameObject.AddComponent<Button>();
            btn.targetGraphic = jobRing;
            btn.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); jobPopup.Open(); });
            jobPill.gameObject.SetActive(false);
            jobPopup = new JobPopup(canvasRoot);
        }

        void RefreshJobPill()
        {
            if (jobPill == null) return;
            var s = GameManager.I.S;
            bool show = s.atFarm && s.farmJob >= 0;
            if (jobPill.gameObject.activeSelf != show) jobPill.gameObject.SetActive(show);
            if (!s.atFarm && jobPopup.IsOpen) jobPopup.Close();
            jobPopup.Refresh();
            if (!show) return;
            jobWage.text = Fmt.Price(s.farmWageOwed);
            jobBadge.transform.parent.gameObject.SetActive(s.farmWarnings > 0);
            jobBadge.text = s.farmWarnings.ToString();
            bool slow = FarmJob.Idle > FarmJob.IdleLimit * 0.5f;
            jobNudge.gameObject.SetActive(slow);
            if (slow) jobIdle.text = Loc.F("job.hud_idle", Mathf.CeilToInt(FarmJob.IdleLimit - FarmJob.Idle));
            float pulse = slow ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            jobRing.color = Color.Lerp(new Color(0.98f, 0.66f, 0.12f), new Color(0.95f, 0.2f, 0.15f), pulse);
            float sc = slow ? 1f + 0.06f * pulse : 1f;
            jobPill.localScale = new Vector3(sc, sc, 1);
            jobPopup.Refresh();
        }        public void Toast(string msg, Zone? zone = null)
        {
            AudioManager.Play(msg == Loc.T("ui.not_enough") ? "ui_error" : "ui_toast", 0.7f, 0.25f);
            if (toastRt == null || toastRt.gameObject.activeSelf)
            {
                if (toastQueue.Count < 4) toastQueue.Enqueue(new KeyValuePair<string, Zone?>(msg, zone));
                return;
            }
            toastText.text = msg;
            toastZone = zone;
            // Icon theo khu: nguyên liệu / đầu bếp / khách giận; thông báo chung dùng icon tiền
            var icon = zone == Zone.Line ? Art.Sprite(IngredientDB.Icon(Ingredient.Flour))
                : zone == Zone.Kitchen ? Art.Anim("Chef/Cooking")?.frames[0]
                : zone == Zone.Hall ? Art.Anim("Customer01/Angry01")?.frames[0]
                : Art.Sprite(UIKit.CashIcon);
            toastIcon.sprite = icon;
            toastIcon.enabled = icon != null;
            toastTimer = ToastTime;
            toastRt.gameObject.SetActive(true);
        }

        void UpdateToast()
        {
            if (!toastRt.gameObject.activeSelf)
            {
                if (toastQueue.Count > 0)
                {
                    var next = toastQueue.Dequeue();
                    Toast(next.Key, next.Value);
                }
                return;
            }
            toastTimer -= Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.4f);
            if (toastTimer <= 0) toastRt.gameObject.SetActive(false);
        }

        void OnToastClick()
        {
            if (toastZone.HasValue) Focus(toastZone.Value);
            toastTimer = Mathf.Min(toastTimer, 0.4f);
        }

        void Focus(Zone z)
        {
            AudioManager.Play("ui_tab", 0.5f);
            CameraController.I?.Focus(z);
        }

        public void OpenRoute(int junction)
        {
            CloseSheet();
            AudioManager.Play("ui_open", 0.6f);
            route.Open(junction);
        }

        public void OpenPrices()
        {
            CloseSheet();
            AudioManager.Play("ui_open", 0.6f);
            prices.Open();
        }

        public void OpenSheet(ISelectable s)
        {
            prices.Close();
            route.Close();
            recipe.Close();
            bankPanel.Close();
            officePanel.Close();
            CloseFarmPanels();
            // Ngân hàng, Văn phòng Farm và các bảng Farm dùng bảng dạng thẻ / lưới, còn lại dùng bảng danh sách
            if (s is Bank) { sheet.Close(); bankPanel.Open(); }
            else if (s is FarmOffice) { sheet.Close(); officePanel.Open(); }
            else if (s is FarmZonesSheet) { sheet.Close(); zonesPanel.Open(); }
            else if (s is FarmZoneSheet zs) { sheet.Close(); zonePanel.Open(zs.zone); }
            else if (s is FarmHandsSheet) { sheet.Close(); handsPanel.Open(); }
            else if (s is FarmStoreSheet) { sheet.Close(); storePanel.Open(); }
            else if (s is HrSheet hs) { sheet.Close(); hrPanel.Open(hs.tab); }
            else sheet.Open(s);
            AudioManager.Play("ui_open", 0.6f);
        }

        public void OpenRecipe(MachineSlot m)
        {
            prices.Close();
            route.Close();
            sheet.Close();
            recipe.Open(m);
            AudioManager.Play("ui_open", 0.6f);
        }

        public void CloseSheet()
        {
            sheet.Close();
            bankPanel.Close();
            officePanel.Close();
            CloseFarmPanels();
            recipe.Close();
            route.Close();
            prices.Close();
        }

        Vector2 lastScreen;

        /// Vùng an toàn (tránh tai thỏ / thanh home) đã kiểm tra hợp lệ: một số máy / Simulator trả về vùng sai
        /// (theo hướng màn hình cũ, vượt ra ngoài màn hình, quá nhỏ) → khi đó dùng cả màn hình, cắt bớt cho nằm gọn trong màn.
        static Rect SafeRect()
        {
            var full = new Rect(0, 0, Screen.width, Screen.height);
            var sa = Screen.safeArea;
            if (sa.width < Screen.width * 0.6f || sa.height < Screen.height * 0.6f) return full;
            float x0 = Mathf.Clamp(sa.xMin, 0, Screen.width), y0 = Mathf.Clamp(sa.yMin, 0, Screen.height);
            float x1 = Mathf.Clamp(sa.xMax, x0, Screen.width), y1 = Mathf.Clamp(sa.yMax, y0, Screen.height);
            // thanh home ở mép dưới khi màn ngang chỉ cần chừa ít: không để nó đẩy cả giao diện lên
            y0 = Mathf.Min(y0, Screen.height * 0.04f);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        void ApplySafeArea()
        {
            if (Screen.width == 0) return;
            // Co giãn theo màn hình: màn rộng (điện thoại ≥ 16:9) khớp theo chiều cao; màn vuông hơn (tablet 4:3, 16:10)
            // khớp theo chiều rộng để bố cục 1920 điểm luôn vừa ngang, không chồng lên nhau
            float aspect = (float)Screen.width / Screen.height;
            float match = aspect >= 16f / 9f - 0.01f ? 1f : 0f;
            if (scaler != null && !Mathf.Approximately(scaler.matchWidthOrHeight, match))
            {
                scaler.matchWidthOrHeight = match;
                lastInset = -1f;
            }
            var sa = SafeRect();
            var screen = new Vector2(Screen.width, Screen.height);
            if (sa != lastSafe || screen != lastScreen)
            {
                // đổi máy / xoay màn hình / đổi thiết bị trong Simulator: tính lại vùng an toàn
                lastSafe = sa;
                lastScreen = screen;
                safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
                safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
                safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
                lastInset = -1f;
            }
            if (topBarBg == null || canvasRoot.rect.height <= 0) return;

            // Thanh trên cố định: camera chỉ vẽ phần màn hình phía dưới thanh
            float canvasH = canvasRoot.rect.height;
            float notch = (Screen.height - sa.yMax) / Screen.height * canvasH;
            float inset = (notch + TopBarHeight) / canvasH;
            if (Mathf.Approximately(inset, lastInset)) return;
            lastInset = inset;
            topBarBg.offsetMin = new Vector2(0, -(notch + TopBarHeight));
            CameraController.I?.SetTopInset(inset);
        }
    }
}

namespace PanPastry
{
    /// Chữ UI bay lên rồi mờ dần (số tiền cộng thêm).
    public class UIFloat : MonoBehaviour
    {
        const float Life = 1.1f;
        float t;
        RectTransform rt;
        UnityEngine.UI.Text text;

        void Start()
        {
            rt = (RectTransform)transform;
            text = GetComponent<UnityEngine.UI.Text>();
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            rt.anchoredPosition += new Vector2(0, 60f * Time.unscaledDeltaTime);
            var c = text.color;
            text.color = new Color(c.r, c.g, c.b, 1f - t / Life);
            if (t >= Life) Destroy(gameObject);
        }
    }
}
