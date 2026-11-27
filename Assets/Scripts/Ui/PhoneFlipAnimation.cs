using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// "Turn the phone around" picture for the turn step: a phone that keeps turning 180° around its
    /// upright axis, showing its back (camera lens) and then its screen (a little mascot face).
    /// Built from rounded UI panels, so it needs no image asset.
    /// </summary>
    public class PhoneFlipAnimation : MonoBehaviour
    {
        const float HoldSeconds = 0.9f;
        const float FlipSeconds = 0.8f;

        RectTransform m_Phone;
        GameObject m_Back, m_Front;
        float m_Time;

        /// <summary>Adds the animated phone to <paramref name="parent"/> at <paramref name="anchor"/>.</summary>
        public static PhoneFlipAnimation Create(Transform parent, Vector2 anchor)
        {
            var cfg = AppConfig.Current;
            var go = new GameObject("PhoneFlip", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Ui.Place((RectTransform)go.transform, anchor, new Vector2(260, 480));
            var anim = go.AddComponent<PhoneFlipAnimation>();

            var body = Ui.Panel(go.transform, "Body", new Vector2(0.5f, 0.5f), new Vector2(260, 480), Ui.Theme.Teal400, rounded: true);
            Ui.Round(body, 14f * Ui.DesignScale);
            anim.m_Phone = body.rectTransform;

            // Back: brand colour with a camera lens near the top.
            var back = Ui.Panel(body.transform, "Back", new Vector2(0.5f, 0.5f), new Vector2(232, 452), cfg.UiColor, rounded: true);
            var lens = Ui.Panel(back.transform, "Lens", new Vector2(0.28f, 0.88f), new Vector2(56, 56), cfg.BackgroundColor, rounded: true);
            Ui.Panel(lens.transform, "Glass", new Vector2(0.5f, 0.5f), new Vector2(28, 28), cfg.PostureLineColor, rounded: true);
            anim.m_Back = back.gameObject;

            // Front: dark screen with a simple smiling face, so "screen facing the room" is clear.
            var front = Ui.Panel(body.transform, "Front", new Vector2(0.5f, 0.5f), new Vector2(232, 452), Color.white, rounded: true);
            Ui.Gradient(front, Ui.Theme.Navy800, Ui.Theme.Navy900);
            Ui.Panel(front.transform, "EyeL", new Vector2(0.36f, 0.58f), new Vector2(28, 28), cfg.PostureLineColor, rounded: true);
            Ui.Panel(front.transform, "EyeR", new Vector2(0.64f, 0.58f), new Vector2(28, 28), cfg.PostureLineColor, rounded: true);
            Ui.Panel(front.transform, "Mouth", new Vector2(0.5f, 0.45f), new Vector2(90, 16), cfg.PostureLineColor, rounded: true);
            anim.m_Front = front.gameObject;
            front.gameObject.SetActive(false);
            return anim;
        }

        void Update()
        {
            m_Time += Time.deltaTime;
            float cycle = HoldSeconds + FlipSeconds;
            float t = m_Time % (2f * cycle);
            bool firstHalf = t < cycle;           // back → front, then front → back
            float local = firstHalf ? t : t - cycle;

            float angle = local < HoldSeconds ? 0f : Mathf.SmoothStep(0f, 180f, (local - HoldSeconds) / FlipSeconds);
            // Squash the width like a card turning; swap the face at the half-way point.
            float scaleX = Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));
            m_Phone.localScale = new Vector3(Mathf.Max(0.02f, scaleX), 1f, 1f);
            bool showingStart = angle < 90f;
            bool frontVisible = firstHalf ? !showingStart : showingStart;
            m_Front.SetActive(frontVisible);
            m_Back.SetActive(!frontVisible);
        }
    }
}
