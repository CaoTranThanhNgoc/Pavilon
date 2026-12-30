using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace PanPastry.EditorTools
{
    /// Gắn icon app cho Android. Android 8 trở lên cần icon "Adaptive" (2 lớp, máy tự cắt tròn / bo góc);
    /// để trống ô này thì máy thu nhỏ icon thường vào giữa một khung trắng → icon trông nhỏ.
    /// Chỉ điền những ô còn trống, nên icon tự chọn trong Player Settings không bị đổi.
    [InitializeOnLoad]
    public static class AppIconSetup
    {
        const string Adaptive = "Assets/AppIcon/AppIcon_Adaptive.png", Round = "Assets/AppIcon/AppIcon_Round.png";

        static AppIconSetup() => EditorApplication.delayCall += () => Apply(false);

        [MenuItem("PanPastry/Gắn lại icon app")]
        static void Again() => Apply(true);

        static void Apply(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Texture2D adaptive = Load(Adaptive), round = Load(Round);
            if (adaptive == null || round == null) return;
            bool changed = false;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                if (icons.Length == 0) continue;
                bool layered = icons[0].maxLayerCount >= 2;
                if (!layered && !kind.ToString().Contains("Round")) continue; // ô thường: dùng Default Icon
                if (!force && icons.Any(i => i.GetTextures().Any(t => t != null))) continue;
                foreach (var i in icons)
                    if (layered) i.SetTextures(adaptive, adaptive); // hình kín cả khung nên hai lớp dùng chung
                    else i.SetTextures(round);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                changed = true;
            }
            if (!changed) return;
            AssetDatabase.SaveAssets();
            Debug.Log("[PanPastry] Đã gắn icon app cho Android (Adaptive + Round).");
        }

        static Texture2D Load(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && (imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed))
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
