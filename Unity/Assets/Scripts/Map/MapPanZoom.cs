using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TokyoDominion.Map
{
    /// <summary>
    /// Pans and zooms a map content rect inside this viewport: drag to pan, pinch with two
    /// fingers or use the mouse wheel to zoom. Content stays within the viewport.
    /// </summary>
    public sealed class MapPanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private const float WheelZoomStep = 1.15f;
        private const float EdgeMargin = 40.0f;

        private RectTransform viewport;
        private RectTransform content;
        private Canvas rootCanvas;
        private bool isPinching;
        private float previousPinchDistance;
        private Vector2 previousPinchCenter;

        public float MinZoom { get; private set; } = 1.0f;
        public float MaxZoom { get; private set; } = 8.0f;
        public float Zoom { get; private set; } = 1.0f;
        public bool IsDragging { get; private set; }

        /// <summary>The point of the content, in content units, at the middle of the view.</summary>
        public Vector2 ViewCenter => content == null ? Vector2.zero : -content.anchoredPosition / Zoom;

        /// <summary>Raised with the new zoom whenever the zoom changes.</summary>
        public event Action<float> ZoomChanged;

        public void Initialize(RectTransform mapContent, float minZoom, float maxZoom)
        {
            viewport = (RectTransform)transform;
            content = mapContent;
            rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            MinZoom = Mathf.Max(0.01f, minZoom);
            MaxZoom = Mathf.Max(MinZoom, maxZoom);
            SetView(Vector2.zero, MinZoom);
        }

        /// <summary>Centres the view on a point in content units, at the given zoom.</summary>
        public void SetView(Vector2 contentPoint, float zoom)
        {
            if (content == null)
            {
                return;
            }

            ApplyZoom(zoom);
            content.anchoredPosition = -contentPoint * Zoom;
            ClampPosition();
        }

        public void ZoomAroundCenter(float factor)
        {
            if (viewport == null)
            {
                return;
            }

            ZoomAround(viewport.rect.center, factor);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            IsDragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (content == null || isPinching || Input.touchCount >= 2)
            {
                return;
            }

            content.anchoredPosition += eventData.delta / ScaleFactor;
            ClampPosition();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            IsDragging = false;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (viewport == null || Mathf.Approximately(eventData.scrollDelta.y, 0.0f))
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position,
                    EventCamera, out Vector2 localPoint))
            {
                ZoomAround(localPoint, Mathf.Pow(WheelZoomStep, Mathf.Sign(eventData.scrollDelta.y)));
            }
        }

        private void Update()
        {
            if (content == null || Input.touchCount < 2)
            {
                isPinching = false;
                return;
            }

            Touch first = Input.GetTouch(0);
            Touch second = Input.GetTouch(1);
            Vector2 center = (first.position + second.position) * 0.5f;
            float distance = Vector2.Distance(first.position, second.position);
            if (!isPinching)
            {
                // Only start a pinch when both fingers began on the map.
                if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, first.position, EventCamera) ||
                    !RectTransformUtility.RectangleContainsScreenPoint(viewport, second.position, EventCamera))
                {
                    return;
                }

                isPinching = true;
                previousPinchDistance = distance;
                previousPinchCenter = center;
                return;
            }

            if (previousPinchDistance > 1.0f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, center, EventCamera,
                    out Vector2 localCenter))
            {
                content.anchoredPosition += (center - previousPinchCenter) / ScaleFactor;
                ZoomAround(localCenter, distance / previousPinchDistance);
            }

            previousPinchDistance = distance;
            previousPinchCenter = center;
        }

        private float ScaleFactor => rootCanvas == null ? 1.0f : Mathf.Max(0.0001f, rootCanvas.scaleFactor);

        private Camera EventCamera =>
            rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;

        private void ZoomAround(Vector2 viewportPoint, float factor)
        {
            if (content == null)
            {
                return;
            }

            // The viewport point keeps showing the same part of the map while zooming.
            Vector2 pivotPoint = viewportPoint - viewport.rect.center;
            Vector2 contentPoint = (pivotPoint - content.anchoredPosition) / Zoom;
            ApplyZoom(Zoom * factor);
            content.anchoredPosition = pivotPoint - contentPoint * Zoom;
            ClampPosition();
        }

        private void ApplyZoom(float zoom)
        {
            float clamped = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            bool changed = !Mathf.Approximately(clamped, Zoom);
            Zoom = clamped;
            content.localScale = new Vector3(Zoom, Zoom, 1.0f);
            if (changed)
            {
                ZoomChanged?.Invoke(Zoom);
            }
        }

        private void ClampPosition()
        {
            Vector2 scaledSize = content.rect.size * Zoom;
            Vector2 viewportSize = viewport.rect.size;
            float rangeX = Mathf.Max(0.0f, (scaledSize.x - viewportSize.x) * 0.5f + EdgeMargin);
            float rangeY = Mathf.Max(0.0f, (scaledSize.y - viewportSize.y) * 0.5f + EdgeMargin);
            Vector2 position = content.anchoredPosition;
            content.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -rangeX, rangeX),
                Mathf.Clamp(position.y, -rangeY, rangeY));
        }
    }
}
