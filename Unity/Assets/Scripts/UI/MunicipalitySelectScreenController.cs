using System.Collections.Generic;
using TokyoDominion.Core;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    public sealed class MunicipalitySelectScreenController : MonoBehaviour
    {
        public const string SceneName = "MunicipalitySelectScene";

        private readonly Dictionary<string, Button> regionButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> municipalityButtons = new Dictionary<string, Button>();

        private RectTransform listContent;
        private Text nameText;
        private Text summaryText;
        private Text statsText;
        private Button startButton;
        private string currentRegion;
        private string selectedMunicipalityId;

        private void Start()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Municipalities == null || gameManager.Municipalities.Count == 0)
            {
                Debug.LogError("Municipality selection requires loaded municipality data.");
                SceneManager.LoadScene("TitleScene");
                return;
            }

            BuildLayout(gameManager.Municipalities);
            ShowRegion(MunicipalityData.RegionWards);
            SelectMunicipality(null);
        }

        private void BuildLayout(MunicipalityManager municipalities)
        {
            Canvas canvas = ScreenUIFactory.CreateCanvas("MunicipalitySelectCanvas");
            ScreenUIFactory.CreateBackdrop(canvas.transform, 1.0f);
            ScreenUIFactory.CreateImage(canvas.transform, "SelectTitleAccent", new Vector2(-896.0f, 470.0f),
                new Vector2(8.0f, 54.0f), UITheme.Primary);
            ScreenUIFactory.CreateText(canvas.transform, "SelectTitle", "自治体を選択",
                new Vector2(-360.0f, 470.0f), new Vector2(1040.0f, 80.0f), 46,
                TextAnchor.MiddleLeft, true);

            float tabX = -740.0f;
            foreach (string region in MunicipalityLabels.RegionOrder)
            {
                string capturedRegion = region;
                int count = municipalities.GetByRegion(region).Count;
                string label = $"{MunicipalityLabels.GetRegionLabel(region)}（{count}）";
                Button tab = ScreenUIFactory.CreateButton(canvas.transform, label, new Vector2(tabX, 375.0f),
                    new Vector2(320.0f, 72.0f), () => ShowRegion(capturedRegion));
                regionButtons[region] = tab;
                tabX += 360.0f;
            }

            listContent = ScreenUIFactory.CreateScrollGrid(canvas.transform, "MunicipalityList",
                new Vector2(-380.0f, -90.0f), new Vector2(1040.0f, 820.0f), new Vector2(232.0f, 72.0f),
                new Vector2(14.0f, 14.0f), 4);

            Image detailPanel = ScreenUIFactory.CreatePanel(canvas.transform, "DetailPanel",
                new Vector2(560.0f, -10.0f), new Vector2(700.0f, 980.0f));
            nameText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedName", string.Empty,
                new Vector2(0.0f, 400.0f), new Vector2(620.0f, 80.0f), 48, TextAnchor.MiddleCenter, true);
            summaryText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedSummary", string.Empty,
                new Vector2(0.0f, 300.0f), new Vector2(620.0f, 110.0f), 26, TextAnchor.MiddleCenter);
            statsText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedStats", string.Empty,
                new Vector2(0.0f, 20.0f), new Vector2(560.0f, 420.0f), 28, TextAnchor.UpperLeft);

            var sourceLines = new List<string>();
            if (!string.IsNullOrEmpty(municipalities.PopulationSource))
            {
                sourceLines.Add($"人口: {municipalities.PopulationSource}");
            }

            if (!string.IsNullOrEmpty(municipalities.StatsSource))
            {
                sourceLines.Add($"能力値: {municipalities.StatsSource}");
            }

            ScreenUIFactory.CreateText(detailPanel.transform, "DataSources", string.Join("\n", sourceLines),
                new Vector2(0.0f, -225.0f), new Vector2(670.0f, 70.0f), 17, TextAnchor.MiddleCenter);

            startButton = ScreenUIFactory.CreateButton(detailPanel.transform, "この自治体で開始",
                new Vector2(0.0f, -320.0f), new Vector2(460.0f, 86.0f), StartSelectedGame);
            ScreenUIFactory.CreateButton(detailPanel.transform, "タイトルへ戻る",
                new Vector2(0.0f, -425.0f), new Vector2(460.0f, 72.0f), ReturnToTitle);
        }

        private void ShowRegion(string region)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || listContent == null)
            {
                return;
            }

            currentRegion = region;
            foreach (KeyValuePair<string, Button> entry in regionButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == region);
            }

            for (int index = listContent.childCount - 1; index >= 0; index--)
            {
                Destroy(listContent.GetChild(index).gameObject);
            }

            municipalityButtons.Clear();
            foreach (MunicipalityData municipality in gameManager.Municipalities.GetByRegion(region))
            {
                string municipalityId = municipality.Id;
                Button button = ScreenUIFactory.CreateButton(listContent, municipality.Name, Vector2.zero,
                    new Vector2(232.0f, 72.0f), () => SelectMunicipality(municipalityId));
                municipalityButtons[municipalityId] = button;
            }

            listContent.anchoredPosition = Vector2.zero;
            RefreshMunicipalityButtons();
        }

        private void SelectMunicipality(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            MunicipalityData municipality = null;
            if (gameManager != null && municipalityId != null)
            {
                gameManager.Municipalities.TryGetById(municipalityId, out municipality);
            }

            selectedMunicipalityId = municipality?.Id;
            startButton.interactable = municipality != null;
            ScreenUIFactory.SetButtonState(startButton, municipality != null, municipality == null);
            RefreshMunicipalityButtons();

            if (municipality == null)
            {
                nameText.text = "未選択";
                summaryText.text = "左の一覧から\nプレイする自治体を選んでください";
                statsText.text = string.Empty;
                return;
            }

            nameText.text = municipality.Name;
            int troopCap = MilitaryBalance.TroopCap(municipality.WorkingAgePopulation);
            summaryText.text =
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)} / {MunicipalityLabels.GetTypeLabel(municipality.Type)}\n" +
                $"人口 {municipality.Population:N0}人\n" +
                $"兵力上限 {troopCap:N0}人・難易度 {MilitaryBalance.GetDifficultyLabel(troopCap)}";
            statsText.text =
                $"資金　　　{municipality.Finance:N0}\n" +
                $"経済　　　{municipality.Economy:0}\n" +
                $"産業　　　{municipality.Industry:0}\n" +
                $"インフラ　{municipality.Infrastructure:0}\n" +
                $"治安　　　{municipality.Security:0}\n" +
                $"軍事　　　{municipality.Military:0}\n" +
                $"外交　　　{municipality.Diplomacy:0}\n" +
                $"安定　　　{municipality.Stability:0}";
        }

        private void RefreshMunicipalityButtons()
        {
            foreach (KeyValuePair<string, Button> entry in municipalityButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == selectedMunicipalityId, true);
            }
        }

        private void StartSelectedGame()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || selectedMunicipalityId == null)
            {
                return;
            }

            if (!gameManager.StartNewGame(selectedMunicipalityId, out string error))
            {
                Debug.LogError($"Could not start game: {error}");
                return;
            }

            SceneManager.LoadScene("GameScene");
        }

        private static void ReturnToTitle()
        {
            SceneManager.LoadScene("TitleScene");
        }
    }
}
