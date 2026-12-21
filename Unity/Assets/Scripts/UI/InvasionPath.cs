using UnityEngine;

namespace TokyoDominion.UI
{
    /// <summary>The curved way troops take from one municipality to another, on screen.</summary>
    internal readonly struct InvasionPath
    {
        /// <summary>How far the curve bends to the side, as a share of its length.</summary>
        private const float Bend = 0.16f;

        private readonly Vector2 start;
        private readonly Vector2 middle;
        private readonly Vector2 end;

        public InvasionPath(Vector2 start, Vector2 end)
        {
            this.start = start;
            this.end = end;
            Vector2 way = end - start;
            Length = Mathf.Max(1.0f, way.magnitude);
            // Always bend upwards, like a throw.
            var side = new Vector2(-way.y, way.x);
            middle = (start + end) * 0.5f + side * (way.x >= 0.0f ? Bend : -Bend) * 2.0f;
        }

        public float Length { get; }
        public Vector2 End => end;

        /// <summary>The point at a share (0-1) of the way.</summary>
        public Vector2 GetPoint(float share)
        {
            float left = 1.0f - share;
            return start * (left * left) + middle * (2.0f * left * share) + end * (share * share);
        }

        public Vector2 GetDirection(float share)
        {
            Vector2 direction = (middle - start) * (1.0f - share) + (end - middle) * share;
            return direction.sqrMagnitude < 0.0001f ? Vector2.right : direction.normalized;
        }
    }
}
