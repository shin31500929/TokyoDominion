using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Military;

namespace TokyoDominion.Events
{
    /// <summary>
    /// Answers events for the other factions: the option that looks best among those they can pay for without
    /// touching their reserve, with some whim so that they do not all answer alike.
    /// </summary>
    internal sealed class ChoiceEventAI
    {
        private readonly MilitarySystem military;
        private readonly ChoiceEventSystem events;

        public ChoiceEventAI(MilitarySystem military, ChoiceEventSystem events)
        {
            this.military = military;
            this.events = events;
        }

        public EventOption Choose(string factionId, ChoiceEventDefinition definition, Random random)
        {
            float spendable = military.GetTreasury(factionId) -
                              military.GetUpkeep(factionId) * MilitaryBalance.AiReserveMonths;
            EventOption best = null;
            float bestScore = float.MinValue;
            foreach (EventOption option in definition.Options)
            {
                float cost = events.GetCost(factionId, option);
                if (cost > 0.0f && cost > spendable)
                {
                    continue;
                }

                float score = Score(option) + (float)random.NextDouble() * ChoiceEventBalance.AiWhim;
                if (score > bestScore)
                {
                    best = option;
                    bestScore = score;
                }
            }

            // Every event has an option without a price, so there is always one left.
            return best;
        }

        /// <summary>What an option is worth on average, in points of a rating.</summary>
        private static float Score(EventOption option)
        {
            return Score(option.Effects) + option.Chance * Score(option.SuccessEffects) +
                   (1.0f - option.Chance) * Score(option.FailureEffects);
        }

        private static float Score(IReadOnlyList<EventEffect> effects)
        {
            float score = 0.0f;
            foreach (EventEffect effect in effects)
            {
                score += effect.Amount * GetWeight(effect);
            }

            return score;
        }

        private static float GetWeight(EventEffect effect)
        {
            switch (effect.Kind)
            {
                case EventEffectKind.Money: return ChoiceEventBalance.AiMoneyWeight;
                case EventEffectKind.Troops: return ChoiceEventBalance.AiTroopWeight;
                case EventEffectKind.Population: return ChoiceEventBalance.AiPopulationWeight;
                case EventEffectKind.Trust: return ChoiceEventBalance.AiTrustWeight;
                case EventEffectKind.NonAggression: return ChoiceEventBalance.AiPactWeight;
                default: return effect.Stat == PolicyStat.Military ? ChoiceEventBalance.AiTrainingWeight : 1.0f;
            }
        }
    }
}
