using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Builds the UI in code (canvases, text, buttons), so screens need no prefabs. Sizes are in a
    /// 1080×1920 reference layout. Text uses the design team's Nunito (Resources/Fonts; built-in font
    /// if missing). The look follows the design team's UI prototype (PostureQuest-UI-Prototip-Sunum):
    /// its colour tokens are in <see cref="Theme"/>, buttons have a teal gradient and a soft shadow,
    /// cards and pills have rounded corners and thin borders.
    /// </summary>
    public static class Ui
    {
        const int CornerRadius = 32; // reference pixels of the rounded sprite; other radii scale it
        /// <summary>The prototype is drawn on a 378 px wide phone; this turns its px into reference px.</summary>
        public const float DesignScale = 1080f / 378f;

        /// <summary>Colour tokens from the design prototype.</summary>
        public static class Theme
        {
            public static readonly Color Teal700 = Hex(0x0F766E), Teal600 = Hex(0x0D9488), Teal500 = Hex(0x14B8A6),
                Teal400 = Hex(0x2DD4BF), Teal300 = Hex(0x5EEAD4), Teal100 = Hex(0xCCFBF1), Teal50 = Hex(0xF0FDFA);
            public static readonly Color Orange600 = Hex(0xEA580C), Orange500 = Hex(0xFF8C00), Orange300 = Hex(0xFDBA74),
                Orange100 = Hex(0xFFEDD5), Orange50 = Hex(0xFFF7ED);
            public static readonly Color Green600 = Hex(0x059669), Green300 = Hex(0x6EE7B7), Green100 = Hex(0xD1FAE5), Green50 = Hex(0xECFDF5);
            public static readonly Color Amber600 = Hex(0xD97706), Amber500 = Hex(0xF59E0B), Amber400 = Hex(0xFBBF24),
                Amber200 = Hex(0xFDE68A), Amber100 = Hex(0xFEF3C7);
            public static readonly Color Navy950 = Hex(0x0B1120), Navy900 = Hex(0x0F172A), Navy800 = Hex(0x1E293B),
                Navy700 = Hex(0x334155), Slate500 = Hex(0x64748B), Slate400 = Hex(0x94A3B8), Slate300 = Hex(0xCBD5E1),
                Slate200 = Hex(0xE2E8F0), Slate100 = Hex(0xF1F5F9), Surface = Hex(0xF8FAFC);
            public static readonly Color Blue50 = Hex(0xEFF6FF), Blue200 = Hex(0xBFDBFE), Blue800 = Hex(0x1E40AF);

            public static Color Hex(int rgb, float alpha = 1f) =>
                new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
            public static Color A(Color c, float alpha) { c.a = alpha; return c; }
        }

        public enum ButtonStyle
        {
            /// <summary>Teal gradient, white text (cta-primary).</summary>
            Primary,
            /// <summary>White with a teal border and teal text (cta-secondary).</summary>
            Secondary,
            /// <summary>See-through navy with a light border, white text (cta-ghost), for use over the camera.</summary>
            Ghost,
            /// <summary>Amber gradient with navy text (the "Parent summary" / finish button).</summary>
            Amber,
        }

        static Font s_Font, s_HeavyFont;
        static Sprite s_Rounded, s_Shadow;
        static readonly System.Collections.Generic.Dictionary<int, Sprite> s_Rings = new();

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

        /// <summary>A soft, blurred rounded rectangle for drop shadows (9-sliced).</summary>
        static Sprite ShadowSprite
        {
            get
            {
                if (s_Shadow != null) return s_Shadow;
                const int blur = 24, radius = CornerRadius, edge = radius + blur;
                const int size = edge * 2 + 4;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, edge, size - edge);
                    float cy = Mathf.Clamp(y + 0.5f, edge, size - edge);
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude - radius; // outside the shape
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + blur * 0.5f) / blur));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply();
                var border = new Vector4(edge, edge, edge, edge);
                s_Shadow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                         SpriteMeshType.FullRect, border);
                return s_Shadow;
            }
        }

        /// <summary>
        /// A rounded outline only (transparent inside), with the ring <paramref name="thickness"/> sprite pixels wide;
        /// 9-sliced like <see cref="Rounded"/>, so a see-through fill inside it does not show the border colour.
        /// </summary>
        static Sprite Ring(int thickness)
        {
            thickness = Mathf.Clamp(thickness, 1, CornerRadius);
            if (s_Rings.TryGetValue(thickness, out var ring) && ring != null) return ring;
            const int size = CornerRadius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, CornerRadius, size - CornerRadius);
                float cy = Mathf.Clamp(y + 0.5f, CornerRadius, size - CornerRadius);
                float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude - CornerRadius;
                // Distance to the edge from inside: in the middle rows/columns it is the distance to the side.
                float inside = Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f));
                float depth = d > -CornerRadius && (x < CornerRadius || x >= size - CornerRadius) && (y < CornerRadius || y >= size - CornerRadius) ? -d : inside;
                float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(thickness + 0.5f - depth);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            var border = new Vector4(CornerRadius, CornerRadius, CornerRadius, CornerRadius);
            ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s_Rings[thickness] = ring;
            return ring;
        }

        /// <summary>Gives an image rounded corners (9-sliced, so the corners keep their size).</summary>
        public static void Round(Image image) => Round(image, CornerRadius);

        /// <summary>Rounded corners of <paramref name="radius"/> reference pixels (half the height = a pill).</summary>
        public static void Round(Image image, float radius)
        {
            image.sprite = Rounded;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CornerRadius / Mathf.Max(1f, radius);
        }

        /// <summary>A vertical gradient on a graphic (top colour to bottom colour, multiplied with its colour).</summary>
        public static void Gradient(Graphic g, Color top, Color bottom)
        {
            var grad = g.GetComponent<UiGradient>();
            if (grad == null) grad = g.gameObject.AddComponent<UiGradient>();
            grad.Set(top, bottom);
        }

        /// <summary>
        /// A rounded panel with a coloured border: the border panel with the fill inside it.
        /// Returns the fill (its parent is the border). Radius and border width are in reference pixels.
        /// </summary>
        public static Image Card(Transform parent, string name, Vector2 anchor, Vector2 size, Color fill, Color border,
                                 float borderWidth, float radius)
        {
            // The border is an outline ring, so a see-through fill stays see-through.
            var outer = Panel(parent, name, anchor, size, border);
            float scale = CornerRadius / Mathf.Max(1f, radius); // sprite pixels per reference pixel
            outer.sprite = Ring(Mathf.RoundToInt(borderWidth * scale + 0.5f));
            outer.type = UnityEngine.UI.Image.Type.Sliced;
            outer.pixelsPerUnitMultiplier = scale;
            var inner = Panel(outer.rectTransform, "Fill", new Vector2(0.5f, 0.5f), Vector2.zero, fill);
            Round(inner, Mathf.Max(1f, radius - borderWidth));
            Stretch(inner.rectTransform, borderWidth);
            return inner;
        }

        /// <summary>A soft shadow under <paramref name="target"/>: added as its first child behind everything, so it moves with it.</summary>
        public static Image Shadow(RectTransform target, Color color, float spread, Vector2 offset)
        {
            var go = new GameObject("Shadow", typeof(Image), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            go.transform.SetParent(target, false);
            go.transform.SetAsFirstSibling();
            var img = go.GetComponent<Image>();
            img.sprite = ShadowSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            Stretch(img.rectTransform, -spread);
            img.rectTransform.anchoredPosition = offset;
            return img;
        }

        /// <summary>
        /// A soft shadow as its own element at <paramref name="anchor"/> with the size of the element it sits under
        /// (create it just before that element, so it is drawn behind it).
        /// </summary>
        public static Image ShadowAt(Transform parent, Vector2 anchor, Vector2 size, Color color, float spread, Vector2 offset)
        {
            var img = Panel(parent, "Shadow", anchor, size + Vector2.one * (2f * spread), color);
            img.sprite = ShadowSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.rectTransform.anchoredPosition = offset;
            return img;
        }

        /// <summary>Fills the parent, inset by <paramref name="inset"/> on every side (negative = larger).</summary>
        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>A full-screen background with a vertical gradient through <paramref name="stops"/> (top first).</summary>
        public static RawImage GradientBackground(Transform parent, string name, params Color[] stops)
        {
            var tex = new Texture2D(1, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[256];
            for (int y = 0; y < 256; y++)
            {
                float t = 1f - y / 255f; // texture row 0 is the bottom
                float f = t * (stops.Length - 1);
                int i = Mathf.Min((int)f, stops.Length - 2);
                px[y] = Color.Lerp(stops[i], stops[i + 1], f - i);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Background(parent, name, tex);
        }

        /// <summary>A full-screen radial gradient: <paramref name="inner"/> at <paramref name="centre"/> (0..1) fading to <paramref name="outer"/>.</summary>
        public static RawImage RadialBackground(Transform parent, string name, Color inner, Color outer, Vector2 centre, float reach)
        {
            const int w = 64, h = 112; // about the phone's aspect
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var d = new Vector2((x + 0.5f) / w - centre.x, ((y + 0.5f) / h - centre.y) * h / w);
                px[y * w + x] = Color.Lerp(inner, outer, Mathf.Clamp01(d.magnitude / reach));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Background(parent, name, tex);
        }

        static RawImage Background(Transform parent, string name, Texture2D tex)
        {
            var go = new GameObject(name, typeof(RawImage));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            Stretch(img.rectTransform);
            go.AddComponent<DestroyTexture>();
            return img;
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
            // Expand: the canvas is always at least 1080 × 1920 reference pixels, so a layout made for that size is
            // never cut off. Tall phones (19.5:9) get extra height instead of losing width at the sides.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return canvas;
        }

        /// <summary>
        /// A child of a full-screen <paramref name="parent"/> (a canvas or a full-screen panel) that keeps out of the
        /// notch, Dynamic Island and home indicator. Put buttons and text in it; backgrounds stay on the parent.
        /// </summary>
        public static RectTransform SafeArea(Transform parent)
        {
            var go = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            go.GetComponent<SafeAreaFitter>().Fit();
            return rt;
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

        /// <summary>
        /// A button in the prototype's style: rounded face (gradient for primary and amber), soft shadow, Nunito ExtraBold label.
        /// The returned Button sits on the root; the face is a child, so the root can be moved freely.
        /// </summary>
        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 size,
                                    ButtonStyle style = ButtonStyle.Primary)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Place(rt, anchor, size);
            float radius = Mathf.Min(18f * DesignScale, size.y * 0.5f);

            Color textColor = Color.white;
            Image face;
            switch (style)
            {
                case ButtonStyle.Secondary:
                    face = Card(rt, "Face", new Vector2(0.5f, 0.5f), size, Color.white, Theme.Teal600, 1.5f * DesignScale, radius);
                    Stretch((RectTransform)face.transform.parent);
                    textColor = Theme.Teal700;
                    break;
                case ButtonStyle.Ghost:
                    face = Card(rt, "Face", new Vector2(0.5f, 0.5f), size, Theme.A(Theme.Navy900, 0.62f),
                                new Color(1f, 1f, 1f, 0.3f), 1.5f * DesignScale, Mathf.Min(12f * DesignScale, size.y * 0.5f));
                    Stretch((RectTransform)face.transform.parent);
                    break;
                case ButtonStyle.Amber:
                    Shadow(rt, Theme.A(Theme.Amber500, 0.34f), 26f, new Vector2(0f, -22f));
                    face = Panel(rt, "Face", new Vector2(0.5f, 0.5f), size, Color.white);
                    Round(face, radius);
                    Stretch(face.rectTransform);
                    Gradient(face, Theme.Amber400, Theme.Amber600);
                    textColor = Theme.Navy900;
                    break;
                default:
                    Shadow(rt, Theme.A(Theme.Teal600, 0.32f), 26f, new Vector2(0f, -22f));
                    face = Panel(rt, "Face", new Vector2(0.5f, 0.5f), size, Color.white);
                    Round(face, radius);
                    Stretch(face.rectTransform);
                    Gradient(face, Theme.Teal500, Theme.Teal600);
                    break;
            }
            face.raycastTarget = true; // taps on the face reach the Button on the root
            var button = go.GetComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f);
            colors.disabledColor = new Color(0.72f, 0.76f, 0.8f, 0.55f); // greyed like the prototype's disabled button
            button.colors = colors;

            var text = Text(go.transform, "Label", new Vector2(0.5f, 0.5f), size, 52);
            text.font = HeavyFont;
            text.text = label;
            text.color = textColor;
            return button;
        }

        /// <summary>
        /// A vertical scroll area filling <paramref name="parent"/> (less <paramref name="top"/> and <paramref name="bottom"/>);
        /// the returned content stacks its children top to bottom, <paramref name="width"/> wide, and grows to fit them.
        /// </summary>
        public static RectTransform VerticalList(RectTransform parent, float top, float bottom, float width, float spacing = 24f)
        {
            var view = Panel(parent, "Scroll", new Vector2(0.5f, 0.5f), Vector2.zero, new Color(0f, 0f, 0f, 0f));
            view.raycastTarget = true; // drag anywhere
            var vr = view.rectTransform;
            vr.anchorMin = Vector2.zero;
            vr.anchorMax = Vector2.one;
            vr.offsetMin = new Vector2(0f, bottom);
            vr.offsetMax = new Vector2(0f, -top);
            view.gameObject.AddComponent<RectMask2D>();

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter))
                .GetComponent<RectTransform>();
            content.SetParent(vr, false);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(width, 100f);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(0, 0, 10, 30);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = vr;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>A rounded box in a <see cref="VerticalList"/> that stacks its own children (padding in reference pixels).</summary>
        public static RectTransform ListBox(Transform parent, Color fill, int padX = 30, int padY = 24, float spacing = 8f)
        {
            var go = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            bg.color = fill;
            Round(bg, 16f * DesignScale);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padX, padX, padY, padY);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        /// <summary>Left-aligned wrapping text for a <see cref="VerticalList"/> or <see cref="ListBox"/>; rich text allowed.</summary>
        public static Text ListText(Transform parent, string text, int size, Color color, bool heavy = false)
        {
            var t = Text(parent, "Text", Vector2.zero, new Vector2(100f, 10f), size);
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.color = color;
            t.text = text;
            if (heavy) t.font = HeavyFont;
            return t;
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
