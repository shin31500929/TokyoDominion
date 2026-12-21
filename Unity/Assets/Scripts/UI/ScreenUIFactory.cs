using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    internal static class ScreenUIFactory
    {
        private static readonly Color BackgroundColor = new Color(0.055f, 0.075f, 0.12f);
        public static readonly Color PanelColor = new Color(0.09f, 0.13f, 0.20f);
        public static readonly Color AccentColor = new Color(0.20f, 0.68f, 0.78f);
        public static readonly Color MutedButtonColor = new Color(0.16f, 0.24f, 0.34f);
        public static readonly Color HighlightColor = new Color(0.93f, 0.62f, 0.20f);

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

        public static Canvas CreateCanvas(string name)
        {
            var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            // Expand keeps the whole 1920x1080 layout on screen at any aspect ratio
            // (wider screens get side margins, narrower ones get top and bottom margins).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Image background = canvasObject.AddComponent<Image>();
            background.color = BackgroundColor;
            background.raycastTarget = false;
            EnsureEventSystem();
            EnsureCamera();
            return canvas;
        }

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
            return text;
        }

        public static Button CreateButton(Transform parent, string label, Vector2 position,
            Vector2 size, UnityEngine.Events.UnityAction onClick, int fontSize = 30)
        {
            GameObject buttonObject = CreateRectObject(label + "Button", parent, position, size);
            Image image = buttonObject.AddComponent<Image>();
            image.color = AccentColor;

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            Text text = CreateText(buttonObject.transform, label + "Label", label, Vector2.zero,
                size, fontSize, TextAnchor.MiddleCenter, true);
            text.raycastTarget = false;
            return button;
        }

        public static void SetButtonState(Button button, bool highlighted, bool muted = false)
        {
            if (button == null || !(button.targetGraphic is Image image))
            {
                return;
            }

            image.color = highlighted ? HighlightColor : (muted ? MutedButtonColor : AccentColor);
        }

        public static RectTransform CreateScrollGrid(Transform parent, string name, Vector2 position,
            Vector2 size, Vector2 cellSize, Vector2 spacing, int columns)
        {
            GameObject scrollObject = CreateRectObject(name, parent, position, size);
            Image scrollBackground = scrollObject.AddComponent<Image>();
            scrollBackground.color = PanelColor;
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
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter fitter = contentObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport;
            scrollRect.content = content;
            return content;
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
            GameObject panelObject = CreateRectObject(name, parent, position, size);
            Image image = panelObject.AddComponent<Image>();
            image.color = PanelColor;
            image.raycastTarget = false;
            return image;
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
            camera.backgroundColor = BackgroundColor;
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
            Object.DontDestroyOnLoad(eventSystem);
        }
    }
}
