using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;

namespace TokyoDominion.Military
{
    /// <summary>
    /// The price of a large empire: every territory costs some of its troops each turn (統治コスト), and
    /// an empire that is left with few troops by a defeat or by unpaid soldiers falls apart (帝国崩壊).
    /// </summary>
    public sealed partial class MilitarySystem
    {
        /// <summary>Troops the faction will lose to the cost of governing when this turn ends.</summary>
        public int GetGoverningLosses(string factionId)
        {
            float rate = GetGoverningRate(factionId);
            int total = 0;
            foreach (MunicipalityState territory in GetTerritories(factionId))
            {
                total += GoverningLosses(territory, rate);
            }

            return total;
        }

        private float GetGoverningRate(string factionId)
        {
            return MilitaryBalance.GoverningCost(CountTerritories(factionId)) *
                   (1.0f - GetAbility(factionId, LocalAbilityKind.GoverningCost));
        }

        private static int GoverningLosses(MunicipalityState territory, float rate)
        {
            return (int)Math.Round(territory.Troops * rate);
        }

        /// <summary>Takes the cost of governing from every faction. Returns the player's losses.</summary>
        private int PayGoverningCosts()
        {
            int playerLosses = 0;
            foreach (Faction faction in factions)
            {
                if (!faction.IsAlive)
                {
                    continue;
                }

                float rate = GetGoverningRate(faction.Id);
                foreach (MunicipalityState territory in GetTerritories(faction.Id))
                {
                    int losses = GoverningLosses(territory, rate);
                    territory.Troops -= losses;
                    playerLosses += faction.IsPlayer ? losses : 0;
                }
            }

            return playerLosses;
        }

        /// <summary>
        /// Brings back troops of the factions whose local ability does so, up to what each territory can keep.
        /// Returns how many the player got.
        /// </summary>
        private int RecoverTroops()
        {
            int playerGain = 0;
            foreach (Faction faction in factions)
            {
                float rate = GetAbility(faction.Id, LocalAbilityKind.Recovery);
                if (rate <= 0.0f)
                {
                    continue;
                }

                foreach (MunicipalityState territory in GetTerritories(faction.Id))
                {
                    int room = Math.Max(0, MilitaryBalance.TroopCap(territory) - territory.Troops);
                    int gain = Math.Min(room, (int)Math.Round(territory.Troops * rate));
                    territory.Troops += gain;
                    playerGain += faction.IsPlayer ? gain : 0;
                }
            }

            return playerGain;
        }

        /// <summary>
        /// Lets an empire with too few troops to hold its land fall apart: every territory but its home breaks away,
        /// and the home starts again with new troops. Null when the faction holds together.
        /// </summary>
        private CollapseResult CollapseIfTooWeak(Faction faction)
        {
            List<MunicipalityState> territories = GetTerritories(faction.Id);
            int cap = 0;
            foreach (MunicipalityState territory in territories)
            {
                cap += MilitaryBalance.TroopCap(territory);
            }

            if (!faction.IsAlive || territories.Count < 2 ||
                GetTotalTroops(faction.Id) >= cap * MilitaryBalance.CollapseTroopShare)
            {
                return null;
            }

            // The founding municipality, unless it was lost on the way.
            MunicipalityState capital = GetCapital(faction.Id);
            MunicipalityState home = territories.Find(territory => territory.Id == faction.Id) ?? capital;
            if (home != capital)
            {
                home.Treasury = capital.Treasury;
                capital.Treasury = 0.0f;
                MoveCapital(faction, home);
            }

            int truceUntil = Diplomacy.CurrentTurn + MilitaryBalance.CollapseTruceTurns;
            home.Troops = Math.Max(home.Troops, TroopShare(home, MilitaryBalance.CollapseHomeTroopShare));
            faction.TruceUntilTurn = Math.Max(faction.TruceUntilTurn, truceUntil);

            var freed = new List<string>();
            foreach (MunicipalityState territory in territories)
            {
                if (territory != home)
                {
                    BreakAway(territory, truceUntil);
                    freed.Add(territory.Id);
                }
            }

            return new CollapseResult(faction.Id, home.Id, freed);
        }

        /// <summary>The territory goes back to the faction it founded, which returns if it had been destroyed.</summary>
        private void BreakAway(MunicipalityState territory, int truceUntil)
        {
            Faction founder = factionsById[territory.Id];
            territory.OwnerId = founder.Id;
            territory.Troops = Math.Max(territory.Troops, TroopShare(territory, MilitaryBalance.FreedTroopShare));
            if (founder.IsAlive)
            {
                return;
            }

            territory.Treasury = (float)Math.Round(territory.Revenue * MilitaryBalance.FreedTreasuryRate, 1);
            founder.Trust = DiplomacyBalance.MaxTrust;
            founder.TruceUntilTurn = truceUntil;
            founder.GuardUntilTurn = 0;
            founder.DisruptedUntilTurn = 0;
            founder.WaryUntilTurn = 0;
            MoveCapital(founder, territory);
        }

        private void MoveCapital(Faction faction, MunicipalityState capital)
        {
            faction.CapitalId = capital.Id;
            if (faction.IsPlayer)
            {
                economy.Player = capital;
                economy.ResetDeltaBase();
            }
        }

        private static int TroopShare(MunicipalityState territory, float share)
        {
            return (int)Math.Round(MilitaryBalance.TroopCap(territory) * share);
        }

        private string DescribeCollapse(CollapseResult collapse)
        {
            return $"{factionsById[collapse.FactionId].DisplayName}が崩壊し、{collapse.FreedIds.Count}自治体が独立";
        }
    }
}
