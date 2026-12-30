using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PanPastry
{
    /// Tài khoản người chơi: đăng ký / đăng nhập / đăng xuất, mỗi tài khoản một bản lưu tiến trình riêng.
    /// • Có dịch vụ mây (Unity Gaming Services): tài khoản và tiến trình lưu trên mây, đăng nhập máy khác vẫn chơi tiếp.
    ///   Bản lưu cũng giữ một bản trên máy; mất mạng vẫn chơi được, có mạng lại thì tự đồng bộ.
    /// • Không có dịch vụ mây: tài khoản lưu trên máy (mật khẩu băm SHA-256 có muối).
    /// Chưa đăng nhập = chơi "khách". Đăng ký khi đang chơi khách thì mang luôn tiến trình hiện tại sang.
    public static class AccountManager
    {
        const string AccountsPref = "panpastry.accounts", CurrentPref = "panpastry.current", GuestKey = "panpastry.save.v5";
        const float PushInterval = 30f;

        [Serializable] class Account { public string user, salt, hash; }
        [Serializable] class AccountList { public List<Account> list = new List<Account>(); }

        public static string CurrentUser => PlayerPrefs.GetString(CurrentPref, "");
        public static bool LoggedIn => CurrentUser.Length > 0;
        public static string SaveKey => KeyFor(CurrentUser);
        public static string KeyFor(string user) => user.Length > 0 ? GuestKey + ".u." + user : GuestKey;

        public static bool Cloud => CloudBridge.Available;
        // Phiên trên máy chủ đang thuộc về ai: null = chưa có, "" = khách, còn lại = tài khoản đó.
        // Chỉ gửi / tải dữ liệu khi đúng là phiên của người đang chơi.
        static string session;
        static bool cloudChecked; // đã so với bản trên mây; chưa so thì không đẩy lên (tránh đè mất tiến trình trên mây)
        static bool checking, switching;
        static int gen;           // tăng mỗi lần đổi tài khoản: phản hồi mạng của tài khoản trước về trễ thì bỏ qua

        public static bool CloudSynced => LoggedIn && BoardOnline;
        /// Bảng xếp hạng trực tuyến dùng được (đã đăng nhập tài khoản, hoặc khách đã vào phiên ẩn danh).
        public static bool BoardOnline => Cloud && CloudBridge.Impl.SignedIn && session == CurrentUser;

        // ---------- bản lưu của ai: đóng dấu chủ vào từng bản lưu ----------
        const string GuestStamp = "@guest", AsideKey = GuestKey + ".old", PidPref = "panpastry.pid.", OldShopPref = "panpastry.guest.oldshop";
        public static string StampFor(string user) => user.Length > 0 ? user : GuestStamp;

        /// Bản lưu của người đang chơi. Ô của khách mà chứa bản lưu của một tài khoản thì cất đi, khách chơi bản riêng.
        public static string LoadSlot()
        {
            var json = PlayerPrefs.GetString(SaveKey, "");
            if (LoggedIn || json.Length == 0) return json;
            var s = Parse(json);
            if (s == null || s.owner == GuestStamp) return json;
            if (string.IsNullOrEmpty(s.owner))
            {
                // bản lưu từ phiên bản cũ, chưa đóng dấu: khách mà có tên quán thì có thể là bản sao của một tài khoản
                if (string.IsNullOrEmpty(s.shopName)) return json;
                bool copy = LoadLocal().list.Exists(a => Parse(PlayerPrefs.GetString(KeyFor(a.user), ""))?.shopName == s.shopName);
                if (!copy) { PlayerPrefs.SetString(OldShopPref, s.shopName); return json; } // chưa chắc: so lại khi có tài khoản cùng tên quán đăng xuất
            }
            SetGuestAside(json);
            return "";
        }

        static void SetGuestAside(string json)
        {
            PlayerPrefs.SetString(AsideKey, json);
            PlayerPrefs.DeleteKey(GuestKey);
            PlayerPrefs.DeleteKey(OldShopPref);
            PlayerPrefs.Save();
        }

        static GameState Parse(string json)
        {
            try { return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<GameState>(json); }
            catch { return null; }
        }

        /// Thế giới mới đã dựng xong với đúng bản lưu.
        public static void WorldLoaded() => switching = false;

        // mã người chơi trên máy chủ của từng tài khoản: dùng lại phiên cũ phải khớp mã này
        static string PidOf(string user) => user.StartsWith(UnityPrefix) ? user.Substring(UnityPrefix.Length) : PlayerPrefs.GetString(PidPref + user, "");

        static void OpenSession(string user, bool isChecked)
        {
            session = user;
            cloudChecked = isChecked;
            var pid = CloudBridge.Impl.PlayerId;
            if (user.Length > 0 && !string.IsNullOrEmpty(pid)) PlayerPrefs.SetString(PidPref + user, pid);
        }

        static void SetCurrent(string user)
        {
            gen++;
            Busy = checking = false;
            lastPush = -999f;
            Ranking.ResetTimers();
            PlayerPrefs.SetString(CurrentPref, user);
        }

        // ---------- mã khách (tên hiện trên bảng xếp hạng khi chưa đặt tên quán) ----------
        const string GuestCodePref = "panpastry.guestcode";
        public static string GuestCode
        {
            get
            {
                var c = PlayerPrefs.GetString(GuestCodePref, "");
                if (c.Length == 0) { c = UnityEngine.Random.Range(1000, 10000).ToString(); PlayerPrefs.SetString(GuestCodePref, c); PlayerPrefs.Save(); }
                return c;
            }
        }

        /// Chơi khách: vào phiên ẩn danh để gửi điểm và xem chung bảng xếp hạng với mọi tài khoản.
        public static void EnsureGuest(Action<bool> done = null)
        {
            if (LoggedIn || Busy || CloudBridge.Impl == null) { done?.Invoke(false); return; }
            int g = gen;
            WaitReady(0, () =>
            {
                if (g != gen || Busy || !Cloud) { done?.Invoke(false); return; }
                if (BoardOnline) { done?.Invoke(true); return; }
                CloudBridge.Impl.EnsureGuest(ok =>
                {
                    if (g != gen || Busy) { done?.Invoke(false); return; }
                    if (ok) OpenSession("", false);
                    done?.Invoke(ok);
                });
            });
        }

        // ---------- Tài khoản Unity (email, có "Quên mật khẩu" trên trang của Unity) ----------
        const string UnityPrefix = "unity:";
        /// Đang đăng nhập bằng Tài khoản Unity (email) thay vì tên + mật khẩu.
        public static bool IsUnityAccount => CurrentUser.StartsWith(UnityPrefix);
        /// Tên ngắn hiện thay cho mã tài khoản Unity khi chưa đặt tên quán.
        public static string ShortName => IsUnityAccount ? "Player " + CurrentUser.Substring(Math.Max(UnityPrefix.Length, CurrentUser.Length - 4)) : CurrentUser;

        /// Tên hiện cho người chơi: tài khoản tên đăng nhập → tên đăng nhập; Apple/Google/Email → tên quán (hoặc "Player xxxx").
        public static string DisplayName
        {
            get
            {
                if (!LoggedIn) return Loc.T("acc.guest");
                if (!IsUnityAccount) return CurrentUser;
                var shop = GameManager.I != null ? GameManager.I.S.shopName : "";
                return string.IsNullOrEmpty(shop) ? ShortName : shop;
            }
        }

        /// Cắt ngắn chữ quá dài (thêm "…").
        public static string Clip(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 1) + "…";

        /// Đăng nhập / đăng ký bằng email (mở trang của Unity). Tài khoản mới mang theo tiến trình đang chơi khách.
        public static void LoginUnity(Action<string> done)
        {
            if (!Cloud) { done("acc.err_cloud"); return; }
            Busy = true;
            session = null;
            CloudBridge.Impl.SignInUnity((pid, e) =>
            {
                if (e != null) { LoginFailed(e, done); return; }
                string user = UnityPrefix + pid;
                CloudBridge.Impl.Pull((json, pe) =>
                {
                    var local = PlayerPrefs.GetString(KeyFor(user), "");
                    if (pe != null && local.Length == 0) { CloudBridge.Impl.SignOut(); LoginFailed(pe, done); return; }
                    OpenSession(user, pe == null);
                    if (pe == null && string.IsNullOrEmpty(json) && local.Length == 0)
                    {
                        // tài khoản mới tinh: mang tiến trình đang chơi khách sang rồi đẩy lên mây
                        var cur = MoveGuestSaveTo(user);
                        if (!string.IsNullOrEmpty(cur)) CloudBridge.Impl.Push(cur);
                        PendingUi.Notice = Loc.T("acc.created");
                        done(null);
                        Restart();
                        return;
                    }
                    PendingUi.Notice = Loc.F("acc.welcome", "Apple / Google / Email");
                    Switch(user, pe == null ? Newer(json, local) : local);
                    done(null);
                });
            });
        }

        /// Không vào được tài khoản: vẫn ở chế độ khách với bản lưu của khách.
        static void LoginFailed(string err, Action<string> done)
        {
            Busy = false;
            session = null;
            EnsureGuest();
            done(err);
        }

        /// Gắn email (Tài khoản Unity) vào tài khoản tên + mật khẩu đang dùng: quên mật khẩu thì đăng nhập bằng email để lấy lại.
        public static void LinkUnity(Action<string> done)
        {
            if (!CloudSynced) { done("acc.err_cloud"); return; }
            Busy = true;
            CloudBridge.Impl.LinkUnity(e => { Busy = false; done(e); });
        }

        /// Mở trang quản lý Tài khoản Unity (đổi mật khẩu, email).
        public static void OpenAccountPortal()
        {
            var url = CloudBridge.Impl?.AccountPortalUrl;
            if (!string.IsNullOrEmpty(url)) Application.OpenURL(url);
        }

        // ---------- đổi mật khẩu / xoá tài khoản ----------

        /// Đổi mật khẩu tài khoản đang đăng nhập.
        public static void ChangePassword(string current, string next, Action<string> done)
        {
            if (!LoggedIn) { done("acc.err_need_login"); return; }
            string user = CurrentUser;
            var err = Validate(user, next);
            if (err != null) { done(err); return; }
            if (current == next) { done("acc.err_same_pass"); return; }
            if (!Cloud)
            {
                if (!CheckLocal(user, current)) { done(WrongPass(current, "acc.err_wrong_pass")); return; }
                CacheLocal(user, next);
                done(null);
                return;
            }
            if (!CloudSynced) { done("acc.err_cloud"); return; }
            Busy = true;
            CloudBridge.Impl.ChangePassword(current, next, e =>
            {
                Busy = false;
                // máy chủ chỉ nói "invalid password": mật khẩu hiện tại không khớp bản ghi trên máy thì nó là cái sai
                if (e == "acc.err_wrong" || (e == "acc.err_pass_rules" && !CheckLocal(user, current))) { done(WrongPass(current, "acc.err_wrong_pass")); return; }
                if (e != null) { done(e); return; }
                CacheLocal(user, next);
                done(null);
            });
        }

        /// Xoá vĩnh viễn tài khoản đang đăng nhập (cần nhập đúng mật khẩu): xoá trên máy chủ, bản lưu trên mây và trên máy, rồi về chơi khách.
        public static void DeleteAccount(string pass, Action<string> done)
        {
            if (!LoggedIn) { done("acc.err_need_login"); return; }
            string user = CurrentUser;
            // tài khoản email (Unity) không có mật khẩu lưu trong game: chỉ cần bấm xác nhận 2 lần
            if (!IsUnityAccount && !CheckLocal(user, pass))
            {
                if (CloudBridge.Impl == null) { done(WrongPass(pass, "acc.err_wrong_pass")); return; }
                if (!Cloud) { done("acc.err_network"); return; }
                // bản ghi trên máy có thể đã cũ (đổi mật khẩu ở máy khác): máy chủ mới là nơi quyết định
                Busy = true;
                CloudBridge.Impl.CheckPassword(user, pass, e =>
                {
                    Busy = false;
                    if (e != null) { done(e == "acc.err_wrong" || e == "acc.err_pass_rules" ? WrongPass(pass, "acc.err_wrong_pass") : e); return; }
                    CacheLocal(user, pass);
                    DeleteAccount(pass, done);
                });
                return;
            }
            // game không có dịch vụ mây: tài khoản chỉ nằm trên máy
            if (CloudBridge.Impl == null) { RemoveLocal(user); done(null); return; }
            // có dịch vụ mây: bắt buộc xoá được trên máy chủ (không thì đăng nhập lại vẫn vào được) → mất mạng thì báo, không xoá nửa vời
            if (!Cloud) { done("acc.err_network"); return; }
            if (IsUnityAccount && !CloudSynced) { done("acc.err_cloud"); return; }
            Busy = true;
            Action doDelete = () => CloudBridge.Impl.DeleteAccount(Ranking.Board, e =>
            {
                Busy = false;
                if (e != null) { done(e); return; }
                RemoveLocal(user);
                done(null);
            });
            if (CloudSynced) { doDelete(); return; }
            // phiên trên mây đã hết hạn: đăng nhập lại bằng mật khẩu vừa nhập rồi mới xoá
            CloudBridge.Impl.SignIn(user, pass, e =>
            {
                if (e != null) { Busy = false; done(e == "acc.err_wrong" ? "acc.err_wrong_pass" : e); return; }
                doDelete();
            });
        }

        static void RemoveLocal(string user)
        {
            var a = LoadLocal();
            a.list.RemoveAll(x => x.user == user);
            StoreLocal(a);
            GameManager.I?.Retire(); // không lưu đè lại bản vừa xoá
            PlayerPrefs.DeleteKey(KeyFor(user));
            PlayerPrefs.DeleteKey(PidPref + user);
            PlayerPrefs.DeleteKey(GuestKey); // không giữ bản sao tiến trình khách (đăng nhập lại không "khôi phục" được gì)
            session = null;
            cloudChecked = false;
            SetCurrent("");
            PlayerPrefs.Save();
            PendingUi.Notice = Loc.T("acc.deleted");
            Restart();
        }
        public static bool Busy { get; private set; }

        static float lastPush = -999f;

        // ---------- tài khoản trên máy ----------
        static AccountList LoadLocal()
        {
            var json = PlayerPrefs.GetString(AccountsPref, "");
            return string.IsNullOrEmpty(json) ? new AccountList() : JsonUtility.FromJson<AccountList>(json) ?? new AccountList();
        }

        static void StoreLocal(AccountList a)
        {
            PlayerPrefs.SetString(AccountsPref, JsonUtility.ToJson(a));
            PlayerPrefs.Save();
        }

        static string Hash(string salt, string pass)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + ":" + pass)));
        }

        /// Ghi nhớ mật khẩu (dạng băm) trên máy để đăng nhập được cả khi mất mạng.
        static void CacheLocal(string user, string pass)
        {
            var a = LoadLocal();
            a.list.RemoveAll(x => x.user == user);
            var salt = Guid.NewGuid().ToString("N");
            a.list.Add(new Account { user = user, salt = salt, hash = Hash(salt, pass) });
            StoreLocal(a);
        }

        static bool CheckLocal(string user, string pass)
        {
            var acc = LoadLocal().list.Find(x => x.user == user);
            return acc != null && acc.hash == Hash(acc.salt, pass ?? "");
        }

        static string Normalize(string user) => (user ?? "").Trim().ToLowerInvariant();

        /// Có chữ có dấu hoặc khoảng trắng: thường do bộ gõ tiếng Việt đang bật, mà ô mật khẩu che chữ nên người chơi không thấy.
        public static bool HasAccent(string pass)
        {
            foreach (char c in pass ?? "") if (c <= 32 || c > 126) return true;
            return false;
        }

        /// Báo sai mật khẩu; nếu vừa gõ có dấu thì chỉ ra luôn nguyên nhân.
        static string WrongPass(string pass, string key) => HasAccent(pass) ? "acc.err_pass_accent" : key;

        /// Trả về khoá lỗi (Loc) hoặc null nếu hợp lệ. Có dịch vụ mây thì theo quy tắc mật khẩu của Unity.
        static string Validate(string user, string pass)
        {
            pass = pass ?? "";
            if (user.Length < 3 || user.Length > 16) return "acc.err_user_len";
            foreach (char c in user) if (!(char.IsLetterOrDigit(c) && c < 128) && c != '_') return "acc.err_user_chars";
            if (HasAccent(pass)) return "acc.err_pass_accent";
            if (Cloud)
            {
                bool up = false, low = false, dig = false, sym = false;
                foreach (char c in pass)
                {
                    if (char.IsUpper(c)) up = true;
                    else if (char.IsLower(c)) low = true;
                    else if (char.IsDigit(c)) dig = true;
                    else sym = true;
                }
                if (pass.Length < 8 || pass.Length > 30 || !up || !low || !dig || !sym) return "acc.err_pass_rules";
            }
            else if (pass.Length < 4) return "acc.err_pass_len";
            return null;
        }

        public static string PasswordHint => Loc.T(Cloud ? "acc.pass_rules" : "acc.pass_local");

        // ---------- tên nhà hàng (hiện trên bảng xếp hạng, không đổi theo ngôn ngữ) ----------
        public const int ShopNameMin = 3, ShopNameMax = 20;

        /// Chuẩn hoá: bỏ khoảng trắng thừa, chỉ giữ chữ (có dấu tiếng Việt), số, khoảng trắng và & ' - .
        public static string CleanShopName(string name)
        {
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in (name ?? "").Trim())
            {
                if (char.IsWhiteSpace(c)) { if (!space && sb.Length > 0) sb.Append(' '); space = true; continue; }
                space = false;
                if (char.IsLetterOrDigit(c) || c == '&' || c == '\'' || c == '-' || c == '.') sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        static string ValidateShop(string clean)
        {
            if (clean.Length < ShopNameMin || clean.Length > ShopNameMax) return "acc.err_shop_len";
            return null;
        }

        /// Đổi tên nhà hàng khi đã đăng nhập.
        public static string Rename(string shopName)
        {
            var clean = CleanShopName(shopName);
            var err = ValidateShop(clean);
            if (err != null) return err;
            GameManager.I.S.shopName = clean;
            GameManager.I.Save(true);
            return null;
        }

        // ---------- đăng ký / đăng nhập / đăng xuất ----------

        /// Đăng ký. done(khoá lỗi hoặc null). Thành công thì đăng nhập luôn và mang tiến trình đang chơi sang.
        public static void Register(string user, string pass, string shopName, Action<string> done)
        {
            user = Normalize(user);
            var err = Validate(user, pass);
            if (err != null) { done(err); return; }
            var shop = CleanShopName(shopName);
            err = ValidateShop(shop);
            if (err != null) { done(err); return; }
            if (!Cloud)
            {
                if (LoadLocal().list.Exists(x => x.user == user)) { done("acc.err_exists"); return; }
                CacheLocal(user, pass);
                MoveGuestSaveTo(user, shop);
                PendingUi.Notice = Loc.F("acc.welcome_new", user);
                done(null);
                Restart();
                return;
            }
            Busy = true;
            session = null;
            CloudBridge.Impl.SignUp(user, pass, e =>
            {
                if (e != null) { LoginFailed(e, done); return; }
                CacheLocal(user, pass);
                OpenSession(user, true);
                var json = MoveGuestSaveTo(user, shop); // tên quán đi cùng tiến trình đang chơi sang tài khoản mới
                if (!string.IsNullOrEmpty(json)) CloudBridge.Impl.Push(json);
                PendingUi.Notice = Loc.F("acc.welcome_new", user);
                done(null);
                Restart();
            });
        }

        public static void Login(string user, string pass, Action<string> done)
        {
            user = Normalize(user);
            if (!Cloud)
            {
                if (!CheckLocal(user, pass)) { done(WrongPass(pass, "acc.err_wrong")); return; }
                PendingUi.Notice = Loc.F("acc.welcome", user);
                Switch(user, null);
                done(null);
                return;
            }
            Busy = true;
            session = null;
            CloudBridge.Impl.SignIn(user, pass, e =>
            {
                if (e != null)
                {
                    // Mất mạng nhưng đã từng đăng nhập trên máy này: vào chơi bằng bản lưu trên máy
                    if (e == "acc.err_network" && CheckLocal(user, pass)) { cloudChecked = false; PendingUi.Notice = Loc.T("acc.mode_offline"); Switch(user, null); done(null); return; }
                    LoginFailed(e == "acc.err_wrong" || e == "acc.err_pass_rules" ? WrongPass(pass, "acc.err_wrong") : e, done);
                    return;
                }
                CacheLocal(user, pass);
                CloudBridge.Impl.Pull((json, pe) =>
                {
                    var local = PlayerPrefs.GetString(KeyFor(user), "");
                    // không tải được tiến trình mà máy này cũng chưa có: báo lỗi, không mở một quán mới tinh
                    if (pe != null && local.Length == 0) { CloudBridge.Impl.SignOut(); LoginFailed(pe, done); return; }
                    OpenSession(user, pe == null);
                    PendingUi.Notice = Loc.F("acc.welcome", user);
                    Switch(user, pe == null ? Newer(json, local) : local);
                    done(null);
                });
            });
        }

        /// Đăng xuất: lưu + đẩy tiến trình của tài khoản, rồi quay về đúng bản lưu của khách.
        public static void Logout()
        {
            if (!LoggedIn || switching) return;
            var gm = GameManager.I;
            if (gm != null)
            {
                gm.Save(true);
                // bản lưu khách từ phiên bản cũ là bản sao của chính tài khoản này (cùng tên quán): cất đi
                var guest = PlayerPrefs.GetString(GuestKey, "");
                var old = Parse(guest);
                var oldShop = old == null ? "" : string.IsNullOrEmpty(old.owner) ? old.shopName : PlayerPrefs.GetString(OldShopPref, "");
                if (!string.IsNullOrEmpty(oldShop) && oldShop == gm.S.shopName) SetGuestAside(guest);
                gm.Retire();
            }
            PendingUi.Notice = Loc.T("acc.logged_out");
            if (Cloud) CloudBridge.Impl.SignOut();
            session = null;
            cloudChecked = false;
            SetCurrent("");
            PlayerPrefs.Save();
            Restart();
        }

        /// Khách vừa tạo tài khoản: chuyển hẳn tiến trình đang chơi sang tài khoản đó (không để lại bản sao ở chế độ khách).
        static string MoveGuestSaveTo(string user, string shop = null)
        {
            var gm = GameManager.I;
            string json = "";
            if (gm != null)
            {
                gm.Save();
                gm.Retire();
                if (shop != null) gm.S.shopName = shop;
                gm.S.owner = StampFor(user);
                json = JsonUtility.ToJson(gm.S);
            }
            PlayerPrefs.DeleteKey(GuestKey);
            PlayerPrefs.DeleteKey(OldShopPref);
            SetCurrent(user);
            if (json.Length > 0) PlayerPrefs.SetString(KeyFor(user), json);
            PlayerPrefs.Save();
            return json;
        }

        /// Lưu bản đang chơi vào đúng ô của nó, rồi chuyển sang tài khoản user với bản lưu json (null: giữ bản trên máy).
        static void Switch(string user, string json)
        {
            GameManager.I?.Save();
            GameManager.I?.Retire();
            SetCurrent(user);
            if (!string.IsNullOrEmpty(json)) PlayerPrefs.SetString(KeyFor(user), json);
            PlayerPrefs.Save();
            Restart();
        }

        /// Chọn bản lưu mới hơn (theo thời điểm lưu cuối) giữa bản trên mây và bản trên máy.
        static string Newer(string cloud, string local)
        {
            if (string.IsNullOrEmpty(cloud)) return local;
            if (string.IsNullOrEmpty(local)) return cloud;
            try
            {
                long c = JsonUtility.FromJson<GameState>(cloud).lastSaveUnix, l = JsonUtility.FromJson<GameState>(local).lastSaveUnix;
                return c > l ? cloud : local;
            }
            catch { return local; }
        }

        // ---------- đồng bộ trong lúc chơi ----------

        /// Gọi sau mỗi lần GameManager lưu: đẩy lên mây (tối đa 30 giây một lần, hoặc ngay khi force).
        public static void OnSaved(string json, bool force)
        {
            if (!LoggedIn || !Cloud) return;
            if (!force && Time.unscaledTime - lastPush < PushInterval) return;
            lastPush = Time.unscaledTime;
            if (CloudSynced && cloudChecked) CloudBridge.Impl.Push(json);
            else CheckCloud(); // lúc mở game chưa so được với bản trên mây (mất mạng): thử lại
        }

        /// Lúc dựng xong thế giới. Vừa đăng nhập thì đã tải bản trên mây rồi; mở lại game thì so với bản trên mây.
        public static void RestoreOnStart()
        {
            if (!LoggedIn) { EnsureGuest(); return; } // khách: phiên ẩn danh cho bảng xếp hạng chung
            if (!cloudChecked && CloudBridge.Impl != null) CheckCloud();
        }

        /// Dùng lại phiên trên mây của tài khoản đang chơi; bản trên mây mới hơn (chơi ở máy khác) thì nạp bản đó, không thì đẩy bản này lên.
        static void CheckCloud()
        {
            if (checking) return;
            checking = true;
            int g = gen;
            string user = CurrentUser;
            WaitReady(0, () =>
            {
                if (g != gen) return;
                if (!Cloud) { checking = false; return; }
                Action pull = () => CloudBridge.Impl.Pull((json, e) =>
                {
                    if (g != gen) return; // đã đổi tài khoản trong lúc tải
                    checking = false;
                    var gm = GameManager.I;
                    if (e != null || gm == null) return;
                    cloudChecked = true;
                    var cloud = Parse(json);
                    if (cloud != null && cloud.lastSaveUnix > gm.LoadedUnix)
                    {
                        gm.Retire();
                        PlayerPrefs.SetString(KeyFor(user), json);
                        PlayerPrefs.Save();
                        Restart();
                    }
                    else gm.Save(true);
                });
                if (CloudSynced) { pull(); return; }
                CloudBridge.Impl.RestoreSession(user, PidOf(user), ok =>
                {
                    if (g != gen) return;
                    if (!ok) { checking = false; return; }
                    OpenSession(user, false);
                    pull();
                });
            });
        }

        // dịch vụ mây khởi tạo bất đồng bộ: chờ tối đa ~5 giây
        static void WaitReady(int tries, Action then)
        {
            if (Cloud || tries > 50) { then(); return; }
            var go = new GameObject("CloudWait");
            UnityEngine.Object.DontDestroyOnLoad(go); // dựng lại thế giới trong lúc chờ thì vẫn chờ tiếp
            go.AddComponent<DelayCall>().Init(0.1f, () => WaitReady(tries + 1, then));
        }

        /// Lưu rồi dựng lại toàn bộ thế giới theo trạng thái hiện tại (vd. sau khi phá sản / thanh lý: nhân viên, máy, bàn thay đổi).
        /// Sau khi dựng lại: hiện thông báo và mở bảng đã hẹn (PendingUi) thay cho màn hình menu.
        public static void RebuildWorld(string toast, ISelectable sheet)
        {
            GameManager.I?.Save(true);
            PendingUi.Toast = toast;
            PendingUi.Sheet = sheet;
            Restart();
        }

        /// Dựng lại game với bản lưu của tài khoản vừa chọn (xoá thế giới hiện tại, giữ camera).
        static void Restart()
        {
            GameManager.I?.Retire(); // thế giới cũ không được lưu nữa
            if (switching) return;
            switching = true;
            Time.timeScale = 1f;
            new GameObject("Restarter").AddComponent<AccountRestarter>();
        }
    }

    /// Việc giao diện cần làm ngay sau khi thế giới được dựng lại.
    public static class PendingUi
    {
        public static string Toast;
        public static ISelectable Sheet;
        /// Thông báo ngắn sau khi đăng nhập / đăng xuất (vẫn mở màn hình menu như thường).
        public static string Notice;
        public static bool Any => !string.IsNullOrEmpty(Toast) || Sheet != null;
    }

    /// Gọi một hàm sau một khoảng thời gian thực (không phụ thuộc tạm dừng).
    public class DelayCall : MonoBehaviour
    {
        float t;
        Action call;

        public void Init(float delay, Action a)
        {
            t = delay;
            call = a;
        }

        void Update()
        {
            t -= Time.unscaledDeltaTime;
            if (t > 0) return;
            Destroy(gameObject);
            call?.Invoke();
        }
    }

    /// Xoá thế giới cũ rồi dựng lại ở khung hình sau.
    public class AccountRestarter : MonoBehaviour
    {
        System.Collections.IEnumerator Start()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go == gameObject) continue;
                if (go.GetComponent<Camera>() != null)
                {
                    var cc = go.GetComponent<CameraController>();
                    if (cc != null) Destroy(cc);
                    continue;
                }
                Destroy(go);
            }
            yield return null; // đợi các đối tượng cũ bị huỷ hẳn
            Bootstrap.Build();
            Destroy(gameObject);
        }
    }
}
