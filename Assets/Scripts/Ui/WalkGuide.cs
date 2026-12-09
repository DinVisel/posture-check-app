using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The walking check's instruction card, under the mascot for the whole walk: a looping demo of a child walking
    /// over the stones, numbered steps, and live checks (walk count, feet in the picture, facing the phone, steps
    /// counted) so the child and grown-up can see what the app needs and what is going wrong.
    /// </summary>
    public class WalkGuide : MonoBehaviour
    {
        const float Width = 1000f, Height = 510f;

        Text m_Status, m_Problem;
        Image m_Card;
        float m_ProblemUntil;

        static string L(string key) => AppConfig.Current.Line(key);

        public static WalkGuide Create(Transform parent)
        {
            var canvas = Ui.Canvas("WalkGuideCanvas", parent, 31); // above the mascot (30), below the skip button (35)
            var safe = Ui.SafeArea(canvas.transform);
            var guide = canvas.gameObject.AddComponent<WalkGuide>();
            guide.Build(safe);
            return guide;
        }

        void Build(RectTransform safe)
        {
            m_Card = Ui.Card(safe, "Card", new Vector2(0.5f, 1f), new Vector2(Width, Height), Ui.Theme.A(Color.white, 0.93f),
                             Ui.Theme.Teal500, 1.5f * Ui.DesignScale, 24f * Ui.DesignScale);
            var card = (RectTransform)m_Card.transform.parent;
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -380f); // below the mascot and its bubble

            // The demo on the left.
            var demo = new GameObject("Demo", typeof(RectTransform)).GetComponent<RectTransform>();
            demo.SetParent(card, false);
            demo.anchorMin = demo.anchorMax = new Vector2(0f, 0.5f);
            demo.sizeDelta = new Vector2(300f, 420f);
            demo.anchoredPosition = new Vector2(170f, 0f);
            PostureFigure.CreateWalking(demo, new Vector2(300f, 420f));

            // The steps on the right.
            var title = Ui.Text(card, "Title", new Vector2(0f, 1f), new Vector2(640f, 70f), 44);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(330f, -20f);
            title.alignment = TextAnchor.MiddleLeft;
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = L("walk.guide.title");

            var steps = Ui.Text(card, "Steps", new Vector2(0f, 1f), new Vector2(640f, 200f), 31);
            steps.rectTransform.pivot = new Vector2(0f, 1f);
            steps.rectTransform.anchoredPosition = new Vector2(330f, -90f);
            steps.alignment = TextAnchor.UpperLeft;
            steps.color = Ui.Theme.Navy700;
            steps.lineSpacing = 1.05f;
            steps.text = $"1.  {L("walk.guide.step1")}\n2.  {L("walk.guide.step2")}\n3.  {L("walk.guide.step3")}\n4.  {L("walk.guide.step4")}";

            m_Status = Ui.Text(card, "Status", new Vector2(0f, 0f), new Vector2(640f, 100f), 30);
            m_Status.rectTransform.pivot = new Vector2(0f, 0f);
            m_Status.rectTransform.anchoredPosition = new Vector2(330f, 100f);
            m_Status.alignment = TextAnchor.MiddleLeft;
            m_Status.font = Ui.HeavyFont;
            m_Status.supportRichText = true;

            m_Problem = Ui.Text(card, "Problem", new Vector2(0f, 0f), new Vector2(640f, 85f), 27);
            m_Problem.rectTransform.pivot = new Vector2(0f, 0f);
            m_Problem.rectTransform.anchoredPosition = new Vector2(330f, 12f);
            m_Problem.alignment = TextAnchor.UpperLeft;
            m_Problem.font = Ui.HeavyFont;
            m_Problem.color = Ui.Theme.Orange600;
        }

        /// <summary>The live checks: which walk this is, steps counted, and green / orange words for what the app needs to see right now.</summary>
        public void SetStatus(int walk, int walks, bool feet, bool facing, bool clear, int steps)
        {
            string ok = ColorUtility.ToHtmlStringRGB(Ui.Theme.Green600), bad = ColorUtility.ToHtmlStringRGB(Ui.Theme.Orange600);
            string Mark(bool good, string key) => $"<color=#{(good ? ok : bad)}>{L(key + (good ? ".ok" : ".bad"))}</color>";
            m_Status.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Theme.Navy900)}>{string.Format(L("walk.guide.count"), Mathf.Min(walk, walks), walks)}" +
                            $"  ·  {string.Format(L("walk.guide.steps"), steps)}</color>\n" +
                            $"{Mark(feet, "walk.guide.feet")}  ·  {Mark(facing, "walk.guide.facing")}" +
                            (feet ? $"  ·  {Mark(clear, "walk.guide.clear")}" : "");
            if (m_Problem.text.Length > 0 && Time.time > m_ProblemUntil) m_Problem.text = "";
        }

        /// <summary>Shows what went wrong in the last walk for a while (orange, under the checks).</summary>
        public void ShowProblem(string text, float seconds = 12f)
        {
            m_Problem.text = text ?? "";
            m_ProblemUntil = Time.time + seconds;
        }
    }
}
