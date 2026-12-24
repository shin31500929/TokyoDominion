using System.Collections.Generic;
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
        /// <summary>The title is laid out on its picture, not on the other screens' layout.</summary>
        private const float ArtWidth = 1920.0f;
        private const float ArtHeight = 1080.0f;
        private const float MenuX = -610.0f;
        private const float MenuWidth = 580.0f;
        private const float MenuGap = 14.0f;
        private const float PrimaryHeight = 176.0f;
        private const float EntryHeight = 112.0f;

        private const float FadeInSeconds = 1.1f;
        private const float MenuDelay = 0.45f;
        private const float MenuStagger = 0.09f;
        private const float MenuSlideSeconds = 0.5f;
        private const float MenuSlideDistance = 90.0f;

        private readonly List<CanvasGroup> menuItems = new List<CanvasGroup>();
        private readonly List<Vector2> menuPositions = new List<Vector2>();
        private Text messageText;
        private SettingsDialogView settingsDialog;
        private Image curtain;
        private float elapsed;

        private void Start()
        {
            Canvas canvas = ScreenUIFactory.CreateCanvas("TitleCanvas", ArtWidth, ArtHeight);
            TitleBackdrop.Create(canvas.transform);
            BuildMenu(canvas.transform);
            settingsDialog = SettingsDialogView.Create(
                ScreenUIFactory.CreateDialogCanvas("TitleDialogCanvas").transform);

            curtain = ScreenUIFactory.CreateImage(canvas.transform, "Curtain", Vector2.zero, Vector2.zero,
                Color.black);
            ScreenUIFactory.Stretch(curtain.rectTransform);
            ApplyIntro();
        }

        private void Update()
        {
            if (curtain == null)
            {
                return;
            }

            // The first frames after loading can be long; do not let them swallow the intro.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            ApplyIntro();
        }

        private void BuildMenu(Transform parent)
        {
            Text tagline = ScreenUIFactory.CreateText(parent, "Tagline", "東京62自治体　領土拡大戦略シミュレーション",
                new Vector2(MenuX + 14.0f, 262.0f), new Vector2(MenuWidth, 40.0f), 27, TextAnchor.MiddleLeft);
            tagline.color = new Color(1.0f, 1.0f, 1.0f, 0.72f);
            tagline.raycastTarget = false;
            AddMenuItem(tagline.gameObject);

            SaveSummary save = SaveManager.ReadLatestSummary();
            float top = 220.0f;
            if (save != null)
            {
                AddEntry(parent, "続きから", DescribeSave(save), ref top, true, true, ContinueGame);
                AddEntry(parent, "ゲーム開始", null, ref top, false, true, StartGame);
            }
            else
            {
                AddEntry(parent, "ゲーム開始", "自治体を選んで新しく始める", ref top, true, true, StartGame);
                AddEntry(parent, "続きから", DescribeSave(null), ref top, false, false, ContinueGame);
            }

            AddEntry(parent, "設定", null, ref top, false, true, ShowSettings);
            AddEntry(parent, "終了", null, ref top, false, true, QuitGame);

            messageText = ScreenUIFactory.CreateText(parent, "TitleMessage", string.Empty,
                new Vector2(MenuX, top - 40.0f), new Vector2(MenuWidth, 80.0f), 28, TextAnchor.UpperLeft);
            messageText.color = EconomyFormat.LossColor;
            messageText.raycastTarget = false;
        }

        /// <summary>Adds a menu entry below <paramref name="top"/> and moves it down past the entry.</summary>
        private void AddEntry(Transform parent, string label, string note, ref float top, bool primary,
            bool isEnabled, UnityEngine.Events.UnityAction onClick)
        {
            float height = primary ? PrimaryHeight : EntryHeight;
            TitleMenuButton button = TitleMenuButton.Create(parent, label, note,
                new Vector2(MenuX, top - height * 0.5f), new Vector2(MenuWidth, height), primary, isEnabled, onClick);
            AddMenuItem(button.gameObject);
            top -= height + MenuGap;
        }

        private void AddMenuItem(GameObject item)
        {
            menuItems.Add(item.AddComponent<CanvasGroup>());
            menuPositions.Add(item.GetComponent<RectTransform>().anchoredPosition);
        }

        /// <summary>Lifts the black curtain and slides the menu in one entry after another.</summary>
        private void ApplyIntro()
        {
            curtain.color = new Color(0.0f, 0.0f, 0.0f, 1.0f - Mathf.SmoothStep(0.0f, 1.0f, elapsed / FadeInSeconds));
            float share = 0.0f;
            for (int index = 0; index < menuItems.Count; index++)
            {
                share = Mathf.Clamp01((elapsed - MenuDelay - index * MenuStagger) / MenuSlideSeconds);
                float remaining = Mathf.Pow(1.0f - share, 3.0f);
                menuItems[index].alpha = share;
                menuItems[index].GetComponent<RectTransform>().anchoredPosition =
                    menuPositions[index] - new Vector2(MenuSlideDistance * remaining, 0.0f);
            }

            if (elapsed >= FadeInSeconds && share >= 1.0f)
            {
                Destroy(curtain.gameObject);
                curtain = null;
            }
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
                : $"\n{kind} {save.SavedAtLocal:yyyy/MM/dd HH:mm}";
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

        private void ShowSettings()
        {
            settingsDialog.Show();
        }

        private static void QuitGame()
        {
            Application.Quit();
        }
    }
}
