using TokyoDominion.Core;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    public sealed class GameScreenController : MonoBehaviour
    {
        private Text turnText;
        private Text playerText;
        private Text financeText;
        private Text populationText;

        private void Start()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.IsGameStarted ||
                !gameManager.TryGetPlayerMunicipality(out MunicipalityData player))
            {
                Debug.LogError("Game screen requires an active game and a valid player municipality.");
                return;
            }

            Canvas canvas = ScreenUIFactory.CreateCanvas("GameCanvas");
            ScreenUIFactory.CreateText(canvas.transform, "GameTitle", "TOKYO DOMINION",
                new Vector2(0.0f, 440.0f), new Vector2(1200.0f, 80.0f), 44,
                TextAnchor.MiddleCenter, true);

            turnText = ScreenUIFactory.CreateText(canvas.transform, "TurnValue", string.Empty,
                new Vector2(0.0f, 345.0f), new Vector2(700.0f, 70.0f), 36,
                TextAnchor.MiddleCenter, true);
            playerText = ScreenUIFactory.CreateText(canvas.transform, "PlayerName", string.Empty,
                new Vector2(0.0f, 260.0f), new Vector2(1000.0f, 70.0f), 40,
                TextAnchor.MiddleCenter, true);

            Image informationPanel = ScreenUIFactory.CreatePanel(canvas.transform, "InformationPanel",
                new Vector2(0.0f, 35.0f), new Vector2(950.0f, 300.0f));
            financeText = ScreenUIFactory.CreateText(informationPanel.transform, "FinanceValue", string.Empty,
                new Vector2(-190.0f, 40.0f), new Vector2(380.0f, 100.0f), 30,
                TextAnchor.MiddleCenter);
            populationText = ScreenUIFactory.CreateText(informationPanel.transform, "PopulationValue", string.Empty,
                new Vector2(190.0f, 40.0f), new Vector2(380.0f, 100.0f), 30,
                TextAnchor.MiddleCenter);
            ScreenUIFactory.CreateText(informationPanel.transform, "InformationHint", "自治体情報",
                new Vector2(0.0f, -65.0f), new Vector2(800.0f, 70.0f), 26,
                TextAnchor.MiddleCenter);

            ScreenUIFactory.CreateButton(canvas.transform, "ターンを進める", new Vector2(0.0f, -220.0f),
                new Vector2(440.0f, 86.0f), AdvanceTurn);
            ScreenUIFactory.CreateButton(canvas.transform, "タイトルへ戻る", new Vector2(0.0f, -335.0f),
                new Vector2(440.0f, 76.0f), gameManager.ReturnToTitle);

            UpdateDisplay(gameManager, player);
        }

        private void AdvanceTurn()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.AdvanceTurn())
            {
                Debug.LogError("Could not advance the turn because no game is active.");
                return;
            }

            UpdateDisplay(gameManager, null);
        }

        private void UpdateDisplay(GameManager gameManager, MunicipalityData player)
        {
            if (player == null && !gameManager.TryGetPlayerMunicipality(out player))
            {
                Debug.LogError("Player municipality could not be found.");
                return;
            }

            turnText.text = $"ターン {gameManager.CurrentTurn}";
            playerText.text = $"プレイヤー: {player.Name}";
            financeText.text = $"資金\n{player.Finance:N0}";
            populationText.text = $"人口\n{player.Population:N0}";
        }
    }
}
