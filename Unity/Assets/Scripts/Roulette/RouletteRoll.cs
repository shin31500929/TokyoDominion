using System;

namespace TokyoDominion.Roulette
{
    /// <summary>
    /// One spin of an action roulette. The ball lands on <see cref="Position"/> (0-1) and the action
    /// succeeds when that lies within the winning share. Some actions still achieve a part of it beyond that
    /// share (小成功), up to <see cref="FailureStart"/>. The wheel on screen shows the real draw.
    /// </summary>
    public readonly struct RouletteRoll
    {
        internal RouletteRoll(float chance, float failureStart, float position)
        {
            Chance = chance;
            FailureStart = failureStart;
            Position = position;
        }

        public float Chance { get; }
        public float Position { get; }
        public bool Success => Position < Chance;

        /// <summary>Where the failing share begins. The same as <see cref="Chance"/> without a 小成功.</summary>
        public float FailureStart { get; }

        /// <summary>True for a 小成功: neither a success nor a failure.</summary>
        public bool IsPartial => !Success && Position < FailureStart;

        /// <summary>Success or failure.</summary>
        internal static RouletteRoll Spin(Random random, float chance)
        {
            return Spin(random, chance, chance);
        }

        /// <summary>Success, 小成功 or failure.</summary>
        internal static RouletteRoll SpinWithPartial(Random random, float chance)
        {
            return Spin(random, chance, 1.0f - RouletteBalance.FailureChance(chance));
        }

        private static RouletteRoll Spin(Random random, float chance, float failureStart)
        {
            // The cast can round a value just below 1 up to 1, which is off the wheel.
            return new RouletteRoll(chance, failureStart, Math.Min(0.99999f, (float)random.NextDouble()));
        }
    }
}
