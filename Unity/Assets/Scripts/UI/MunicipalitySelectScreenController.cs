using System.Collections.Generic;
using TokyoDominion.Core;
using TokyoDominion.Economy;
using TokyoDominion.Map;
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

        private static readonly Vector2 ListButtonSize = new Vector2(158.0f, 60.0f);
        private const int ListColumns = 6;

        private readonly Dictionary<string, Button> regionButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> municipalityButtons = new Dictionary<string, Button>();

        private RectTransform listContent;
        private MunicipalityLocatorMap locatorMap;
        private Text nameText;
        private Text summaryText;
        private StatTableView factTable;
        private StatTableView ratingTable;
        private StatGuideDialogView statGuideDialog;
        private Text specialtyText;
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

            BuildLayout(gameManager.Municipalities, gameManager.MapShapes);
            ShowRegion(MunicipalityData.RegionWards);
            SelectMunicipality(null);
        }

        private void BuildLayout(MunicipalityManager municipalities, MunicipalityMapShapes mapShapes)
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
                new Vector2(-380.0f, 132.0f), new Vector2(1040.0f, 376.0f), ListButtonSize,
                new Vector2(10.0f, 10.0f), ListColumns);
            if (mapShapes != null && mapShapes.Count > 0)
            {
                locatorMap = MunicipalityLocatorMap.Create(canvas.transform, new Vector2(-380.0f, -285.0f),
                    new Vector2(1040.0f, 430.0f), mapShapes, municipalities);
                locatorMap.MunicipalityTapped += SelectFromMap;
            }

            Image detailPanel = ScreenUIFactory.CreatePanel(canvas.transform, "DetailPanel",
                new Vector2(560.0f, -10.0f), new Vector2(700.0f, 980.0f));
            nameText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedName", string.Empty,
                new Vector2(0.0f, 400.0f), new Vector2(620.0f, 80.0f), 48, TextAnchor.MiddleCenter, true);
            summaryText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedSummary", string.Empty,
                new Vector2(0.0f, 338.0f), new Vector2(620.0f, 40.0f), 26, TextAnchor.MiddleCenter);
            summaryText.color = UITheme.SubtleText;
            factTable = StatTableView.CreateFacts(detailPanel.transform, "Facts", new Vector2(0.0f, 304.0f), 560.0f,
                37.0f, 25, 1, "人口", "年間予算", "開始時の資金", "兵力上限", "難易度");
            ratingTable = StatTableView.CreateRatings(detailPanel.transform, "Ratings", new Vector2(0.0f, 97.0f),
                560.0f, 38.0f, 25, "経済", "産業", "インフラ", "治安", "練度", "外交", "安定");
            factTable.ExplainOnTap(ExplainStat, StatTopic.Population, StatTopic.Budget, StatTopic.Treasury,
                StatTopic.Troops, StatTopic.Difficulty);
            ratingTable.ExplainOnTap(ExplainStat, StatGuide.Ratings);

            var sourceLines = new List<string>();
            if (!string.IsNullOrEmpty(municipalities.PopulationSource))
            {
                sourceLines.Add($"人口: {municipalities.PopulationSource}");
            }

            if (!string.IsNullOrEmpty(municipalities.StatsSource))
            {
                sourceLines.Add($"能力値: {municipalities.StatsSource}");
            }

            specialtyText = ScreenUIFactory.CreateText(detailPanel.transform, "Specialty", string.Empty,
                new Vector2(0.0f, -207.0f), new Vector2(620.0f, 66.0f), 22, TextAnchor.MiddleCenter);
            ScreenUIFactory.CreateText(detailPanel.transform, "DataSources", string.Join("\n", sourceLines),
                new Vector2(0.0f, -276.0f), new Vector2(670.0f, 62.0f), 17, TextAnchor.MiddleCenter);

            startButton = ScreenUIFactory.CreateButton(detailPanel.transform, "この自治体で開始",
                new Vector2(0.0f, -354.0f), new Vector2(460.0f, 78.0f), StartSelectedGame);
            ScreenUIFactory.CreateButton(detailPanel.transform, "タイトルへ戻る",
                new Vector2(0.0f, -438.0f), new Vector2(460.0f, 66.0f), ReturnToTitle);
            statGuideDialog = StatGuideDialogView.Create(canvas.transform, StatGuide.SelectTopics);
        }

        private void ExplainStat(StatTopic topic)
        {
            statGuideDialog.Show(topic);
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
                    ListButtonSize, () => SelectMunicipality(municipalityId), 26);
                municipalityButtons[municipalityId] = button;
            }

            listContent.anchoredPosition = Vector2.zero;
            RefreshMunicipalityButtons();
        }

        /// <summary>Selects a municipality tapped on the map, opening the tab that lists it.</summary>
        private void SelectFromMap(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null ||
                !gameManager.Municipalities.TryGetById(municipalityId, out MunicipalityData municipality))
            {
                return;
            }

            if (municipality.Region != currentRegion)
            {
                ShowRegion(municipality.Region);
            }

            SelectMunicipality(municipalityId);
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
                summaryText.text = "左の一覧か地図から自治体を選んでください";
                factTable.Hide();
                ratingTable.Hide();
                specialtyText.text = string.Empty;
                return;
            }

            nameText.text = municipality.Name;
            summaryText.text =
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)} / {MunicipalityLabels.GetTypeLabel(municipality.Type)}" +
                (municipality.IsTownOrVillage
                    ? "　" + EconomyFormat.Colored("「地の利」と「奇襲」が使える", UITheme.Notice)
                    : string.Empty);

            int troopCap = MilitaryBalance.TroopCap(municipality.WorkingAgePopulation);
            factTable.ShowFacts(
                $"{municipality.Population:N0}人",
                EconomyFormat.Money(municipality.Finance),
                EconomyFormat.Money(municipality.Finance * EconomyBalance.StartingTreasuryRate),
                $"{troopCap:N0}人",
                MilitaryBalance.GetDifficultyLabel(troopCap));
            ratingTable.ShowRatings(municipality.Economy, municipality.Industry, municipality.Infrastructure,
                municipality.Security, municipality.Military, municipality.Diplomacy, municipality.Stability);
            LocalSpecialty specialty = LocalCatalog.Find(municipality.Id);
            specialtyText.text = specialty == null
                ? EconomyFormat.Colored("ご当地の特殊能力はありません", UITheme.SubtleText)
                : EconomyFormat.Colored($"特殊能力「{specialty.AbilityName}」", UITheme.Notice) + "\n" +
                  LocalFormat.DescribeAbility(specialty, municipality.Industry) +
                  $"・税収 +{LocalFormat.Percent(LocalBalance.AbilityTaxBonus * LocalBalance.IndustryScale(municipality.Industry))}";
        }

        private void RefreshMunicipalityButtons()
        {
            foreach (KeyValuePair<string, Button> entry in municipalityButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == selectedMunicipalityId, true);
            }

            locatorMap?.Show(currentRegion, selectedMunicipalityId);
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
