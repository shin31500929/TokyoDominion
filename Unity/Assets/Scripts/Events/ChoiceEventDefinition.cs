using System;
using System.Collections.Generic;
using TokyoDominion.Economy;

namespace TokyoDominion.Events
{
    public enum EventEffectKind
    {
        /// <summary>Money, as a share of the annual budget of all the player's territories.</summary>
        Money,

        /// <summary>Points of one rating in every territory.</summary>
        Rating,

        /// <summary>
        /// Troops in every territory. A gain is a share of what the territory can keep, a loss a share of
        /// the troops that are there.
        /// </summary>
        Troops,

        /// <summary>Population of every territory, as a share.</summary>
        Population,

        /// <summary>信用, in points.</summary>
        Trust,

        /// <summary>A 不可侵条約 with the neighbour the event is about.</summary>
        NonAggression,
    }

    public readonly struct EventEffect
    {
        private EventEffect(EventEffectKind kind, float amount, PolicyStat stat = default)
        {
            Kind = kind;
            Amount = amount;
            Stat = stat;
        }

        public EventEffectKind Kind { get; }

        /// <summary>A share or points, depending on the kind. Negative for a cost or a loss.</summary>
        public float Amount { get; }

        /// <summary>Which rating changes. Only for <see cref="EventEffectKind.Rating"/>.</summary>
        public PolicyStat Stat { get; }

        internal static EventEffect Money(float budgetShare) => new EventEffect(EventEffectKind.Money, budgetShare);
        internal static EventEffect Rating(PolicyStat stat, float points) => new EventEffect(EventEffectKind.Rating, points, stat);
        internal static EventEffect Troops(float share) => new EventEffect(EventEffectKind.Troops, share);
        internal static EventEffect Population(float share) => new EventEffect(EventEffectKind.Population, share);
        internal static EventEffect Trust(float points) => new EventEffect(EventEffectKind.Trust, points);
        internal static EventEffect NonAggression() => new EventEffect(EventEffectKind.NonAggression, 1.0f);
    }

    /// <summary>One answer to an event: certain effects, and for some a gamble on top.</summary>
    public sealed class EventOption
    {
        internal EventOption(string label, string result, params EventEffect[] effects)
        {
            Label = label;
            Result = result;
            Effects = effects;
            SuccessEffects = Array.Empty<EventEffect>();
            FailureEffects = Array.Empty<EventEffect>();
        }

        public string Label { get; }

        /// <summary>What happened, told after the choice (after a success, when it is a gamble).</summary>
        public string Result { get; }

        /// <summary>What always happens, including the price.</summary>
        public IReadOnlyList<EventEffect> Effects { get; }

        /// <summary>True when the outcome is not certain.</summary>
        public bool IsGamble { get; private set; }

        /// <summary>Chance of success (0-1) of a gamble. Shown before the player chooses.</summary>
        public float Chance { get; private set; }
        public string FailureResult { get; private set; }
        public IReadOnlyList<EventEffect> SuccessEffects { get; private set; }
        public IReadOnlyList<EventEffect> FailureEffects { get; private set; }

        internal EventOption Gamble(float chance, EventEffect[] success, string failureResult, EventEffect[] failure)
        {
            IsGamble = true;
            Chance = chance;
            SuccessEffects = success;
            FailureResult = failureResult;
            FailureEffects = failure;
            return this;
        }
    }

    /// <summary>
    /// An event that asks the player to decide. "{place}" in its text is the territory where it happens and
    /// "{neighbor}" the other faction it is about.
    /// </summary>
    public sealed class ChoiceEventDefinition
    {
        internal ChoiceEventDefinition(string id, string title, string body, params EventOption[] options)
        {
            Id = id;
            Title = title;
            Body = body;
            Options = options;
        }

        public string Id { get; }
        public string Title { get; }
        public string Body { get; }
        public IReadOnlyList<EventOption> Options { get; }

        /// <summary>The months (1-12) in which it can happen. Null for the whole year.</summary>
        public IReadOnlyList<int> Months { get; private set; }

        /// <summary>The municipalities where it can happen. Null for anywhere.</summary>
        public IReadOnlyList<string> PlaceIds { get; private set; }

        /// <summary>The regions (see MunicipalityData) where it can happen. Null for anywhere.</summary>
        public IReadOnlyList<string> Regions { get; private set; }

        /// <summary>True when it needs a neighbouring faction that could sign a 不可侵条約.</summary>
        public bool NeedsNeighbor { get; private set; }

        /// <summary>Tied to a season, a place or a single region, so it is preferred while it is possible.</summary>
        public bool IsSpecial => Months != null || PlaceIds != null || (Regions != null && Regions.Count == 1);

        internal ChoiceEventDefinition In(params int[] months)
        {
            Months = months;
            return this;
        }

        internal ChoiceEventDefinition At(params string[] placeIds)
        {
            PlaceIds = placeIds;
            return this;
        }

        internal ChoiceEventDefinition Within(params string[] regions)
        {
            Regions = regions;
            return this;
        }

        internal ChoiceEventDefinition WithNeighbor()
        {
            NeedsNeighbor = true;
            return this;
        }
    }
}
