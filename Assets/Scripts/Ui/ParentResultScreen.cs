using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The grown-up's result (steps 3.2 and 3.4, storyboard frame 8), as one scrolling page: the headline from
    /// <see cref="ResultLogic"/>, the flagged signs in plain words (or what could not be measured), pictures of
    /// the child's positions with the posture lines drawn on (tap one to see it full screen), and
    /// "This is not a diagnosis." on every result. "Measured values" opens the numbers behind it.
    /// Silent on purpose: nothing about the result is spoken, so the child does not hear it.
    /// Look: the prototype's light parent summary (scr-parent): white cards with thin slate borders,
    /// an orange or green headline card, a blue "not a diagnosis" banner.
    /// </summary>
    public static class ParentResultScreen
    {
        public enum Choice { None, CheckAgain }

        const float Width = 1080f;
        const float ContentWidth = 960f;
        const float BottomBar = 210f;
        const float Gap = 36f;
        const float CardWidth = 468f;
        const float CardImageHeight = 600f;
        const float CardCaption = 76f;
        const float CardRadius = 18f * Ui.DesignScale;
        const float Border = 1.5f * Ui.DesignScale;

        static readonly MeasureKind[] ValueOrder =
        {
            MeasureKind.ShoulderTilt, MeasureKind.HipTilt, MeasureKind.KneeLeft, MeasureKind.KneeRight,
            MeasureKind.HeadForward, MeasureKind.FootLeft, MeasureKind.FootRight,
        };

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>Shows the result; returns when the parent taps "Check again".</summary>
        public static IEnumerator Run(MonoBehaviour host, ResultLogic.CheckResult result,
                                      IReadOnlyDictionary<MeasureKind, MeasureValue> values,
                                      IReadOnlyList<FlowController.PoseResult> poses,
                                      IReadOnlyList<PositionSnapshot> snapshots)
        {
            var cfg = AppConfig.Current;
            AudioPlayer.Stop();
            Ui.EnsureEventSystem();
            var canvas = Ui.Canvas("ParentResultCanvas", host.transform, 25);
            var root = canvas.transform;
            Ui.Panel(root, "Background", new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), Ui.Theme.Surface);
            var safe = Ui.SafeArea(root); // the title stays below the Dynamic Island, the buttons above the home bar

            var flagged = new HashSet<ResultLogic.Sign>();
            foreach (var f in result.findings) flagged.Add(f.sign);

            var content = BuildScroll(safe);
            float y = 70f; // distance from the top of the content

            var title = Add(content, Ui.Text(content, "Title", Vector2.zero, new Vector2(ContentWidth, 110), 70), ref y, 110f);
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = L("result.parentTitle");
            y += Gap * 0.5f;

            // Headline card, coloured by outcome (result-hero-card: orange for signs, green for good); as tall as its text.
            var (cardFill, cardBorder) = result.outcome switch
            {
                ResultLogic.Outcome.SignsFound => (Ui.Theme.Orange50, Ui.Theme.Orange300),
                ResultLogic.Outcome.Incomplete => (Color.white, Ui.Theme.Slate200),
                _ => (Ui.Theme.Green50, Ui.Theme.Green300),
            };
            var headlineText = L(result.HeadlineLine);
            float headH = TextHeight(headlineText, 52, ContentWidth - 80f, heavy: true) + 80f;
            var card = Ui.Card(content, "Headline", Vector2.zero, new Vector2(ContentWidth, headH), cardFill, cardBorder, Border, CardRadius);
            var cardRt = (RectTransform)card.transform.parent;
            Place(cardRt, ref y, headH);
            var headline = Ui.Text(cardRt, "Text", new Vector2(0.5f, 0.5f), new Vector2(ContentWidth - 80f, headH - 40f), 52);
            headline.font = Ui.HeavyFont;
            headline.color = Ui.Theme.Navy900;
            headline.text = headlineText;
            y += Gap;

            // What was noticed, and what could not be measured.
            if (result.findings.Count > 0)
            {
                AddLabel(content, L("result.signsLabel"), ref y);
                var sb = new StringBuilder();
                foreach (var f in result.findings) sb.Append("•  ").Append(L(f.line)).Append('\n');
                AddBody(content, sb.ToString().TrimEnd(), ref y);
            }
            if (result.notMeasured.Count > 0)
            {
                AddLabel(content, L("result.notMeasuredLabel"), ref y);
                var sb = new StringBuilder();
                foreach (var s in result.notMeasured)
                {
                    sb.Append("•  ").Append(L("signName." + s));
                    if (result.why.TryGetValue(s, out var why)) sb.Append(": ").Append(L(why));
                    sb.Append('\n');
                }
                AddBody(content, sb.ToString().TrimEnd(), ref y);
            }
            if (result.notChecked.Count > 0)
            {
                AddLabel(content, L("result.notCheckedLabel"), ref y);
                var sb = new StringBuilder();
                foreach (var s in result.notChecked) sb.Append("•  ").Append(L("signName." + s)).Append('\n');
                AddBody(content, sb.ToString().TrimEnd(), ref y);
            }
            if (result.findings.Count == 0 && result.notMeasured.Count == 0)
                AddBody(content, L("result.goodDetail"), ref y);

            AddLearnMore(content, flagged, ref y);

            if (cfg.reminder.enabled)
            {
                AddReminder(host, content, ref y);
                y += Gap;
            }

            // Pictures of the positions, two per row.
            GameObject viewer = null;
            if (snapshots != null && snapshots.Count > 0)
            {
                AddLabel(content, L("result.positions"), ref y);
                var hint = AddBody(content, L("result.positionsHint"), ref y, 36);
                hint.color = Ui.Theme.Slate500;
                y += 10f;
                viewer = new GameObject("ViewerHolder", typeof(RectTransform));
                viewer.transform.SetParent(root, false);
                var vh = (RectTransform)viewer.transform;
                vh.anchorMin = Vector2.zero;
                vh.anchorMax = Vector2.one;
                vh.offsetMin = vh.offsetMax = Vector2.zero;
                int index = 0;
                for (int i = 0; i < snapshots.Count; i += 2)
                {
                    for (int c = 0; c < 2 && i + c < snapshots.Count; c++)
                    {
                        int at = index++;
                        float x = (c == 0 ? -1f : 1f) * (CardWidth * 0.5f + 12f);
                        if (i + 1 >= snapshots.Count) x = 0f; // a last single card sits in the middle
                        var cardGo = BuildCard(content, snapshots[at], flagged, x, y);
                        var holder = viewer.transform;
                        cardGo.onClick.AddListener(() => OpenViewer(holder, snapshots, at, flagged, values));
                    }
                    y += CardImageHeight + CardCaption + 24f;
                }
                y += Gap * 0.5f;
            }

            // Shown on every result, whatever it says (not-diag-banner: light blue).
            var noteFill = Ui.Card(content, "NotDiagnosis", Vector2.zero, new Vector2(ContentWidth, 190), Ui.Theme.Blue50, Ui.Theme.Blue200,
                                   Border, 14f * Ui.DesignScale);
            var note = (RectTransform)noteFill.transform.parent;
            Place(note, ref y, 190f);
            var noteText = Ui.Text(note, "Text", new Vector2(0.5f, 0.64f), new Vector2(ContentWidth - 60f, 70), 50);
            noteText.font = Ui.HeavyFont;
            noteText.color = Ui.Theme.Blue800;
            noteText.text = L("result.notDiagnosis");
            var limits = Ui.Text(note, "Limits", new Vector2(0.5f, 0.26f), new Vector2(ContentWidth - 60f, 70), 30);
            limits.color = Ui.Theme.A(Ui.Theme.Blue800, 0.8f);
            limits.text = L("results.note");
            FitText(limits, 22, 30);
            y += Gap;

            // Where the methods come from: opens the Sources sheet over the whole screen.
            var sources = SourcesScreen.AddButton(content, root, Vector2.zero, new Vector2(360, 110));
            Place((RectTransform)sources.transform, ref y, 110f);
            y += Gap;

            content.sizeDelta = new Vector2(Width, y);

            // Fixed bottom bar, on the safe area; its white continues down behind the home indicator.
            var bar = Ui.Panel(safe, "BottomBar", new Vector2(0.5f, 0f), new Vector2(4000, BottomBar), Color.white);
            bar.rectTransform.pivot = new Vector2(0.5f, 0f);
            bar.raycastTarget = true;
            var under = Ui.Panel(bar.rectTransform, "BelowSafeArea", new Vector2(0.5f, 0f), new Vector2(4000, 1000), Color.white);
            under.rectTransform.pivot = new Vector2(0.5f, 1f);
            var line = Ui.Panel(bar.rectTransform, "TopLine", new Vector2(0.5f, 1f), new Vector2(4000, 3f), Ui.Theme.Slate200);
            line.rectTransform.pivot = new Vector2(0.5f, 1f);
            var details = BuildDetails(root, values, poses);
            details.SetActive(false);
            var choice = Choice.None;
            var showDetails = Ui.Button(bar.rectTransform, "Details", L("result.details"), new Vector2(0.5f, 0.5f), new Vector2(460, 140),
                                        Ui.ButtonStyle.Secondary);
            ((RectTransform)showDetails.transform).anchoredPosition = new Vector2(-250f, 0f);
            showDetails.onClick.AddListener(() => details.SetActive(true));
            var again = Ui.Button(bar.rectTransform, "CheckAgain", L("result.again"), new Vector2(0.5f, 0.5f), new Vector2(460, 140));
            ((RectTransform)again.transform).anchoredPosition = new Vector2(250f, 0f);
            again.onClick.AddListener(() => choice = Choice.CheckAgain);
            details.transform.SetAsLastSibling();
            if (viewer != null) viewer.transform.SetAsLastSibling();

            while (choice == Choice.None) yield return null;
            Object.Destroy(canvas.gameObject);
        }

        /// <summary>
        /// "Remind me to check again in N months": asks for notification permission, schedules the reminder,
        /// then shows the date. If notifications are off, tapping again opens the phone's settings.
        /// </summary>
        static void AddReminder(MonoBehaviour host, RectTransform content, ref float y)
        {
            var cfg = AppConfig.Current;
            const float h = 130f;
            var button = Ui.Button(content, "Reminder", L("reminder.button").Replace("{months}", cfg.reminder.months.ToString()),
                                   Vector2.zero, new Vector2(ContentWidth, h), Ui.ButtonStyle.Secondary);
            Place((RectTransform)button.transform, ref y, h);
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 42;
            label.rectTransform.sizeDelta = new Vector2(ContentWidth - 60f, h);
            FitText(label, 28, 42);

            bool busy = false, denied = false;
            button.onClick.AddListener(() =>
            {
                if (busy) return;
                if (denied)
                {
                    Reminder.OpenSettings();
                    denied = false;
                    label.text = L("reminder.button").Replace("{months}", cfg.reminder.months.ToString());
                    return;
                }
                busy = true;
                var when = Reminder.NextCheck(System.DateTime.Now);
                host.StartCoroutine(Reminder.Schedule(when, outcome =>
                {
                    busy = false;
                    if (button == null) return; // screen already closed
                    switch (outcome)
                    {
                        case Reminder.Outcome.Set:
                            label.text = L("reminder.set").Replace("{date}", Reminder.FormatDate(when));
                            button.interactable = false;
                            break;
                        case Reminder.Outcome.Denied:
                            label.text = L("reminder.denied");
                            denied = true;
                            break;
                        default:
                            label.text = L("reminder.unavailable");
                            button.interactable = false;
                            break;
                    }
                }));
            });
        }

        /// <summary>A full-height vertical scroll area above the bottom bar; returns its content (top-anchored).</summary>
        static RectTransform BuildScroll(Transform root)
        {
            var view = Ui.Panel(root, "Scroll", new Vector2(0.5f, 0.5f), Vector2.zero, new Color(0f, 0f, 0f, 0f));
            view.raycastTarget = true; // drag anywhere
            var vr = view.rectTransform;
            vr.anchorMin = Vector2.zero;
            vr.anchorMax = Vector2.one;
            vr.offsetMin = new Vector2(0f, BottomBar);
            vr.offsetMax = Vector2.zero;
            view.gameObject.AddComponent<RectMask2D>();

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(vr, false);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(Width, 100f);

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = vr;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>Puts an element at <paramref name="y"/> from the top of the content and moves y past it.</summary>
        static void Place(RectTransform rt, ref float y, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            y += height;
        }

        static Text Add(RectTransform content, Text t, ref float y, float height)
        {
            Place(t.rectTransform, ref y, height);
            return t;
        }

        static void AddLabel(RectTransform content, string text, ref float y)
        {
            var t = Ui.Text(content, "Label", Vector2.zero, new Vector2(ContentWidth, 70), 46);
            t.font = Ui.HeavyFont;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = Ui.Theme.Slate500; // section label: small caps grey, like the prototype
            t.text = text.ToUpperInvariant();
            t.fontSize = 36;
            Place(t.rectTransform, ref y, 70f);
            y += 6f;
        }

        static Text AddBody(RectTransform content, string text, ref float y, int size = 44)
        {
            float h = TextHeight(text, size, ContentWidth, heavy: false, lineSpacing: 1.15f) + 10f;
            var t = Ui.Text(content, "Body", Vector2.zero, new Vector2(ContentWidth, h), size);
            t.alignment = TextAnchor.UpperLeft;
            t.lineSpacing = 1.15f;
            t.color = Ui.Theme.Navy700;
            t.text = text;
            Place(t.rectTransform, ref y, h);
            y += Gap;
            return t;
        }

        /// <summary>
        /// "Learn about each sign": one row per sign (the ones noticed first, marked orange) that opens its
        /// <see cref="InfoSheet"/> with an animation, causes, effects and when to see a doctor.
        /// </summary>
        static void AddLearnMore(RectTransform content, ICollection<ResultLogic.Sign> flagged, ref float y)
        {
            var signs = new List<ResultLogic.Sign>();
            foreach (var s in ResultLogic.Signs) if (flagged.Contains(s) && InfoSheet.Find(s) != null) signs.Add(s);
            foreach (var s in ResultLogic.Signs) if (!flagged.Contains(s) && InfoSheet.Find(s) != null) signs.Add(s);
            if (signs.Count == 0) return;

            AddLabel(content, L("info.learnLabel"), ref y);
            var hint = AddBody(content, L("info.learnHint"), ref y, 36);
            hint.color = Ui.Theme.Slate500;
            y += 6f;
            const float rowH = 130f;
            foreach (var sign in signs)
            {
                bool noticed = flagged.Contains(sign);
                var fill = Ui.Card(content, "Learn" + sign, Vector2.zero, new Vector2(ContentWidth, rowH),
                                   noticed ? Ui.Theme.Orange50 : Color.white, noticed ? Ui.Theme.Orange300 : Ui.Theme.Slate200,
                                   Border, 14f * Ui.DesignScale);
                var row = (RectTransform)fill.transform.parent;
                Place(row, ref y, rowH);
                y += 16f;
                var name = Ui.Text(row, "Name", new Vector2(0.5f, 0.5f), new Vector2(ContentWidth - 80f, rowH), 44);
                name.alignment = TextAnchor.MiddleLeft;
                name.font = Ui.HeavyFont;
                name.color = Ui.Theme.Navy900;
                name.supportRichText = true;
                string tag = noticed ? $"   <color=#{ColorUtility.ToHtmlStringRGB(Ui.Theme.Orange600)}><size=32>{L("info.noticed")}</size></color>" : "";
                name.text = InfoSheet.Find(sign).title + tag;
                var arrow = Ui.Text(row, "Arrow", new Vector2(1f, 0.5f), new Vector2(80f, rowH), 64);
                arrow.rectTransform.anchoredPosition = new Vector2(-50f, 0f);
                arrow.font = Ui.HeavyFont;
                arrow.color = Ui.Theme.Teal600;
                arrow.text = "›";

                var img = row.GetComponent<Image>();
                img.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = img;
                var s = sign;
                button.onClick.AddListener(() => InfoSheet.Open(row, s));
            }
            y += Gap;
        }

        /// <summary>Height a text needs at a fixed size and width (reference pixels).</summary>
        static float TextHeight(string text, int size, float width, bool heavy, float lineSpacing = 1f)
        {
            var settings = new TextGenerationSettings
            {
                font = heavy ? Ui.HeavyFont : Ui.Font,
                fontSize = size,
                fontStyle = FontStyle.Normal,
                lineSpacing = lineSpacing,
                richText = true,
                scaleFactor = 1f,
                generationExtents = new Vector2(width, 0f),
                horizontalOverflow = HorizontalWrapMode.Wrap,
                verticalOverflow = VerticalWrapMode.Overflow,
                textAnchor = TextAnchor.UpperLeft,
                pivot = Vector2.zero,
                color = Color.white,
                updateBounds = false,
            };
            var gen = new TextGenerator();
            return gen.GetPreferredHeight(text, settings);
        }

        static Button BuildCard(RectTransform content, PositionSnapshot snap, ICollection<ResultLogic.Sign> flagged, float x, float y)
        {
            var cfg = AppConfig.Current;
            // White card with a thin slate border (metric-row / result card look).
            var fill = Ui.Card(content, "PositionCard", Vector2.zero, new Vector2(CardWidth, CardImageHeight + CardCaption),
                               Color.white, Ui.Theme.Slate200, Border, CardRadius);
            var cardImg = fill.transform.parent.GetComponent<Image>();
            cardImg.raycastTarget = true;
            var rt = cardImg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);

            var pic = SnapshotView.Build(rt, snap, new Vector2(CardWidth - 20f, CardImageHeight - 20f), flagged);
            pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 1f);
            pic.pivot = new Vector2(0.5f, 1f);
            pic.anchoredPosition = new Vector2(0f, -10f);

            var cap = Ui.Text(rt, "Caption", new Vector2(0.5f, 0f), new Vector2(CardWidth - 30f, CardCaption), 36);
            cap.rectTransform.pivot = new Vector2(0.5f, 0f);
            cap.font = Ui.HeavyFont;
            cap.text = snap.caption;
            cap.color = snap.kind == PositionSnapshot.Kind.Pose && !snap.held ? Ui.Theme.Slate400 : Ui.Theme.Navy900;
            FitText(cap, 24, 36);

            var button = cardImg.gameObject.AddComponent<Button>();
            button.targetGraphic = cardImg;
            var colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            return button;
        }

        /// <summary>
        /// Full-screen view of one position: the picture on top, and under it what was measured in that position
        /// (values, expected ranges, what they mean; for poses, how each limb compared). Previous / next and close.
        /// </summary>
        static void OpenViewer(Transform holder, IReadOnlyList<PositionSnapshot> snapshots, int index,
                               ICollection<ResultLogic.Sign> flagged, IReadOnlyDictionary<MeasureKind, MeasureValue> values)
        {
            for (int i = holder.childCount - 1; i >= 0; i--) Object.Destroy(holder.GetChild(i).gameObject);
            var cfg = AppConfig.Current;
            var snap = snapshots[index];

            // Fills the screen whatever its height: buttons along the bottom, details above them, the picture on top.
            var back = Ui.Panel(holder, "Viewer", new Vector2(0.5f, 0.5f), Vector2.zero, cfg.BackgroundColor);
            back.raycastTarget = true; // blocks taps on the screen behind
            var br = back.rectTransform;
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = br.offsetMax = Vector2.zero;
            var go = back.gameObject;
            br = Ui.SafeArea(br); // the background fills the screen; picture and buttons stay in the safe area

            var canvasRect = ((RectTransform)holder.GetComponentInParent<Canvas>().transform).rect;
            float safeHeight = canvasRect.height * (Screen.height > 0 ? Screen.safeArea.height / Screen.height : 1f);
            const float bottom = 230f, top = 30f, captionH = 90f, gap = 20f;
            float avail = Mathf.Max(900f, safeHeight - bottom - top);
            float picH = Mathf.Clamp(avail * 0.46f, 400f, 1100f);
            float detailsH = avail - picH - captionH - 2f * gap;

            var pic = SnapshotView.Build(br, snap, new Vector2(Mathf.Min(1000f, picH * 0.8f), picH), flagged);
            pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 1f);
            pic.pivot = new Vector2(0.5f, 1f);
            pic.anchoredPosition = new Vector2(0f, -top);

            var cap = Ui.Text(br, "Caption", new Vector2(0.5f, 1f), new Vector2(1000, captionH), 50);
            cap.rectTransform.pivot = new Vector2(0.5f, 1f);
            cap.rectTransform.anchoredPosition = new Vector2(0f, -(top + picH + gap * 0.5f));
            cap.font = Ui.HeavyFont;
            cap.text = snap.caption;

            // White sheet with the details, scrolling if they do not fit.
            var sheetFill = Ui.Card(br, "Details", new Vector2(0.5f, 0f), new Vector2(1020f, detailsH), Color.white, Ui.Theme.Slate200,
                                    Border, CardRadius);
            var sheet = (RectTransform)sheetFill.transform.parent;
            sheet.pivot = new Vector2(0.5f, 0f);
            sheet.anchoredPosition = new Vector2(0f, bottom + gap * 0.5f);
            var list = Ui.VerticalList(sheet, 20f, 20f, 940f, spacing: 18f);
            MeasureDetails.Build(list, snap, values);

            if (snapshots.Count > 1)
            {
                int prev = (index - 1 + snapshots.Count) % snapshots.Count;
                int next = (index + 1) % snapshots.Count;
                var p = Ui.Button(br, "Previous", "<", new Vector2(0.5f, 0f), new Vector2(150, 150), Ui.ButtonStyle.Ghost);
                ((RectTransform)p.transform).anchoredPosition = new Vector2(-420f, 110f);
                p.onClick.AddListener(() => OpenViewer(holder, snapshots, prev, flagged, values));
                var n = Ui.Button(br, "Next", ">", new Vector2(0.5f, 0f), new Vector2(150, 150), Ui.ButtonStyle.Ghost);
                ((RectTransform)n.transform).anchoredPosition = new Vector2(420f, 110f);
                n.onClick.AddListener(() => OpenViewer(holder, snapshots, next, flagged, values));
            }
            var close = Ui.Button(br, "Close", L("result.close"), new Vector2(0.5f, 0f), new Vector2(400, 150));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0f, 110f);
            close.onClick.AddListener(() => Object.Destroy(go));
        }

        /// <summary>The numbers behind the result, with out-of-range values marked; closes with its button.</summary>
        static GameObject BuildDetails(Transform root, IReadOnlyDictionary<MeasureKind, MeasureValue> values,
                                       IReadOnlyList<FlowController.PoseResult> poses)
        {
            var cfg = AppConfig.Current;
            // Dimmed backdrop and a white sheet (pdf-modal / pdf-sheet).
            var panel = Ui.Panel(root, "DetailsPanel", new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), Ui.Theme.A(Ui.Theme.Navy900, 0.72f));
            panel.raycastTarget = true; // blocks taps on the screen behind
            var go = panel.gameObject;
            var boxFill = Ui.Card(go.transform, "Box", new Vector2(0.5f, 0.5f), new Vector2(1000, 1300), Color.white, Ui.Theme.Slate200,
                                  Border, 24f * Ui.DesignScale);
            var box = boxFill.transform.parent.GetComponent<Image>();

            var title = Ui.Text(box.rectTransform, "Title", new Vector2(0.5f, 0.92f), new Vector2(940, 110), 62);
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = L("results.title");

            string flagHex = "#" + ColorUtility.ToHtmlStringRGB(Ui.Theme.Orange600);
            var sb = new StringBuilder();
            foreach (var kind in ValueOrder)
            {
                var v = values != null && values.TryGetValue(kind, out var r) ? r : MeasureValue.CouldNotMeasure;
                string value = v.Format(kind);
                if (v.IsFlagged(kind, cfg.thresholds)) value = $"<color={flagHex}>{value}  {L("results.flag")}</color>";
                else if (!v.measured) value = $"<color=#94A3B8>{value}</color>";
                sb.Append(L("results." + kind)).Append(":  ").Append(value).Append('\n');
            }
            int held = 0;
            if (poses != null) foreach (var p in poses) if (p.held) held++;
            sb.Append(L("results.poses")).Append(":  ").Append($"{held} / {poses?.Count ?? 0}");

            var rows = Ui.Text(box.rectTransform, "Rows", new Vector2(0.5f, 0.52f), new Vector2(900, 760), 44);
            rows.alignment = TextAnchor.MiddleLeft;
            rows.color = Ui.Theme.Navy900;
            rows.lineSpacing = 1.25f;
            rows.supportRichText = true;
            rows.text = sb.ToString();
            FitText(rows, 28, 44);

            var note = Ui.Text(box.rectTransform, "Note", new Vector2(0.5f, 0.18f), new Vector2(900, 110), 30);
            note.color = Ui.Theme.Slate500;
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
