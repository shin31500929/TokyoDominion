using TokyoDominion.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    public sealed class TitleScreenController : MonoBehaviour
    {
        private void Start()
        {
            Canvas canvas = ScreenUIFactory.CreateCanvas("TitleCanvas");
            ScreenUIFactory.CreateText(canvas.transform, "GameTitle", "TOKYO DOMINION",
                new Vector2(0.0f, 300.0f), new Vector2(1200.0f, 130.0f), 76,
                TextAnchor.MiddleCenter, true);
            ScreenUIFactory.CreateText(canvas.transform, "Subtitle", "A turn-based strategy game",
                new Vector2(0.0f, 220.0f), new Vector2(900.0f, 60.0f), 30,
                TextAnchor.MiddleCenter);

            ScreenUIFactory.CreateButton(canvas.transform, "ゲーム開始", new Vector2(0.0f, 65.0f),
                new Vector2(440.0f, 86.0f), StartGame);
            ScreenUIFactory.CreateButton(canvas.transform, "設定（準備中）", new Vector2(0.0f, -45.0f),
                new Vector2(440.0f, 76.0f), ShowSettingsMessage);
            ScreenUIFactory.CreateButton(canvas.transform, "終了", new Vector2(0.0f, -145.0f),
                new Vector2(440.0f, 76.0f), QuitGame);
        }

        private void StartGame()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Municipalities == null ||
                gameManager.Municipalities.AllMunicipalities.Count == 0)
            {
                Debug.LogError("Game cannot start because municipality data is unavailable.");
                return;
            }

            string defaultMunicipalityId = gameManager.Municipalities.AllMunicipalities[0].Id;
            if (!gameManager.StartNewGame(defaultMunicipalityId, out string error))
            {
                Debug.LogError($"Could not start game: {error}");
                return;
            }

            SceneManager.LoadScene("GameScene");
        }

        private static void ShowSettingsMessage()
        {
            Debug.Log("Settings screen is not implemented yet.");
        }

        private static void QuitGame()
        {
            Application.Quit();
        }
    }
}
