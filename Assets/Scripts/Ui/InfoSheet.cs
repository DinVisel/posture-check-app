using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// "Learn more" about one sign (config.json "info"): a sheet that slides up from the bottom over a dimmed
    /// screen, with a small animation of the body part and short sections: what it is, how common, what can
    /// cause it, what it can lead to, when to see a doctor, and the sources (tap to open). Slides down to close.
    /// </summary>
    public class InfoSheet : MonoBehaviour
    {
        const float SlideSeconds = 0.28f;
        const float Width = 1080f;
        const float ListWidth = 940f;

        RectTransform m_Sheet;
        Image m_Dim;
        float m_SheetHeight;
        bool m_Closing;

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>The info entry for a sign, or null if config.json has none.</summary>
        public static AppConfig.InfoEntry Find(ResultLogic.Sign sign)
        {
            var all = AppConfig.Current.info;
            if (all == null) return null;
            foreach (var e in all) if (e != null && e.sign == sign.ToString()) return e;
            return null;
        }

        /// <summary>Opens the sheet for <paramref name="sign"/> over the canvas that holds <paramref name="anyChild"/>.</summary>
        public static void Open(Transform anyChild, ResultLogic.Sign sign)
        {
            var entry = Find(sign);
            if (entry == null) return;
            var canvas = anyChild.GetComponentInParent<Canvas>().rootCanvas;
            var go = new GameObject("InfoSheet", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.AddComponent<InfoSheet>().Build(rt, sign, entry);
        }

        void Build(RectTransform root, ResultLogic.Sign sign, AppConfig.InfoEntry e)
        {
            // Dimmed backdrop: blocks the screen behind; tapping it closes the sheet.
            m_Dim = Ui.Panel(root, "Dim", new Vector2(0.5f, 0.5f), Vector2.zero, Ui.Theme.A(Ui.Theme.Navy900, 0f));
            m_Dim.raycastTarget = true;
            Ui.Stretch(m_Dim.rectTransform);
            var dimButton = m_Dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);

            // The sheet: most of the screen height, rounded top, sliding up from below.
            float canvasH = ((RectTransform)root.parent).rect.height;
            m_SheetHeight = Mathf.Max(1200f, canvasH * 0.86f);
            var fill = Ui.Card(root, "Sheet", new Vector2(0.5f, 0f), new Vector2(Width + 40f, m_SheetHeight + 60f), Color.white,
                               Ui.Theme.Slate200, 1.5f * Ui.DesignScale, 28f * Ui.DesignScale);
            m_Sheet = (RectTransform)fill.transform.parent;
            m_Sheet.pivot = new Vector2(0.5f, 0f);
            m_Sheet.anchoredPosition = new Vector2(0f, -m_SheetHeight - 60f);
            m_Sheet.GetComponent<Image>().raycastTarget = true;

            // Grab handle and header.
            var handle = Ui.Panel(m_Sheet, "Handle", new Vector2(0.5f, 1f), new Vector2(120f, 12f), Ui.Theme.Slate300, rounded: true);
            handle.rectTransform.anchoredPosition = new Vector2(0f, -30f);
            var title = Ui.Text(m_Sheet, "Title", new Vector2(0.5f, 1f), new Vector2(760f, 100f), 58);
            title.rectTransform.anchoredPosition = new Vector2(-80f, -100f);
            title.alignment = TextAnchor.MiddleLeft;
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = e.title;
            var close = Ui.Button(m_Sheet, "Close", "×", new Vector2(1f, 1f), new Vector2(110f, 110f), Ui.ButtonStyle.Secondary);
            ((RectTransform)close.transform).anchoredPosition = new Vector2(-90f, -100f);
            close.onClick.AddListener(Close);

            // Everything else scrolls: the animation, then the sections. The bottom 60 stays below the screen edge.
            var list = Ui.VerticalList(m_Sheet, 170f, 90f, ListWidth, spacing: 22f);
            var figureBox = Ui.ListBox(list, Ui.Theme.Teal50, padX: 20, padY: 20);
            figureBox.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            figureBox.GetComponent<VerticalLayoutGroup>().childControlWidth = false;
            PostureFigure.Create(figureBox, sign, new Vector2(560f, 560f));
            Ui.ListText(figureBox, L("info.figureHint." + sign), 28, Ui.Theme.Slate500).alignment = TextAnchor.UpperCenter;
            ((RectTransform)figureBox.GetChild(1)).sizeDelta = new Vector2(ListWidth - 40f, 10f);

            Section(list, "info.section.what", e.what);
            Section(list, "info.section.common", e.common);
            Bullets(list, "info.section.causes", e.causes);
            Bullets(list, "info.section.effects", e.effects);
            if (!string.IsNullOrEmpty(e.doctor))
            {
                var box = Ui.ListBox(list, Ui.Theme.Blue50);
                Ui.ListText(box, L("info.section.doctor"), 38, Ui.Theme.Blue800, heavy: true);
                Ui.ListText(box, e.doctor, 34, Ui.Theme.Blue800);
            }

            if (e.sources != null && e.sources.Length > 0)
            {
                Ui.ListText(list, L("info.section.sources"), 38, Ui.Theme.Navy900, heavy: true);
                foreach (var s in e.sources)
                {
                    if (s == null || string.IsNullOrEmpty(s.title)) continue;
                    var row = Ui.ListBox(list, Ui.Theme.Slate100, padY: 18, spacing: 4f);
                    Ui.ListText(row, s.title, 30, Ui.Theme.Navy900, heavy: true);
                    if (!string.IsNullOrEmpty(s.detail)) Ui.ListText(row, s.detail, 26, Ui.Theme.Slate500);
                    if (string.IsNullOrEmpty(s.url)) continue;
                    Ui.ListText(row, s.url, 24, Ui.Theme.Teal700);
                    var button = row.gameObject.AddComponent<Button>();
                    button.targetGraphic = row.GetComponent<Image>();
                    string url = s.url;
                    button.onClick.AddListener(() => Application.OpenURL(url));
                }
            }
            Ui.ListText(list, L("info.disclaimer"), 28, Ui.Theme.Slate500);

            StartCoroutine(Slide(open: true));
        }

        static void Section(RectTransform list, string headingKey, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var box = Ui.ListBox(list, Color.white, padX: 4, padY: 4);
            Ui.ListText(box, L(headingKey), 38, Ui.Theme.Navy900, heavy: true);
            Ui.ListText(box, text, 34, Ui.Theme.Navy700);
        }

        static void Bullets(RectTransform list, string headingKey, string[] items)
        {
            if (items == null || items.Length == 0) return;
            var box = Ui.ListBox(list, Color.white, padX: 4, padY: 4, spacing: 10f);
            Ui.ListText(box, L(headingKey), 38, Ui.Theme.Navy900, heavy: true);
            foreach (var item in items)
                if (!string.IsNullOrEmpty(item)) Ui.ListText(box, "•  " + item, 34, Ui.Theme.Navy700);
        }

        void Close()
        {
            if (m_Closing) return;
            m_Closing = true;
            StartCoroutine(Slide(open: false));
        }

        IEnumerator Slide(bool open)
        {
            float hidden = -m_SheetHeight - 60f, shown = -60f; // the rounded bottom stays below the screen edge
            for (float t = 0f; t < SlideSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / SlideSeconds;
                k = open ? 1f - (1f - k) * (1f - k) * (1f - k) : k * k * k; // ease out when opening, in when closing
                Apply(open ? k : 1f - k, hidden, shown);
                yield return null;
            }
            Apply(open ? 1f : 0f, hidden, shown);
            if (!open) Destroy(gameObject);
        }

        void Apply(float k, float hidden, float shown)
        {
            m_Sheet.anchoredPosition = new Vector2(0f, Mathf.Lerp(hidden, shown, k));
            m_Dim.color = Ui.Theme.A(Ui.Theme.Navy900, 0.6f * k);
        }
    }
}
