using UnityEngine;

namespace PanPastry
{
    /// Công tắc đèn thật gắn trên tường sau của nhà hàng: chạm để bật / tắt đèn trong quán (GameState.lightsOn, NightSky vẽ ánh sáng).
    /// Trời tối mà chưa bật thì công tắc vẫn sáng rõ cho dễ tìm.
    public class LightSwitch : MonoBehaviour, IClickable
    {
        const string OnKey = "Ui/Light_On", OffKey = "Ui/Light_Off";
        const float Height = 0.78f;
        const int GlowOrder = 4905; // trên màn đêm (NightSky)
        static int hintDay = -1;    // mỗi đêm chỉ nhắc một lần
        SpriteRenderer body;
        Vector3 scale;
        int order;
        float press;

        static GameState S => GameManager.I.S;

        public void Build(Vector2 pos)
        {
            transform.position = pos;
            order = Gfx.SortY(pos.y);
            body = Gfx.Pic(transform, "Body", OffKey, Vector2.zero, new Vector2(Height, Height), order, new Color(0.96f, 0.94f, 0.89f));
            scale = body.transform.localScale;
            Gfx.Collider(gameObject, new Vector2(1.2f, 1.2f)); // rộng hơn hình cho dễ chạm
        }

        public void OnClick()
        {
            S.lightsOn = !S.lightsOn;
            press = 1f;
            AudioManager.Play("ui_toggle");
        }

        void Update()
        {
            bool on = S.lightsOn;
            var sp = Art.Sprite(on ? OnKey : OffKey);
            if (sp != null) body.sprite = sp;
            bool find = !on && SkyCurve.Dark(GameClock.Hour(S)) > 0.35f;
            body.sortingOrder = find ? GlowOrder : order;
            press = Mathf.MoveTowards(press, 0f, Time.deltaTime * 6f);
            body.transform.localScale = scale * (1f - 0.08f * press);

            int day = GameClock.Day(S);
            if (find && !S.atFarm && S.tutorialDone && hintDay != day && GameManager.I.Taking && Hud.I != null)
            {
                hintDay = day;
                Hud.I.Toast(Loc.T("light.hint"), Zone.Hall);
            }
        }
    }
}