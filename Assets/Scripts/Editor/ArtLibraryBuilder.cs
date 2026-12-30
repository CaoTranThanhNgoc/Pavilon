using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PanPastry.EditorTools
{
    /// Dựng Assets/Resources/PanPastryArt.asset từ Assets/Materia.
    /// Tự chạy khi mở project (nếu thiếu hoặc khác phiên bản), hoặc qua menu PanPastry/Rebuild Art Library.
    [InitializeOnLoad]
    public static class ArtLibraryBuilder
    {
        public const int Version = 31;
        const string Root = "Assets/Materia/";
        const string OutDir = "Assets/Resources";
        const string OutPath = OutDir + "/" + Art.ResourcePath + ".asset";

        // Customer: chỉ lấy các anim game dùng, giảm số frame để nhẹ máy (Docs mục 7.4).
        static readonly string[] CustomerAnims =
        {
            "StandAndWait", "StandAndAngry", "ReadMenu", "CallWaiters", "Waiting For the Food01",
            "Eat", "Satisfied01", "Angry01", "BackViewAnim01"
        };

        // Nút / khung UI cần 9-slice: viền trái, dưới, phải, trên (pixel).
        static readonly Dictionary<string, Vector4> UiBorders = new Dictionary<string, Vector4>
        {
            ["Btn_Green"] = new Vector4(28, 30, 28, 24),
            ["Btn_Gray"] = new Vector4(28, 30, 28, 24),
            ["Btn_Red"] = new Vector4(28, 30, 28, 24),
            ["Btn_Yellow"] = new Vector4(28, 30, 28, 24),
            ["Bubble_Background"] = new Vector4(24, 24, 24, 24),
            ["Cartoon RPG UI_Window - Popup"] = new Vector4(40, 40, 40, 40),
            ["Cartoon RPG UI_Window - Dialogue"] = new Vector4(40, 40, 40, 40),
            ["Cartoon RPG UI_Progress Bar - Background"] = new Vector4(26, 26, 26, 26),
            ["Cartoon RPG UI_Progress Bar - Exp"] = new Vector4(26, 26, 26, 26),
            ["Button normal"] = new Vector4(40, 50, 40, 36),
            ["Button pressed"] = new Vector4(40, 50, 40, 36),
        };

        /// Món ăn bày trên quầy gỗ ở màn hình menu (khớp danh sách trong MainMenu).
        public static readonly string[] MenuFoods =
        {
            "Food_fast/1", "Food_fast/4", "Food_diff/16", "Food_Pastry/5", "Food_Pastry/13", "Food_fast/13", "Food_diff/11", "Food_Pastry/16", "Food_fast/2",
        };

        static ArtLibraryBuilder() => EditorApplication.delayCall += AutoBuild;

        static void AutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(OutPath);
            if (lib == null || lib.version != Version) Build();
        }

        [MenuItem("PanPastry/Rebuild Art Library")]
        public static void Build()
        {
            SetupUiImport();

            var lib = ScriptableObject.CreateInstance<ArtLibrary>();
            lib.version = Version;
            lib.grayShader = Shader.Find(Art.GrayShaderName);

            AddHappyHarvest(lib);
            AddWorkers(lib);
            // icon đồng hồ: bản PNG đã canh cùng cỡ từ sun_icon / moon_icon
            foreach (var key in new[] { "Ui/Clock_Sun", "Ui/Clock_Moon", "Ui/Light_On", "Ui/Light_Off" }) SingleSprite(Root + key + ".png");
            foreach (var folder in new[] { "Other Assets", "Ui", "Floor", "UI_update" })
                foreach (var file in Pngs(folder))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (folder == "Ui" && (name == "Artboard 1" || name == "sun_icon" || name == "moon_icon")) continue; // ảnh tổng hợp 1920×1080 và ảnh gốc của icon đồng hồ, không dùng
                    AddSprite(lib, folder + "/" + name);
                }
            AddSprite(lib, "Objects_1/item_money");
            AddSprite(lib, "Logo/logo_pavilon");                     // logo game (màn hình menu)
            SingleSprite(Root + "Logo/Background.png", false);
            AddSprite(lib, "Logo/Background");                       // tranh nền màn hình menu
            // cờ chọn ngôn ngữ (hình tròn) + nút nhạc / âm thanh bật – tắt
            foreach (var key in new[] { "Logo/vietnam", "Logo/united-kingdom", "Logo/BtnMusic", "Logo/BtnMusicOff", "Logo/BtnSound", "Logo/BtnSound Off" })
            {
                SingleSprite(Root + key + ".png");
                AddSprite(lib, key);
            }
            // cần điều khiển: đế + núm
            foreach (var key in new[] { "Joystick/Joystick_Base", "Joystick/Joystick_Knob" })
            {
                SingleSprite(Root + key + ".png");
                AddSprite(lib, key);
            }
            foreach (var key in MenuFoods) AddSprite(lib, key);      // món ăn bày trên quầy ở màn hình menu
            foreach (var key in new[] { "shine_01", "shine_02", "shine_03" }) AddSprite(lib, "Objects_1/" + key);
            foreach (var kind in new[] { "Wooden", "Brick" })
                for (int lv = 1; lv <= 4; lv++) AddSprite(lib, "warehouse/Houses and Warehouses_" + kind + " Warehouse - Level " + lv);
            foreach (var key in new[] { "box_01", "box_02", "box_03", "spring_01", "spring_02", "spring_03" }) AddSprite(lib, "Objects_1/" + key);
            foreach (var key in new[] { "object-04", "object-05", "object-06", "object-10", "object-11", "object-12", "object-24", "object-28" }) AddSprite(lib, "Objects_2/" + key);
            foreach (var d in DishDB.All) AddSprite(lib, d.sprite);
            foreach (var i in IngredientDB.All) AddSprite(lib, IngredientDB.Icon(i));

            AddAnim(lib, "Car01", "Car/Car01", 1, 20f);
            AddAnim(lib, "Bike01", "Car/Bike01", 1, 8f);
            AddSprite(lib, "RoadTile/01/1");
            for (int i = 1; i <= Layout.CarSprites; i++) AddSprite(lib, "Car/car_updown/car_" + i.ToString("00"));
            foreach (var key in new[] { "Display1", "Display2", "Display4", "Lamp1", "CashRegister", "OpenBox" }) AddSprite(lib, "Other Assets/" + key);
            // Khung thừa đã được lược khỏi project: lấy mọi khung còn lại (tốc độ giữ nguyên như trước)
            foreach (var a in new[] { "Cooking", "WaitForOrder1" }) AddAnim(lib, "Chef/" + a, "Characters/Chef/" + a, 1, 7.5f);
            foreach (var dir in Directory.GetDirectories(Root + "Characters/Waiters"))
            {
                string a = Path.GetFileName(dir);
                AddAnim(lib, "Waiters/" + a, "Characters/Waiters/" + a, 1, 7.5f);
            }
            for (int i = 1; i <= 10; i++)
            {
                string c = "Customer" + i.ToString("00");
                foreach (var a in CustomerAnims) AddAnim(lib, c + "/" + a, "Characters/" + c + "/" + a, 1, 10f / 3f);
            }

            Directory.CreateDirectory(OutDir);
            var existing = AssetDatabase.LoadAssetAtPath<ArtLibrary>(OutPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(lib, existing);
                EditorUtility.SetDirty(existing);
            }
            else AssetDatabase.CreateAsset(lib, OutPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PanPastry] ArtLibrary: {lib.sprites.Count} sprite, {lib.anims.Count} anim → {OutPath}");
        }

        /// Ảnh đặt chế độ "nhiều sprite" mà chưa cắt thì không có sprite nào: chuyển sang 1 sprite.
        static void SingleSprite(string path, bool crisp = true)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            // nút nhỏ trên UI: không nén + có mipmap để thu nhỏ vẫn nét, không mờ / răng cưa
            if (ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
                && (!crisp || ti.mipmapEnabled && ti.textureCompression == TextureImporterCompression.Uncompressed)) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            if (crisp)
            {
                ti.mipmapEnabled = true;
                ti.filterMode = FilterMode.Trilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }

        static IEnumerable<string> Pngs(string folder) =>
            Directory.Exists(Root + folder)
                ? Directory.GetFiles(Root + folder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p)
                : Enumerable.Empty<string>();

        static Sprite LoadSprite(string assetPath)
        {
            Sprite best = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (o is Sprite s && (best == null || s.rect.width * s.rect.height > best.rect.width * best.rect.height))
                    best = s;
            return best;
        }

        static void AddSprite(ArtLibrary lib, string key)
        {
            if (string.IsNullOrEmpty(key) || lib.sprites.Any(s => s.key == key)) return;
            var sp = LoadSprite(Root + key + ".png");
            if (sp == null) { Debug.LogWarning("[PanPastry] Không thấy sprite: " + key); return; }
            lib.sprites.Add(new ArtSprite { key = key, sprite = sp });
        }

        static void AddAnim(ArtLibrary lib, string key, string folder, int step, float fps)
        {
            var files = Pngs(folder).ToList();
            if (files.Count == 0) { Debug.LogWarning("[PanPastry] Không thấy anim: " + folder); return; }
            var frames = new List<Sprite>();
            var offsets = new List<Vector2>();
            for (int i = 0; i < files.Count; i += step)
            {
                var sp = LoadSprite(files[i]);
                if (sp == null) continue;
                var tex = new Vector2(sp.texture.width, sp.texture.height);
                frames.Add(sp);
                offsets.Add((sp.rect.position + sp.pivot - tex / 2f) / sp.pixelsPerUnit);
            }
            lib.anims.Add(new ArtAnim { key = key, fps = fps / step, frames = frames.ToArray(), offsets = offsets.ToArray() });
        }

        // ----- Người làm thuê ở Farm (Materia/Worker): ảnh 700 px → thu còn 256 px, lấy 1/3 số khung cho nhẹ -----
        static void AddWorkers(ArtLibrary lib)
        {
            foreach (var w in FarmWorkers.Art)
            {
                string dir = "Worker/" + w + "/";
                if (Directory.Exists(Root + dir + "Front"))
                {
                    WorkerAnim(lib, "Worker/" + w + "/Idle", dir + "Front/PNG Sequences/Idle");
                    WorkerAnim(lib, "Worker/" + w + "/Walk_Front", dir + "Front/PNG Sequences/Walk");
                    WorkerAnim(lib, "Worker/" + w + "/Walk_Side", dir + "Side/PNG Sequences/Walk");
                    WorkerAnim(lib, "Worker/" + w + "/Walk_Back", dir + "Back/PNG Sequences/Walk");
                }
                else WorkerAnim(lib, "Worker/" + w + "/Idle", dir + "Idle");
            }
        }

        static void WorkerAnim(ArtLibrary lib, string key, string folder)
        {
            const int Step = 3;
            var files = Pngs(folder).ToList();
            for (int i = 0; i < files.Count; i += Step)
            {
                if (!(AssetImporter.GetAtPath(files[i]) is TextureImporter ti)) continue;
                if (ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single && ti.maxTextureSize == 256) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.maxTextureSize = 256;
                ti.mipmapEnabled = true;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            AddAnim(lib, key, folder, Step, 24f);
        }

        // ----- Happy Harvest (Unity 2D sample): hình khu Farm -----
        const string HH = Root + "HappyHarvest/";

        /// Mọi PNG trong HappyHarvest → khoá "HH/<tên file>" (sheet nhiều ô: lấy ô lớn nhất, game cắt lại bằng Art.Slice từ texture);
        /// rule tile, nhân vật PSD có xương và bộ điều khiển hoạt ảnh → lib.objects.
        static void AddHappyHarvest(ArtLibrary lib)
        {
            if (!Directory.Exists(HH)) { Debug.LogWarning("[PanPastry] Chưa có " + HH); return; }
            foreach (var file in Directory.GetFiles(HH, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                string key = "HH/" + Path.GetFileNameWithoutExtension(file);
                var sp = LoadSprite(file);
                if (sp != null && !lib.sprites.Any(s => s.key == key)) lib.sprites.Add(new ArtSprite { key = key, sprite = sp });
            }
            void Obj(string key, string path)
            {
                var o = AssetDatabase.LoadMainAssetAtPath(HH + path);
                if (o == null) { Debug.LogWarning("[PanPastry] Không thấy " + HH + path); return; }
                lib.objects.Add(new ArtObject { key = key, obj = o });
            }
            Obj("HH/Tile/Grass", "Tiles/Grass/Tiles/RuleTile_Grass.asset");
            Obj("HH/Tile/GrassDark", "Tiles/Grass/RuleTile_GrassDarker.asset");
            Obj("HH/Tile/Dirt", "Tiles/Dirt/RuleTile_Dirt.asset");
            Obj("HH/Tile/Walkway", "Tiles/Walkway/Tiles/RuleTile_Walkway.asset");
            Obj("HH/Tile/Soil", "Tiles/Soil/Tiles/RuleTile_SoilDig.asset");
            Obj("HH/Tile/SoilWet", "Tiles/SoilWatered/Tiles/RuleTIle_Soil_Watered.asset");
            Obj("HH/Tile/Pines", "Tiles/Pinetrees/RuleTile_Pinetrees.asset");
            Obj("HH/Chicken", "Animals/Chicken/PSD/PSD_Chicken.psd");
            Obj("HH/ChickenCtrl", "Animals/Chicken/Animations/Controller_Prefab_Chicken.controller");
            Obj("HH/Cow", "Animals/Cow/PSD/PSD_Cow.psd");
            Obj("HH/CowCtrl", "Animals/Cow/Animation/Controller_cow.controller");
            Obj("HH/Pig", "Animals/Piggy/PSD/PSD_Piggy.psd");
            Obj("HH/PigCtrl", "Animals/Piggy/Animation/Controller_piggy.controller");
            Obj("HH/Scarecrow", "Environment/Scarecrow/PSD/PSD_Scarecow.psd");
            Obj("HH/ScarecrowCtrl", "Environment/Scarecrow/Animations/Controller_Scarecow.controller");
            Obj("HH/Market", "Environment/Market/PSD/PSD_Market.psd");
            Obj("HH/MarketCtrl", "Environment/Market/Animation/Controller_PSD_Market.controller");
        }

        static void SetupUiImport()
        {
            foreach (var kv in UiBorders)
            {
                string path = Root + "Ui/" + kv.Key + ".png";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                // 9-slice dùng cả cho SpriteRenderer (thanh thời gian trong world) → cần mesh Full Rect
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                bool fullRect = st.spriteMeshType == SpriteMeshType.FullRect;
                if (ti.spriteImportMode == SpriteImportMode.Single && ti.spriteBorder == kv.Value && fullRect) continue;
                st.spriteMode = (int)SpriteImportMode.Single;
                st.spriteBorder = kv.Value;
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spriteBorder = kv.Value;
                ti.SaveAndReimport();
            }
        }
    }
}
