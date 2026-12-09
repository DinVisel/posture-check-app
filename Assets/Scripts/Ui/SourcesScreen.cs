using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The "Sources and credits" sheet: the papers, models and tools the app is built on (config.json "sources"),
    /// and a note on where the flag limits come from. Tapping a source opens its link.
    /// </summary>
    public static class SourcesScreen
    {
        const float SheetWidth = 1000f;
        const float SheetHeight = 1700f;
        const float RowWidth = 900f;
        const float Border = 1.5f * Ui.DesignScale;

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>A small secondary button that opens the sheet; the sheet is built on <paramref name="overlayRoot"/>.</summary>
        public static Button AddButton(Transform parent, Transform overlayRoot, Vector2 anchor, Vector2 size)
        {
            var button = Ui.Button(parent, "Sources", L("sources.button"), anchor, size, Ui.ButtonStyle.Secondary);
            GameObject sheet = null;
            button.onClick.AddListener(() =>
            {
                if (sheet == null) sheet = Build(overlayRoot);
                sheet.transform.SetAsLastSibling();
                sheet.SetActive(true);
            });
            return button;
        }

        /// <summary>Builds the sheet (active) over <paramref name="root"/>; its Close button hides it.</summary>
        public static GameObject Build(Transform root)
        {
            // Dimmed backdrop that blocks taps on the screen behind, and a white sheet (same look as "Measured values").
            var panel = Ui.Panel(root, "SourcesPanel", new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), Ui.Theme.A(Ui.Theme.Navy900, 0.72f));
            panel.raycastTarget = true;
            var go = panel.gameObject;
            var fill = Ui.Card(go.transform, "Box", new Vector2(0.5f, 0.5f), new Vector2(SheetWidth, SheetHeight), Color.white,
                               Ui.Theme.Slate200, Border, 24f * Ui.DesignScale);
            var box = (RectTransform)fill.transform.parent;

            var title = Ui.Text(box, "Title", new Vector2(0.5f, 1f), new Vector2(RowWidth, 110), 62);
            title.rectTransform.anchoredPosition = new Vector2(0f, -90f);
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = L("sources.title");

            var content = Ui.VerticalList(box, top: 160f, bottom: 210f, width: RowWidth);
            Ui.ListText(content, L("sources.intro"), 34, Ui.Theme.Slate500, heavy: false);

            var sources = AppConfig.Current.sources;
            if (sources != null)
                foreach (var s in sources)
                    if (s != null && !string.IsNullOrEmpty(s.title))
                        AddRow(content, s);

            Ui.ListText(content, L("sources.limitsNote"), 32, Ui.Theme.Blue800, heavy: false);

            var close = Ui.Button(box, "Close", L("result.close"), new Vector2(0.5f, 0f), new Vector2(400, 120));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0f, 100f);
            close.onClick.AddListener(() => go.SetActive(false));
            return go;
        }

        /// <summary>One source: a light card with the title, the detail line and the link; tapping it opens the link.</summary>
        static void AddRow(Transform parent, AppConfig.SourceEntry s)
        {
            var row = Ui.ListBox(parent, Ui.Theme.Slate100).gameObject;
            row.name = "Source";
            var bg = row.GetComponent<Image>();
            row.AddComponent<Button>();

            Ui.ListText(row.transform, s.title, 36, Ui.Theme.Navy900, heavy: true);
            if (!string.IsNullOrEmpty(s.detail)) Ui.ListText(row.transform, s.detail, 30, Ui.Theme.Slate500, heavy: false);
            if (!string.IsNullOrEmpty(s.url))
            {
                Ui.ListText(row.transform, s.url, 26, Ui.Theme.Teal700, heavy: false);
                var button = row.GetComponent<Button>();
                button.targetGraphic = bg;
                string url = s.url;
                button.onClick.AddListener(() => Application.OpenURL(url));
            }
            else
            {
                row.GetComponent<Button>().interactable = false;
            }
        }
    }
}
