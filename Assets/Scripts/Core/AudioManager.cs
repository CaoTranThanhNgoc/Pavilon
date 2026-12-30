using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    /// Âm thanh: nhạc nền (menu / thường / cao điểm, chuyển mượt) + hiệu ứng.
    /// File nằm trong Resources/Audio (tên = khoá). Thiếu file thì im lặng, game vẫn chạy.
    /// Mỗi hiệu ứng có khoảng nghỉ tối thiểu và giới hạn số tiếng cùng lúc để không bị ồn.
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        const string MusicPref = "panpastry.music", SfxPref = "panpastry.sfx";
        const int Voices = 10;
        const float MusicVolume = 0.45f, FadeSpeed = 1.2f;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        AudioSource musicA, musicB;
        string musicKey;

        public bool MusicOn { get; private set; }
        public bool SfxOn { get; private set; }

        void Awake()
        {
            I = this;
            MusicOn = PlayerPrefs.GetInt(MusicPref, 1) == 1;
            SfxOn = PlayerPrefs.GetInt(SfxPref, 1) == 1;
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            musicA = NewSource(true);
            musicB = NewSource(true);
            for (int i = 0; i < Voices; i++) voices.Add(NewSource(false));
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        AudioClip Clip(string key)
        {
            if (!clips.TryGetValue(key, out var c))
            {
                c = Resources.Load<AudioClip>("Audio/" + key);
                clips[key] = c;
            }
            return c;
        }

        // ---------- Hiệu ứng ----------

        /// Phát hiệu ứng. minGap: khoảng nghỉ tối thiểu giữa hai lần phát cùng tiếng.
        public static void Play(string key, float volume = 1f, float minGap = 0.06f, float pitchJitter = 0.04f) =>
            I?.PlayInternal(key, volume, minGap, pitchJitter);

        /// Hiệu ứng tại một chỗ trong thế giới: ngoài màn hình thì nhỏ dần (đứng ở sảnh không nghe ồn dây chuyền).
        public static void PlayAt(string key, Vector2 pos, float volume = 1f, float minGap = 0.08f)
        {
            if (I == null) return;
            var cam = Camera.main;
            if (cam != null)
            {
                float halfW = cam.orthographicSize * cam.aspect;
                float off = Mathf.Abs(pos.x - cam.transform.position.x) - halfW;
                if (off > 0) volume *= Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(off / 10f));
            }
            I.PlayInternal(key, volume, minGap, 0.06f);
        }

        void PlayInternal(string key, float volume, float minGap, float pitchJitter)
        {
            if (!SfxOn || volume <= 0.01f) return;
            float now = Time.unscaledTime;
            if (lastPlay.TryGetValue(key, out var t) && now - t < minGap) return;
            var clip = Clip(key);
            if (clip == null) return;
            lastPlay[key] = now;
            AudioSource src = null;
            foreach (var v in voices) if (!v.isPlaying) { src = v; break; }
            if (src == null) return; // đủ tiếng rồi: bỏ qua cho đỡ ồn
            src.clip = clip;
            src.volume = volume;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.Play();
        }

        // ---------- Nhạc nền ----------

        void Update()
        {
            var gm = GameManager.I;
            string want = Hud.I != null && Hud.I.MenuOpen ? "music_menu"
                : gm != null && gm.InRush ? "music_rush" : "music_game";
            if (want != musicKey)
            {
                musicKey = want;
                // nguồn đang tắt dần nhường chỗ cho bài mới
                var tmp = musicA;
                musicA = musicB;
                musicB = tmp;
                musicA.clip = Clip(want);
                musicA.volume = 0f;
                if (musicA.clip != null) musicA.Play();
            }
            float target = MusicOn ? MusicVolume : 0f;
            float dt = Time.unscaledDeltaTime * FadeSpeed;
            musicA.volume = Mathf.MoveTowards(musicA.volume, target, dt);
            musicB.volume = Mathf.MoveTowards(musicB.volume, 0f, dt);
            if (musicB.isPlaying && musicB.volume <= 0f) musicB.Stop();
        }

        public void SetMusic(bool on)
        {
            MusicOn = on;
            PlayerPrefs.SetInt(MusicPref, on ? 1 : 0);
        }

        public void SetSfx(bool on)
        {
            SfxOn = on;
            PlayerPrefs.SetInt(SfxPref, on ? 1 : 0);
        }
    }
}
