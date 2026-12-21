using TokyoDominion.Core;
using TokyoDominion.Economy;
using TokyoDominion.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    public sealed class TitleScreenController : MonoBehaviour
    {
        private Text messageText;

        private void Start()
        {
            Canvas canvas = ScreenUIFactory.CreateCanvas("TitleCanvas");
            ScreenUIFactory.CreateText(canvas.transform, "GameTitle", "TOKYO DOMINION",
                new Vector2(0.0f, 300.0f), new Vector2(1200.0f, 130.0f), 76,
                TextAnchor.MiddleCenter, true);
            ScreenUIFactory.CreateText(canvas.transform, "Subtitle", "A turn-based strategy game",
                new Vector2(0.0f, 220.0f), new Vector2(900.0f, 60.0f), 30,
                TextAnchor.MiddleCenter);

            SaveSummary save = SaveManager.ReadLatestSummary();
            Button continueButton = ScreenUIFactory.CreateButton(canvas.transform, "続きから",
                new Vector2(0.0f, 95.0f), new Vector2(440.0f, 86.0f), ContinueGame);
            continueButton.interactable = save != null;
            ScreenUIFactory.SetButtonState(continueButton, save != null, save == null);
            ScreenUIFactory.CreateText(canvas.transform, "SaveInfo", DescribeSave(save),
                new Vector2(0.0f, 30.0f), new Vector2(900.0f, 40.0f), 22, TextAnchor.MiddleCenter);

            ScreenUIFactory.CreateButton(canvas.transform, "ゲーム開始", new Vector2(0.0f, -45.0f),
                new Vector2(440.0f, 76.0f), StartGame);
            ScreenUIFactory.CreateButton(canvas.transform, "設定（準備中）", new Vector2(0.0f, -140.0f),
                new Vector2(440.0f, 76.0f), ShowSettingsMessage);
            ScreenUIFactory.CreateButton(canvas.transform, "終了", new Vector2(0.0f, -235.0f),
                new Vector2(440.0f, 76.0f), QuitGame);
            messageText = ScreenUIFactory.CreateText(canvas.transform, "TitleMessage", string.Empty,
                new Vector2(0.0f, -320.0f), new Vector2(900.0f, 50.0f), 24, TextAnchor.MiddleCenter);
            messageText.color = EconomyFormat.LossColor;
        }

        private static string DescribeSave(SaveSummary save)
        {
            if (save == null)
            {
                return "セーブデータはありません";
            }

            string name = save.PlayerMunicipalityId;
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null && gameManager.Municipalities != null &&
                gameManager.Municipalities.TryGetById(save.PlayerMunicipalityId, out var municipality))
            {
                name = municipality.Name;
            }

            string kind = save.Slot == SaveSlot.Auto ? "オートセーブ" : "セーブ";
            string savedAt = save.SavedAtLocal == System.DateTime.MinValue
                ? string.Empty
                : $"（{kind} {save.SavedAtLocal:yyyy/MM/dd HH:mm}）";
            return $"{name}勢力・{EconomyBalance.FormatTurnDate(save.Turn)}{savedAt}";
        }

        private void ContinueGame()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            if (!gameManager.ContinueGame(out string error))
            {
                messageText.text = error;
                return;
            }

            SceneManager.LoadScene("GameScene");
        }

        private void StartGame()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Municipalities == null ||
                gameManager.Municipalities.Count == 0)
            {
                Debug.LogError("Game cannot start because municipality data is unavailable.");
                return;
            }

            SceneManager.LoadScene(MunicipalitySelectScreenController.SceneName);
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
