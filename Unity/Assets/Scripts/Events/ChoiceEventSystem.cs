using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Military;

namespace TokyoDominion.Events
{
    /// <summary>An event that has come up for a faction and waits for its answer.</summary>
    public sealed class PendingChoiceEvent
    {
        internal PendingChoiceEvent(ChoiceEventDefinition definition, string placeId, string neighborId)
        {
            Definition = definition;
            PlaceId = placeId;
            NeighborId = neighborId;
        }

        public ChoiceEventDefinition Definition { get; }

        /// <summary>The territory where it happens.</summary>
        public string PlaceId { get; }

        /// <summary>The faction it is about, or null.</summary>
        public string NeighborId { get; }
    }

    /// <summary>One change that a choice makes, in the units shown to the player.</summary>
    public readonly struct EventChange
    {
        internal EventChange(EventEffect effect, float value)
        {
            Effect = effect;
            Value = value;
        }

        public EventEffect Effect { get; }

        /// <summary>億円, people, or points, depending on the effect. For a rating, the average of the territories.</summary>
        public float Value { get; }
    }

    public sealed class ChoiceEventResult
    {
        internal ChoiceEventResult(EventOption option, bool success, List<EventChange> changes)
        {
            Option = option;
            Success = success;
            Changes = changes;
        }

        public EventOption Option { get; }

        /// <summary>False only when a gamble failed.</summary>
        public bool Success { get; }
        public string Text => Success ? Option.Result : Option.FailureResult;
        public IReadOnlyList<EventChange> Changes { get; }
    }

    /// <summary>
    /// Events that ask the player to decide (選択イベント). Every few turns one comes up at the start of the
    /// turn. Its effects reach all the faction's territories and its prices follow their budget, so that it
    /// matters as much to an empire as to a village. The other factions get events by the same rules, and
    /// <see cref="ChoiceEventAI"/> answers for them at once.
    /// </summary>
    public sealed class ChoiceEventSystem
    {
        private readonly MilitarySystem military;
        private readonly EconomySystem economy;
        private readonly ChoiceEventAI ai;
        private readonly Dictionary<string, Dictionary<string, int>> lastTurns =
            new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        private Random random;

        internal ChoiceEventSystem(MilitarySystem military, EconomySystem economy)
        {
            this.military = military;
            this.economy = economy;
            ai = new ChoiceEventAI(military, this);
        }

        /// <summary>The event the player has to answer, or null.</summary>
        public PendingChoiceEvent Pending { get; private set; }

        /// <summary>The turn on which each event last came up, by faction and then by event.</summary>
        internal IReadOnlyDictionary<string, Dictionary<string, int>> LastTurns => lastTurns;

        private string PlayerId => military.PlayerFaction.Id;

        /// <summary>What an effect would change for the player now, before limits such as a rating's maximum.</summary>
        public EventChange Preview(EventEffect effect)
        {
            return Preview(PlayerId, effect);
        }

        private EventChange Preview(string factionId, EventEffect effect)
        {
            List<MunicipalityState> territories = military.GetTerritories(factionId);
            float value = effect.Amount;
            switch (effect.Kind)
            {
                case EventEffectKind.Money:
                    float budget = 0.0f;
                    foreach (MunicipalityState territory in territories)
                    {
                        budget += territory.Revenue;
                    }

                    // At least 0.1 億円, like every other price.
                    value = Math.Sign(effect.Amount) *
                            Math.Max(0.1f, (float)Math.Round(budget * Math.Abs(effect.Amount), 1));
                    break;

                case EventEffectKind.Troops:
                    value = 0.0f;
                    foreach (MunicipalityState territory in territories)
                    {
                        value += TroopChange(territory, effect.Amount);
                    }

                    break;

                case EventEffectKind.Population:
                    double people = 0.0;
                    foreach (MunicipalityState territory in territories)
                    {
                        people += territory.ExactPopulation * effect.Amount;
                    }

                    value = (float)Math.Round(people);
                    break;
            }

            return new EventChange(effect, value);
        }

        /// <summary>Why the player cannot pick an option, or null when they can.</summary>
        public string GetBlocker(EventOption option)
        {
            float cost = GetCost(PlayerId, option);
            return cost > 0.0f && military.GetTreasury(PlayerId) + 0.0001f < cost ? "資金が足りません" : null;
        }

        /// <summary>The price (億円) of an option for a faction, or 0.</summary>
        internal float GetCost(string factionId, EventOption option)
        {
            float cost = 0.0f;
            foreach (EventEffect effect in option.Effects)
            {
                if (effect.Kind == EventEffectKind.Money && effect.Amount < 0.0f)
                {
                    cost -= Preview(factionId, effect).Value;
                }
            }

            return cost;
        }

        /// <summary>Answers the waiting event. False when there is none or the option cannot be paid for.</summary>
        public bool TryChoose(EventOption option, out ChoiceEventResult result, out string error)
        {
            result = null;
            if (Pending == null || !military.PlayerFaction.IsAlive)
            {
                error = "イベントが起きていません";
                return false;
            }

            bool known = false;
            foreach (EventOption candidate in Pending.Definition.Options)
            {
                known |= candidate == option;
            }

            error = known ? GetBlocker(option) : "このイベントの選択肢ではありません";
            if (error != null)
            {
                return false;
            }

            result = Resolve(military.PlayerFaction, Pending, option);
            Pending = null;
            return true;
        }

        /// <summary>
        /// The other factions' events, before they act. Returns what happened next to the player, in words.
        /// </summary>
        internal List<string> ResolveForOthers(int turn)
        {
            var nearby = new List<string>();
            List<Faction> bordering = military.Diplomacy.GetBorderingFactions(PlayerId);
            foreach (Faction faction in military.Factions)
            {
                if (faction.IsPlayer || !faction.IsAlive || military.Assist.HasSpunThisTurn(faction.Id))
                {
                    continue;
                }

                PendingChoiceEvent drawn = TryDraw(faction.Id, turn);
                if (drawn == null)
                {
                    continue;
                }

                ChoiceEventResult result = Resolve(faction, drawn, ai.Choose(faction.Id, drawn.Definition, random));
                if (bordering.Contains(faction))
                {
                    string outcome = !result.Option.IsGamble ? string.Empty : result.Success ? "（成功）" : "（失敗）";
                    nearby.Add($"{faction.DisplayName}: {drawn.Definition.Title} → {result.Option.Label}{outcome}");
                }
            }

            return nearby;
        }

        private ChoiceEventResult Resolve(Faction faction, PendingChoiceEvent choiceEvent, EventOption option)
        {
            bool success = !option.IsGamble || random.NextDouble() < option.Chance;
            var changes = new List<EventChange>();
            Apply(faction, choiceEvent, option.Effects, changes);
            if (option.IsGamble)
            {
                Apply(faction, choiceEvent, success ? option.SuccessEffects : option.FailureEffects, changes);
            }

            return new ChoiceEventResult(option, success, changes);
        }

        /// <summary>
        /// Decides whether the turn that begins brings an event. It never comes together with the special
        /// assist, so that at most one of them interrupts the player.
        /// </summary>
        internal void OfferToPlayer(int turn)
        {
            // An event that was not answered passes.
            Pending = null;
            if (!military.IsPlayerDefeated && !military.HasPlayerWon && !military.Assist.IsPlayerSpinPending)
            {
                Pending = TryDraw(PlayerId, turn);
            }
        }

        /// <summary>Decides whether a faction has an event this turn, and which. Null for none.</summary>
        private PendingChoiceEvent TryDraw(string factionId, int turn)
        {
            if (turn < ChoiceEventBalance.FirstTurn)
            {
                return null;
            }

            Dictionary<string, int> history = GetHistory(factionId);
            int lastTurn = 0;
            foreach (int past in history.Values)
            {
                lastTurn = Math.Max(lastTurn, past);
            }

            int gap = turn - lastTurn;
            if (gap < ChoiceEventBalance.MinGapTurns ||
                (gap < ChoiceEventBalance.MaxGapTurns && random.NextDouble() >= ChoiceEventBalance.Chance))
            {
                return null;
            }

            PendingChoiceEvent drawn = Draw(factionId, history, turn);
            if (drawn != null)
            {
                history[drawn.Definition.Id] = turn;
            }

            return drawn;
        }

        private Dictionary<string, int> GetHistory(string factionId)
        {
            if (!lastTurns.TryGetValue(factionId, out Dictionary<string, int> history))
            {
                history = new Dictionary<string, int>(StringComparer.Ordinal);
                lastTurns[factionId] = history;
            }

            return history;
        }

        internal void Reseed(Random newRandom)
        {
            random = newRandom;
        }

        /// <summary>Puts back when an event last came up, from a saved game.</summary>
        internal void RestoreLastTurn(string factionId, string eventId, int turn)
        {
            if (ChoiceEventCatalog.Find(eventId) != null && military.TryGetFaction(factionId, out _))
            {
                GetHistory(factionId)[eventId] = Math.Max(0, turn);
            }
        }

        /// <summary>Puts back the waiting event of a saved game. One that no longer fits is dropped.</summary>
        internal void RestorePending(string eventId, string placeId, string neighborId)
        {
            ChoiceEventDefinition definition = ChoiceEventCatalog.Find(eventId);
            if (definition == null || !military.IsPlayerTerritory(placeId) ||
                (definition.NeedsNeighbor && !military.TryGetFaction(neighborId, out _)))
            {
                return;
            }

            Pending = new PendingChoiceEvent(definition, placeId, definition.NeedsNeighbor ? neighborId : null);
        }

        private PendingChoiceEvent Draw(string factionId, Dictionary<string, int> history, int turn)
        {
            List<Faction> neighbors = FindNeighbors(factionId);
            var candidates = new List<ChoiceEventDefinition>();
            foreach (ChoiceEventDefinition definition in ChoiceEventCatalog.All)
            {
                if ((history.TryGetValue(definition.Id, out int last) &&
                     turn - last < ChoiceEventBalance.RepeatTurns) ||
                    (definition.Months != null && !Contains(definition.Months, EconomyBalance.GetMonth(turn))) ||
                    (definition.NeedsNeighbor && neighbors.Count == 0) || FindPlaces(factionId, definition).Count == 0)
                {
                    continue;
                }

                int weight = definition.IsSpecial ? ChoiceEventBalance.SpecialWeight : 1;
                for (int index = 0; index < weight; index++)
                {
                    candidates.Add(definition);
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            ChoiceEventDefinition drawn = candidates[random.Next(candidates.Count)];
            List<MunicipalityState> places = FindPlaces(factionId, drawn);
            return new PendingChoiceEvent(drawn, places[random.Next(places.Count)].Id,
                drawn.NeedsNeighbor ? neighbors[random.Next(neighbors.Count)].Id : null);
        }

        /// <summary>The faction's territories where the event can happen.</summary>
        private List<MunicipalityState> FindPlaces(string factionId, ChoiceEventDefinition definition)
        {
            List<MunicipalityState> places = military.GetTerritories(factionId);
            places.RemoveAll(place =>
                (definition.PlaceIds != null && !Contains(definition.PlaceIds, place.Id)) ||
                (definition.Regions != null && !Contains(definition.Regions, place.Data.Region)));
            return places;
        }

        /// <summary>
        /// Neighbouring factions that could sign a 不可侵条約 with the faction now. Never the player, who
        /// must not be bound by a pact that others decide on.
        /// </summary>
        private List<Faction> FindNeighbors(string factionId)
        {
            List<Faction> neighbors = military.Diplomacy.GetBorderingFactions(factionId);
            neighbors.RemoveAll(faction => faction.IsPlayer ||
                                           military.Diplomacy.HasPact(factionId, faction.Id) ||
                                           military.Diplomacy.GetPactBlocker(factionId, faction.Id,
                                               PactKind.NonAggression) != null);
            return neighbors;
        }

        private void Apply(Faction faction, PendingChoiceEvent choiceEvent, IReadOnlyList<EventEffect> effects,
            List<EventChange> changes)
        {
            foreach (EventEffect effect in effects)
            {
                changes.Add(new EventChange(effect, Apply(faction, choiceEvent, effect)));
            }
        }

        /// <summary>Applies one effect and returns what really changed.</summary>
        private float Apply(Faction faction, PendingChoiceEvent choiceEvent, EventEffect effect)
        {
            List<MunicipalityState> territories = military.GetTerritories(faction.Id);
            float value = Preview(faction.Id, effect).Value;
            switch (effect.Kind)
            {
                case EventEffectKind.Money:
                    MunicipalityState capital = military.GetCapital(faction.Id);
                    capital.Treasury = Math.Max(0.0f, (float)Math.Round(capital.Treasury + value, 1));
                    return value;

                case EventEffectKind.Rating:
                    float total = 0.0f;
                    foreach (MunicipalityState territory in territories)
                    {
                        float before = territory.GetRating(effect.Stat);
                        territory.SetRating(effect.Stat, before + effect.Amount);
                        total += territory.GetRating(effect.Stat) - before;
                        territory.Revenue = EconomyBalance.Revenue(territory);
                    }

                    return total / Math.Max(1, territories.Count);

                case EventEffectKind.Troops:
                    foreach (MunicipalityState territory in territories)
                    {
                        territory.Troops += TroopChange(territory, effect.Amount);
                    }

                    return value;

                case EventEffectKind.Population:
                    foreach (MunicipalityState territory in territories)
                    {
                        territory.ExactPopulation *= 1.0 + effect.Amount;
                        territory.Revenue = EconomyBalance.Revenue(territory);
                    }

                    return value;

                case EventEffectKind.Trust:
                    float trust = faction.Trust;
                    faction.Trust = Math.Max(0.0f, Math.Min(DiplomacyBalance.MaxTrust, trust + effect.Amount));
                    return faction.Trust - trust;

                case EventEffectKind.NonAggression:
                    military.Diplomacy.MakePact(faction.Id, choiceEvent.NeighborId, PactKind.NonAggression);
                    return value;

                default:
                    throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, null);
            }
        }

        private static int TroopChange(MunicipalityState territory, float share)
        {
            return share >= 0.0f
                ? (int)Math.Round(MilitaryBalance.TroopCap(territory) * share)
                : -(int)Math.Round(territory.Troops * -share);
        }

        private static bool Contains<T>(IReadOnlyList<T> list, T item)
        {
            foreach (T candidate in list)
            {
                if (EqualityComparer<T>.Default.Equals(candidate, item))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
