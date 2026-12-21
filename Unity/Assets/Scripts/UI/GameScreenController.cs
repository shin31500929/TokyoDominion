using System.Collections.Generic;
using System.Text;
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
        private Text selectedNameText;
        private Text selectedSummaryText;
        private Text relationText;
        private Text statsText;
        private Text neighborsText;
        private TokyoMapView mapView;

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
            BuildTopBar(canvas.transform, gameManager);
            BuildInformationPanel(canvas.transform, gameManager);

            if (gameManager.MapShapes != null && gameManager.MapShapes.Count > 0)
            {
                mapView = TokyoMapView.Create(canvas.transform, new Vector2(-300.0f, -38.0f),
                    new Vector2(1260.0f, 950.0f), gameManager.MapShapes, gameManager.Municipalities);
                mapView.MunicipalitySelected += ShowMunicipality;
                mapView.ShowRelations(player.Id, gameManager.Adjacency);
                mapView.FocusOn(player.Id);
            }
            else
            {
                ScreenUIFactory.CreateText(canvas.transform, "MapUnavailable", "地図データを読み込めませんでした",
                    new Vector2(-300.0f, -38.0f), new Vector2(1260.0f, 80.0f), 30, TextAnchor.MiddleCenter);
            }

            UpdateTurnDisplay(gameManager, player);
            SelectMunicipality(player.Id);
        }

        private void BuildTopBar(Transform parent, GameManager gameManager)
        {
            ScreenUIFactory.CreateText(parent, "GameTitle", "TOKYO DOMINION",
                new Vector2(-690.0f, 497.0f), new Vector2(520.0f, 60.0f), 34, TextAnchor.MiddleLeft, true);
            turnText = ScreenUIFactory.CreateText(parent, "TurnValue", string.Empty,
                new Vector2(-230.0f, 497.0f), new Vector2(360.0f, 60.0f), 32, TextAnchor.MiddleCenter, true);
            playerText = ScreenUIFactory.CreateText(parent, "PlayerName", string.Empty,
                new Vector2(220.0f, 497.0f), new Vector2(540.0f, 60.0f), 32, TextAnchor.MiddleCenter, true);

            string mapSource = gameManager.MapShapes?.Source;
            if (!string.IsNullOrEmpty(mapSource))
            {
                ScreenUIFactory.CreateText(parent, "MapSource", $"地図: {mapSource}",
                    new Vector2(700.0f, 497.0f), new Vector2(480.0f, 60.0f), 16, TextAnchor.MiddleRight);
            }
        }

        private void BuildInformationPanel(Transform parent, GameManager gameManager)
        {
            Image panel = ScreenUIFactory.CreatePanel(parent, "InformationPanel",
                new Vector2(650.0f, -38.0f), new Vector2(560.0f, 950.0f));
            Transform panelTransform = panel.transform;

            ScreenUIFactory.CreateText(panelTransform, "InformationCaption", "自治体情報（地図をタップ）",
                new Vector2(0.0f, 438.0f), new Vector2(520.0f, 40.0f), 20, TextAnchor.MiddleCenter);
            selectedNameText = ScreenUIFactory.CreateText(panelTransform, "SelectedName", string.Empty,
                new Vector2(0.0f, 388.0f), new Vector2(520.0f, 60.0f), 40, TextAnchor.MiddleCenter, true);
            selectedSummaryText = ScreenUIFactory.CreateText(panelTransform, "SelectedSummary", string.Empty,
                new Vector2(0.0f, 330.0f), new Vector2(520.0f, 50.0f), 24, TextAnchor.MiddleCenter);
            relationText = ScreenUIFactory.CreateText(panelTransform, "Relation", string.Empty,
                new Vector2(0.0f, 272.0f), new Vector2(520.0f, 70.0f), 26, TextAnchor.MiddleCenter, true);
            statsText = ScreenUIFactory.CreateText(panelTransform, "SelectedStats", string.Empty,
                new Vector2(0.0f, 100.0f), new Vector2(440.0f, 260.0f), 24, TextAnchor.UpperLeft);
            neighborsText = ScreenUIFactory.CreateText(panelTransform, "Neighbors", string.Empty,
                new Vector2(0.0f, -95.0f), new Vector2(520.0f, 170.0f), 20, TextAnchor.UpperLeft);

            ScreenUIFactory.CreateButton(panelTransform, "自分の自治体を表示", new Vector2(0.0f, -245.0f),
                new Vector2(440.0f, 66.0f), ShowPlayerMunicipality);
            ScreenUIFactory.CreateButton(panelTransform, "ターンを進める", new Vector2(0.0f, -330.0f),
                new Vector2(440.0f, 80.0f), AdvanceTurn);
            ScreenUIFactory.CreateButton(panelTransform, "タイトルへ戻る", new Vector2(0.0f, -415.0f),
                new Vector2(440.0f, 66.0f), gameManager.ReturnToTitle);
        }

        private void AdvanceTurn()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.AdvanceTurn())
            {
                Debug.LogError("Could not advance the turn because no game is active.");
                return;
            }

            UpdateTurnDisplay(gameManager, null);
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

        private void UpdateTurnDisplay(GameManager gameManager, MunicipalityData player)
        {
            if (player == null && !gameManager.TryGetPlayerMunicipality(out player))
            {
                Debug.LogError("Player municipality could not be found.");
                return;
            }

            turnText.text = $"ターン {gameManager.CurrentTurn}";
            playerText.text = $"プレイヤー: {player.Name}";
        }

        private void ShowMunicipality(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            MunicipalityData municipality = null;
            if (gameManager == null || municipalityId == null ||
                !gameManager.Municipalities.TryGetById(municipalityId, out municipality))
            {
                selectedNameText.text = "未選択";
                selectedSummaryText.text = string.Empty;
                relationText.text = string.Empty;
                statsText.text = string.Empty;
                neighborsText.text = string.Empty;
                return;
            }

            selectedNameText.text = municipality.Name;
            selectedSummaryText.text =
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)} / " +
                $"{MunicipalityLabels.GetTypeLabel(municipality.Type)}　人口 {municipality.Population:N0}人";
            relationText.text = DescribeRelation(gameManager, municipality.Id);
            statsText.text =
                $"資金　　　{municipality.Finance:N0}\n" +
                $"経済　　　{municipality.Economy:0}\n" +
                $"産業　　　{municipality.Industry:0}\n" +
                $"インフラ　{municipality.Infrastructure:0}\n" +
                $"治安　　　{municipality.Security:0}\n" +
                $"軍事　　　{municipality.Military:0}\n" +
                $"外交　　　{municipality.Diplomacy:0}\n" +
                $"安定　　　{municipality.Stability:0}";
            neighborsText.text = DescribeNeighbors(gameManager, municipality.Id);
        }

        private static string DescribeRelation(GameManager gameManager, string municipalityId)
        {
            string playerId = gameManager.PlayerMunicipalityId;
            Color color = TokyoMapView.GetRelationColor(municipalityId, playerId, gameManager.Adjacency);
            string label;
            if (municipalityId == playerId)
            {
                label = "あなたの自治体";
            }
            else if (gameManager.Adjacency != null &&
                     gameManager.Adjacency.TryGetLink(playerId, municipalityId, out AdjacencyLink link))
            {
                label = link.IsSea ? $"海路で隣接\n<size=18>{link.Route}</size>" : "陸で隣接";
            }
            else
            {
                label = "隣接していません";
            }

            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{label}</color>";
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
