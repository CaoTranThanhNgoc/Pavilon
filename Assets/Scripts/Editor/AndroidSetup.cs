using UnityEditor;
using UnityEngine;

namespace PanPastry.EditorTools
{
    /// Android tối thiểu: hạ từ Android 15 (API 35) xuống Android 8 (API 26) để máy cũ cũng cài được game.
    /// Chỉ chạy một lần khi đang để API 35; sau đó tự chọn số khác trong Player Settings thì giữ nguyên.
    [InitializeOnLoad]
    public static class AndroidSetup
    {
        const string Done = "PanPastry.AndroidMin26";

        static AndroidSetup() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            if (EditorPrefs.GetBool(Done, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if ((int)PlayerSettings.Android.minSdkVersion == 35)
            {
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                AssetDatabase.SaveAssets();
                Debug.Log("[PanPastry] Android tối thiểu: API 26 (Android 8).");
            }
            EditorPrefs.SetBool(Done, true);
        }
    }
}
