using UnityEditor;
using UnityEngine;

namespace PanPastry.EditorTools
{
    /// Lối tắt để thử game trong Editor (chỉ chạy khi đang Play, không có trong bản build).
    public static class DebugMenu
    {
        [MenuItem("PanPastry/Thử nghiệm/Mở khoá và tới Farm")]
        static void GoFarm()
        {
            if (!Ready()) return;
            GameManager.I.S.farmUnlocked = true;
            Owner.I?.GoToFarm();
        }

        [MenuItem("PanPastry/Thử nghiệm/Nhận việc trồng trọt ở Farm")]
        static void JobCrop() => Job(0);

        [MenuItem("PanPastry/Thử nghiệm/Nhận việc chăn nuôi ở Farm")]
        static void JobAnimal() => Job(1);

        [MenuItem("PanPastry/Thử nghiệm/Cộng 1000 tiền")]
        static void AddMoney()
        {
            if (!Ready()) return;
            GameManager.I.S.money += 1000;
        }

        static void Job(int job)
        {
            if (!Ready()) return;
            GameManager.I.S.farmUnlocked = true;
            GameManager.I.S.farmJob = job;
            Owner.I?.GoToFarm();
        }

        static bool Ready()
        {
            if (Application.isPlaying && GameManager.I != null) return true;
            EditorUtility.DisplayDialog("PanPastry", "Hãy bấm Play và vào game trước (qua màn hình menu).", "OK");
            return false;
        }
    }
}
