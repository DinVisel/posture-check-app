using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// A yes/no question answered from where the child stands: two big buttons at shoulder height on the left and
    /// right of the screen. Holding a hand over a button (tracked on the camera image) fills its ring and picks it,
    /// so nobody has to walk to the phone; a grown-up can also just tap. A small card in the middle says what the
    /// choice is.
    /// </summary>
    public static class HandChoice
    {
        /// <summary>Points that count as "the hand", best first (the finger tip reaches furthest).</summary>
        static readonly BodyPoint[][] Hands =
        {
            new[] { BodyPoint.LeftIndex, BodyPoint.LeftWrist },
            new[] { BodyPoint.RightIndex, BodyPoint.RightWrist },
        };

        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>Shows the question until a button is picked; <paramref name="done"/> gets true for "yes".</summary>
        public static IEnumerator Run(Transform parent, FrontCamera camera, PoseSmoother pose,
                                      string titleKey, string questionKey, string yesKey, string noKey,
                                      System.Action<bool> done)
        {
            var cfg = AppConfig.Current.choice;
            Ui.EnsureEventSystem();
            var canvas = Ui.Canvas("HandChoiceCanvas", parent, 40); // above the mascot (30) and the skip button (35)
            var safe = Ui.SafeArea(canvas.transform);

            // The card: what the choice is, and how to answer.
            var fill = Ui.Card(safe, "Card", new Vector2(0.5f, 0.2f), new Vector2(860, 330), Ui.Theme.A(Color.white, 0.94f),
                               Ui.Theme.Teal500, 1.5f * Ui.DesignScale, 24f * Ui.DesignScale);
            var card = (RectTransform)fill.transform.parent;
            var title = Ui.Text(card, "Title", new Vector2(0.5f, 0.78f), new Vector2(800, 90), 56);
            title.font = Ui.HeavyFont;
            title.color = Ui.Theme.Navy900;
            title.text = L(titleKey);
            var question = Ui.Text(card, "Question", new Vector2(0.5f, 0.48f), new Vector2(800, 90), 44);
            question.color = Ui.Theme.Navy800;
            question.text = L(questionKey);
            var hint = Ui.Text(card, "Hint", new Vector2(0.5f, 0.18f), new Vector2(800, 70), 32);
            hint.color = Ui.Theme.Slate500;
            hint.text = L("choice.hint");

            int picked = -1; // 0 = yes, 1 = no
            float x = Mathf.Clamp(cfg.buttonX, 0.05f, 0.45f), y = Mathf.Clamp01(cfg.buttonY);
            // Yes on the screen's right, no on the left (the same for everyone: the picture is already mirrored).
            var yes = BuildButton(safe, "Yes", L(yesKey), new Vector2(1f - x, y), true, out var yesRing);
            var no = BuildButton(safe, "No", L(noKey), new Vector2(x, y), false, out var noRing);
            yes.onClick.AddListener(() => picked = 0);
            no.onClick.AddListener(() => picked = 1);

            // A dot on each tracked hand, so the child sees where their hand is on the screen.
            var cursors = new Image[Hands.Length];
            for (int i = 0; i < cursors.Length; i++)
            {
                cursors[i] = Ui.Panel(canvas.transform, "Hand", Vector2.zero, Vector2.one * 70f, Ui.Theme.A(Ui.Theme.Amber400, 0.9f), rounded: true);
                cursors[i].rectTransform.anchorMin = cursors[i].rectTransform.anchorMax = Vector2.zero;
            }

            float dwell = Mathf.Max(0.3f, cfg.dwellSeconds);
            float yesHold = 0f, noHold = 0f;
            // The hand counts anywhere inside the ring, a little bigger than the button.
            var yesRt = yesRing.rectTransform;
            var noRt = noRing.rectTransform;
            var canvasRt = (RectTransform)canvas.transform;
            while (picked < 0)
            {
                bool onYes = false, onNo = false;
                for (int h = 0; h < Hands.Length; h++)
                {
                    bool seen = HandOnScreen(camera, pose, Hands[h], out var screen);
                    cursors[h].enabled = seen;
                    if (!seen) continue;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out var local);
                    cursors[h].rectTransform.anchoredPosition = local + canvasRt.rect.size * 0.5f;
                    onYes |= RectTransformUtility.RectangleContainsScreenPoint(yesRt, screen, null);
                    onNo |= RectTransformUtility.RectangleContainsScreenPoint(noRt, screen, null);
                }
                // Only one button can fill at a time: a hand on each does nothing.
                float dt = Time.deltaTime;
                yesHold = onYes && !onNo ? yesHold + dt : Mathf.Max(0f, yesHold - 2f * dt);
                noHold = onNo && !onYes ? noHold + dt : Mathf.Max(0f, noHold - 2f * dt);
                yesRing.fillAmount = yesHold / dwell;
                noRing.fillAmount = noHold / dwell;
                if (yesHold >= dwell) picked = 0;
                else if (noHold >= dwell) picked = 1;
                yield return null;
            }

            AudioPlayer.Success();
            Object.Destroy(canvas.gameObject);
            done?.Invoke(picked == 0);
        }

        /// <summary>Screen position of the first visible point of a hand.</summary>
        static bool HandOnScreen(FrontCamera camera, PoseSmoother pose, BodyPoint[] points, out Vector2 screen)
        {
            screen = default;
            if (pose == null || !pose.HasPose || camera == null || camera.Frame == null) return false;
            float minVis = AppConfig.Current.thresholds.minVisibility;
            foreach (var p in points)
            {
                var lm = pose[p];
                if (lm.visibility < minVis) continue;
                screen = camera.FrameToScreen(lm.position);
                return true;
            }
            return false;
        }

        static Sprite s_Disc, s_Ring, s_Edge;

        /// <summary>A big round button with a ring around it that fills while a hand is held over it.</summary>
        static Button BuildButton(RectTransform parent, string name, string label, Vector2 anchor, bool primary, out Image ring)
        {
            const float size = 330f, ringSize = size + 70f;
            if (s_Disc == null) s_Disc = PoseGuide.CreateRingSprite(256, 1f);
            if (s_Ring == null) s_Ring = PoseGuide.CreateRingSprite(256, 0.16f);

            var track = Ui.Panel(parent, name + "Track", anchor, Vector2.one * ringSize, Ui.Theme.A(Color.white, 0.45f));
            track.sprite = s_Ring;
            ring = Ui.Panel(parent, name + "Fill", anchor, Vector2.one * ringSize, Ui.Theme.Amber400);
            ring.sprite = s_Ring;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.fillAmount = 0f;

            var face = Ui.Panel(parent, name, anchor, Vector2.one * size, primary ? Ui.Theme.Teal600 : Color.white);
            face.sprite = s_Disc;
            face.raycastTarget = true;
            if (!primary)
            {
                // White face with a teal edge, like the app's secondary buttons.
                var edge = Ui.Panel(face.rectTransform, "Edge", new Vector2(0.5f, 0.5f), Vector2.one * size, Ui.Theme.Teal600);
                if (s_Edge == null) s_Edge = PoseGuide.CreateRingSprite(256, 0.03f);
                edge.sprite = s_Edge;
            }
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var text = Ui.Text(face.rectTransform, "Label", new Vector2(0.5f, 0.5f), Vector2.one * (size - 50f), 58);
            text.font = Ui.HeavyFont;
            text.color = primary ? Color.white : Ui.Theme.Teal700;
            text.text = label;
            return button;
        }
    }
}
