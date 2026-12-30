using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    [Serializable]
    public class ArtSprite
    {
        public string key;
        public Sprite sprite;
    }

    [Serializable]
    public class ArtAnim
    {
        public string key;
        public float fps;
        public Sprite[] frames;
        public Vector2[] offsets; // bù vị trí do Unity cắt sát viền từng frame (đơn vị world gốc)
    }

    /// Tài nguyên khác (rule tile, nhân vật PSD có xương, bộ điều khiển hoạt ảnh).
    [Serializable]
    public class ArtObject
    {
        public string key;
        public UnityEngine.Object obj;
    }

    /// Danh mục hình dùng trong game. Được dựng tự động bởi Editor/ArtLibraryBuilder
    /// (menu PanPastry/Rebuild Art Library) vào Assets/Resources/PanPastryArt.asset.
    public class ArtLibrary : ScriptableObject
    {
        public int version;
        public Shader grayShader; // tham chiếu để shader được đưa vào bản build
        public List<ArtSprite> sprites = new List<ArtSprite>();
        public List<ArtAnim> anims = new List<ArtAnim>();
        public List<ArtObject> objects = new List<ArtObject>();
    }

    public static class Art
    {
        public const string ResourcePath = "PanPastryArt";
        public const string GrayShaderName = "PanPastry/SpriteGrayscale";

        static bool loaded;
        static Shader grayShader;
        static Material grayMat;

        /// Vật liệu trắng đen cho món / trạm chưa mở. Null nếu không có shader.
        public static Material GrayMaterial
        {
            get
            {
                Ensure();
                if (grayMat == null)
                {
                    var sh = grayShader != null ? grayShader : Shader.Find(GrayShaderName);
                    if (sh != null) grayMat = new Material(sh);
                }
                return grayMat;
            }
        }
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, ArtAnim> anims = new Dictionary<string, ArtAnim>();
        static readonly Dictionary<string, UnityEngine.Object> objects = new Dictionary<string, UnityEngine.Object>();

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            var lib = Resources.Load<ArtLibrary>(ResourcePath);
            if (lib == null)
            {
                Debug.LogWarning("[PanPastry] Chưa có ArtLibrary, dùng hình khối. Chạy menu PanPastry/Rebuild Art Library.");
                return;
            }
            grayShader = lib.grayShader;
            foreach (var s in lib.sprites) if (s.sprite != null) sprites[s.key] = s.sprite;
            foreach (var a in lib.anims) if (a.frames != null && a.frames.Length > 0) anims[a.key] = a;
            if (lib.objects != null) foreach (var o in lib.objects) if (o.obj != null) objects[o.key] = o.obj;
        }

        public static Sprite Sprite(string key)
        {
            Ensure();
            return key != null && sprites.TryGetValue(key, out var s) ? s : null;
        }

        public static ArtAnim Anim(string key)
        {
            Ensure();
            return key != null && anims.TryGetValue(key, out var a) ? a : null;
        }

        public static Sprite Food(DishDef d) => Sprite(d.sprite);

        /// Rule tile / prefab nhân vật PSD / bộ điều khiển hoạt ảnh theo khoá.
        public static T Obj<T>(string key) where T : UnityEngine.Object
        {
            Ensure();
            return key != null && objects.TryGetValue(key, out var o) ? o as T : null;
        }

        // ----- Cắt hình từ sprite sheet pixel-art (khu Farm) -----
        public const float PixelPPU = 32f; // 32 px = 1 đơn vị world
        static readonly Dictionary<string, Sprite> slices = new Dictionary<string, Sprite>();

        /// Cắt vùng (x, y, w, h) tính theo pixel, gốc góc trên-trái của sheet. pivotY: 0 = chân hình, 0.5 = giữa.
        public static Sprite Slice(string sheet, int x, int y, int w, int h, float pivotY = 0.5f, int border = 0, float ppu = PixelPPU)
        {
            string key = sheet + ":" + x + "," + y + "," + w + "," + h + "," + pivotY + "," + border + "," + ppu;
            if (slices.TryGetValue(key, out var cached)) return cached;
            var src = Sprite(sheet);
            Sprite sp = null;
            if (src != null)
            {
                var tex = src.texture;
                sp = UnityEngine.Sprite.Create(tex, new Rect(x, tex.height - y - h, w, h), new Vector2(0.5f, pivotY), ppu, 0, SpriteMeshType.FullRect,
                    new Vector4(border, border, border, border)); // border > 0: khung 9 ô (viền giữ nguyên, giữa lát lặp)
                sp.name = key;
            }
            slices[key] = sp;
            return sp;
        }
    }
}
