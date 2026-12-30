using System;
using UnityEngine;
using UnityEngine.UI;

namespace PanPastry
{
    /// Bảng tài khoản (theo bản phác), 2 cột cho màn hình ngang.
    /// • Chưa đăng nhập: trái = lời chào + nhân viên vẫy chào + "đang chơi khách"; phải = nút Apple · Google · Email,
    ///   "hoặc dùng tên đăng nhập", chọn Đăng nhập / Tạo mới (chữ gạch chân), 2 ô nhập ("Quên?" nằm trong ô mật khẩu), nút vàng.
    /// • Đã đăng nhập: trái = ảnh đại diện, tên quán, kiểu tài khoản, nhãn đồng bộ, đổi tên quán, Đăng xuất;
    ///   phải = Bảo mật: các hàng bấm để mở (Đổi mật khẩu, Liên kết email), "Xoá tài khoản" chữ đỏ nhỏ ở góc.
    /// Dòng thông báo cuối bảng chỉ hiện khi có gì cần báo (lỗi kèm bước tiếp theo, đang kết nối, thành công).
    public class AccountPanel
    {
        const float W = 1360f, H = 880f, Pad = 56f;
        const int FontField = 34, FontButton = 34;
        const int UserMax = 16, PassMax = 32;
        const float ShowW = 112f; // chữ "Hiện / Ẩn" ở mép phải ô mật khẩu
        static readonly Color OkColor = new Color(0.62f, 1f, 0.5f), ErrColor = new Color(1f, 0.6f, 0.5f), InfoColor = new Color(1f, 0.88f, 0.6f);
        static readonly Color Light = new Color(1f, 0.95f, 0.86f), Gold = new Color(1f, 0.8f, 0.35f), Faded = new Color(0.86f, 0.72f, 0.55f);

        enum Sec { None, ChangePass, Delete }

        readonly RectTransform root, panel;
        readonly Text msg;
        readonly RectTransform msgRt, divider;
        // chưa đăng nhập
        readonly RectTransform helloTitle, helloSub, helloArt, guestRow, socialRt, orRow, tabLogin, tabReg, tabLine, forgotRt, actionRt, passHint;
        readonly Text helloTitleText, helloSubText, guestText, socialText, orText, tabLoginText, tabRegText, forgotText, actionText, passHintText;
        // đã đăng nhập
        readonly RectTransform avatar, nameRt, typeRt, syncRt, shopLabel, saveRt, logoutRt, securityLabel, rowChange, rowLink, rowManage, manageNoteRt, cancelRt, confirmRt, deleteRt;
        readonly Text nameText, typeText, syncText, shopLabelText, saveText, logoutText, securityText, rowChangeText, rowLinkText, rowLinkHint, rowManageText, manageNoteText, cancelText, confirmText, deleteText;
        readonly Image syncBg, confirmImg;
        readonly InputField user, pass, shop;
        readonly Image userBg, passBg, shopBg, userIcon, passIcon;
        static readonly Color IconInk = new Color(0.55f, 0.36f, 0.2f);
        readonly Color fieldColor;
        readonly Text userShow, passShow; // nút hiện / ẩn mật khẩu trong ô
        bool showPass, userIsPass;       // userIsPass: ô trên đang là "mật khẩu hiện tại"
        bool registerMode;
        Sec sec;

        public AccountPanel(Transform parent)
        {
            root = UIKit.Fill(parent, "Account");
            UIKit.DimFill(root); // nền tối mờ phủ kín màn hình: tập trung vào bảng
            panel = UIKit.Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-W / 2, -H / 2), new Vector2(W / 2, H / 2));
            UIKit.SetSprite(UIKit.Image(panel, UIKit.Wood), UIKit.PanelSprite, UIKit.Wood, UIKit.ThinPanel);
            divider = R("Divider");
            UIKit.Image(divider, new Color(1f, 0.9f, 0.7f, 0.22f));

            // ----- chưa đăng nhập: cột trái (lời chào) -----
            helloTitle = R("HelloTitle");
            helloTitleText = UIKit.Text(helloTitle, 60, TextAnchor.MiddleCenter, Light);
            helloTitleText.gameObject.AddComponent<Outline>().effectColor = new Color(0.23f, 0.14f, 0.08f, 0.9f);
            helloSub = R("HelloSub");
            helloSubText = UIKit.Text(helloSub, 28, TextAnchor.MiddleCenter, Gold);
            helloArt = R("HelloArt");
            UIKit.Icon(helloArt, Art.Anim("Waiters/Idle")?.frames[0]);
            guestRow = R("Guest");
            UIKit.SetSprite(UIKit.Image(guestRow, UIKit.Parchment), UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            guestText = UIKit.Text(UIKit.Rect(guestRow, "T", Vector2.zero, Vector2.one, new Vector2(18, 4), new Vector2(-18, -4)), 24, TextAnchor.MiddleCenter, UIKit.Ink);

            // ----- chưa đăng nhập: cột phải -----
            socialRt = R("Social");
            UIKit.Button(socialRt, "Ui/Btn_Green", UIKit.Green, LoginSocial, out socialText, 40);
            orRow = R("Or");
            UIKit.Image(UIKit.Rect(orRow, "L", new Vector2(0, 0.5f), new Vector2(0.2f, 0.5f), new Vector2(0, -2), new Vector2(0, 2)), new Color(1f, 0.9f, 0.7f, 0.3f));
            UIKit.Image(UIKit.Rect(orRow, "R", new Vector2(0.8f, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -2), new Vector2(0, 2)), new Color(1f, 0.9f, 0.7f, 0.3f));
            orText = UIKit.Text(UIKit.Rect(orRow, "T", new Vector2(0.2f, 0), new Vector2(0.8f, 1), Vector2.zero, Vector2.zero), 26, TextAnchor.MiddleCenter, Faded);
            // chọn chế độ: chữ có gạch chân vàng (không giống nút bấm)
            tabLogin = TextTab("TabLogin", false, out tabLoginText);
            tabReg = TextTab("TabRegister", true, out tabRegText);
            tabLine = R("TabLine");
            UIKit.Image(tabLine, new Color(0.98f, 0.66f, 0.12f));

            user = Field("User", false, "acc.user", UserMax, out userBg, out userIcon);
            pass = Field("Pass", true, "acc.pass", PassMax, out passBg, out passIcon);
            fieldColor = userBg.color;
            userShow = ShowButton(user);
            passShow = ShowButton(pass);
            // "Quên?" nằm trong ô mật khẩu, bên trái chữ "Hiện"
            forgotRt = UIKit.Rect(pass.transform, "Forgot", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-ShowW - 122, 6), new Vector2(-ShowW - 6, -6));
            forgotText = UIKit.Text(forgotRt, 26, TextAnchor.MiddleRight, new Color(0.69f, 0.42f, 0.16f));
            forgotText.raycastTarget = true;
            var fb = forgotRt.gameObject.AddComponent<Button>();
            fb.targetGraphic = forgotText;
            fb.onClick.AddListener(ShowForgot);
            passHint = R("PassHint");
            passHintText = UIKit.Text(passHint, 24, TextAnchor.MiddleLeft, Faded);
            shop = Field("Shop", false, "acc.shop", AccountManager.ShopNameMax, out shopBg, out var shopIcon);
            shopIcon.sprite = Art.Sprite(UIKit.ShopIcon);
            shopIcon.color = Color.white;
            shopIcon.enabled = shopIcon.sprite != null;
            actionRt = R("Action");
            UIKit.Button(actionRt, "Ui/Btn_Yellow", UIKit.Yellow, Action, out actionText, FontButton);

            // ----- đã đăng nhập: hồ sơ -----
            avatar = R("Avatar");
            UIKit.Image(avatar, new Color(0.98f, 0.66f, 0.12f), true);
            UIKit.Image(UIKit.Rect(avatar, "Core", Vector2.zero, Vector2.one, new Vector2(7, 7), new Vector2(-7, -7)), UIKit.Parchment, true);
            UIKit.Icon(UIKit.Rect(avatar, "Face", Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -10)), Art.Anim("Waiters/Idle")?.frames[0]);
            nameRt = R("Name");
            nameText = UIKit.Text(nameRt, 46, TextAnchor.MiddleLeft, Light);
            nameText.gameObject.AddComponent<Outline>().effectColor = new Color(0.23f, 0.14f, 0.08f, 0.9f);
            typeRt = R("Type");
            typeText = UIKit.Text(typeRt, 24, TextAnchor.MiddleLeft, Gold);
            syncRt = R("Sync");
            syncBg = UIKit.Image(syncRt, new Color(0.18f, 0.42f, 0.18f));
            syncText = UIKit.Text(UIKit.Rect(syncRt, "T", Vector2.zero, Vector2.one, new Vector2(12, 2), new Vector2(-12, -2)), 22, TextAnchor.MiddleCenter, new Color(0.85f, 0.96f, 0.78f));
            shopLabel = R("ShopLabel");
            shopLabelText = UIKit.Text(shopLabel, 24, TextAnchor.MiddleLeft, Faded);
            saveRt = R("SaveShop");
            UIKit.Button(saveRt, "Ui/Btn_Yellow", UIKit.Yellow, SaveShop, out saveText, FontButton);
            logoutRt = R("Logout");
            UIKit.Button(logoutRt, "Ui/Btn_Gray", UIKit.Gray, AccountManager.Logout, out logoutText, FontButton);

            // ----- đã đăng nhập: bảo mật -----
            securityLabel = R("Security");
            securityText = UIKit.Text(securityLabel, 34, TextAnchor.MiddleLeft, Gold);
            rowChange = RowButton("RowChange", UIKit.Glyph("lock"), () => Open(Sec.ChangePass), out rowChangeText, out _);
            rowLink = RowButton("RowLink", UIKit.Glyph("mail"), LinkEmail, out rowLinkText, out rowLinkHint);
            rowManage = RowButton("RowManage", UIKit.Glyph("lock"), ManageUnity, out rowManageText, out _);
            manageNoteRt = R("ManageNote");
            manageNoteText = UIKit.Text(manageNoteRt, 24, TextAnchor.UpperLeft, Faded, FontStyle.Bold, true);
            cancelRt = R("Cancel");
            UIKit.Button(cancelRt, "Ui/Btn_Gray", UIKit.Gray, () => Open(Sec.None), out cancelText, 30);
            confirmRt = R("Confirm");
            confirmImg = (Image)UIKit.Button(confirmRt, "Ui/Btn_Yellow", UIKit.Yellow, Confirm, out confirmText, 30).targetGraphic;
            // "Xoá tài khoản": chữ đỏ nhỏ có gạch chân ở góc (khó bấm nhầm)
            deleteRt = R("Delete");
            deleteText = UIKit.Text(deleteRt, 26, TextAnchor.MiddleRight, new Color(1f, 0.6f, 0.52f));
            deleteText.raycastTarget = true;
            var db = deleteRt.gameObject.AddComponent<Button>();
            db.targetGraphic = deleteText;
            db.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); Open(Sec.Delete); });
            UIKit.Image(UIKit.Rect(deleteRt, "Underline", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-200, 6), new Vector2(0, 8)), new Color(1f, 0.6f, 0.52f));

            // ----- dòng thông báo (chỉ hiện khi có nội dung) -----
            msgRt = R("Message");
            var msgBg = UIKit.Image(msgRt, new Color(0.12f, 0.07f, 0.04f, 0.45f));
            UIKit.SetSprite(msgBg, UIKit.RowSprite, msgBg.color, UIKit.ThinRow);
            msgBg.color = new Color(0.12f, 0.07f, 0.04f, 0.45f);
            msg = UIKit.Text(UIKit.Rect(msgRt, "T", Vector2.zero, Vector2.one, new Vector2(24, 6), new Vector2(-24, -6)),
                28, TextAnchor.MiddleCenter, InfoColor, FontStyle.Bold, true);

            const float cs = 66f, ci = 16f;
            var close = UIKit.Rect(panel, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-cs / 2 - ci, -cs / 2 - ci), new Vector2(cs / 2 - ci, cs / 2 - ci));
            var closeBtn = UIKit.Button(close, UIKit.CloseIcon, UIKit.Red, Close, out var x, 40);
            ((Image)closeBtn.targetGraphic).preserveAspect = true;
            x.text = Art.Sprite(UIKit.CloseIcon) != null ? "" : "X";
            root.gameObject.SetActive(false);
        }

        // ---------- dựng khung ----------

        /// Ô mới neo góc trên-trái của bảng (vị trí đặt lại mỗi lần mở bằng Place).
        RectTransform R(string name) => UIKit.Rect(panel, name, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);

        RectTransform TextTab(string name, bool register, out Text label)
        {
            var rt = R(name);
            label = UIKit.Text(rt, 32, TextAnchor.MiddleLeft, Light);
            label.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = label;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); SetMode(register); });
            return rt;
        }

        /// Hàng bấm được: thẻ giấy, icon trái, chữ, bên phải dấu › hoặc ghi chú nhỏ.
        RectTransform RowButton(string name, Sprite icon, Action onClick, out Text label, out Text right)
        {
            var rt = R(name);
            var bg = UIKit.Image(rt, UIKit.Parchment);
            UIKit.SetSprite(bg, UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); onClick(); });
            UIKit.Icon(UIKit.Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, -26), new Vector2(74, 26)), icon).color = IconInk;
            label = UIKit.Text(UIKit.Rect(rt, "Label", new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(92, 4), new Vector2(0, -4)), 32, TextAnchor.MiddleLeft, UIKit.Ink);
            right = UIKit.Text(UIKit.Rect(rt, "Right", new Vector2(0.55f, 0), new Vector2(1, 1), new Vector2(0, 4), new Vector2(-24, -4)), 24, TextAnchor.MiddleRight, new Color(0.69f, 0.42f, 0.16f));
            right.text = "›";
            return rt;
        }

        InputField Field(string name, bool password, string placeholderKey, int limit, out Image bg, out Image icon)
        {
            var rt = R(name);
            bg = UIKit.Image(rt, UIKit.Parchment);
            UIKit.SetSprite(bg, UIKit.RowSprite, UIKit.Parchment, UIKit.ThinRow);
            // icon nhỏ bên trái ô (người / khoá / cửa hàng)
            icon = UIKit.Icon(UIKit.Rect(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, -22), new Vector2(64, 22)), UIKit.Glyph(password ? "lock" : "user"));
            icon.color = IconInk;
            var text = UIKit.Text(UIKit.Rect(rt, "Text", Vector2.zero, Vector2.one, new Vector2(78, 8), new Vector2(-26, -8)),
                FontField, TextAnchor.MiddleLeft, UIKit.Ink, FontStyle.Bold, false);
            // ô nhập cần chữ thường (không tự co) để con trỏ đúng vị trí
            var fit = text.GetComponent<AutoFitText>();
            if (fit != null) UnityEngine.Object.Destroy(fit);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.supportRichText = false;
            if (text is UpperText ut) ut.Upper = false; // ô nhập: giữ đúng chữ người chơi gõ
            var ph = UIKit.Text(UIKit.Rect(rt, "Placeholder", Vector2.zero, Vector2.one, new Vector2(78, 8), new Vector2(-26, -8)),
                30, TextAnchor.MiddleLeft, new Color(0.45f, 0.35f, 0.28f, 0.7f), FontStyle.Bold, false);
            ph.gameObject.AddComponent<LocText>().key = placeholderKey;
            var f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = bg;
            f.textComponent = text;
            f.placeholder = ph;
            f.characterLimit = limit;
            f.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Standard;
            f.lineType = InputField.LineType.SingleLine;
            var img = bg;
            f.onValueChanged.AddListener(_ => img.color = fieldColor); // sửa ô thì bỏ tô đỏ
            return f;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.gameObject.SetActive(true);
            rt.offsetMin = new Vector2(x, -y - h);
            rt.offsetMax = new Vector2(x + w, -y);
        }

        static void Place(Component c, float x, float y, float w, float h) => Place((RectTransform)c.transform, x, y, w, h);

        static void SetPlaceholder(InputField f, string key)
        {
            var lt = f.placeholder != null ? f.placeholder.GetComponent<LocText>() : null;
            if (lt != null) lt.key = key;
            if (f.placeholder is Text t) t.text = Loc.T(key);
        }

        /// Ô tên đăng nhập dùng lại làm ô "mật khẩu hiện tại": đổi cả giới hạn độ dài, không thì mật khẩu dài hơn 16 ký tự bị cắt mất.
        void SetUserField(bool password)
        {
            userIsPass = password;
            user.characterLimit = password ? PassMax : UserMax;
        }

        /// Chữ bấm được "Hiện / Ẩn" ở mép phải ô mật khẩu, cùng kiểu với "Quên?".
        Text ShowButton(InputField f)
        {
            var rt = UIKit.Rect(f.transform, "Show", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-ShowW + 6, 6), new Vector2(-24, -6));
            var t = UIKit.Text(rt, 26, TextAnchor.MiddleRight, new Color(0.69f, 0.42f, 0.16f));
            t.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            b.onClick.AddListener(() => { AudioManager.Play("ui_click", 0.6f); showPass = !showPass; ApplyShow(); });
            return t;
        }

        /// Hiện / che chữ trong các ô mật khẩu; chữ gõ vào chừa chỗ cho "Hiện" và "Quên?".
        void ApplyShow()
        {
            var type = showPass ? InputField.ContentType.Standard : InputField.ContentType.Password;
            userShow.text = passShow.text = Loc.T(showPass ? "acc.hide" : "acc.show");
            userShow.gameObject.SetActive(userIsPass);
            user.contentType = userIsPass ? type : InputField.ContentType.Standard;
            pass.contentType = type;
            Inset(user, userIsPass ? ShowW : 26f);
            Inset(pass, forgotRt.gameObject.activeSelf ? ShowW + 130f : ShowW);
        }

        static void Inset(InputField f, float right)
        {
            var max = new Vector2(-right, -8);
            f.textComponent.rectTransform.offsetMax = max;
            f.placeholder.rectTransform.offsetMax = max;
            f.ForceLabelUpdate();
        }

        // ---------- bố cục ----------

        void Layout()
        {
            foreach (Transform c in panel)
                if (c.name != "Close" && c.name != "Message") c.gameObject.SetActive(false);
            contentBottom = AccountManager.LoggedIn ? LayoutProfile() : LayoutGuest();
            ApplyShow();
            Resize();
        }

        float contentBottom;

        /// Khung vừa khít nội dung (lề trên = lề dưới) → nội dung luôn nằm giữa theo chiều dọc; có thông báo thì khung dài thêm một dòng.
        void Resize()
        {
            bool hasMsg = !string.IsNullOrEmpty(msg.text);
            const float Top = 64f;
            float h = contentBottom + (hasMsg ? 24 + 80 : 0) + Top;
            Place(msgRt, Pad, contentBottom + 24, W - 2 * Pad, 80);
            msgRt.gameObject.SetActive(hasMsg); // trống thì ẩn (Place bật lại nên đặt sau)
            panel.offsetMin = new Vector2(-W / 2, -h / 2);
            panel.offsetMax = new Vector2(W / 2, h / 2);
        }

        /// Trả về đáy nội dung (toạ độ từ đỉnh khung).
        float LayoutGuest()
        {
            bool cloud = AccountManager.Cloud;
            // cột trái: lời chào
            const float lw = 500f;
            helloTitleText.text = Loc.T("acc.title");
            Place(helloTitle, Pad, 64, lw, 80);
            helloSubText.text = Loc.T("acc.hello_sub");
            Place(helloSub, Pad, 138, lw, 40);
            Place(helloArt, Pad + 50, 196, lw - 100, 400);
            // (bỏ dòng "đang chơi khách · tiến trình…" — ít chữ hơn)
            // cột phải: cách đăng nhập
            float rx = Pad + lw + 76, rw = W - Pad - rx, y = 64;
            if (cloud)
            {
                socialText.text = Loc.T("acc.social");
                Place(socialRt, rx, y, rw, 112); y += 112 + 18;
                orText.text = Loc.T("acc.or_user");
                Place(orRow, rx, y, rw, 40); y += 40 + 16;
            }
            tabLoginText.text = Loc.T("acc.tab_login");
            tabRegText.text = Loc.T("acc.tab_register");
            Place(tabLogin, rx + 4, y, 220, 52);
            Place(tabReg, rx + 4 + 250, y, 220, 52);
            tabLoginText.color = registerMode ? Faded : Light;
            tabRegText.color = registerMode ? Light : Faded;
            float lineW = Mathf.Min(220f, (registerMode ? tabRegText : tabLoginText).preferredWidth);
            Place(tabLine, rx + 4 + (registerMode ? 250 : 0), y + 52, lineW, 5);
            y += 52 + 22;

            SetPlaceholder(user, "acc.user");
            SetPlaceholder(pass, "acc.pass");
            SetUserField(false);
            userIcon.sprite = UIKit.Glyph("user");
            Place(user, rx, y, rw, 84); y += 84 + 16;
            Place(pass, rx, y, rw, 84); y += 84;
            forgotText.text = Loc.T("acc.forgot_short");
            forgotRt.gameObject.SetActive(!registerMode);
            if (registerMode)
            {
                passHintText.text = AccountManager.PasswordHint;
                Place(passHint, rx + 8, y + 10, rw - 8, 34); y += 56;
                Place(shop, rx, y, rw, 84); y += 84 + 22;
                actionText.text = Loc.T("acc.register");
            }
            else
            {
                y += 22;
                actionText.text = Loc.T("acc.login");
            }
            Place(actionRt, rx, y, rw, 96);
            float bottom = Mathf.Max(600f, y + 96);
            Place(divider, Pad + lw + 36, 74, 4, bottom - 84);
            return bottom;
        }

        float LayoutProfile()
        {
            bool unity = AccountManager.IsUnityAccount, cloud = AccountManager.Cloud, synced = AccountManager.CloudSynced;
            // cột trái: hồ sơ
            const float lw = 600f;
            Place(avatar, Pad + 4, 64, 150, 150);
            nameText.text = AccountManager.Clip(AccountManager.DisplayName, 16);
            Place(nameRt, Pad + 176, 88, lw - 176, 64);
            typeText.text = unity ? Loc.T("acc.type_unity") : Loc.F("acc.type_user", AccountManager.CurrentUser);
            Place(typeRt, Pad + 176, 154, lw - 176, 34);
            // (bỏ nhãn trạng thái máy chủ / đồng bộ: người chơi không cần biết)
            shopLabelText.text = Loc.T("acc.shop_label");
            Place(shopLabel, Pad + 4, 262, lw, 36);
            const float sw = 150f;
            Place(shop, Pad, 302, lw - sw - 14, 84);
            saveText.text = Loc.T("acc.save");
            Place(saveRt, Pad + lw - sw, 302, sw, 84);
            logoutText.text = Loc.T("acc.logout");
            Place(logoutRt, Pad, 414, lw, 92);
            const float leftBottom = 506f;

            // cột phải: bảo mật
            float rx = Pad + lw + 76, rw = W - Pad - rx, y = 64;
            float bottom;
            securityText.text = Loc.T("acc.security");
            Place(securityLabel, rx, y, rw, 50); y += 66;
            if (sec == Sec.None)
            {
                if (unity)
                {
                    rowManageText.text = Loc.T("acc.manage_unity");
                    Place(rowManage, rx, y, rw, 96); y += 96 + 14;
                    manageNoteText.text = Loc.T("acc.manage_note");
                    Place(manageNoteRt, rx + 8, y, rw - 8, 80);
                }
                else
                {
                    rowChangeText.text = Loc.T("acc.change_pass");
                    Place(rowChange, rx, y, rw, 96); y += 96 + 14;
                    if (cloud)
                    {
                        rowLinkText.text = Loc.T("acc.link_email");
                        rowLinkHint.text = Loc.T("acc.link_short");
                        Place(rowLink, rx, y, rw, 96);
                    }
                }
                // "Xoá tài khoản" ngang hàng đáy nút Đăng xuất
                deleteText.text = Loc.T("acc.delete");
                bottom = Mathf.Max(leftBottom, y + 50);
                Place(deleteRt, rx + rw - 240, bottom - 50, 240, 50);
                ((RectTransform)deleteRt.Find("Underline")).offsetMin = new Vector2(-Mathf.Min(240f, deleteText.preferredWidth), 4);
                Place(divider, Pad + lw + 36, 74, 4, bottom - 84);
                return bottom;
            }

            // mở rộng: đổi mật khẩu (2 ô) hoặc xoá tài khoản (1 ô mật khẩu với tài khoản tên đăng nhập)
            bool del = sec == Sec.Delete;
            if (!del || !unity)
            {
                SetPlaceholder(user, "acc.cur_pass");
                SetUserField(true);
                userIcon.sprite = UIKit.Glyph("lock");
                Place(user, rx, y, rw, 80); y += 80 + 16;
            }
            if (!del)
            {
                SetPlaceholder(pass, "acc.new_pass");
                Place(pass, rx, y, rw, 80); y += 80;
                forgotRt.gameObject.SetActive(false);
                passHintText.text = AccountManager.PasswordHint;
                Place(passHint, rx + 8, y + 10, rw - 8, 34); y += 60;
            }
            else
            {
                manageNoteText.text = Loc.T(unity ? "acc.delete_warn_unity" : "acc.delete_warn");
                Place(manageNoteRt, rx + 8, y, rw - 8, 110); y += 120;
            }
            float bw = (rw - 14) / 2f;
            cancelText.text = Loc.T("acc.cancel");
            Place(cancelRt, rx, y, bw, 84);
            confirmText.text = Loc.T(del ? "acc.delete_confirm" : "acc.change_pass");
            UIKit.SetSprite(confirmImg, del ? "Ui/Btn_Red" : "Ui/Btn_Yellow", del ? UIKit.Red : UIKit.Yellow, UIKit.ThinButton);
            Place(confirmRt, rx + bw + 14, y, bw, 84);
            bottom = Mathf.Max(leftBottom, y + 84);
            Place(divider, Pad + lw + 36, 74, 4, bottom - 84);
            return bottom;
        }

        // ---------- thông báo ----------

        void Show(Color c, string key)
        {
            msg.color = c;
            msg.text = Loc.T(key);
            Resize();
        }

        void Info(string key) => Show(InfoColor, key);
        void Ok(string key) { AudioManager.Play("ui_buy", 0.8f); Show(OkColor, key); }

        void Fail(string key)
        {
            AudioManager.Play("ui_error", 0.8f);
            Show(ErrColor, key);
            // tô đỏ ô cần sửa
            var bad = new Color(1f, 0.62f, 0.55f);
            switch (key)
            {
                case "acc.err_user_len": case "acc.err_user_chars": case "acc.err_exists": userBg.color = bad; break;
                case "acc.err_wrong": userBg.color = bad; passBg.color = bad; break;
                case "acc.err_pass_rules": case "acc.err_pass_len": case "acc.err_same_pass": passBg.color = bad; break;
                case "acc.err_wrong_pass": userBg.color = bad; break; // đã đăng nhập: ô trên là mật khẩu hiện tại
                case "acc.err_pass_accent":
                    if (AccountManager.LoggedIn && AccountManager.HasAccent(user.text)) userBg.color = bad;
                    if (AccountManager.HasAccent(pass.text)) passBg.color = bad;
                    break;
                case "acc.err_shop_len": shopBg.color = bad; break;
                case "acc.err_empty": case "acc.err_empty_pass":
                    if (user.text.Length == 0) userBg.color = bad;
                    if (pass.text.Length == 0 && pass.gameObject.activeSelf) passBg.color = bad;
                    break;
            }
        }

        void ClearMessage()
        {
            msg.text = "";
            Resize();
        }

        void ClearMarks() { userBg.color = passBg.color = shopBg.color = fieldColor; }

        /// Chạy việc cần mạng: báo "đang kết nối", chặn bấm lại, xong thì báo lỗi kèm bước tiếp theo.
        void Run(string waitKey, Action<Action<string>> action, Action onOk = null)
        {
            if (AccountManager.Busy) return;
            ClearMarks();
            Info(waitKey);
            action(e =>
            {
                if (msg == null || root == null || !root.gameObject.activeInHierarchy) return;
                if (e != null) { Fail(e); return; }
                if (onOk != null) onOk(); else ClearMessage();
            });
        }

        // ---------- hành động ----------

        void SetMode(bool register)
        {
            if (registerMode == register) return;
            registerMode = register;
            ClearMessage();
            ClearMarks();
            Layout();
        }

        void Open(Sec s)
        {
            sec = s;
            showPass = false;
            user.text = pass.text = "";
            ClearMarks();
            ClearMessage(); // phần xoá: cảnh báo hiện ngay trong cột, không lặp ở dòng dưới
            if (s == Sec.Delete) AudioManager.Play("ui_error", 0.6f);
            Layout();
        }

        void Confirm()
        {
            if (sec == Sec.ChangePass) ChangePassword();
            else if (sec == Sec.Delete) DeleteAccount();
        }

        void LoginSocial() => Run("acc.opening", AccountManager.LoginUnity);

        /// Nút chính cột phải: Đăng nhập / Tạo tài khoản.
        void Action()
        {
            if (user.text.Trim().Length == 0 || pass.text.Length == 0) { ClearMarks(); Fail("acc.err_empty"); return; }
            if (registerMode) Run("acc.connecting", done => AccountManager.Register(user.text, pass.text, shop.text, done));
            else Run("acc.connecting", done => AccountManager.Login(user.text, pass.text, done));
        }

        void SaveShop()
        {
            ClearMarks();
            var err = AccountManager.Rename(shop.text);
            if (err != null) { Fail(err); return; }
            shop.text = GameManager.I.S.shopName;
            nameText.text = AccountManager.Clip(AccountManager.DisplayName, 16);
            Ok("acc.shop_saved");
        }

        void ChangePassword()
        {
            if (user.text.Length == 0 || pass.text.Length == 0) { ClearMarks(); Fail("acc.err_empty_pass"); return; }
            Run("acc.connecting", done => AccountManager.ChangePassword(user.text, pass.text, done), () =>
            {
                sec = Sec.None;
                user.text = pass.text = "";
                Layout();
                Ok("acc.pass_changed");
            });
        }

        void LinkEmail() => Run("acc.opening", AccountManager.LinkUnity, () => Ok("acc.linked"));

        void ManageUnity()
        {
            AccountManager.OpenAccountPortal();
            Info("acc.manage_note");
        }

        /// Xoá tài khoản (đã mở phần xác nhận): tài khoản tên đăng nhập cần nhập mật khẩu hiện tại.
        void DeleteAccount()
        {
            bool unity = AccountManager.IsUnityAccount;
            if (!unity && user.text.Length == 0) { ClearMarks(); Fail("acc.err_empty_pass"); return; }
            Run("acc.connecting", done => AccountManager.DeleteAccount(user.text, done));
        }

        void ShowForgot()
        {
            AudioManager.Play("ui_click", 0.6f);
            Info(AccountManager.Cloud ? "acc.forgot_cloud" : "acc.forgot_local");
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            registerMode = false;
            sec = Sec.None;
            showPass = false;
            user.text = pass.text = "";
            shop.text = GameManager.I.S.shopName;
            msg.text = "";
            ClearMarks();
            Layout();
        }

        void Close() => root.gameObject.SetActive(false);
    }
}
