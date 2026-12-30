using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace PanPastry
{
    /// Màn hình Loading lúc mở game: tranh nền từ đen dần hiện màu theo % thanh tải, xong thì mờ dần để lộ menu.
    public class LoadingScreen : MonoBehaviour
    {
        /// Đã hiện Loading một lần (dựng lại thế giới sau phá sản / thanh lý thì không hiện lại).
        public static bool Shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Shown = false; // chạy lại trong Editor (tắt domain reload) vẫn hiện Loading

        const string BarBg = "Ui/Cartoon RPG UI_Progress Bar - Background", BarFill = "Ui/Cartoon RPG UI_Progress Bar - Exp";
        float minFill, inset;
        Image paint, fill;
        Material satMat;
        RectTransform fillRt, inner;
        Text caption;
        CanvasGroup group;
        float progress, shown;

        public static void Show(RectTransform canvasRoot)
        {
            Shown = true;
            var root = UIKit.Fill(canvasRoot, "Loading");
            root.SetAsLastSibling();
            var go = root.gameObject.AddComponent<LoadingScreen>();
            go.Build(root);
        }

        void Build(RectTransform root)
        {
            group = root.gameObject.AddComponent<CanvasGroup>();
            var bg = UIKit.Image(root, Color.black); // chặn bấm xuyên trong lúc tải
            bg.raycastTarget = true;
            var sp = Art.Sprite("Logo/Background");
            if (sp != null)
            {
                paint = UIKit.Icon(UIKit.Rect(root, "Paint", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), sp);
                paint.preserveAspect = false;
                var fit = paint.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = sp.rect.width / sp.rect.height;
                paint.color = Color.black;
                // ảnh trắng đen → dần có màu (shader chỉnh độ bão hoà); thiếu shader thì dùng kiểu đen → màu
                var sh = Resources.Load<Shader>("Shaders/UISaturate");
                if (sh != null && sh.isSupported)
                {
                    satMat = new Material(sh);
                    paint.material = satMat;
                }
            }

            // thanh tải: asset có sẵn của bộ UI (khung nâu "Progress Bar - Background" + phần chạy cam "Progress Bar - Exp"),
            // cả hai 9-slice cùng tỉ lệ nên phần chạy nằm khít trong khung; thiếu asset thì dùng khung bo tròn tự vẽ
            var bar = UIKit.Rect(root, "Bar", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-440, 96), new Vector2(440, 170));
            inner = bar;
            fillRt = UIKit.Rect(bar, "Fill", Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            if (Art.Sprite(BarBg) != null && Art.Sprite(BarFill) != null)
            {
                UIKit.SetSprite(UIKit.Image(bar, Color.white), BarBg, Color.white, 1.3f);
                // phần chạy: khung RoundCard bo 16, viền nâu dày 3.3 → màu cam lấn nhẹ dưới mép viền (2.8) và bo góc đồng tâm,
                // nên không còn khe trắng giữa màu cam và viền
                inset = 2.8f;
                minFill = 28f;
                fillRt.offsetMin = new Vector2(inset, inset);
                fill = UIKit.Round(UIKit.Image(fillRt, Color.white), new Color(0.99f, 0.66f, 0.12f), 16f - inset);
                fillRt.SetAsLastSibling();
            }
            else
            {
                UIKit.Round(UIKit.Image(bar, Color.white), new Color(0.23f, 0.14f, 0.08f), 20f);
                fillRt.offsetMin = new Vector2(6, 6);
                fill = UIKit.Round(UIKit.Image(fillRt, Color.white), new Color(0.99f, 0.74f, 0.18f), 14f);
                inset = 6f;
                minFill = 60f;
            }

            // chữ "Đang tải..." nằm giữa thanh (không hiện số phần trăm)
            caption = UIKit.Text(UIKit.Rect(bar, "Caption", Vector2.zero, Vector2.one, new Vector2(0, 2), Vector2.zero),
                UIKit.SizeBody, TextAnchor.MiddleCenter, Color.white);
            caption.font = Gfx.DisplayFont;
            caption.fontStyle = FontStyle.Normal;
            caption.transform.SetAsLastSibling();
            foreach (var t in new[] { caption })
            {
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.15f, 0.08f, 0.03f, 0.9f);
                o.effectDistance = new Vector2(2, -2);
            }
            caption.text = Loc.T("ui.loading");
            Apply();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return null; // chờ khung đầu dựng xong bố cục
            // tải giả lập 5–10 giây (ngẫu nhiên mỗi lần mở): chạy từng chặng, có lúc chững lại như đang tải thật,
            // đủ lâu để thấy tranh chuyển dần từ trắng đen sang đủ màu
            float total = Random.Range(5f, 10f);
            int steps = Random.Range(5, 9);
            float from = 0f;
            for (int i = 1; i <= steps; i++)
            {
                float to = i == steps ? 1f : Mathf.Clamp(i / (float)steps + Random.Range(-0.05f, 0.05f), from + 0.04f, 0.97f);
                float run = total * 0.75f / steps * Random.Range(0.7f, 1.3f);   // thời gian chạy chặng này
                float wait = i == steps ? 0f : total * 0.25f / steps * Random.Range(0.3f, 1.7f); // chững lại sau chặng
                for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / run)
                {
                    progress = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                    Apply();
                    yield return null;
                }
                progress = from = to;
                Apply();
                if (wait > 0) yield return new WaitForSecondsRealtime(wait);
            }
            progress = 1f;
            Apply();
            yield return new WaitForSecondsRealtime(0.4f);
            // mờ dần cả màn Loading để lộ menu phía dưới (cùng tranh nền nên chuyển rất mượt)
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.6f) { group.alpha = 1f - k; yield return null; }
            if (satMat != null) Destroy(satMat);
            Destroy(gameObject);
        }

        void Apply()
        {
            // màu tranh: đen → đủ màu theo % tải (hơi đi trước một chút để cuối thanh đã sáng rõ)
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            if (paint != null && satMat != null)
            {
                // trắng đen (hơi tối lúc đầu) → đủ màu, sáng dần theo % tải
                satMat.SetFloat("_Saturation", p);
                float b = Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1.6f)));
                paint.color = new Color(b, b, b, 1f);
            }
            else if (paint != null) paint.color = new Color(p, p, p, 1f);
            float w = inner.rect.width - 2f * inset, h = inner.rect.height;
            float fw = progress <= 0.001f || w <= 0 ? 0f : Mathf.Max(minFill, progress * w);
            fillRt.gameObject.SetActive(fw > 0f);
            fillRt.offsetMax = new Vector2(inset + fw, -inset);
        }
    }

    /// Màn đen phủ toàn màn hình để chuyển cảnh nhẹ nhàng: tối dần → đổi cảnh → sáng dần.
    public class ScreenFader : MonoBehaviour
    {
        static ScreenFader inst;
        CanvasGroup group;
        Image img;
        bool busy;

        public static ScreenFader Get(RectTransform canvasRoot)
        {
            if (inst != null) return inst;
            var rt = UIKit.Rect(canvasRoot, "Fader", Vector2.zero, Vector2.one, new Vector2(-4000, -4000), new Vector2(4000, 4000));
            inst = rt.gameObject.AddComponent<ScreenFader>();
            inst.img = UIKit.Image(rt, Color.black);
            inst.group = rt.gameObject.AddComponent<CanvasGroup>();
            inst.group.alpha = 0f;
            inst.group.blocksRaycasts = false;
            rt.gameObject.SetActive(false);
            return inst;
        }

        public bool Busy => busy;

        /// Tối dần (outTime) → chạy mid → giữ chút → sáng dần (inTime). Chạy theo giờ thật (kể cả lúc game tạm dừng).
        public void Fade(Action mid, float outTime = 0.35f, float inTime = 0.45f)
        {
            if (busy) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            StartCoroutine(Run(mid, outTime, inTime));
        }

        /// Bắt đầu từ màn đen rồi sáng dần (vd. vừa dựng lại thế giới).
        public void FadeIn(float inTime = 0.5f)
        {
            if (busy) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            group.alpha = 1f;
            StartCoroutine(Run(null, 0f, inTime));
        }

        IEnumerator Run(Action mid, float outTime, float inTime)
        {
            busy = true;
            group.blocksRaycasts = true;
            for (float t = group.alpha; outTime > 0 && t < 1f; t += Time.unscaledDeltaTime / outTime) { group.alpha = Mathf.SmoothStep(0, 1, t); yield return null; }
            group.alpha = 1f;
            mid?.Invoke();
            transform.SetAsLastSibling(); // mid có thể mở bảng mới: màn đen vẫn nằm trên cùng
            yield return new WaitForSecondsRealtime(0.12f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / inTime) { group.alpha = 1f - Mathf.SmoothStep(0, 1, t); yield return null; }
            group.alpha = 0f;
            group.blocksRaycasts = false;
            busy = false;
            gameObject.SetActive(false);
        }
    }
}
