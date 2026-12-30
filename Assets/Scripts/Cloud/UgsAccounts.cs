using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;

namespace PanPastry
{
    /// Tài khoản + lưu tiến trình trên mây bằng Unity Gaming Services
    /// (Authentication: tên/mật khẩu; Cloud Save: một khoá "save" chứa JSON tiến trình).
    /// Cần liên kết project với Unity Cloud (Edit → Project Settings → Services) và bật Username & Password
    /// trong Authentication trên Unity Cloud Dashboard.
    public class UgsAccounts : ICloudAccounts
    {
        const string SaveField = "save";

        public bool Ready { get; private set; }
        public bool SignedIn => Ready && leaving == 0 && AuthenticationService.Instance.IsSignedIn;
        public string PlayerId => SignedIn ? AuthenticationService.Instance.PlayerId : null;

        // Đăng nhập / đăng xuất chạy lần lượt từng việc: phiên cũ đóng xong hẳn rồi mới mở phiên mới (không lẫn danh tính)
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        int leaving;                          // đã bấm đăng xuất, đang chờ đóng phiên: coi như không còn đăng nhập
        Task sending = Task.CompletedTask;    // tiến trình / điểm đang gửi dở

        /// Chạy một việc trong hàng đợi; trả về khoá lỗi hoặc null.
        async Task<string> InTurn(Func<Task> work, Func<Exception, string> error)
        {
            await gate.WaitAsync();
            try { await work(); return null; }
            catch (Exception e) { return error(e); }
            finally { gate.Release(); }
        }

        Task Sending(Task t)
        {
            sending = sending.IsCompleted ? t : Task.WhenAll(sending, t);
            return t;
        }

        static UgsAccounts instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            instance = new UgsAccounts();
            CloudBridge.Impl = instance;
        }

        // Khởi tạo dịch vụ SAU khi tải cảnh: lúc này mọi gói UGS (Leaderboards, Cloud Save, Player Accounts) đã tự đăng ký xong.
        // Khởi tạo sớm hơn (BeforeSceneLoad) thì gói đăng ký muộn bị bỏ sót → "Leaderboards service has not been initialized".
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => instance?.Init();

        async void Init()
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized) await UnityServices.InitializeAsync();
                else while (UnityServices.State == ServicesInitializationState.Initializing) await Task.Yield();
                Ready = UnityServices.State == ServicesInitializationState.Initialized;
                try { var _ = LeaderboardsService.Instance; }
                catch (Exception e) { Debug.LogWarning("[PanPastry] Leaderboards chưa sẵn sàng: " + e.Message); }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PanPastry] Cloud chưa sẵn sàng, dùng tài khoản trên máy: " + e.Message);
                Ready = false;
            }
        }

        static string ErrorKey(Exception e, string fallback)
        {
            string m = (e.Message ?? "").ToLowerInvariant();
            // Chưa bật "Username & Password" trong Unity Cloud Dashboard → Authentication
            if (m.Contains("provider is not available") || m.Contains("permission_denied")) return "acc.err_provider";
            if (m.Contains("too many") || m.Contains("rate limit")) return "acc.err_cloud"; // thử quá nhiều lần liền
            if (m.Contains("username or password")) return "acc.err_wrong"; // "Invalid username or password"
            if (m.Contains("exist") || m.Contains("taken") || m.Contains("conflict")) return "acc.err_exists";
            if (m.Contains("network") || m.Contains("connect") || m.Contains("timeout") || m.Contains("transport")) return "acc.err_network";
            if (m.Contains("password") && (m.Contains("invalid") || m.Contains("requirement") || m.Contains("format"))) return "acc.err_pass_rules";
            Debug.LogWarning("[PanPastry] Cloud: " + e.Message);
            return fallback;
        }

        // Hồ sơ đăng nhập: tài khoản tên/mật khẩu dùng hồ sơ mặc định; khách dùng hồ sơ riêng (đăng nhập ẩn danh, giữ danh tính trên máy)
        const string ProfileUser = "default", ProfileGuest = "guest", ProfileCheck = "check";

        static void UseProfile(string profile, bool clearOld)
        {
            var auth = AuthenticationService.Instance;
            if (auth.Profile == profile) return;
            if (auth.IsSignedIn) auth.SignOut(clearOld);
            auth.SwitchProfile(profile);
        }

        public async void EnsureGuest(Action<bool> done)
        {
            if (!Ready) { done(false); return; }
            var err = await InTurn(async () =>
            {
                UseProfile(ProfileGuest, false);
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }, e => { Debug.LogWarning("[PanPastry] Guest sign-in: " + e.Message); return e.Message; });
            done(err == null);
        }

        public async void ChangePassword(string current, string next, Action<string> done)
        {
            try
            {
                if (!SignedIn) { done("acc.err_cloud"); return; }
                await AuthenticationService.Instance.UpdatePasswordAsync(current, next);
                done(null);
            }
            catch (Exception e) { done(ErrorKey(e, "acc.err_wrong")); }
        }

        /// Thử đăng nhập ở một hồ sơ riêng rồi quay về phiên cũ: sai mật khẩu thì người chơi vẫn đang đăng nhập như trước.
        public async void CheckPassword(string user, string pass, Action<string> done)
        {
            if (!Ready) { done("acc.err_cloud"); return; }
            done(await InTurn(async () =>
            {
                var auth = AuthenticationService.Instance;
                UseProfile(ProfileCheck, false);
                try { await auth.SignInWithUsernamePasswordAsync(user, pass); }
                finally
                {
                    UseProfile(ProfileUser, true);
                    if (auth.SessionTokenExists)
                        try { await auth.SignInAnonymouslyAsync(); } // dùng lại phiên đã lưu
                        catch (Exception e) { Debug.LogWarning("[PanPastry] Session restore: " + e.Message); }
                }
            }, e => ErrorKey(e, "acc.err_wrong")));
        }

        bool erasing; // đang xoá tài khoản: không gửi thêm tiến trình / điểm (kẻo ghi lại thứ vừa xoá)

        /// Bỏ tên và điểm của người chơi khỏi bảng xếp hạng. Game không có quyền xoá hẳn một dòng (chỉ máy chủ quản trị mới được),
        /// nên ghi đè: tên trống, điểm 0, ẩn khỏi bảng. Phần còn lại chỉ là một mã ngẫu nhiên không gắn với ai.
        static async Task EraseScore(string board)
        {
            try { await LeaderboardsService.Instance.GetPlayerScoreAsync(board); }
            catch (LeaderboardsException e) when (e.Reason == LeaderboardsExceptionReason.EntryNotFound || e.Reason == LeaderboardsExceptionReason.NotFound
                || e.Reason == LeaderboardsExceptionReason.LeaderboardNotFound) { return; } // chưa từng lên bảng
            var left = await LeaderboardsService.Instance.AddPlayerScoreAsync(board, 0,
                new AddPlayerScoreOptions { Metadata = new Meta { name = "", closed = 1 } });
            if (left.Score > 0) // bảng để chế độ "giữ điểm cao nhất" thì ghi đè không ăn
                Debug.LogWarning("[PanPastry] Leaderboard " + board + ": đặt Update Type = Keep latest trên Unity Dashboard để xoá được điểm khi xoá tài khoản.");
        }

        public async void DeleteAccount(string board, Action<string> done)
        {
            try
            {
                if (!SignedIn) { done("acc.err_cloud"); return; }
                erasing = true;
                await Task.WhenAny(sending, Task.Delay(5000)); // tiến trình / điểm đang gửi dở: chờ xong rồi mới xoá
                // lỗi mạng giữa chừng thì dừng và báo lỗi, tài khoản vẫn còn để bấm xoá lại
                await EraseScore(board);
                try { await CloudSaveService.Instance.Data.Player.DeleteAsync(SaveField); }
                catch (CloudSaveException e) when (e.Reason == CloudSaveExceptionReason.NotFound) { } // chưa có bản lưu cũng được
                await AuthenticationService.Instance.DeleteAccountAsync();
                // xoá xong: bỏ hết phiên đăng nhập còn nhớ (không tự vào lại tài khoản vừa xoá)
                try { if (PlayerAccountService.Instance.IsSignedIn) PlayerAccountService.Instance.SignOut(); } catch (Exception) { }
                try { if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true); } catch (Exception) { }
                try { AuthenticationService.Instance.ClearSessionToken(); } catch (Exception) { }
                erasing = false;
                done(null);
            }
            catch (Exception e) { erasing = false; done(ErrorKey(e, "acc.err_cloud")); }
        }

        // ----- Tài khoản Unity (Unity Player Accounts: đăng nhập bằng email trên trang của Unity, có "Quên mật khẩu") -----
        public string AccountPortalUrl
        {
            get { try { return PlayerAccountService.Instance.AccountPortalUrl; } catch (Exception) { return null; } }
        }

        /// Mở trang đăng nhập của Unity (trình duyệt) và chờ người chơi đăng nhập xong → mã truy cập.
        static async Task<string> UnityAccessToken()
        {
            var pas = PlayerAccountService.Instance;
            if (pas.IsSignedIn && !string.IsNullOrEmpty(pas.AccessToken)) return pas.AccessToken;
            var tcs = new TaskCompletionSource<string>();
            Action ok = () => tcs.TrySetResult(pas.AccessToken);
            Action<RequestFailedException> fail = e => tcs.TrySetException(e);
            pas.SignedIn += ok;
            pas.SignInFailed += fail;
            try
            {
                await pas.StartSignInAsync();
                return await tcs.Task;
            }
            finally
            {
                pas.SignedIn -= ok;
                pas.SignInFailed -= fail;
            }
        }

        static string UnityErrorKey(Exception e)
        {
            string m = (e.Message ?? "").ToLowerInvariant();
            // chưa tạo cấu hình Unity Player Accounts (Project Settings → Services → Authentication) hoặc chưa bật trên Dashboard
            if (m.Contains("client") || m.Contains("settings") || m.Contains("configur") || m.Contains("not enabled")) return "acc.err_upa_setup";
            if (m.Contains("cancel")) return "acc.err_upa_cancel";
            if (m.Contains("already") && m.Contains("link")) return "acc.err_upa_linked";
            return ErrorKey(e, "acc.err_cloud");
        }

        public async void SignInUnity(Action<string, string> done)
        {
            if (!Ready) { done(null, "acc.err_cloud"); return; }
            string token, id = null;
            try { token = await UnityAccessToken(); }
            catch (Exception e) { done(null, UnityErrorKey(e)); return; }
            var err = await InTurn(async () =>
            {
                UseProfile(ProfileUser, false);
                if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
                await AuthenticationService.Instance.SignInWithUnityAsync(token);
                id = AuthenticationService.Instance.PlayerId;
            }, UnityErrorKey);
            done(id, err);
        }

        public async void LinkUnity(Action<string> done)
        {
            try
            {
                if (!SignedIn) { done("acc.err_cloud"); return; }
                string token = await UnityAccessToken();
                await AuthenticationService.Instance.LinkWithUnityAsync(token);
                done(null);
            }
            catch (Exception e) { done(UnityErrorKey(e)); }
        }

        public async void SignUp(string user, string pass, Action<string> done) => done(await InTurn(async () =>
        {
            UseProfile(ProfileUser, false);
            if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
            await AuthenticationService.Instance.SignUpWithUsernamePasswordAsync(user, pass);
        }, e => ErrorKey(e, "acc.err_cloud")));

        public async void SignIn(string user, string pass, Action<string> done) => done(await InTurn(async () =>
        {
            UseProfile(ProfileUser, false);
            if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
            await AuthenticationService.Instance.SignInWithUsernamePasswordAsync(user, pass);
        }, e => ErrorKey(e, "acc.err_wrong")));

        /// Đăng xuất: từ lúc gọi là không dùng phiên này nữa; chờ gửi nốt tiến trình (tối đa 5 giây) rồi xoá hẳn phiên khỏi máy.
        public async void SignOut()
        {
            if (!Ready) return;
            leaving++;
            var last = sending;
            await InTurn(async () =>
            {
                try
                {
                    await Task.WhenAny(last, Task.Delay(5000));
                    UseProfile(ProfileUser, false);
                    if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
                    else AuthenticationService.Instance.ClearSessionToken();
                    if (PlayerAccountService.Instance.IsSignedIn) PlayerAccountService.Instance.SignOut();
                }
                finally { leaving--; }
            }, e => { Debug.LogWarning("[PanPastry] Sign-out: " + e.Message); return e.Message; });
        }

        public async void RestoreSession(string user, string playerId, Action<bool> done)
        {
            if (!Ready) { done(false); return; }
            bool ok = false;
            await InTurn(async () =>
            {
                var auth = AuthenticationService.Instance;
                UseProfile(ProfileUser, false);
                if (!auth.IsSignedIn)
                {
                    if (!auth.SessionTokenExists) return;
                    await auth.SignInAnonymouslyAsync(); // dùng lại phiên đã lưu
                }
                ok = string.IsNullOrEmpty(playerId)
                    ? string.Equals((await auth.GetPlayerInfoAsync()).Username, user, StringComparison.OrdinalIgnoreCase)
                    : auth.PlayerId == playerId;
                if (!ok) auth.SignOut(true); // phiên còn nhớ là của tài khoản khác: bỏ
            }, e => e.Message);
            done(ok);
        }

        public async void Push(string json, Action<string> done = null)
        {
            try
            {
                if (!SignedIn || erasing) { done?.Invoke("acc.err_cloud"); return; }
                await Sending(CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { SaveField, json } }));
                done?.Invoke(null);
            }
            catch (Exception e) { done?.Invoke(ErrorKey(e, "acc.err_cloud")); }
        }

        // ----- Bảng xếp hạng (Unity Leaderboards) -----
        [Serializable] class Meta { public string name; public int closed; } // closed = 1: quán đang phá sản → ẩn khỏi bảng

        public string LastBoardError { get; private set; }

        public async void SubmitScore(string board, double score, string displayName, bool closed)
        {
            try
            {
                if (!SignedIn || erasing) return;
                await Sending(LeaderboardsService.Instance.AddPlayerScoreAsync(board, score,
                    new AddPlayerScoreOptions { Metadata = new Meta { name = displayName, closed = closed ? 1 : 0 } }));
                LastBoardError = null;
            }
            catch (Exception e)
            {
                LastBoardError = board + ": " + e.Message;
                Debug.LogWarning("[PanPastry] Leaderboard submit " + board + ": " + e.Message);
            }
        }

        public async void FetchBoard(string board, int limit, Action<List<CloudEntry>, CloudEntry, string> done)
        {
            var list = new List<CloudEntry>();
            CloudEntry me = null;
            try
            {
                if (!SignedIn) { done(list, null, "acc.err_cloud"); return; }
                string myId = AuthenticationService.Instance.PlayerId;
                var page = await LeaderboardsService.Instance.GetScoresAsync(board, new GetScoresOptions { Limit = limit, IncludeMetadata = true });
                foreach (var e in page.Results) { var x = ToEntry(e, myId); if (x != null) list.Add(x); } // bỏ quán đang phá sản
                try { me = ToEntry(await LeaderboardsService.Instance.GetPlayerScoreAsync(board, new GetPlayerScoreOptions { IncludeMetadata = true }), myId); }
                catch (Exception) { me = null; } // chưa có điểm trên bảng
                done(list, me, null);
            }
            catch (Exception e)
            {
                LastBoardError = board + ": " + e.Message;
                Debug.LogWarning("[PanPastry] Leaderboard fetch " + board + ": " + e.Message);
                done(list, me, ErrorKey(e, "acc.err_cloud"));
            }
        }

        static CloudEntry ToEntry(Unity.Services.Leaderboards.Models.LeaderboardEntry e, string myId)
        {
            string name = e.PlayerName;
            if (!string.IsNullOrEmpty(e.Metadata))
            {
                try
                {
                    var m = JsonUtility.FromJson<Meta>(e.Metadata);
                    if (m.closed != 0) return null; // quán đang phá sản: không hiện trên bảng
                    if (!string.IsNullOrEmpty(m.name)) name = m.name;
                }
                catch { }
            }
            return new CloudEntry { name = name, score = e.Score, rank = e.Rank + 1, isMe = e.PlayerId == myId };
        }

        public async void Pull(Action<string, string> done)
        {
            try
            {
                if (!SignedIn) { done(null, "acc.err_cloud"); return; }
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { SaveField });
                done(data.TryGetValue(SaveField, out var item) ? item.Value.GetAs<string>() : null, null);
            }
            catch (Exception e) { done(null, ErrorKey(e, "acc.err_cloud")); }
        }
    }
}
