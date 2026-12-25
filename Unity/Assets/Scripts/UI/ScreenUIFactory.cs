using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    internal static class ScreenUIFactory
    {
        /// <summary>
        /// The layout of every screen but the title, in canvas units. It is small on purpose: on a phone held
        /// sideways, about 6 cm high, one unit is half a point, so a button needs a side of 76 or more
        /// (close to the 44 points a finger needs) and text a size of 18 or more.
        /// </summary>
        public const float LayoutWidth = 1360.0f;
        public const float LayoutHeight = 765.0f;

        private const string BackdropPath = "Title/Backdrop";

        /// <summary>
        /// Button tints. A tint can only darken, so the resting tint is below full and the
        /// multiplier brings it back to the plate's own colour; pointing at it goes brighter.
        /// </summary>
        private const float TintRange = 1.35f;

        private const string RegularFontPath = "Fonts/BIZUDPGothic-Regular";
        private const string BoldFontPath = "Fonts/BIZUDPGothic-Bold";
        private static Font regularFont;
        private static Font boldFont;
        private static Font builtinFont;

        /// <summary>
        /// The bundled Japanese font (BIZ UDPGothic), or Unity's built-in font if it is missing.
        /// </summary>
        public static Font GetFont(bool bold)
        {
            if (HasBundledFont(bold))
            {
                return bold ? boldFont : regularFont;
            }

            if (builtinFont == null)
            {
                builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return builtinFont;
        }

        private static bool HasBundledFont(bool bold)
        {
            if (bold)
            {
                if (boldFont == null)
                {
                    boldFont = Resources.Load<Font>(BoldFontPath);
                }

                return boldFont != null;
            }

            if (regularFont == null)
            {
                regularFont = Resources.Load<Font>(RegularFontPath);
            }

            return regularFont != null;
        }

        /// <summary>A screen's canvas, at least as large as the given layout at any aspect ratio.</summary>
        public static Canvas CreateCanvas(string name, float width = LayoutWidth, float height = LayoutHeight)
        {
            Canvas canvas = CreateBareCanvas(name, width, height);
            Image background = canvas.gameObject.AddComponent<Image>();
            background.color = UITheme.Background;
            background.raycastTarget = false;
            EnsureEventSystem();
            EnsureCamera();
            return canvas;
        }

        /// <summary>A canvas over the screen's own, for windows on a screen that has another layout size.</summary>
        public static Canvas CreateDialogCanvas(string name)
        {
            Canvas canvas = CreateBareCanvas(name, LayoutWidth, LayoutHeight);
            canvas.sortingOrder = 1;
            return canvas;
        }

        private static Canvas CreateBareCanvas(string name, float width, float height)
        {
            var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(width, height);
            // Expand keeps the whole layout on screen at any aspect ratio (wider screens get side
            // margins, narrower ones get top and bottom margins).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return canvas;
        }

        /// <summary>
        /// The night skyline behind a screen's panels. It covers the canvas at any aspect ratio.
        /// </summary>
        /// <param name="strength">0 (hidden) to 1 (as bright as the picture).</param>
        public static void CreateBackdrop(Transform parent, float strength)
        {
            Texture2D picture = Resources.Load<Texture2D>(BackdropPath);
            if (picture == null)
            {
                Debug.LogError($"Backdrop 'Resources/{BackdropPath}' is missing.");
                return;
            }

            GameObject backdropObject = CreateRectObject("Backdrop", parent, Vector2.zero, Vector2.zero);
            RawImage image = backdropObject.AddComponent<RawImage>();
            image.texture = picture;
            image.color = new Color(1.0f, 1.0f, 1.0f, strength);
            image.raycastTarget = false;
            AspectRatioFitter fitter = backdropObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = (float)picture.width / picture.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        /// <summary>
        /// A text. Taps go through it: even an empty text would otherwise take the taps meant for a button
        /// that lies under it.
        /// </summary>
        public static Text CreateText(Transform parent, string name, string value, Vector2 position,
            Vector2 size, int fontSize, TextAnchor alignment, bool bold = false)
        {
            GameObject textObject = CreateRectObject(name, parent, position, size);
            Text text = textObject.AddComponent<Text>();
            text.font = GetFont(bold);
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            // The bundled bold font is drawn as is; only the built-in fallback needs synthetic bold.
            text.fontStyle = bold && !HasBundledFont(bold) ? FontStyle.Bold : FontStyle.Normal;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button CreateButton(Transform parent, string label, Vector2 position,
            Vector2 size, UnityEngine.Events.UnityAction onClick, int fontSize = 30)
        {
            GameObject buttonObject = CreateRectObject(label + "Button", parent, position, size);
            PlateImage image = buttonObject.AddComponent<PlateImage>();
            image.Style = PlateStyle.Button;
            image.color = UITheme.Button;

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetTints(button);
            button.onClick.AddListener(onClick);

            CreateText(buttonObject.transform, label + "Label", label, Vector2.zero,
                size, fontSize, TextAnchor.MiddleCenter, true);
            return button;
        }

        /// <summary>Makes a button brighten when pointed at, darken when pressed and fade when disabled.</summary>
        public static void SetTints(Button button)
        {
            const float rest = 1.0f / TintRange;
            ColorBlock colors = button.colors;
            colors.colorMultiplier = TintRange;
            colors.normalColor = new Color(rest, rest, rest, rest);
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = new Color(1.0f, 1.0f, 1.0f, rest);
            colors.pressedColor = new Color(rest * 0.7f, rest * 0.7f, rest * 0.7f, rest);
            colors.disabledColor = new Color(rest * 0.8f, rest * 0.8f, rest * 0.8f, rest * 0.6f);
            button.colors = colors;
        }

        /// <summary>
        /// Makes an area of plain text, with everything inside it, react to taps. It lights up
        /// faintly while pointed at or pressed.
        /// </summary>
        public static void MakeTappable(GameObject area, UnityEngine.Events.UnityAction onTap)
        {
            Image image = area.AddComponent<Image>();
            image.color = Color.white;
            Button button = area.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.clear;
            colors.selectedColor = Color.clear;
            colors.highlightedColor = new Color(1.0f, 1.0f, 1.0f, 0.07f);
            colors.pressedColor = new Color(1.0f, 1.0f, 1.0f, 0.16f);
            button.colors = colors;
            button.onClick.AddListener(onTap);
        }

        public static void SetButtonState(Button button, bool highlighted, bool muted = false)
        {
            if (button == null || !(button.targetGraphic is Image image))
            {
                return;
            }

            image.color = highlighted ? UITheme.Primary : (muted ? UITheme.MutedButton : UITheme.Button);
        }

        public static RectTransform CreateScrollGrid(Transform parent, string name, Vector2 position,
            Vector2 size, Vector2 cellSize, Vector2 spacing, int columns)
        {
            GameObject scrollObject = CreateRectObject(name, parent, position, size);
            PlateImage scrollBackground = scrollObject.AddComponent<PlateImage>();
            scrollBackground.Style = PlateStyle.Card;
            scrollBackground.color = UITheme.Inset;
            ScrollRect scrollRect = scrollObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 30.0f;

            GameObject viewportObject = CreateRectObject(name + "Viewport", scrollObject.transform,
                Vector2.zero, Vector2.zero);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(16.0f, 16.0f);
            viewport.offsetMax = new Vector2(-16.0f, -16.0f);
            viewportObject.AddComponent<RectMask2D>();

            GameObject contentObject = CreateRectObject(name + "Content", viewport, Vector2.zero, Vector2.zero);
            RectTransform content = contentObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0.0f, 1.0f);
            content.anchorMax = new Vector2(1.0f, 1.0f);
            content.pivot = new Vector2(0.5f, 1.0f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = contentObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cellSize;
            grid.spacing = spacing;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, columns);
            // Keeps the edge of the first row clear of the mask.
            grid.padding = new RectOffset(0, 0, 2, 2);
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter fitter = contentObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport;
            scrollRect.content = content;
            return content;
        }

        /// <summary>
        /// An area that scrolls up and down. Children go into the returned rect, whose origin is the middle of
        /// its top edge; set its content's height with <see cref="SetScrollHeight"/>.
        /// </summary>
        public static RectTransform CreateScrollArea(Transform parent, string name, Vector2 position, Vector2 size)
        {
            // Invisible, but it lets a drag that starts between the items scroll too.
            Image area = CreateImage(parent, name, position, size, Color.clear, true);
            area.gameObject.AddComponent<RectMask2D>();
            ScrollRect scrollRect = area.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 30.0f;

            RectTransform content = CreateRectObject(name + "Content", area.transform, Vector2.zero, size)
                .GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0.5f, 1.0f);
            content.anchorMax = new Vector2(0.5f, 1.0f);
            content.pivot = new Vector2(0.5f, 1.0f);
            scrollRect.viewport = area.rectTransform;
            scrollRect.content = content;

            RectTransform origin = CreateRectObject(name + "Items", content, Vector2.zero, Vector2.zero)
                .GetComponent<RectTransform>();
            origin.anchorMin = new Vector2(0.5f, 1.0f);
            origin.anchorMax = new Vector2(0.5f, 1.0f);
            return origin;
        }

        /// <summary>Sets how much there is to scroll in an area made by <see cref="CreateScrollArea"/>.</summary>
        public static void SetScrollHeight(RectTransform items, float height, bool backToTop)
        {
            var content = (RectTransform)items.parent;
            content.sizeDelta = new Vector2(content.sizeDelta.x, height);
            if (backToTop)
            {
                content.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>Puts a text this far below the top of a scroll area, which then ends with it.</summary>
        public static void FitScrollText(RectTransform items, Text text, float top, bool backToTop)
        {
            float height = text.preferredHeight;
            text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, height);
            text.rectTransform.anchoredPosition = new Vector2(0.0f, -top - height * 0.5f);
            SetScrollHeight(items, top + height + 12.0f, backToTop);
        }

        public static Image CreateImage(Transform parent, string name, Vector2 position, Vector2 size, Color color,
            bool raycastTarget = false)
        {
            GameObject imageObject = CreateRectObject(name, parent, position, size);
            Image image = imageObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        /// <summary>Stretches a rect to fill its parent.</summary>
        public static void Stretch(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        public static Image CreatePanel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            return CreatePlate(parent, name, position, size, PlateStyle.Panel, UITheme.Panel);
        }

        /// <summary>A surface for one item inside a panel.</summary>
        public static Image CreateCard(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            return CreatePlate(parent, name, position, size, PlateStyle.Card, color);
        }

        /// <summary>The edge of a panel without its surface, to frame what lies under it.</summary>
        public static void CreateFrame(Transform parent, string name, Vector2 position, Vector2 size)
        {
            CreatePlate(parent, name, position, size, PlateStyle.Frame, Color.white);
        }

        private static PlateImage CreatePlate(Transform parent, string name, Vector2 position, Vector2 size,
            PlateStyle style, Color color)
        {
            PlateImage plate = CreateRectObject(name, parent, position, size).AddComponent<PlateImage>();
            plate.Style = style;
            plate.color = color;
            plate.raycastTarget = false;
            return plate;
        }

        public static GameObject CreateRectObject(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);

            RectTransform rectTransform = child.GetComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = position;
            rectTransform.sizeDelta = size;
            return child;
        }

        /// <summary>
        /// The screens are drawn by an overlay canvas, which needs no camera, but the Game view
        /// shows "No cameras rendering" without one. This camera only clears to the background.
        /// </summary>
        private static void EnsureCamera()
        {
            if (Object.FindFirstObjectByType<Camera>() != null)
            {
                return;
            }

            var cameraObject = new GameObject("UICamera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = UITheme.Background;
            camera.cullingMask = 0;
            camera.orthographic = true;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            // A finger always moves a little during a tap. Unity's 10 pixels are about 0.5 mm on a phone, so
            // many taps on the map and in lists would count as drags; allow about 1.5 mm instead.
            EventSystem events = eventSystem.GetComponent<EventSystem>();
            events.pixelDragThreshold = Mathf.Max(events.pixelDragThreshold, Mathf.RoundToInt(Screen.dpi * 0.06f));
            Object.DontDestroyOnLoad(eventSystem);
        }
    }
}
