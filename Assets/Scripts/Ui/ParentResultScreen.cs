using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The grown-up's result (step 3.2, storyboard frame 8): the headline from <see cref="ResultLogic"/>,
    /// the flagged signs in plain words (or what could not be measured), and "This is not a diagnosis."
    /// on every result. "Measured values" opens the numbers behind it. Silent on purpose: nothing about the
    /// result is spoken, so the child does not hear it.
    /// </summary>
    public static class ParentResultScreen
    {
        public enum Choice { None, CheckAgain }

        static readonly MeasureKind[] ValueOrder =
        {
            MeasureKind.ShoulderTilt, MeasureKind.HipTilt, MeasureKind.KneeLeft, MeasureKind.KneeRight,
            MeasureKind.HeadForward, MeasureKind.FootLeft, MeasureKind.FootRight,
        };

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>Shows the result; returns when the parent taps "Check again".</summary>
        public static IEnumerator Run(Transform parent, ResultLogic.CheckResult result,
                                      IReadOnlyDictionary<MeasureKind, MeasureValue> values,
                                      IReadOnlyList<FlowController.PoseResult> poses)
        {
            var cfg = AppConfig.Current;
            AudioPlayer.Stop();
            Ui.EnsureEventSystem();
            var canvas = Ui.Canvas("ParentResultCanvas", parent, 25);
            var root = canvas.transform;
            Ui.Panel(root, "Background", new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), cfg.BackgroundColor);

            var title = Ui.Text(root, "Title", new Vector2(0.5f, 0.92f), new Vector2(1000, 120), 70);
            title.font = Ui.HeavyFont;
            title.color = cfg.PostureLineColor;
            title.text = L("result.parentTitle");

            // Headline card, coloured by outcome.
            var cardColor = result.outcome switch
            {
                ResultLogic.Outcome.SignsFound => cfg.PostureLineOutOfRangeColor,
                ResultLogic.Outcome.Incomplete => new Color(0.4f, 0.45f, 0.55f),
                _ => cfg.UiColor,
            };
            var card = Ui.Panel(root, "Headline", new Vector2(0.5f, 0.775f), new Vector2(980, 330), cardColor, rounded: true);
            var headline = Ui.Text(card.rectTransform, "Text", new Vector2(0.5f, 0.5f), new Vector2(900, 290), 50);
            headline.font = Ui.HeavyFont;
            headline.text = L(result.HeadlineLine);
            FitText(headline, 34, 50);

            // What was noticed (signs found) or what is missing (incomplete).
            var list = new StringBuilder();
            string label = null;
            if (result.findings.Count > 0)
            {
                label = L("result.signsLabel");
                foreach (var f in result.findings) list.Append("•  ").Append(L(f.line)).Append('\n');
            }
            if (result.notMeasured.Count > 0)
            {
                if (label != null) list.Append('\n').Append(L("result.notMeasuredLabel")).Append('\n');
                else label = L("result.notMeasuredLabel");
                foreach (var s in result.notMeasured) list.Append("•  ").Append(L("signName." + s)).Append('\n');
            }
            if (label != null)
            {
                var head = Ui.Text(root, "ListLabel", new Vector2(0.5f, 0.6f), new Vector2(940, 80), 46);
                head.font = Ui.HeavyFont;
                head.alignment = TextAnchor.MiddleLeft;
                head.color = cfg.PostureLineColor;
                head.text = label;
                var body = Ui.Text(root, "List", new Vector2(0.5f, 0.44f), new Vector2(940, 520), 44);
                body.alignment = TextAnchor.UpperLeft;
                body.lineSpacing = 1.15f;
                body.text = list.ToString().TrimEnd();
                FitText(body, 30, 44);
            }
            else
            {
                var calm = Ui.Text(root, "AllMeasured", new Vector2(0.5f, 0.5f), new Vector2(940, 300), 44);
                calm.color = new Color(0.85f, 0.88f, 0.92f);
                calm.text = L("result.goodDetail");
                FitText(calm, 30, 44);
            }

            // Shown on every result, whatever it says.
            var noteBack = cfg.BubbleBorderColor;
            noteBack.a = 0.22f;
            var note = Ui.Panel(root, "NotDiagnosis", new Vector2(0.5f, 0.235f), new Vector2(980, 170), noteBack, rounded: true);
            var noteText = Ui.Text(note.rectTransform, "Text", new Vector2(0.5f, 0.62f), new Vector2(920, 70), 50);
            noteText.font = Ui.HeavyFont;
            noteText.text = L("result.notDiagnosis");
            var limits = Ui.Text(note.rectTransform, "Limits", new Vector2(0.5f, 0.24f), new Vector2(920, 60), 30);
            limits.color = new Color(0.8f, 0.83f, 0.88f);
            limits.text = L("results.note");
            FitText(limits, 22, 30);

            var details = BuildDetails(root, values, poses);
            details.SetActive(false);

            var choice = Choice.None;
            var showDetails = Ui.Button(root, "Details", L("result.details"), new Vector2(0.27f, 0.09f), new Vector2(460, 140));
            showDetails.onClick.AddListener(() => details.SetActive(true));
            var again = Ui.Button(root, "CheckAgain", L("result.again"), new Vector2(0.73f, 0.09f), new Vector2(460, 140));
            again.onClick.AddListener(() => choice = Choice.CheckAgain);
            details.transform.SetAsLastSibling(); // over the buttons when open

            while (choice == Choice.None) yield return null;
            Object.Destroy(canvas.gameObject);
        }

        /// <summary>The numbers behind the result, with out-of-range values marked; closes with its button.</summary>
        static GameObject BuildDetails(Transform root, IReadOnlyDictionary<MeasureKind, MeasureValue> values,
                                       IReadOnlyList<FlowController.PoseResult> poses)
        {
            var cfg = AppConfig.Current;
            var panel = Ui.Panel(root, "DetailsPanel", new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), new Color(0f, 0f, 0f, 0.6f));
            panel.raycastTarget = true; // blocks taps on the screen behind
            var go = panel.gameObject;
            var box = Ui.Panel(go.transform, "Box", new Vector2(0.5f, 0.5f), new Vector2(1000, 1300), cfg.BackgroundColor, rounded: true);

            var title = Ui.Text(box.rectTransform, "Title", new Vector2(0.5f, 0.92f), new Vector2(940, 110), 62);
            title.font = Ui.HeavyFont;
            title.color = cfg.PostureLineColor;
            title.text = L("results.title");

            string flagHex = "#" + ColorUtility.ToHtmlStringRGB(cfg.PostureLineOutOfRangeColor);
            var sb = new StringBuilder();
            foreach (var kind in ValueOrder)
            {
                var v = values != null && values.TryGetValue(kind, out var r) ? r : MeasureValue.CouldNotMeasure;
                string value = v.Format(kind);
                if (v.IsFlagged(kind, cfg.thresholds)) value = $"<color={flagHex}>{value}  {L("results.flag")}</color>";
                else if (!v.measured) value = $"<color=#AAAAAA>{value}</color>";
                sb.Append(L("results." + kind)).Append(":  ").Append(value).Append('\n');
            }
            int held = 0;
            if (poses != null) foreach (var p in poses) if (p.held) held++;
            sb.Append(L("results.poses")).Append(":  ").Append($"{held} / {poses?.Count ?? 0}");

            var rows = Ui.Text(box.rectTransform, "Rows", new Vector2(0.5f, 0.52f), new Vector2(900, 760), 44);
            rows.alignment = TextAnchor.MiddleLeft;
            rows.lineSpacing = 1.25f;
            rows.supportRichText = true;
            rows.text = sb.ToString();
            FitText(rows, 28, 44);

            var note = Ui.Text(box.rectTransform, "Note", new Vector2(0.5f, 0.18f), new Vector2(900, 110), 30);
            note.color = new Color(0.8f, 0.8f, 0.8f);
            note.text = L("results.note");

            var close = Ui.Button(box.rectTransform, "Close", L("result.close"), new Vector2(0.5f, 0.07f), new Vector2(400, 120));
            close.onClick.AddListener(() => go.SetActive(false));
            return go;
        }

        static void FitText(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
        }
    }
}
