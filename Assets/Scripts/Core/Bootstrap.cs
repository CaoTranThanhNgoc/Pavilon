using UnityEngine;

namespace PanPastry
{
    /// Tự dựng game khi bấm Play: không cần kéo thả gì vào scene.
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() => Build();

        /// Dựng toàn bộ game (lúc mở game và sau khi đổi tài khoản nạp lại cảnh).
        public static void Build()
        {
            if (Object.FindAnyObjectByType<GameManager>() != null) return;

            Application.targetFrameRate = 60;
            Application.runInBackground = false; // rời khỏi game thì game dừng hẳn, không chạy ngầm
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;

            var cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.09f);
            cam.gameObject.AddComponent<CameraController>();

            var root = new GameObject("PanPastry");
            root.AddComponent<AudioManager>();
            root.AddComponent<GameManager>();
            root.AddComponent<World>();
            root.AddComponent<Hud>();
        }
    }
}
