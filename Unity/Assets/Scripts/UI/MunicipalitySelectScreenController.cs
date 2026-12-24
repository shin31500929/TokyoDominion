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

        private static readonly Vector2 ListButtonSize = new Vector2(138.0f, 76.0f);
        private const float ListX = -290.0f;
        private const float ListWidth = 760.0f;
        private const int ListColumns = 5;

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
            ScreenUIFactory.CreateImage(canvas.transform, "SelectTitleAccent", new Vector2(-664.0f, 344.0f),
                new Vector2(8.0f, 42.0f), UITheme.Primary);
            ScreenUIFactory.CreateText(canvas.transform, "SelectTitle", "自治体を選択",
                new Vector2(-276.0f, 344.0f), new Vector2(740.0f, 54.0f), 36,
                TextAnchor.MiddleLeft, true);

            float tabX = ListX - 256.0f;
            foreach (string region in MunicipalityLabels.RegionOrder)
            {
                string capturedRegion = region;
                int count = municipalities.GetByRegion(region).Count;
                string label = $"{MunicipalityLabels.GetRegionLabel(region)}（{count}）";
                Button tab = ScreenUIFactory.CreateButton(canvas.transform, label, new Vector2(tabX, 270.0f),
                    new Vector2(248.0f, 78.0f), () => ShowRegion(capturedRegion), 27);
                regionButtons[region] = tab;
                tabX += 256.0f;
            }

            listContent = ScreenUIFactory.CreateScrollGrid(canvas.transform, "MunicipalityList",
                new Vector2(ListX, 60.0f), new Vector2(ListWidth, 324.0f), ListButtonSize,
                new Vector2(8.0f, 8.0f), ListColumns);
            if (mapShapes != null && mapShapes.Count > 0)
            {
                locatorMap = MunicipalityLocatorMap.Create(canvas.transform, new Vector2(ListX, -240.0f),
                    new Vector2(ListWidth, 262.0f), mapShapes, municipalities);
                locatorMap.MunicipalityTapped += SelectFromMap;
            }

            Image detailPanel = ScreenUIFactory.CreatePanel(canvas.transform, "DetailPanel",
                new Vector2(385.0f, 0.0f), new Vector2(570.0f, 744.0f));
            nameText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedName", string.Empty,
                new Vector2(0.0f, 338.0f), new Vector2(530.0f, 48.0f), 38, TextAnchor.MiddleCenter, true);
            summaryText = ScreenUIFactory.CreateText(detailPanel.transform, "SelectedSummary", string.Empty,
                new Vector2(0.0f, 298.0f), new Vector2(540.0f, 32.0f), 20, TextAnchor.MiddleCenter);
            summaryText.color = UITheme.SubtleText;
            factTable = StatTableView.CreateFacts(detailPanel.transform, "Facts", new Vector2(0.0f, 276.0f), 510.0f,
                36.0f, 22, 1, "人口", "年間予算", "開始時の資金", "兵力上限", "難易度");
            ratingTable = StatTableView.CreateRatings(detailPanel.transform, "Ratings", new Vector2(0.0f, 92.0f),
                510.0f, 37.0f, 22, "経済", "産業", "インフラ", "治安", "練度", "外交", "安定");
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
                new Vector2(0.0f, -202.0f), new Vector2(540.0f, 52.0f), 19, TextAnchor.MiddleCenter);
            ScreenUIFactory.CreateText(detailPanel.transform, "DataSources", string.Join("\n", sourceLines),
                new Vector2(0.0f, -250.0f), new Vector2(560.0f, 40.0f), 13, TextAnchor.MiddleCenter);

            startButton = ScreenUIFactory.CreateButton(detailPanel.transform, "この自治体で開始",
                new Vector2(92.0f, -316.0f), new Vector2(350.0f, 84.0f), StartSelectedGame, 30);
            ScreenUIFactory.CreateButton(detailPanel.transform, "戻る",
                new Vector2(-180.0f, -316.0f), new Vector2(174.0f, 84.0f), ReturnToTitle, 28);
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
                    ListButtonSize, () => SelectMunicipality(municipalityId), 25);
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
