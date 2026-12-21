using System.Collections.Generic;
using System.Text;
using TokyoDominion.Core;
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
        private readonly Dictionary<string, Button> menuButtons = new Dictionary<string, Button>();

        private Text turnText;
        private Text selectedNameText;
        private Text badgeText;
        private Text statsLeftText;
        private Text statsRightText;
        private Text detailText;
        private Text noticeText;
        private GameObject systemOverlay;
        private TokyoMapView mapView;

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
            BuildDetailPanel(canvas.transform);
            BuildSystemOverlay(canvas.transform, gameManager);

            UpdateStatusBar(gameManager, player);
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

            string[] labels = { "人口", "資金", "治安", "安定" };
            float x = -330.0f;
            foreach (string label in labels)
            {
                Text caption = ScreenUIFactory.CreateText(barTransform, label + "Caption", label,
                    new Vector2(x, 22.0f), new Vector2(230.0f, 30.0f), 20, TextAnchor.MiddleLeft);
                caption.color = SubtleTextColor;
                statusValues[label] = ScreenUIFactory.CreateText(barTransform, label + "Value", string.Empty,
                    new Vector2(x, -16.0f), new Vector2(230.0f, 46.0f), 32, TextAnchor.MiddleLeft, true);
                x += 250.0f;
            }

            Text turnCaption = ScreenUIFactory.CreateText(barTransform, "TurnCaption", "ターン",
                new Vector2(640.0f, 22.0f), new Vector2(160.0f, 30.0f), 20, TextAnchor.MiddleCenter);
            turnCaption.color = SubtleTextColor;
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
                ("内政", () => ShowComingSoon("内政")),
                ("経済", () => ShowComingSoon("経済")),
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
                new Vector2(0.0f, -ContentHeight * 0.5f + 90.0f), new Vector2(MenuWidth - 24.0f, 150.0f), 20,
                TextAnchor.LowerCenter);
            noticeText.color = SubtleTextColor;
        }

        private void BuildMap(Transform parent, GameManager gameManager, MunicipalityData player)
        {
            float left = -ReferenceWidth * 0.5f + Margin * 2.0f + MenuWidth;
            float right = ReferenceWidth * 0.5f - Margin * 2.0f - PanelWidth;
            var position = new Vector2((left + right) * 0.5f, ContentCenterY);
            var size = new Vector2(right - left, ContentHeight);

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
                    () => ShowComingSoon(capturedLabel), 24);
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
            mapView?.ShowWholeMainland();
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

            UpdateStatusBar(gameManager, null);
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

        private void UpdateStatusBar(GameManager gameManager, MunicipalityData player)
        {
            if (player == null && !gameManager.TryGetPlayerMunicipality(out player))
            {
                Debug.LogError("Player municipality could not be found.");
                return;
            }

            turnText.text = gameManager.CurrentTurn.ToString();
            statusValues["人口"].text = FormatPopulation(player.Population);
            statusValues["資金"].text = player.Finance.ToString("N0");
            statusValues["治安"].text = player.Security.ToString("0");
            statusValues["安定"].text = player.Stability.ToString("0");
        }

        private void ShowMunicipality(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            MunicipalityData municipality = null;
            if (gameManager == null || municipalityId == null ||
                !gameManager.Municipalities.TryGetById(municipalityId, out municipality))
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
                $"人口　　{FormatPopulation(municipality.Population)}\n" +
                $"資金　　{municipality.Finance:N0}\n" +
                $"経済　　{municipality.Economy:0}\n" +
                $"産業　　{municipality.Industry:0}";
            statsRightText.text =
                $"インフラ {municipality.Infrastructure:0}\n" +
                $"治安　　{municipality.Security:0}\n" +
                $"軍事　　{municipality.Military:0}\n" +
                $"外交　　{municipality.Diplomacy:0}\n" +
                $"安定　　{municipality.Stability:0}";
            detailText.text =
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)}の{MunicipalityLabels.GetTypeLabel(municipality.Type)}・" +
                $"人口 {municipality.Population:N0}人\n" +
                DescribeSeaRoute(gameManager, municipality.Id) +
                DescribeNeighbors(gameManager, municipality.Id);
        }

        private static string FormatPopulation(int population)
        {
            return population >= 10000 ? $"{population / 10000.0f:0.0}万人" : $"{population:N0}人";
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
