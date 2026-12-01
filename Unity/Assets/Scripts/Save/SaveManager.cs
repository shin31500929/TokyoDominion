using System;
using TokyoDominion.Core;
using UnityEngine;

namespace TokyoDominion.Save
{
    [Serializable]
    public sealed class SaveGameData
    {
        [SerializeField] private int version = 1;
        [SerializeField] private int currentTurn;
        [SerializeField] private string playerMunicipalityId;

        public int Version => version;
        public int CurrentTurn => currentTurn;
        public string PlayerMunicipalityId => playerMunicipalityId;

        public SaveGameData(int currentTurn, string playerMunicipalityId)
        {
            this.currentTurn = currentTurn;
            this.playerMunicipalityId = playerMunicipalityId;
        }
    }

    public sealed class SaveManager
    {
        public bool TryCreateSnapshot(GameManager gameManager, out SaveGameData saveData, out string error)
        {
            if (gameManager == null || !gameManager.IsGameStarted)
            {
                saveData = null;
                error = "Cannot create save data before a game has started.";
                return false;
            }

            saveData = new SaveGameData(gameManager.CurrentTurn, gameManager.PlayerMunicipalityId);
            error = null;
            return true;
        }
    }
}
