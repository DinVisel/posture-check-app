using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Builds the plain placeholder UI in code (canvases, text, buttons), so screens need no
    /// prefabs. Sizes are in a 1080×1920 reference layout. Text uses the design team's Nunito
    /// (Resources/Fonts; built-in font if missing); buttons and panels can have rounded corners.
    /// </summary>
    public static class Ui
    {
        const int CornerRadius = 32; // reference pixels

        static Font s_Font, s_HeavyFont;
        static Sprite s_Rounded;

        /// <summary>Body text: Nunito Bold.</summary>
        public static Font Font => s_Font != null ? s_Font : s_Font = LoadFont("Fonts/Nunito-Bold");
        /// <summary>Titles and buttons: Nunito ExtraBold.</summary>
        public static Font HeavyFont => s_HeavyFont != null ? s_HeavyFont : s_HeavyFont = LoadFont("Fonts/Nunito-ExtraBold");

        static Font LoadFont(string path) =>
            Resources.Load<Font>(path) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A white rounded-rectangle sprite for 9-slicing, made in code (no asset needed).</summary>
        static Sprite Rounded
        {
            get
            {
                if (s_Rounded != null) return s_Rounded;
                const int size = CornerRadius * 2 + 4;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Distance outside the rounded corner, anti-aliased over one pixel.
                    float cx = Mathf.Clamp(x + 0.5f, CornerRadius, size - CornerRadius);
                    float cy = Mathf.Clamp(y + 0.5f, CornerRadius, size - CornerRadius);
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude - CornerRadius;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255));
                }
                tex.SetPixels32(px);
                tex.Apply();
                var border = new Vector4(CornerRadius, CornerRadius, CornerRadius, CornerRadius);
                s_Rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                          SpriteMeshType.FullRect, border);
                return s_Rounded;
            }
        }

        /// <summary>Gives an image rounded corners (9-sliced, so the corners keep their size).</summary>
        public static void Round(Image image)
        {
            image.sprite = Rounded;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }

        public static Canvas Canvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>Text box anchored to a point of its parent (anchor 0..1), centred on it.</summary>
        public static Text Text(Transform parent, string name, Vector2 anchor, Vector2 size, int fontSize)
        {
            var go = new GameObject(name, typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            Place(text.rectTransform, anchor, size);
            return text;
        }

        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 size, Color color, bool rounded = false)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (rounded) Round(image);
            Place(image.rectTransform, anchor, size);
            return image;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name, typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = AppConfig.Current.UiColor;
            Round(image);
            Place(image.rectTransform, anchor, size);
            var text = Text(go.transform, "Label", new Vector2(0.5f, 0.5f), size, 52);
            text.font = HeavyFont;
            text.text = label;
            text.color = Color.white; // white on the brand teal
            return go.GetComponent<Button>();
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
        }

        /// <summary>Buttons need an EventSystem; creates one (Input System module) if the scene has none.</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
