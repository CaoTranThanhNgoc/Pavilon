using System;
using System.Collections.Generic;

namespace PanPastry
{
    /// Cầu nối tới dịch vụ tài khoản / lưu trữ đám mây. Phần cài đặt thật (Unity Gaming Services) nằm ở
    /// assembly PanPastry.CloudUGS và chỉ được biên dịch khi đã có package Cloud Save; thiếu package thì
    /// Impl = null và game dùng tài khoản lưu trên máy.
    public static class CloudBridge
    {
        public static ICloudAccounts Impl;
        public static bool Available => Impl != null && Impl.Ready;
    }

    /// Mọi callback trả về khoá lỗi (bảng chữ Loc) hoặc null nếu thành công.
    public interface ICloudAccounts
    {
        /// Dịch vụ đã khởi tạo xong (project đã liên kết Unity Cloud, có mạng lúc khởi động).
        bool Ready { get; }
        bool SignedIn { get; }
        /// Mã người chơi của phiên hiện tại (null = chưa đăng nhập).
        string PlayerId { get; }
        void SignUp(string user, string pass, Action<string> done);
        void SignIn(string user, string pass, Action<string> done);
        void SignOut();
        /// Đăng nhập lại bằng phiên đã lưu trên máy (không cần mật khẩu). Phiên đó phải đúng là của tài khoản user (playerId rỗng: so tên đăng nhập).
        void RestoreSession(string user, string playerId, Action<bool> done);
        void Push(string json, Action<string> done = null);
        /// Tải bản lưu trên mây: (json hoặc null nếu chưa có, khoá lỗi).
        void Pull(Action<string, string> done);

        /// Gửi điểm lên bảng xếp hạng (tên nhà hàng / người chơi kèm theo để hiển thị).
        /// closed = quán đang phá sản: vẫn gửi để cập nhật, nhưng bảng xếp hạng ẩn mục này.
        void SubmitScore(string board, double score, string displayName, bool closed);
        /// Lỗi gần nhất khi gửi / tải bảng xếp hạng (null = ổn) — hiện cho người chơi để biết vì sao chưa đồng bộ.
        string LastBoardError { get; }
        /// Lấy top người chơi thật + hạng của mình: (danh sách, mục của mình hoặc null, khoá lỗi).
        void FetchBoard(string board, int limit, Action<List<CloudEntry>, CloudEntry, string> done);

        /// Chơi khách: đăng nhập ẩn danh (hồ sơ riêng, giữ nguyên danh tính trên máy) để gửi điểm / xem chung bảng xếp hạng.
        void EnsureGuest(Action<bool> done);
        /// Đổi mật khẩu khi đang đăng nhập (cần mật khẩu hiện tại).
        void ChangePassword(string current, string next, Action<string> done);
        /// Xoá vĩnh viễn tài khoản đang đăng nhập + bản lưu trên mây.
        void DeleteAccount(string board, Action<string> done);
        /// Hỏi máy chủ xem mật khẩu có đúng không, không làm mất phiên đang dùng.
        void CheckPassword(string user, string pass, Action<string> done);

        /// Đăng nhập / đăng ký bằng Tài khoản Unity (email; trang của Unity có sẵn "Quên mật khẩu"): (mã người chơi, khoá lỗi).
        void SignInUnity(Action<string, string> done);
        /// Gắn Tài khoản Unity (email) vào tài khoản tên + mật khẩu đang đăng nhập → sau này lấy lại được qua email.
        void LinkUnity(Action<string> done);
        /// Trang quản lý Tài khoản Unity (đổi mật khẩu, email…).
        string AccountPortalUrl { get; }
    }

    /// Một dòng bảng xếp hạng lấy từ máy chủ.
    public class CloudEntry
    {
        public string name;
        public double score;
        public int rank;       // hạng trên máy chủ (1 = đầu bảng)
        public bool isMe;
    }
}
