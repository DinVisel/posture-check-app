using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The child's reward at the end of the check (step 3.2, storyboard frame 7): a badge pops in over
    /// turning rays and falling confetti, and the mascot cheers. The child sees only the badge, never the
    /// results. A grown-up press-and-hold button leads on to the parent screen, so a quick tap from the
    /// child does not open it. Badge image: config "assets.badge" (a medal drawn in code if empty).
    /// </summary>
    public static class BadgeScreen
    {
        const float HoldSeconds = 1.2f;
        const int ConfettiCount = 36;

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>Shows the badge; returns once a grown-up has held the button.</summary>
        public static IEnumerator Run(Transform parent, Mascot mascot)
        {
            var cfg = AppConfig.Current;
            Ui.EnsureEventSystem();
            var canvas = Ui.Canvas("BadgeCanvas", parent, 25); // below the mascot (30)
            var root = canvas.transform;
            // scr-exit: teal glow near the top fading to navy.
            Ui.RadialBackground(root, "Background", Ui.Theme.Teal700, Ui.Theme.Navy900, new Vector2(0.5f, 0.82f), 0.95f);

            // Confetti behind everything else.
            var confetti = new RectTransform[ConfettiCount];
            var speeds = new Vector3[ConfettiCount]; // x drift, y fall, spin
            Color[] palette = { cfg.PostureLineColor, cfg.UiColor, cfg.PostureLineOutOfRangeColor, Ui.Theme.Amber400, Color.white };
            for (int i = 0; i < ConfettiCount; i++)
            {
                var piece = Ui.Panel(root, "Confetti", new Vector2(Random.value, 1.1f + Random.value * 0.9f),
                                     new Vector2(Random.Range(18f, 34f), Random.Range(10f, 20f)), palette[i % palette.Length]);
                confetti[i] = piece.rectTransform;
                speeds[i] = new Vector3(Random.Range(-0.03f, 0.03f), Random.Range(0.12f, 0.22f), Random.Range(-200f, 200f));
            }

            var rays = new GameObject("Rays", typeof(RawImage)).GetComponent<RawImage>();
            rays.transform.SetParent(root, false);
            rays.texture = MakeRays();
            rays.color = Ui.Theme.A(Ui.Theme.Amber400, 0.12f); // soft, so the teal glow behind stays visible
            rays.raycastTarget = false;
            Ui.Place(rays.rectTransform, new Vector2(0.5f, 0.56f), new Vector2(1100, 1100));

            var badgeRoot = new GameObject("Badge", typeof(RectTransform)).GetComponent<RectTransform>();
            badgeRoot.SetParent(root, false);
            Ui.Place(badgeRoot, new Vector2(0.5f, 0.56f), new Vector2(560, 560));
            var badgeTex = AppConfig.LoadContentImage(cfg.assets.badge);
            if (badgeTex == null)
            {
                // Ribbon tails behind the drawn medal.
                Ribbon(badgeRoot, -70f, -14f, cfg.UiColor);
                Ribbon(badgeRoot, 70f, 14f, cfg.PostureLineOutOfRangeColor);
                badgeTex = MakeMedal();
            }
            var badge = new GameObject("Image", typeof(RawImage)).GetComponent<RawImage>();
            badge.transform.SetParent(badgeRoot, false);
            badge.texture = badgeTex;
            badge.raycastTarget = false;
            Ui.Place(badge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(560, 560));

            var title = Ui.Text(root, "Title", new Vector2(0.5f, 0.86f), new Vector2(1000, 140), 96);
            title.font = Ui.HeavyFont;
            title.color = Color.white;
            title.text = L("badge.title");
            var name = Ui.Text(root, "BadgeName", new Vector2(0.5f, 0.3f), new Vector2(980, 120), 64);
            name.font = Ui.HeavyFont;
            name.color = Ui.Theme.Amber200;
            name.text = L("badge.name");

            var hold = HoldButton.Create(root, L("badge.parentHold"), new Vector2(0.5f, 0.12f), new Vector2(760, 150), HoldSeconds);

            mascot.SetVisible(true);
            mascot.SetMood(Mascot.Mood.Happy);
            mascot.Line("badge.say", now: true);
            AudioPlayer.Success();

            float t = 0f;
            while (!hold.Done)
            {
                t += Time.deltaTime;
                // Pop in with a little overshoot, then breathe.
                float pop = t < 0.6f ? Overshoot(t / 0.6f) : 1f + 0.03f * Mathf.Sin((t - 0.6f) * 2.5f);
                badgeRoot.localScale = Vector3.one * pop;
                badgeRoot.localRotation = Quaternion.Euler(0f, 0f, t < 0.6f ? (1f - t / 0.6f) * -25f : Mathf.Sin(t * 1.7f) * 3f);
                rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 12f);
                rays.rectTransform.localScale = Vector3.one * Mathf.Clamp01(t / 0.4f);

                for (int i = 0; i < ConfettiCount; i++)
                {
                    var rt = confetti[i];
                    var a = rt.anchorMin;
                    a.x += speeds[i].x * Mathf.Sin(t * 2f + i) * Time.deltaTime * 3f;
                    a.y -= speeds[i].y * Time.deltaTime;
                    if (a.y < -0.05f) a = new Vector2(Random.value, 1.05f);
                    rt.anchorMin = rt.anchorMax = a;
                    rt.localRotation = Quaternion.Euler(0f, 0f, rt.localEulerAngles.z + speeds[i].z * Time.deltaTime);
                }
                mascot.Line("badge.say"); // keeps the line up without repeating it
                yield return null;
            }

            AudioPlayer.Stop();
            mascot.Say(null);
            mascot.SetVisible(false);
            Object.Destroy(rays.texture);
            if (badge.texture != rays.texture) Object.Destroy(badge.texture);
            Object.Destroy(canvas.gameObject);
        }

        static float Overshoot(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        static void Ribbon(Transform parent, float x, float angle, Color color)
        {
            var r = Ui.Panel(parent, "Ribbon", new Vector2(0.5f, 0.5f), new Vector2(120, 300), color);
            r.rectTransform.pivot = new Vector2(0.5f, 1f);
            r.rectTransform.anchoredPosition = new Vector2(x, -60f);
            r.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>An amber medal (the prototype's badge-medal: light top-left, cream ring, darker rim) with a white star, anti-aliased.</summary>
        static Texture2D MakeMedal()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Medal" };
            var px = new Color32[size * size];
            var star = new Vector2[10];
            for (int k = 0; k < 10; k++)
            {
                float ang = Mathf.PI / 2f + k * Mathf.PI / 5f;
                float r = k % 2 == 0 ? 0.27f : 0.115f;
                star[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            }
            var gold = Ui.Theme.Amber500;
            var light = Ui.Theme.Amber200;
            var rim = Ui.Theme.Amber100; // cream ring
            var edge = Ui.Theme.Amber600;
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f);
                float d = p.magnitude;
                float outer = Mathf.Clamp01((0.48f - d) / aa);
                if (outer <= 0f) { px[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                float inner = Mathf.Clamp01((0.40f - d) / aa);
                float ring = Mathf.Clamp01((0.465f - d) / aa); // thin darker rim outside the cream ring
                // Radial light from the top-left (35% 30%), amber in the middle, darker at the edge.
                float r = (p - new Vector2(-0.15f, 0.2f)).magnitude / 0.62f;
                var face = r < 0.68f ? Color.Lerp(light, gold, r / 0.68f) : Color.Lerp(gold, edge, (r - 0.68f) / 0.32f);
                var c = Color.Lerp(Color.Lerp(edge, rim, ring), face, inner);
                float s = StarCoverage(p, star, aa);
                c = Color.Lerp(c, Color.white, s * inner);
                c.a = outer;
                px[y * size + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>1 inside the star polygon, fading over <paramref name="aa"/> at its edge.</summary>
        static float StarCoverage(Vector2 p, Vector2[] poly, float aa)
        {
            bool inside = false;
            float minD = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                minD = Mathf.Min(minD, (a + ab * t - p).magnitude);
            }
            float edge = Mathf.Clamp01(minD / aa);
            return inside ? 0.5f + 0.5f * edge : 0.5f - 0.5f * edge;
        }

        /// <summary>Soft sun rays (white; tinted by the image colour).</summary>
        static Texture2D MakeRays()
        {
            const int size = 256;
            const int count = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Rays" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f);
                float d = p.magnitude * 2f;
                float ang = Mathf.Atan2(p.y, p.x);
                float ray = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Cos(ang * count) * 1.5f));
                float fade = Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 4f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(ray * fade * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }

    /// <summary>A button that only counts after being held down; a bar fills while it is held.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float m_Seconds, m_Held;
        bool m_Down;
        RectTransform m_Fill;
        float m_Width;

        public bool Done { get; private set; }

        public static HoldButton Create(Transform parent, string label, Vector2 anchor, Vector2 size, float seconds)
        {
            // The prototype's amber "Parent summary" button: amber gradient, navy text, soft amber shadow.
            float radius = Mathf.Min(18f * Ui.DesignScale, size.y * 0.5f);
            Ui.ShadowAt(parent, anchor, size, Ui.Theme.A(Ui.Theme.Amber500, 0.34f), 26f, new Vector2(0f, -22f));
            var back = Ui.Panel(parent, "HoldButton", anchor, size, Color.white);
            Ui.Round(back, radius);
            Ui.Gradient(back, Ui.Theme.Amber400, Ui.Theme.Amber600);
            back.raycastTarget = true;
            var fill = Ui.Panel(back.rectTransform, "Fill", new Vector2(0f, 0.5f), new Vector2(0f, size.y), new Color(1f, 1f, 1f, 0.35f), rounded: true);
            Ui.Round(fill, radius);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            var text = Ui.Text(back.rectTransform, "Label", new Vector2(0.5f, 0.5f), size - new Vector2(40, 0), 46);
            text.font = Ui.HeavyFont;
            text.color = Ui.Theme.Navy900;
            text.text = label;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 30;
            text.resizeTextMaxSize = 46;

            var b = back.gameObject.AddComponent<HoldButton>();
            b.m_Seconds = Mathf.Max(0.1f, seconds);
            b.m_Fill = fill.rectTransform;
            b.m_Width = size.x;
            return b;
        }

        public void OnPointerDown(PointerEventData e) => m_Down = true;
        public void OnPointerUp(PointerEventData e) => m_Down = false;
        public void OnPointerExit(PointerEventData e) => m_Down = false;

        void Update()
        {
            if (Done) return;
            m_Held = m_Down ? m_Held + Time.deltaTime : Mathf.Max(0f, m_Held - Time.deltaTime * 3f);
            float f = Mathf.Clamp01(m_Held / m_Seconds);
            m_Fill.sizeDelta = new Vector2(m_Width * f, m_Fill.sizeDelta.y);
            if (f >= 1f) Done = true;
        }
    }
}
