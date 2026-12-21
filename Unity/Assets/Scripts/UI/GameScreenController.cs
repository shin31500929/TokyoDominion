using System.Collections.Generic;
using System.Text;
using TokyoDominion.Core;
using TokyoDominion.Economy;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The main game screen: a status bar on top, the command menu on the left, the map of
    /// Tokyo in the middle and the selected municipality's details on the right.
    /// </summary>
    public sealed class GameScreenController : MonoBehaviour
    {
        private static readonly Color BarColor = new Color(0.07f, 0.10f, 0.16f);
        private static readonly Color SubtleTextColor = new Color(0.70f, 0.76f, 0.85f);
        private static readonly Color PolicyColor = new Color(0.16f, 0.42f, 0.80f);
        private static readonly Color MilitaryColor = new Color(0.20f, 0.55f, 0.32f);
        private static readonly Color AllianceColor = new Color(0.45f, 0.32f, 0.70f);

        private const float TopBarHeight = 110.0f;
        private const float Margin = 12.0f;
        private const float MenuWidth = 220.0f;
        private const float PanelWidth = 460.0f;
        private const float ReferenceWidth = 1920.0f;
        private const float ReferenceHeight = 1080.0f;

        private readonly Dictionary<string, Text> statusValues = new Dictionary<string, Text>();
        private readonly Dictionary<string, Text> statusDeltas = new Dictionary<string, Text>();
        private readonly Dictionary<string, Button> menuButtons = new Dictionary<string, Button>();

        private Text turnText;
        private Text dateText;
        private Text selectedNameText;
        private Text badgeText;
        private Text statsLeftText;
        private Text statsRightText;
        private Text detailText;
        private Text noticeText;
        private GameObject systemOverlay;
        private TokyoMapView mapView;
        private PolicyPanelView policyPanel;
        private string shownMunicipalityId;

        private static float ContentTop => ReferenceHeight * 0.5f - TopBarHeight - Margin;
        private static float ContentBottom => -ReferenceHeight * 0.5f + Margin;
        private static float ContentHeight => ContentTop - ContentBottom;
        private static float ContentCenterY => (ContentTop + ContentBottom) * 0.5f;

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
            BuildTopBar(canvas.transform);
            BuildMenu(canvas.transform);
            BuildMap(canvas.transform, gameManager, player);
            BuildPolicyPanel(canvas.transform);
            BuildDetailPanel(canvas.transform);
            BuildSystemOverlay(canvas.transform, gameManager);

            UpdateStatusBar(gameManager);
            SelectMenu("マップ");
            SelectMunicipality(player.Id);
        }

        private void BuildTopBar(Transform parent)
        {
            Image bar = ScreenUIFactory.CreateImage(parent, "TopBar",
                new Vector2(0.0f, (ReferenceHeight - TopBarHeight) * 0.5f), new Vector2(ReferenceWidth, TopBarHeight),
                BarColor);
            Transform barTransform = bar.transform;
            float left = -ReferenceWidth * 0.5f;

            ScreenUIFactory.CreateText(barTransform, "GameTitle", "TOKYO DOMINION",
                new Vector2(left + 220.0f, 16.0f), new Vector2(400.0f, 50.0f), 36, TextAnchor.MiddleLeft, true);
            Text subtitle = ScreenUIFactory.CreateText(barTransform, "GameSubtitle", "東京統一戦略シミュレーション",
                new Vector2(left + 220.0f, -28.0f), new Vector2(400.0f, 34.0f), 20, TextAnchor.MiddleLeft);
            subtitle.color = SubtleTextColor;

            // Each value shows its change since the end of the previous turn in green or red.
            string[] labels = { "人口", "資金", "経済", "治安", "安定" };
            float x = -430.0f;
            foreach (string label in labels)
            {
                Text caption = ScreenUIFactory.CreateText(barTransform, label + "Caption", label,
                    new Vector2(x, 32.0f), new Vector2(195.0f, 26.0f), 19, TextAnchor.MiddleLeft);
                caption.color = SubtleTextColor;
                Text value = ScreenUIFactory.CreateText(barTransform, label + "Value", string.Empty,
                    new Vector2(x, 0.0f), new Vector2(195.0f, 42.0f), 30, TextAnchor.MiddleLeft, true);
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                statusValues[label] = value;
                Text delta = ScreenUIFactory.CreateText(barTransform, label + "Delta", string.Empty,
                    new Vector2(x, -34.0f), new Vector2(195.0f, 26.0f), 19, TextAnchor.MiddleLeft, true);
                delta.horizontalOverflow = HorizontalWrapMode.Overflow;
                statusDeltas[label] = delta;
                x += 205.0f;
            }

            dateText = ScreenUIFactory.CreateText(barTransform, "TurnCaption", "ターン",
                new Vector2(640.0f, 22.0f), new Vector2(200.0f, 30.0f), 20, TextAnchor.MiddleCenter);
            dateText.color = SubtleTextColor;
            turnText = ScreenUIFactory.CreateText(barTransform, "TurnValue", string.Empty,
                new Vector2(640.0f, -16.0f), new Vector2(160.0f, 46.0f), 36, TextAnchor.MiddleCenter, true);

            Button advance = ScreenUIFactory.CreateButton(barTransform, "次のターン ≫", new Vector2(840.0f, 0.0f),
                new Vector2(210.0f, 76.0f), AdvanceTurn, 26);
            ScreenUIFactory.SetButtonState(advance, true);
        }

        private void BuildMenu(Transform parent)
        {
            float x = -ReferenceWidth * 0.5f + Margin + MenuWidth * 0.5f;
            Image menu = ScreenUIFactory.CreateImage(parent, "CommandMenu", new Vector2(x, ContentCenterY),
                new Vector2(MenuWidth, ContentHeight), ScreenUIFactory.PanelColor);

            var entries = new (string Label, UnityEngine.Events.UnityAction Action)[]
            {
                ("内政", () => ShowPolicies(PolicyCategory.Domestic)),
                ("経済", () => ShowPolicies(PolicyCategory.Economic)),
                ("外交", () => ShowComingSoon("外交")),
                ("軍事", () => ShowComingSoon("軍事")),
                ("マップ", ShowMap),
                ("システム", ToggleSystemOverlay),
            };

            const float buttonHeight = 84.0f;
            float y = ContentHeight * 0.5f - 20.0f - buttonHeight * 0.5f;
            foreach ((string label, UnityEngine.Events.UnityAction action) in entries)
            {
                menuButtons[label] = ScreenUIFactory.CreateButton(menu.transform, label, new Vector2(0.0f, y),
                    new Vector2(MenuWidth - 24.0f, buttonHeight), action, 30);
                y -= buttonHeight + 14.0f;
            }

            noticeText = ScreenUIFactory.CreateText(menu.transform, "MenuNotice", string.Empty,
                new Vector2(0.0f, -ContentHeight * 0.5f + 110.0f), new Vector2(MenuWidth - 24.0f, 190.0f), 20,
                TextAnchor.LowerCenter);
            noticeText.color = SubtleTextColor;
        }

        private static void GetCenterArea(out Vector2 position, out Vector2 size)
        {
            float left = -ReferenceWidth * 0.5f + Margin * 2.0f + MenuWidth;
            float right = ReferenceWidth * 0.5f - Margin * 2.0f - PanelWidth;
            position = new Vector2((left + right) * 0.5f, ContentCenterY);
            size = new Vector2(right - left, ContentHeight);
        }

        private void BuildMap(Transform parent, GameManager gameManager, MunicipalityData player)
        {
            GetCenterArea(out Vector2 position, out Vector2 size);

            if (gameManager.MapShapes == null || gameManager.MapShapes.Count == 0)
            {
                ScreenUIFactory.CreateText(parent, "MapUnavailable", "地図データを読み込めませんでした",
                    position, new Vector2(size.x, 80.0f), 30, TextAnchor.MiddleCenter);
                return;
            }

            mapView = TokyoMapView.Create(parent, position, size, gameManager.MapShapes, gameManager.Municipalities);
            mapView.MunicipalitySelected += ShowMunicipality;
            mapView.ShowRelations(player.Id, gameManager.Adjacency);
            mapView.FocusOn(player.Id);
        }

        private void BuildPolicyPanel(Transform parent)
        {
            GetCenterArea(out Vector2 position, out Vector2 size);
            policyPanel = PolicyPanelView.Create(parent, position, size);
            policyPanel.PolicyExecuted += OnPolicyExecuted;
            policyPanel.Hide();
        }

        private void BuildDetailPanel(Transform parent)
        {
            float x = ReferenceWidth * 0.5f - Margin - PanelWidth * 0.5f;
            Image panel = ScreenUIFactory.CreatePanel(parent, "DetailPanel", new Vector2(x, ContentCenterY),
                new Vector2(PanelWidth, ContentHeight));
            Transform panelTransform = panel.transform;
            float top = ContentHeight * 0.5f;
            float innerWidth = PanelWidth - 40.0f;

            selectedNameText = ScreenUIFactory.CreateText(panelTransform, "SelectedName", string.Empty,
                new Vector2(0.0f, top - 50.0f), new Vector2(innerWidth, 60.0f), 42, TextAnchor.MiddleLeft, true);
            badgeText = ScreenUIFactory.CreateText(panelTransform, "Badge", string.Empty,
                new Vector2(0.0f, top - 104.0f), new Vector2(innerWidth, 40.0f), 24, TextAnchor.MiddleLeft, true);

            ScreenUIFactory.CreateImage(panelTransform, "StatsDivider", new Vector2(0.0f, top - 136.0f),
                new Vector2(innerWidth, 2.0f), new Color(1.0f, 1.0f, 1.0f, 0.12f));
            statsLeftText = ScreenUIFactory.CreateText(panelTransform, "StatsLeft", string.Empty,
                new Vector2(-innerWidth * 0.25f, top - 270.0f), new Vector2(innerWidth * 0.5f - 10.0f, 250.0f), 24,
                TextAnchor.UpperLeft);
            statsRightText = ScreenUIFactory.CreateText(panelTransform, "StatsRight", string.Empty,
                new Vector2(innerWidth * 0.25f, top - 270.0f), new Vector2(innerWidth * 0.5f - 10.0f, 250.0f), 24,
                TextAnchor.UpperLeft);

            ScreenUIFactory.CreateText(panelTransform, "DetailCaption", "詳細情報",
                new Vector2(0.0f, top - 418.0f), new Vector2(innerWidth, 36.0f), 24, TextAnchor.MiddleLeft, true);
            detailText = ScreenUIFactory.CreateText(panelTransform, "Detail", string.Empty,
                new Vector2(0.0f, top - 545.0f), new Vector2(innerWidth, 220.0f), 21, TextAnchor.UpperLeft);

            float bottom = -ContentHeight * 0.5f;
            ScreenUIFactory.CreateButton(panelTransform, "自分の自治体を表示", new Vector2(0.0f, bottom + 150.0f),
                new Vector2(innerWidth, 64.0f), ShowPlayerMunicipality, 26);

            var actions = new (string Label, Color Color)[]
            {
                ("政策実行", PolicyColor),
                ("部隊編成", MilitaryColor),
                ("同盟提案", AllianceColor),
            };
            float actionWidth = (innerWidth - 20.0f) / actions.Length;
            float actionX = -innerWidth * 0.5f + actionWidth * 0.5f;
            foreach ((string label, Color color) in actions)
            {
                string capturedLabel = label;
                Button button = ScreenUIFactory.CreateButton(panelTransform, label,
                    new Vector2(actionX, bottom + 60.0f), new Vector2(actionWidth, 76.0f),
                    capturedLabel == "政策実行"
                        ? (UnityEngine.Events.UnityAction)OpenPolicyFromDetail
                        : () => ShowComingSoon(capturedLabel), 24);
                ((Image)button.targetGraphic).color = color;
                actionX += actionWidth + 10.0f;
            }
        }

        private void BuildSystemOverlay(Transform parent, GameManager gameManager)
        {
            Image shade = ScreenUIFactory.CreateImage(parent, "SystemOverlay", Vector2.zero,
                new Vector2(ReferenceWidth * 2.0f, ReferenceHeight * 2.0f), new Color(0.0f, 0.0f, 0.0f, 0.6f), true);
            systemOverlay = shade.gameObject;

            Image dialog = ScreenUIFactory.CreatePanel(shade.transform, "SystemDialog", Vector2.zero,
                new Vector2(560.0f, 340.0f));
            ScreenUIFactory.CreateText(dialog.transform, "SystemTitle", "システム", new Vector2(0.0f, 115.0f),
                new Vector2(500.0f, 60.0f), 36, TextAnchor.MiddleCenter, true);
            Text note = ScreenUIFactory.CreateText(dialog.transform, "SystemNote",
                "セーブはまだできません。タイトルへ戻ると現在のゲームは失われます。",
                new Vector2(0.0f, 45.0f), new Vector2(500.0f, 70.0f), 21, TextAnchor.MiddleCenter);
            note.color = SubtleTextColor;
            ScreenUIFactory.CreateButton(dialog.transform, "タイトルへ戻る", new Vector2(0.0f, -45.0f),
                new Vector2(420.0f, 70.0f), gameManager.ReturnToTitle, 28);
            ScreenUIFactory.CreateButton(dialog.transform, "閉じる", new Vector2(0.0f, -125.0f),
                new Vector2(420.0f, 60.0f), ToggleSystemOverlay, 26);
            systemOverlay.SetActive(false);
        }

        private void SelectMenu(string label)
        {
            foreach (KeyValuePair<string, Button> entry in menuButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == label, true);
            }
        }

        private void ShowMap()
        {
            SelectMenu("マップ");
            noticeText.text = string.Empty;
            policyPanel?.Hide();
            if (mapView != null)
            {
                mapView.gameObject.SetActive(true);
                mapView.ShowWholeMainland();
            }
        }

        private void ShowPolicies(PolicyCategory category)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Economy == null || policyPanel == null)
            {
                return;
            }

            SelectMenu(EconomyFormat.GetCategoryLabel(category));
            noticeText.text = string.Empty;
            if (mapView != null)
            {
                mapView.gameObject.SetActive(false);
            }

            policyPanel.Show(gameManager.Economy, category);
        }

        private void OpenPolicyFromDetail()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            if (shownMunicipalityId != null && shownMunicipalityId != gameManager.PlayerMunicipalityId)
            {
                noticeText.text = "政策は自分の\n自治体でのみ\n実行できます";
                return;
            }

            ShowPolicies(PolicyCategory.Domestic);
        }

        private void OnPolicyExecuted(PolicyResult result)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            UpdateStatusBar(gameManager);
            ShowMunicipality(shownMunicipalityId);
        }

        private void ShowComingSoon(string feature)
        {
            noticeText.text = $"「{feature}」は\n準備中です";
        }

        private void ToggleSystemOverlay()
        {
            if (systemOverlay == null)
            {
                return;
            }

            bool show = !systemOverlay.activeSelf;
            systemOverlay.SetActive(show);
            if (show)
            {
                systemOverlay.transform.SetAsLastSibling();
            }
        }

        private void AdvanceTurn()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.AdvanceTurn())
            {
                Debug.LogError("Could not advance the turn because no game is active.");
                return;
            }

            UpdateStatusBar(gameManager);
            ShowTurnReport(gameManager.Economy.LastReport);
            policyPanel?.Refresh();
            ShowMunicipality(shownMunicipalityId);
        }

        private void ShowTurnReport(TurnReport report)
        {
            if (report == null)
            {
                return;
            }

            Color populationColor = report.PopulationChange >= 0 ? EconomyFormat.GainColor : EconomyFormat.LossColor;
            noticeText.text =
                $"<b>{EconomyBalance.FormatTurnDate(report.NewTurn)}になりました</b>\n" +
                $"税収 {EconomyFormat.Colored(EconomyFormat.SignedMoney(report.Income), EconomyFormat.GainColor)}\n" +
                $"人口 {EconomyFormat.Colored(EconomyFormat.SignedPeople(report.PopulationChange), populationColor)}";
        }

        private void ShowPlayerMunicipality()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            mapView?.FocusOn(gameManager.PlayerMunicipalityId);
            SelectMunicipality(gameManager.PlayerMunicipalityId);
        }

        private void SelectMunicipality(string municipalityId)
        {
            if (mapView != null)
            {
                // The map raises MunicipalitySelected, which updates the panel.
                mapView.Select(municipalityId);
            }
            else
            {
                ShowMunicipality(municipalityId);
            }
        }

        private void UpdateStatusBar(GameManager gameManager)
        {
            EconomySystem economy = gameManager.Economy;
            if (economy == null)
            {
                Debug.LogError("The economy has not been set up for this game.");
                return;
            }

            MunicipalityState player = economy.Player;
            MunicipalitySnapshot before = economy.DeltaBase;
            turnText.text = gameManager.CurrentTurn.ToString();
            dateText.text = $"ターン　{EconomyBalance.FormatTurnDate(gameManager.CurrentTurn)}";

            int people = player.Population - before.Population;
            SetStatus("人口", EconomyFormat.Population(player.Population),
                EconomyFormat.Delta(EconomyFormat.SignedPeople(people), people, 1.0f));
            float money = player.Treasury - before.Treasury;
            SetStatus("資金", EconomyFormat.Money(player.Treasury),
                EconomyFormat.Delta(EconomyFormat.SignedMoney(money), money, 0.05f));
            SetRatingStatus("経済", player.Economy, before.Economy);
            SetRatingStatus("治安", player.Security, before.Security);
            SetRatingStatus("安定", player.Stability, before.Stability);
        }

        private void SetStatus(string label, string value, string delta)
        {
            statusValues[label].text = value;
            statusDeltas[label].text = delta;
        }

        private void SetRatingStatus(string label, float value, float before)
        {
            float change = value - before;
            SetStatus(label, $"{value:0.0}",
                EconomyFormat.Delta(EconomyFormat.SignedRating(change), change, 0.05f));
        }

        private void ShowMunicipality(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            MunicipalityData municipality = null;
            MunicipalityState state = null;
            shownMunicipalityId = municipalityId;
            if (gameManager == null || municipalityId == null ||
                !gameManager.Municipalities.TryGetById(municipalityId, out municipality) ||
                gameManager.Economy == null || !gameManager.Economy.TryGetState(municipalityId, out state))
            {
                selectedNameText.text = "未選択";
                badgeText.text = string.Empty;
                statsLeftText.text = string.Empty;
                statsRightText.text = string.Empty;
                detailText.text = "地図の自治体をタップしてください";
                return;
            }

            selectedNameText.text = municipality.Name;
            badgeText.text = DescribeRelation(gameManager, municipality.Id);
            statsLeftText.text =
                $"人口　　{EconomyFormat.Population(state.Population)}\n" +
                $"資金　　{EconomyFormat.Money(state.Treasury)}\n" +
                $"予算　　{EconomyFormat.Money(state.Revenue)}\n" +
                $"経済　　{state.Economy:0}\n" +
                $"産業　　{state.Industry:0}";
            statsRightText.text =
                $"インフラ {state.Infrastructure:0}\n" +
                $"治安　　{state.Security:0}\n" +
                $"軍事　　{state.Military:0}\n" +
                $"外交　　{state.Diplomacy:0}\n" +
                $"安定　　{state.Stability:0}";
            detailText.text =
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)}の{MunicipalityLabels.GetTypeLabel(municipality.Type)}・" +
                $"人口 {state.Population:N0}人・毎ターン税収 {EconomyFormat.Money(EconomyBalance.MonthlyIncome(state))}\n" +
                DescribeSeaRoute(gameManager, municipality.Id) +
                DescribeNeighbors(gameManager, municipality.Id);
        }

        private static string DescribeRelation(GameManager gameManager, string municipalityId)
        {
            string playerId = gameManager.PlayerMunicipalityId;
            Color color = TokyoMapView.GetRelationColor(municipalityId, playerId, gameManager.Adjacency);
            string label;
            if (municipalityId == playerId)
            {
                label = "★ プレイヤー勢力";
            }
            else if (gameManager.Adjacency != null &&
                     gameManager.Adjacency.TryGetLink(playerId, municipalityId, out AdjacencyLink link))
            {
                label = link.IsSea ? "海路で隣接" : "陸で隣接";
            }
            else
            {
                label = "隣接していません";
            }

            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{label}</color>";
        }

        private static string DescribeSeaRoute(GameManager gameManager, string municipalityId)
        {
            string playerId = gameManager.PlayerMunicipalityId;
            if (municipalityId != playerId && gameManager.Adjacency != null &&
                gameManager.Adjacency.TryGetLink(playerId, municipalityId, out AdjacencyLink link) && link.IsSea)
            {
                return $"自分との航路: {link.Route}\n";
            }

            return string.Empty;
        }

        private static string DescribeNeighbors(GameManager gameManager, string municipalityId)
        {
            if (gameManager.Adjacency == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            AppendNeighbors(builder, gameManager, "陸の隣接",
                gameManager.Adjacency.GetNeighborIds(municipalityId, AdjacencyLink.KindLand));
            AppendNeighbors(builder, gameManager, "海路",
                gameManager.Adjacency.GetNeighborIds(municipalityId, AdjacencyLink.KindSea));
            return builder.ToString();
        }

        private static void AppendNeighbors(StringBuilder builder, GameManager gameManager, string title,
            List<string> neighborIds)
        {
            if (neighborIds == null || neighborIds.Count == 0)
            {
                return;
            }

            var names = new List<string>();
            foreach (string neighborId in neighborIds)
            {
                names.Add(gameManager.Municipalities.TryGetById(neighborId, out MunicipalityData neighbor)
                    ? neighbor.Name
                    : neighborId);
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append($"{title}（{names.Count}）: {string.Join("、", names)}");
        }
    }
}
