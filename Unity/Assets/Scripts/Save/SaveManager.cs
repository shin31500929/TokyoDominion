using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Events;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;

namespace TokyoDominion.Save
{
    /// <summary>The two places a game is kept: the player's own save and the one made every turn.</summary>
    public enum SaveSlot
    {
        Manual,
        Auto,
    }

    /// <summary>Everything needed to carry on a game, written as JSON with <see cref="JsonUtility"/>.</summary>
    [Serializable]
    public sealed class SaveGameData
    {
        public const int CurrentVersion = 7;

        /// <summary>
        /// The oldest version that still loads. Version 2 had no diplomacy, version 3 no assists,
        /// version 4 no invasions waiting between the event and the battle, version 5 no local policies,
        /// version 6 no intrigues and no choice events.
        /// </summary>
        public const int OldestVersion = 2;

        public int version = CurrentVersion;

        /// <summary>When the game was saved, UTC, ISO 8601.</summary>
        public string savedAtUtc;
        public int currentTurn;

        /// <summary>The municipality the player chose at the start; also the player's faction id.</summary>
        public string playerMunicipalityId;

        /// <summary>The player's current capital, which holds the money and carries out policies.</summary>
        public string playerCapitalId;
        public int randomSeed;
        public int playerTroopsAtTurnStart;

        public List<MunicipalitySaveData> municipalities = new List<MunicipalitySaveData>();
        public List<FactionSaveData> factions = new List<FactionSaveData>();
        public List<PolicyUseSaveData> policiesUsedThisTurn = new List<PolicyUseSaveData>();
        public List<string> recruitedThisTurn = new List<string>();
        public List<string> trainedThisTurn = new List<string>();
        public List<string> movedThisTurn = new List<string>();
        public List<string> news = new List<string>();
        public List<RelationSaveData> relations = new List<RelationSaveData>();

        /// <summary>Proposals from other factions that the player has not answered yet.</summary>
        public List<PactOfferSaveData> pactOffers = new List<PactOfferSaveData>();
        public int proposalsUsedThisTurn;

        /// <summary>Zero in saves from before version 7.</summary>
        public int intriguesUsedThisTurn;

        /// <summary>True while the player has a special assist roulette to spin.</summary>
        public bool assistSpinPending;

        /// <summary>The player's invasion that has set out but not been fought. Its ids are empty for none.</summary>
        public PendingInvasionSaveData pendingInvasion = new PendingInvasionSaveData();
        public SnapshotSaveData deltaBase = new SnapshotSaveData();

        /// <summary>The event that waits for the player's answer. Its id is empty for none.</summary>
        public ChoiceEventSaveData pendingEvent = new ChoiceEventSaveData();

        /// <summary>When each event last came up, so that they do not repeat too soon.</summary>
        public List<EventTurnSaveData> eventTurns = new List<EventTurnSaveData>();
    }

    [Serializable]
    public sealed class ChoiceEventSaveData
    {
        public string id;
        public string placeId;

        /// <summary>Empty when the event is not about another faction.</summary>
        public string neighborId;
    }

    [Serializable]
    public sealed class EventTurnSaveData
    {
        /// <summary>Empty in saves from when only the player had events; it is the player's then.</summary>
        public string factionId;
        public string id;
        public int turn;
    }

    [Serializable]
    public sealed class MunicipalitySaveData
    {
        public string id;
        public double population;
        public float revenue;
        public float treasury;
        public float economy;
        public float industry;
        public float infrastructure;
        public float security;
        public float military;
        public float diplomacy;
        public float stability;
        public string ownerId;
        public int troops;

        /// <summary>Months the local policy still works for. Zero in saves from before version 6.</summary>
        public int localPolicyTurnsLeft;
    }

    [Serializable]
    public sealed class FactionSaveData
    {
        public string id;

        /// <summary>Empty once the faction has been destroyed.</summary>
        public string capitalId;
        public float trust;
        public int truceUntilTurn;
        public int guardUntilTurn;
        public float guardFactor;

        /// <summary>Zero in saves from before version 7, which means no intrigue.</summary>
        public int disruptedUntilTurn;
    }

    /// <summary>A pact between two factions, or the memory of a refusal or a broken pact.</summary>
    [Serializable]
    public sealed class RelationSaveData
    {
        public string firstId;
        public string secondId;
        public string pact;
        public int expiresTurn;
        public int brokenTurn;
        public int talksResumeTurn;

        /// <summary>Both zero in saves from before version 7.</summary>
        public int firstWaryUntilTurn;
        public int secondWaryUntilTurn;
    }

    [Serializable]
    public sealed class PactOfferSaveData
    {
        public string fromId;
        public string pact;
    }

    [Serializable]
    public sealed class PendingInvasionSaveData
    {
        public string sourceId;
        public string targetId;
        public int eventSlot;

        /// <summary>Empty when no neighbour joined the defender.</summary>
        public string coalitionFactionId;
    }

    [Serializable]
    public sealed class PolicyUseSaveData
    {
        public string category;
        public int count;
    }

    /// <summary>The status-bar baseline, so the changes shown after loading match those before saving.</summary>
    [Serializable]
    public sealed class SnapshotSaveData
    {
        public string id;
        public int population;
        public float treasury;
        public float revenue;
        public float economy;
        public float industry;
        public float infrastructure;
        public float security;
        public float diplomacy;
        public float stability;
    }

    /// <summary>What the title screen shows about a save without loading it.</summary>
    public sealed class SaveSummary
    {
        public SaveSlot Slot { get; internal set; }
        public DateTime SavedAtLocal { get; internal set; }
        public int Turn { get; internal set; }
        public string PlayerMunicipalityId { get; internal set; }
    }

    /// <summary>
    /// Turns a running game into <see cref="SaveGameData"/> and back, and keeps it in files under
    /// <see cref="Application.persistentDataPath"/>, which is the app's own storage on iOS and Android.
    /// </summary>
    public static class SaveManager
    {
        private const string FolderName = "saves";

        public static string GetPath(SaveSlot slot)
        {
            string file = slot == SaveSlot.Auto ? "autosave.json" : "save1.json";
            return Path.Combine(Application.persistentDataPath, FolderName, file);
        }

        public static bool Exists(SaveSlot slot)
        {
            return File.Exists(GetPath(slot));
        }

        // ----- Snapshot -----

        /// <summary>
        /// Copies the game state. This also restarts the game's dice from a new stored seed, so
        /// playing on gives the same results as loading the save later.
        /// </summary>
        public static SaveGameData CreateSnapshot(int currentTurn, string playerMunicipalityId,
            EconomySystem economy, MilitarySystem military)
        {
            if (economy == null)
            {
                throw new ArgumentNullException(nameof(economy));
            }

            if (military == null)
            {
                throw new ArgumentNullException(nameof(military));
            }

            var data = new SaveGameData
            {
                savedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                currentTurn = currentTurn,
                playerMunicipalityId = playerMunicipalityId,
                playerCapitalId = economy.Player.Id,
                randomSeed = military.ReseedForSave(),
                playerTroopsAtTurnStart = military.PlayerTroopsAtTurnStart,
            };

            foreach (MunicipalityState state in economy.AllStates)
            {
                data.municipalities.Add(new MunicipalitySaveData
                {
                    id = state.Id,
                    population = state.ExactPopulation,
                    revenue = state.Revenue,
                    treasury = state.Treasury,
                    economy = state.Economy,
                    industry = state.Industry,
                    infrastructure = state.Infrastructure,
                    security = state.Security,
                    military = state.Military,
                    diplomacy = state.Diplomacy,
                    stability = state.Stability,
                    ownerId = state.OwnerId,
                    troops = state.Troops,
                    localPolicyTurnsLeft = state.LocalPolicyTurnsLeft,
                });
            }

            foreach (Faction faction in military.Factions)
            {
                data.factions.Add(new FactionSaveData
                {
                    id = faction.Id,
                    capitalId = faction.CapitalId ?? string.Empty,
                    trust = faction.Trust,
                    truceUntilTurn = faction.TruceUntilTurn,
                    guardUntilTurn = faction.GuardUntilTurn,
                    guardFactor = faction.GuardFactor,
                    disruptedUntilTurn = faction.DisruptedUntilTurn,
                });
            }

            DiplomacySystem diplomacy = military.Diplomacy;
            data.proposalsUsedThisTurn = diplomacy.ProposalsUsed;
            data.intriguesUsedThisTurn = military.Intrigue.Used;
            data.assistSpinPending = military.Assist.IsPlayerSpinPending;
            InvasionPlan plan = military.PendingInvasion;
            if (plan != null)
            {
                data.pendingInvasion = new PendingInvasionSaveData
                {
                    sourceId = plan.SourceId,
                    targetId = plan.TargetId,
                    eventSlot = plan.EventSlot,
                    coalitionFactionId = plan.CoalitionFactionId ?? string.Empty,
                };
            }

            PendingChoiceEvent pendingEvent = military.Events.Pending;
            if (pendingEvent != null)
            {
                data.pendingEvent = new ChoiceEventSaveData
                {
                    id = pendingEvent.Definition.Id,
                    placeId = pendingEvent.PlaceId,
                    neighborId = pendingEvent.NeighborId ?? string.Empty,
                };
            }

            foreach (KeyValuePair<string, Dictionary<string, int>> history in military.Events.LastTurns)
            {
                foreach (KeyValuePair<string, int> entry in history.Value)
                {
                    // Older ones no longer matter.
                    if (currentTurn - entry.Value < ChoiceEventBalance.RepeatTurns)
                    {
                        data.eventTurns.Add(new EventTurnSaveData
                        {
                            factionId = history.Key,
                            id = entry.Key,
                            turn = entry.Value,
                        });
                    }
                }
            }

            foreach (Relation relation in diplomacy.Relations)
            {
                data.relations.Add(new RelationSaveData
                {
                    firstId = relation.FirstId,
                    secondId = relation.SecondId,
                    pact = relation.Pact.ToString(),
                    expiresTurn = relation.ExpiresTurn,
                    brokenTurn = relation.BrokenTurn,
                    talksResumeTurn = relation.TalksResumeTurn,
                    firstWaryUntilTurn = relation.FirstWaryUntilTurn,
                    secondWaryUntilTurn = relation.SecondWaryUntilTurn,
                });
            }

            foreach (PactOffer offer in diplomacy.Offers)
            {
                data.pactOffers.Add(new PactOfferSaveData { fromId = offer.FromId, pact = offer.Pact.ToString() });
            }

            foreach (KeyValuePair<PolicyCategory, int> entry in economy.PoliciesUsedThisTurn)
            {
                data.policiesUsedThisTurn.Add(new PolicyUseSaveData { category = entry.Key.ToString(), count = entry.Value });
            }

            data.recruitedThisTurn.AddRange(military.RecruitedThisTurn);
            data.trainedThisTurn.AddRange(military.TrainedThisTurn);
            data.movedThisTurn.AddRange(military.MovedThisTurn);
            data.news.AddRange(military.NewsLog);

            MunicipalitySnapshot baseline = economy.DeltaBase;
            data.deltaBase = new SnapshotSaveData
            {
                id = baseline.Id,
                population = baseline.Population,
                treasury = baseline.Treasury,
                revenue = baseline.Revenue,
                economy = baseline.Economy,
                industry = baseline.Industry,
                infrastructure = baseline.Infrastructure,
                security = baseline.Security,
                diplomacy = baseline.Diplomacy,
                stability = baseline.Stability,
            };
            return data;
        }

        // ----- Restore -----

        /// <summary>
        /// Builds the economy and military of a saved game on top of the current municipality data.
        /// Municipalities missing from the save keep their starting values; unknown ones are skipped.
        /// </summary>
        public static bool TryRestore(SaveGameData data, IEnumerable<MunicipalityData> municipalities,
            MunicipalityAdjacency adjacency, out EconomySystem economy, out MilitarySystem military, out string error)
        {
            economy = null;
            military = null;
            if (data == null)
            {
                error = "セーブデータがありません";
                return false;
            }

            if (!IsSupported(data.version))
            {
                error = $"対応していないセーブデータです（バージョン {data.version}）";
                return false;
            }

            if (data.currentTurn < 1)
            {
                error = "セーブデータのターンが不正です";
                return false;
            }

            try
            {
                economy = new EconomySystem(municipalities, data.playerMunicipalityId);
            }
            catch (ArgumentException)
            {
                error = "セーブデータのプレイヤー自治体が見つかりません";
                return false;
            }

            military = new MilitarySystem(economy, adjacency, data.randomSeed);

            foreach (MunicipalitySaveData saved in data.municipalities ?? new List<MunicipalitySaveData>())
            {
                if (saved == null || !economy.TryGetState(saved.id, out MunicipalityState state))
                {
                    continue;
                }

                state.ExactPopulation = Finite(saved.population, state.ExactPopulation);
                state.Revenue = Finite(saved.revenue, state.Revenue);
                state.Treasury = Finite(saved.treasury, state.Treasury);
                state.Economy = MunicipalityState.Clamp(saved.economy);
                state.Industry = MunicipalityState.Clamp(saved.industry);
                state.Infrastructure = MunicipalityState.Clamp(saved.infrastructure);
                state.Security = MunicipalityState.Clamp(saved.security);
                state.Military = MunicipalityState.Clamp(saved.military);
                state.Diplomacy = MunicipalityState.Clamp(saved.diplomacy);
                state.Stability = MunicipalityState.Clamp(saved.stability);
                state.Troops = Math.Max(0, saved.troops);
                state.LocalPolicyTurnsLeft = state.Specialty == null
                    ? 0
                    : Math.Max(0, Math.Min(LocalBalance.PolicyTurns, saved.localPolicyTurnsLeft));
                if (military.TryGetFaction(saved.ownerId, out _))
                {
                    state.OwnerId = saved.ownerId;
                }
            }

            foreach (FactionSaveData saved in data.factions ?? new List<FactionSaveData>())
            {
                if (saved == null || !military.TryGetFaction(saved.id, out Faction faction))
                {
                    continue;
                }

                faction.CapitalId = string.IsNullOrEmpty(saved.capitalId) ? null : saved.capitalId;
                if (data.version >= 3)
                {
                    faction.Trust = Math.Max(0.0f, Math.Min(DiplomacyBalance.MaxTrust,
                        Finite(saved.trust, DiplomacyBalance.MaxTrust)));
                }

                // Zero in saves from before version 4, which means no truce and no guard.
                faction.TruceUntilTurn = Math.Max(0, saved.truceUntilTurn);
                faction.GuardUntilTurn = Math.Max(0, saved.guardUntilTurn);
                faction.GuardFactor = Math.Max(1.0f, Finite(saved.guardFactor, 1.0f));
                faction.DisruptedUntilTurn = Math.Max(0, saved.disruptedUntilTurn);
            }

            // A capital must be one of the faction's own territories; repair anything that is not.
            foreach (Faction faction in military.Factions)
            {
                if (faction.CapitalId != null && economy.TryGetState(faction.CapitalId, out MunicipalityState capital) &&
                    capital.OwnerId == faction.Id)
                {
                    continue;
                }

                MunicipalityState largest = null;
                foreach (MunicipalityState territory in military.GetTerritories(faction.Id))
                {
                    if (largest == null || territory.Population > largest.Population)
                    {
                        largest = territory;
                    }
                }

                faction.CapitalId = largest?.Id;
            }

            // Relations last, because destroyed factions have none.
            military.Diplomacy.BeginRestore(data.currentTurn, data.proposalsUsedThisTurn);
            military.Intrigue.Restore(data.intriguesUsedThisTurn);
            military.Assist.IsPlayerSpinPending = data.assistSpinPending;
            PendingInvasionSaveData pending = data.pendingInvasion;
            if (pending != null && !string.IsNullOrEmpty(pending.sourceId))
            {
                military.RestorePendingInvasion(pending.sourceId, pending.targetId, pending.eventSlot,
                    pending.coalitionFactionId);
            }

            foreach (EventTurnSaveData saved in data.eventTurns ?? new List<EventTurnSaveData>())
            {
                if (saved != null)
                {
                    military.Events.RestoreLastTurn(
                        string.IsNullOrEmpty(saved.factionId) ? military.PlayerFaction.Id : saved.factionId,
                        saved.id, saved.turn);
                }
            }

            if (!string.IsNullOrEmpty(data.pendingEvent?.id))
            {
                military.Events.RestorePending(data.pendingEvent.id, data.pendingEvent.placeId,
                    data.pendingEvent.neighborId);
            }

            foreach (RelationSaveData saved in data.relations ?? new List<RelationSaveData>())
            {
                if (saved != null && Enum.TryParse(saved.pact, out PactKind pact))
                {
                    military.Diplomacy.RestoreRelation(saved.firstId, saved.secondId, pact, saved.expiresTurn,
                        saved.brokenTurn, saved.talksResumeTurn, saved.firstWaryUntilTurn, saved.secondWaryUntilTurn);
                }
            }

            foreach (PactOfferSaveData saved in data.pactOffers ?? new List<PactOfferSaveData>())
            {
                if (saved != null && Enum.TryParse(saved.pact, out PactKind pact))
                {
                    military.Diplomacy.RestoreOffer(saved.fromId, pact);
                }
            }

            MunicipalityState player = military.GetCapital(military.PlayerFaction.Id);
            if (player == null && !economy.TryGetState(data.playerCapitalId, out player))
            {
                player = economy.Player;
            }

            var policies = new List<KeyValuePair<PolicyCategory, int>>();
            foreach (PolicyUseSaveData use in data.policiesUsedThisTurn ?? new List<PolicyUseSaveData>())
            {
                if (use != null && Enum.TryParse(use.category, out PolicyCategory category))
                {
                    policies.Add(new KeyValuePair<PolicyCategory, int>(category, use.count));
                }
            }

            SnapshotSaveData b = data.deltaBase;
            MunicipalitySnapshot deltaBase = b != null && b.id == player.Id
                ? new MunicipalitySnapshot(b.id, b.population, b.treasury, b.revenue, b.economy, b.industry,
                    b.infrastructure, b.security, b.diplomacy, b.stability)
                : new MunicipalitySnapshot(player);
            economy.RestoreTurnProgress(player, deltaBase, policies);

            military.RestoreTurnProgress(data.randomSeed,
                data.recruitedThisTurn ?? new List<string>(),
                data.trainedThisTurn ?? new List<string>(),
                data.movedThisTurn ?? new List<string>(),
                data.news ?? new List<string>(),
                data.playerTroopsAtTurnStart);

            error = null;
            return true;
        }

        // ----- Files -----

        public static string ToJson(SaveGameData data)
        {
            return JsonUtility.ToJson(data);
        }

        public static SaveGameData FromJson(string json)
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<SaveGameData>(json);
        }

        /// <summary>Writes the save through a temporary file, so a crash mid-write keeps the old save.</summary>
        public static bool TryWrite(SaveSlot slot, SaveGameData data, out string error)
        {
            string path = GetPath(slot);
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, ToJson(data));
                File.Copy(temp, path, true);
                File.Delete(temp);
                error = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not write save file {path}: {exception.Message}");
                error = "保存に失敗しました";
                return false;
            }
        }

        public static bool TryRead(SaveSlot slot, out SaveGameData data, out string error)
        {
            data = null;
            string path = GetPath(slot);
            if (!File.Exists(path))
            {
                error = "セーブデータがありません";
                return false;
            }

            try
            {
                data = FromJson(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                // A broken or half-written file must not stop the title screen from opening.
                Debug.LogError($"Could not read save file {path}: {exception.Message}");
                data = null;
            }

            if (data == null)
            {
                error = "セーブデータを読み込めませんでした";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>Summary of a slot's save, or null when there is none or it cannot be read.</summary>
        public static SaveSummary ReadSummary(SaveSlot slot)
        {
            if (!TryRead(slot, out SaveGameData data, out _) || !IsSupported(data.version))
            {
                return null;
            }

            DateTime savedAt = DateTime.TryParse(data.savedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime parsed)
                ? parsed.ToLocalTime()
                : DateTime.MinValue;
            return new SaveSummary
            {
                Slot = slot,
                SavedAtLocal = savedAt,
                Turn = data.currentTurn,
                PlayerMunicipalityId = data.playerMunicipalityId,
            };
        }

        /// <summary>The most recently written save of either slot, or null when there is none.</summary>
        public static SaveSummary ReadLatestSummary()
        {
            SaveSummary manual = ReadSummary(SaveSlot.Manual);
            SaveSummary auto = ReadSummary(SaveSlot.Auto);
            if (manual == null)
            {
                return auto;
            }

            return auto != null && auto.SavedAtLocal > manual.SavedAtLocal ? auto : manual;
        }

        private static bool IsSupported(int version)
        {
            return version >= SaveGameData.OldestVersion && version <= SaveGameData.CurrentVersion;
        }

        private static double Finite(double value, double fallback)
        {
            return double.IsNaN(value) || double.IsInfinity(value) || value < 0.0 ? fallback : value;
        }

        private static float Finite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }
    }
}
