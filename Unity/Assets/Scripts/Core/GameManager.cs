using System;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using TokyoDominion.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TokyoDominion.Core
{
    public sealed class GameManager : MonoBehaviour
    {
        private const string MunicipalityResourcePath = "Data/municipalities";
        private const string AdjacencyResourcePath = "Data/adjacency";
        private const string MapShapesResourcePath = "Data/map_shapes";

        public static GameManager Instance { get; private set; }
        public event Action<int> TurnAdvanced;

        private MunicipalityManager municipalityManager;
        private MunicipalityAdjacency adjacency;
        private MunicipalityMapShapes mapShapes;
        private TurnManager turnManager;

        public int CurrentTurn => turnManager == null ? 1 : turnManager.CurrentTurn;
        public bool IsGameStarted { get; private set; }
        public string PlayerMunicipalityId { get; private set; }
        public MunicipalityManager Municipalities => municipalityManager;
        public MunicipalityAdjacency Adjacency => adjacency;
        public MunicipalityMapShapes MapShapes => mapShapes;

        /// <summary>Domestic and economic state of every municipality in the current game.</summary>
        public EconomySystem Economy { get; private set; }

        /// <summary>Factions, territories and troops of the current game. The other factions are run by AI.</summary>
        public MilitarySystem Military { get; private set; }

        /// <summary>True once the player has lost every territory or ruled all of Tokyo.</summary>
        public bool IsGameOver => Military != null && (Military.IsPlayerDefeated || Military.HasPlayerWon);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeData();
        }

        // Phones may close a backgrounded app without warning, so save when it is put away.
        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                AutoSave();
            }
        }

        private void OnApplicationQuit()
        {
            AutoSave();
        }

        private void AutoSave()
        {
            if (IsGameStarted && !IsGameOver)
            {
                SaveGame(SaveSlot.Auto, out _);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool StartNewGame(string municipalityId, out string error)
        {
            if (municipalityManager == null || municipalityManager.Count == 0)
            {
                error = "Municipality data is not available.";
                return false;
            }

            if (!municipalityManager.TryGetById(municipalityId, out _))
            {
                error = $"Unknown player municipality id '{municipalityId}'.";
                return false;
            }

            turnManager = CreateTurnManager(1);
            Economy = new EconomySystem(municipalityManager.AllMunicipalities, municipalityId);
            Military = new MilitarySystem(Economy, adjacency, Environment.TickCount);
            PlayerMunicipalityId = municipalityId;
            IsGameStarted = true;
            error = null;
            return true;
        }

        public bool AdvanceTurn()
        {
            if (!IsGameStarted || turnManager == null || Economy == null || Military == null || IsGameOver ||
                turnManager.CurrentTurn == int.MaxValue)
            {
                return false;
            }

            // The other factions act and the month is settled first, so TurnAdvanced listeners
            // see the new values and report.
            Military.ProcessTurnEnd(turnManager.CurrentTurn + 1);
            if (!turnManager.AdvanceTurn())
            {
                return false;
            }

            // Keep the new month safe in case the app is closed; a finished game is not autosaved.
            if (!IsGameOver)
            {
                SaveGame(SaveSlot.Auto, out _);
            }

            return true;
        }

        /// <summary>Writes the current game to a save slot.</summary>
        public bool SaveGame(SaveSlot slot, out string error)
        {
            if (!IsGameStarted || Economy == null || Military == null)
            {
                error = "ゲームが始まっていません";
                return false;
            }

            SaveGameData data = SaveManager.CreateSnapshot(CurrentTurn, PlayerMunicipalityId, Economy, Military);
            return SaveManager.TryWrite(slot, data, out error);
        }

        /// <summary>Loads the newest save, manual or automatic, and makes it the current game.</summary>
        public bool ContinueGame(out string error)
        {
            SaveSummary latest = SaveManager.ReadLatestSummary();
            if (latest == null)
            {
                error = "セーブデータがありません";
                return false;
            }

            return LoadGame(latest.Slot, out error);
        }

        public bool LoadGame(SaveSlot slot, out string error)
        {
            if (municipalityManager == null || municipalityManager.Count == 0)
            {
                error = "自治体データを読み込めていません";
                return false;
            }

            if (!SaveManager.TryRead(slot, out SaveGameData data, out error) ||
                !SaveManager.TryRestore(data, municipalityManager.AllMunicipalities, adjacency,
                    out EconomySystem economy, out MilitarySystem military, out error))
            {
                return false;
            }

            turnManager = CreateTurnManager(data.currentTurn);
            Economy = economy;
            Military = military;
            PlayerMunicipalityId = data.playerMunicipalityId;
            IsGameStarted = true;
            return true;
        }

        public bool TryGetPlayerMunicipality(out MunicipalityData municipality)
        {
            if (municipalityManager == null)
            {
                municipality = null;
                return false;
            }

            return municipalityManager.TryGetById(PlayerMunicipalityId, out municipality);
        }

        public void ReturnToTitle()
        {
            AutoSave();
            IsGameStarted = false;
            Economy = null;
            Military = null;
            SceneManager.LoadScene("TitleScene");
        }

        private void InitializeData()
        {
            municipalityManager = new MunicipalityManager();
            adjacency = new MunicipalityAdjacency();
            mapShapes = new MunicipalityMapShapes();
            turnManager = CreateTurnManager(1);

            TextAsset jsonAsset = Resources.Load<TextAsset>(MunicipalityResourcePath);
            if (jsonAsset == null)
            {
                Debug.LogError($"Could not load Resources/{MunicipalityResourcePath}.json.");
                return;
            }

            if (!municipalityManager.LoadFromJson(jsonAsset.text, out string error))
            {
                Debug.LogError($"Failed to load municipality data: {error}");
                return;
            }

            TextAsset adjacencyAsset = Resources.Load<TextAsset>(AdjacencyResourcePath);
            if (adjacencyAsset == null)
            {
                Debug.LogError($"Could not load Resources/{AdjacencyResourcePath}.json.");
                return;
            }

            if (!adjacency.LoadFromJson(adjacencyAsset.text, municipalityManager, out error))
            {
                Debug.LogError($"Failed to load adjacency data: {error}");
            }

            TextAsset mapShapesAsset = Resources.Load<TextAsset>(MapShapesResourcePath);
            if (mapShapesAsset == null)
            {
                Debug.LogError($"Could not load Resources/{MapShapesResourcePath}.json.");
                return;
            }

            if (!mapShapes.LoadFromJson(mapShapesAsset.text, municipalityManager, out error))
            {
                Debug.LogError($"Failed to load map shapes: {error}");
            }
        }

        private TurnManager CreateTurnManager(int startTurn)
        {
            var manager = new TurnManager(startTurn);
            manager.TurnAdvanced += turn => TurnAdvanced?.Invoke(turn);
            return manager;
        }
    }
}
