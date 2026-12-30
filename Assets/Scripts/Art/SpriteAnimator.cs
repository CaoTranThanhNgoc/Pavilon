using UnityEngine;

namespace PanPastry
{
    /// Chạy anim frame-by-frame từ ArtLibrary. Gốc object = tâm khung hình gốc của nhân vật.
    public class SpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer Renderer { get; private set; }
        public float Speed = 1f;

        ArtAnim anim;
        float time, scale;
        bool flip;

        public static SpriteAnimator Create(Transform parent, string name, Vector2 localPos, float scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var a = go.AddComponent<SpriteAnimator>();
            var child = new GameObject("Sprite");
            child.transform.SetParent(go.transform, false);
            child.transform.localScale = new Vector3(scale, scale, 1);
            a.Renderer = child.AddComponent<SpriteRenderer>();
            a.Renderer.sortingOrder = order;
            if (Gfx.SpriteMat != null) a.Renderer.sharedMaterial = Gfx.SpriteMat;
            a.scale = scale;
            return a;
        }


        public void Play(string key, bool restart = false)
        {
            var a = Art.Anim(key);
            if (a == null || (a == anim && !restart)) return;
            anim = a;
            time = 0;
            Apply();
        }

        public bool Flip
        {
            set
            {
                if (flip == value) return;
                flip = value;
                Apply();
            }
        }

        public int Order { set => Renderer.sortingOrder = value; }
        public Color Color { set => Renderer.color = value; }

        void Update()
        {
            if (anim == null) return;
            time += Time.deltaTime * Speed;
            Apply();
        }

        void Apply()
        {
            if (anim == null) return;
            int i = (int)(time * anim.fps) % anim.frames.Length;
            Renderer.sprite = anim.frames[i];
            Renderer.flipX = flip;
            var o = anim.offsets != null && i < anim.offsets.Length ? anim.offsets[i] * scale : Vector2.zero;
            Renderer.transform.localPosition = new Vector3(flip ? -o.x : o.x, o.y, 0);
        }
    }
}
