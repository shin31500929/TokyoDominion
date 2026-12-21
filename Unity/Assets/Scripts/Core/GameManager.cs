using System;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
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

            turnManager = CreateTurnManager();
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
            return turnManager.AdvanceTurn();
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
            turnManager = CreateTurnManager();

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

        private TurnManager CreateTurnManager()
        {
            var manager = new TurnManager();
            manager.TurnAdvanced += turn => TurnAdvanced?.Invoke(turn);
            return manager;
        }
    }
}
