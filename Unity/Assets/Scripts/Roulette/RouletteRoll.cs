using System;

namespace TokyoDominion.Roulette
{
    /// <summary>
    /// One spin of an action roulette. The ball lands on <see cref="Position"/> (0-1) and the action
    /// succeeds fully when that lies within the winning share, so the wheel on screen shows the real draw.
    /// </summary>
    public readonly struct RouletteRoll
    {
        internal RouletteRoll(float chance, float position)
        {
            Chance = chance;
            Position = position;
        }

        public float Chance { get; }
        public float Position { get; }
        public bool Success => Position < Chance;

        internal static RouletteRoll Spin(Random random, float chance)
        {
            // The cast can round a value just below 1 up to 1, which is off the wheel.
            return new RouletteRoll(chance, Math.Min(0.99999f, (float)random.NextDouble()));
        }
    }
}
