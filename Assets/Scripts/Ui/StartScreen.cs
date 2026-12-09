using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Start screen: the app name and a "Start check" button on the prototype's light teal welcome
    /// background. The mascot greets from its corner (driven by <see cref="FlowController"/>).
    /// A small "Sources" button opens the citations (<see cref="SourcesScreen"/>).
    /// </summary>
    public class StartScreen : MonoBehaviour
    {
        /// <summary>Shows the screen and returns when the button is tapped.</summary>
        public IEnumerator Run()
        {
            var config = AppConfig.Current;
            Ui.EnsureEventSystem();
            var canvas = Ui.Canvas("StartCanvas", transform, 20);
            var root = canvas.transform;
            // Welcome background: soft teal glow at the top fading to white (scr-welcome).
            Ui.RadialBackground(root, "Background", Ui.Theme.Teal100, Color.white, new Vector2(0.5f, 0.9f), 1.1f);
            root = Ui.SafeArea(root);
            var title = Ui.Text(root, "AppName", new Vector2(0.5f, 0.72f), new Vector2(1000, 200), 110);
            title.font = Ui.HeavyFont;
            title.text = config.appName;
            title.color = Ui.Theme.Navy900; // welcome-title: navy on the light background

            bool started = false;
            var button = Ui.Button(root, "Start", config.Line("start.button"), new Vector2(0.5f, 0.45f), new Vector2(620, 170));
            button.onClick.AddListener(() => started = true);
            SourcesScreen.AddButton(root, canvas.transform, new Vector2(0.5f, 0.08f), new Vector2(360, 110));

            while (!started) yield return null;
            Destroy(canvas.gameObject);
        }
    }
}
