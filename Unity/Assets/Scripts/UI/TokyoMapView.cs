using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>What the mainland map shows: the content point in the middle, and the zoom.</summary>
    internal readonly struct MapCamera
    {
        public MapCamera(Vector2 center, float zoom)
        {
            Center = center;
            Zoom = zoom;
        }

        public Vector2 Center { get; }
        public float Zoom { get; }

        public bool IsSameAs(MapCamera other)
        {
            return Mathf.Approximately(Zoom, other.Zoom) && (Center - other.Center).sqrMagnitude < 1.0f;
        }

        public static MapCamera Lerp(MapCamera from, MapCamera to, float amount)
        {
            return new MapCamera(Vector2.Lerp(from.Center, to.Center, amount), Mathf.Lerp(from.Zoom, to.Zoom, amount));
        }
    }

    /// <summary>
    /// The map of Tokyo on the game screen: the mainland (wards and Tama) to scale with pan
    /// and zoom, and the 9 island municipalities in a strip below, each at its own scale.
    /// Municipalities are coloured by the faction that rules them and can be tapped; enemy
    /// territories that the player can attack have a teal outline, allies a green one and factions
    /// with a non-aggression pact a yellow one. A number at each faction's capital is its 戦闘力.
    /// </summary>
    public sealed class TokyoMapView : MonoBehaviour
    {
        public static readonly Color SeaColor = new Color(0.020f, 0.024f, 0.052f);
        public static readonly Color PlayerColor = new Color(0.76f, 0.10f, 0.145f);
        public static readonly Color OtherColor = new Color(0.205f, 0.215f, 0.330f);
        public static readonly Color AttackableBorderColor = new Color(0.35f, 0.90f, 0.95f);

        public static readonly Color AllyBorderColor = new Color(0.45f, 0.95f, 0.45f);
        public static readonly Color NonAggressionBorderColor = new Color(0.98f, 0.86f, 0.35f);

        /// <summary>Colours of the other factions once they rule two or more municipalities.</summary>
        private static readonly Color[] FactionPalette =
        {
            new Color(0.52f, 0.78f, 0.66f),
            new Color(0.30f, 0.55f, 0.82f),
            new Color(0.38f, 0.66f, 0.38f),
            new Color(0.62f, 0.42f, 0.78f),
            new Color(0.80f, 0.72f, 0.30f),
            new Color(0.25f, 0.65f, 0.62f),
            new Color(0.78f, 0.52f, 0.74f),
            new Color(0.55f, 0.48f, 0.30f),
            new Color(0.45f, 0.40f, 0.85f),
            new Color(0.66f, 0.62f, 0.58f),
            new Color(0.86f, 0.56f, 0.24f),
            new Color(0.30f, 0.45f, 0.55f),
        };

        private static readonly Color StrengthTextColor = new Color(1.0f, 0.86f, 0.55f);
        private static readonly Color BorderColor = new Color(0.020f, 0.024f, 0.052f);
        private static readonly Color SelectedBorderColor = Color.white;
        private static readonly Color IslandCellColor = UITheme.Card;
        private static readonly Color SelectedIslandCellColor = UITheme.SelectedCard;

        private const float MapPadding = 14.0f;
        private const float MaxZoom = 10.0f;
        private const float BorderWidth = 1.5f;
        private const float SelectedBorderWidth = 4.5f;
        private const float IslandBorderWidth = 1.0f;
        private const float IslandStripHeight = 150.0f;
        private const float IslandCaptionHeight = 26.0f;
        private const float SectionGap = 8.0f;
        private const int LabelFontSize = 20;
        private const int StrengthFontSize = 18;
        private const float FocusShapeSize = 220.0f;

        /// <summary>How much of the map the two sides of a battle fill in the close view.</summary>
        private const float BattleViewShare = 0.5f;

        /// <summary>The same for the view of all the next targets, which can be spread wide.</summary>
        private const float TargetViewShare = 0.74f;
        private const float TargetViewDrop = -30.0f;
        private const float BattleViewDrop = 56.0f;
        private const float MaxBattleZoom = 5.0f;

        private readonly Dictionary<string, MunicipalityShapeGraphic> graphics =
            new Dictionary<string, MunicipalityShapeGraphic>(StringComparer.Ordinal);
        private readonly Dictionary<string, Text> labels = new Dictionary<string, Text>(StringComparer.Ordinal);
        private readonly Dictionary<string, Image> islandCells = new Dictionary<string, Image>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> fillColors = new Dictionary<string, Color>(StringComparer.Ordinal);
        /// <summary>Outlines that mark a municipality's standing with the player.</summary>
        private readonly Dictionary<string, Color> standingBorders = new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>The ruling faction of each municipality as the map shows it now.</summary>
        private readonly Dictionary<string, string> shownOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Each faction's 戦闘力 and where the map shows it: at its capital.</summary>
        private readonly Dictionary<string, FactionStrength> strengths =
            new Dictionary<string, FactionStrength>(StringComparer.Ordinal);
        private readonly List<FactionStrength> strengthOrder = new List<FactionStrength>();
        private readonly Dictionary<string, Text> strengthLabels = new Dictionary<string, Text>(StringComparer.Ordinal);
        private readonly List<Rect> takenLabelAreas = new List<Rect>();

        private MunicipalityMapShapes shapes;
        private MunicipalityManager municipalities;
        private MapPanZoom panZoom;
        private RectTransform mainlandContent;
        private RectTransform labelLayer;
        private GameObject controls;
        private GameObject legend;
        private bool areStrengthsVisible = true;
        private bool isSelectionLit = true;
        private Vector2 mainlandCenter;
        private float pixelsPerKm;
        private string selectedId;
        private string playerId;

        private sealed class FactionStrength
        {
            public string CapitalId;
            public float Value;
            public int Territories;
            public bool IsPlayer;
        }

        /// <summary>Raised with the municipality id when the player taps a municipality.</summary>
        public event Action<string> MunicipalitySelected;

        /// <summary>Raised when the player asks for the 勢力ランキング.</summary>
        public event Action RankingRequested;

        public string SelectedId => selectedId;

        public static TokyoMapView Create(Transform parent, Vector2 position, Vector2 size,
            MunicipalityMapShapes mapShapes, MunicipalityManager municipalityManager)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("TokyoMap", parent, position, size);
            TokyoMapView view = root.AddComponent<TokyoMapView>();
            view.shapes = mapShapes;
            view.municipalities = municipalityManager;
            view.Build(size);
            return view;
        }

        /// <summary>
        /// Colours every municipality by the faction that rules it: the player red, factions
        /// with two or more territories in their own colour, and lone municipalities slate.
        /// </summary>
        public void ShowFactions(MilitarySystem military, EconomySystem economy)
        {
            playerId = economy.Player.Id;
            fillColors.Clear();
            standingBorders.Clear();
            shownOwners.Clear();
            foreach (MunicipalityShape shape in shapes.AllShapes)
            {
                if (!economy.TryGetState(shape.Id, out MunicipalityState state))
                {
                    continue;
                }

                shownOwners[shape.Id] = state.OwnerId;
                fillColors[shape.Id] = GetFactionColor(military, military.GetOwner(state));
                PactKind pact = military.Diplomacy.GetPact(military.PlayerFaction.Id, state.OwnerId);
                if (pact != PactKind.None)
                {
                    standingBorders[shape.Id] = pact == PactKind.Alliance ? AllyBorderColor : NonAggressionBorderColor;
                }
                else if (military.FindBestPlayerSource(state.Id) != null)
                {
                    standingBorders[shape.Id] = AttackableBorderColor;
                }
            }

            strengths.Clear();
            foreach (Faction faction in military.Factions)
            {
                if (faction.IsAlive)
                {
                    strengths[faction.Id] = new FactionStrength
                    {
                        CapitalId = faction.CapitalId,
                        Value = military.GetStrength(faction.Id),
                        Territories = military.CountTerritories(faction.Id),
                        IsPlayer = faction.IsPlayer,
                    };
                }
            }

            RefreshStyles();
        }

        public static Color GetFactionColor(MilitarySystem military, Faction faction)
        {
            return faction != null && (faction.IsPlayer || military.CountTerritories(faction.Id) >= 2)
                ? GetArmyColor(faction)
                : OtherColor;
        }

        /// <summary>
        /// The faction's own colour, however few territories it has: its troops have to stand out
        /// even while its land is still slate.
        /// </summary>
        public static Color GetArmyColor(Faction faction)
        {
            return faction.IsPlayer ? PlayerColor : FactionPalette[faction.Index % FactionPalette.Length];
        }

        // ----- For the invasion animation -----

        /// <summary>Hands municipalities to new rulers on the map only, as a step of a replay.</summary>
        internal void ShowNewOwners(MilitarySystem military, IEnumerable<KeyValuePair<string, string>> newOwners)
        {
            foreach (KeyValuePair<string, string> entry in newOwners)
            {
                shownOwners[entry.Key] = entry.Value;
                standingBorders.Remove(entry.Key);
            }

            // This can also change the colour of both factions' other land, which depends on
            // how many territories they have at this point of the replay.
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string ownerId in shownOwners.Values)
            {
                counts.TryGetValue(ownerId, out int count);
                counts[ownerId] = count + 1;
            }

            foreach (KeyValuePair<string, string> entry in shownOwners)
            {
                fillColors[entry.Key] = military.TryGetFaction(entry.Value, out Faction faction) &&
                                        (faction.IsPlayer || counts[entry.Value] >= 2)
                    ? GetArmyColor(faction)
                    : OtherColor;
            }

            RefreshStyles();
        }

        /// <summary>The buttons lie where the animation puts its own texts.</summary>
        internal void SetControlsVisible(bool visible)
        {
            controls.SetActive(visible);
        }

        /// <summary>Keeps the selected land in its faction's plain colour, so that only its border marks it.</summary>
        internal void SetSelectionLit(bool lit)
        {
            isSelectionLit = lit;
            RefreshStyles();
        }

        /// <summary>Hides the factions' 戦闘力 while other numbers stand in their place.</summary>
        internal void SetStrengthsVisible(bool visible)
        {
            areStrengthsVisible = visible;
            RefreshStyles();
        }

        /// <summary>Shows both factions' 戦闘力 as it was right after a battle, as a step of a replay.</summary>
        internal void ShowStrengthsAfter(BattleResult battle)
        {
            if (strengths.TryGetValue(battle.AttackerFactionId, out FactionStrength attacker))
            {
                attacker.Value = battle.AttackerTotalStrength;
                attacker.Territories += battle.AttackerWon ? 1 + battle.AbsorbedIds.Count
                    : battle.CounterTookSource ? -1 : 0;
                if (battle.Collapse != null)
                {
                    attacker.CapitalId = battle.Collapse.HomeId;
                    attacker.Territories = 1;
                }
            }

            if (battle.AttackerWon)
            {
                strengths.Remove(battle.DefenderFactionId);
            }
            else if (strengths.TryGetValue(battle.DefenderFactionId, out FactionStrength defender))
            {
                defender.Value = battle.DefenderTotalStrength;
                defender.Territories += battle.CounterTookSource ? 1 : 0;
            }

            RefreshStyles();
        }

        internal bool TryGetGraphic(string municipalityId, out MunicipalityShapeGraphic graphic)
        {
            return graphics.TryGetValue(municipalityId, out graphic);
        }

        /// <summary>Where a municipality is on screen now, in this view's own units.</summary>
        internal Vector2 GetPosition(string municipalityId)
        {
            MunicipalityShapeGraphic graphic = graphics[municipalityId];
            return ToView(graphic, graphic.Shape.IsMainland
                ? graphic.Shape.LabelPoint
                : graphic.Shape.Bounds.Center);
        }

        /// <summary>The shorter side of a municipality's area on screen now, in this view's own units.</summary>
        internal float GetShownSize(string municipalityId)
        {
            MunicipalityShapeGraphic graphic = graphics[municipalityId];
            MapBounds bounds = graphic.Shape.Bounds;
            Vector2 low = ToView(graphic, new Vector2(bounds.XMin, bounds.YMin));
            Vector2 high = ToView(graphic, new Vector2(bounds.XMax, bounds.YMax));
            return Mathf.Min(Mathf.Abs(high.x - low.x), Mathf.Abs(high.y - low.y));
        }

        private Vector2 ToView(MunicipalityShapeGraphic graphic, Vector2 mapPoint)
        {
            return transform.InverseTransformPoint(graphic.transform.TransformPoint(graphic.MapToLocal(mapPoint)));
        }

        internal MapCamera CurrentCamera
        {
            get => new MapCamera(panZoom.ViewCenter, panZoom.Zoom);
            set => panZoom.SetView(value.Center, value.Zoom);
        }

        internal MapCamera WholeMainlandCamera => new MapCamera(Vector2.zero, panZoom.MinZoom);

        /// <summary>
        /// A close view of some mainland municipalities. An island has its own frame below the
        /// mainland, so a battle there is shown with the whole map.
        /// </summary>
        internal MapCamera GetCameraFor(params string[] ids)
        {
            return GetCameraFor(ids, BattleViewShare, BattleViewDrop);
        }

        /// <summary>
        /// The closest view of everything that can be attacked. The islands are always in sight in
        /// their own frame, so only the mainland counts.
        /// </summary>
        internal MapCamera GetCameraForTargets(List<string> ids)
        {
            string[] mainlandIds = ids.FindAll(id => graphics[id].Shape.IsMainland).ToArray();
            return mainlandIds.Length == 0 ? WholeMainlandCamera : GetCameraFor(mainlandIds, TargetViewShare, TargetViewDrop);
        }

        private MapCamera GetCameraFor(string[] ids, float viewShare, float drop)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (string id in ids)
            {
                MunicipalityShape shape = graphics[id].Shape;
                if (!shape.IsMainland)
                {
                    return WholeMainlandCamera;
                }

                min = new Vector2(Mathf.Min(min.x, shape.Bounds.XMin), Mathf.Min(min.y, shape.Bounds.YMin));
                max = new Vector2(Mathf.Max(max.x, shape.Bounds.XMax), Mathf.Max(max.y, shape.Bounds.YMax));
            }

            Vector2 area = (max - min) * pixelsPerKm;
            Vector2 viewport = ((RectTransform)panZoom.transform).rect.size * viewShare;
            float zoom = Mathf.Min(viewport.x / Mathf.Max(1.0f, area.x), viewport.y / Mathf.Max(1.0f, area.y));
            zoom = Mathf.Clamp(zoom, panZoom.MinZoom, MaxBattleZoom);
            // Off the middle, clear of the VS bar at the top or the caption at the bottom.
            return new MapCamera(((min + max) * 0.5f - mainlandCenter) * pixelsPerKm +
                                 new Vector2(0.0f, drop / zoom), zoom);
        }

        public void Select(string municipalityId)
        {
            selectedId = graphics.ContainsKey(municipalityId ?? string.Empty) ? municipalityId : null;
            if (selectedId != null && graphics[selectedId].Shape.IsMainland)
            {
                // Draw the selected outline above its neighbours.
                graphics[selectedId].transform.SetAsLastSibling();
            }

            RefreshStyles();
            MunicipalitySelected?.Invoke(selectedId);
        }

        /// <summary>Centres the mainland map on a municipality, zoomed so that it is easy to tap.</summary>
        public void FocusOn(string municipalityId)
        {
            if (panZoom == null || !shapes.TryGetShape(municipalityId, out MunicipalityShape shape) ||
                !shape.IsMainland)
            {
                ShowWholeMainland();
                return;
            }

            float shapeSize = Mathf.Max(shape.Bounds.Width, shape.Bounds.Height) * pixelsPerKm;
            float zoom = Mathf.Clamp(FocusShapeSize / Mathf.Max(1.0f, shapeSize), panZoom.MinZoom, 4.0f);
            panZoom.SetView((shape.Bounds.Center - mainlandCenter) * pixelsPerKm, zoom);
        }

        public void ShowWholeMainland()
        {
            panZoom?.SetView(Vector2.zero, panZoom.MinZoom);
        }

        private void Build(Vector2 size)
        {
            float mainlandHeight = size.y - IslandStripHeight - SectionGap;
            BuildMainland(new Vector2(0.0f, (size.y - mainlandHeight) * 0.5f), new Vector2(size.x, mainlandHeight));
            BuildIslandStrip(new Vector2(0.0f, (IslandStripHeight - size.y) * 0.5f),
                new Vector2(size.x, IslandStripHeight));
        }

        private void BuildMainland(Vector2 position, Vector2 size)
        {
            Image viewportImage = ScreenUIFactory.CreateImage(transform, "MainlandViewport", position, size,
                SeaColor, true);
            GameObject viewport = viewportImage.gameObject;
            viewport.AddComponent<RectMask2D>();

            MapBounds bounds = shapes.MainlandBounds;
            mainlandCenter = bounds.Center;
            pixelsPerKm = Mathf.Min((size.x - MapPadding * 2.0f) / bounds.Width,
                (size.y - MapPadding * 2.0f) / bounds.Height);

            mainlandContent = ScreenUIFactory.CreateRectObject("MainlandContent", viewport.transform, Vector2.zero,
                new Vector2(bounds.Width, bounds.Height) * pixelsPerKm).GetComponent<RectTransform>();

            RectTransform shapeLayer = ScreenUIFactory.CreateRectObject("Municipalities", mainlandContent,
                Vector2.zero, Vector2.zero).GetComponent<RectTransform>();
            ScreenUIFactory.Stretch(shapeLayer);
            labelLayer = ScreenUIFactory.CreateRectObject("Labels", mainlandContent, Vector2.zero, Vector2.zero)
                .GetComponent<RectTransform>();
            ScreenUIFactory.Stretch(labelLayer);

            foreach (MunicipalityShape shape in shapes.GetByArea(MunicipalityShape.AreaMainland))
            {
                MunicipalityShapeGraphic graphic = CreateShapeGraphic(shapeLayer, shape, mainlandCenter, pixelsPerKm);
                ScreenUIFactory.Stretch(graphic.rectTransform);
                graphic.Clicked += Select;

                if (municipalities.TryGetById(shape.Id, out MunicipalityData municipality))
                {
                    Text label = ScreenUIFactory.CreateText(labelLayer, shape.Id + "Label", municipality.Name,
                        (shape.LabelPoint - mainlandCenter) * pixelsPerKm, new Vector2(240.0f, 40.0f),
                        LabelFontSize, TextAnchor.MiddleCenter, true);
                    label.raycastTarget = false;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Outline outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.85f);
                    outline.effectDistance = new Vector2(1.5f, -1.5f);
                    labels[shape.Id] = label;

                    Text strength = ScreenUIFactory.CreateText(labelLayer, shape.Id + "Strength", string.Empty,
                        (shape.LabelPoint - mainlandCenter) * pixelsPerKm, new Vector2(160.0f, 30.0f),
                        StrengthFontSize, TextAnchor.MiddleCenter, true);
                    strength.raycastTarget = false;
                    strength.color = StrengthTextColor;
                    Outline strengthOutline = strength.gameObject.AddComponent<Outline>();
                    strengthOutline.effectColor = outline.effectColor;
                    strengthOutline.effectDistance = outline.effectDistance;
                    strengthLabels[shape.Id] = strength;
                }
            }

            panZoom = viewport.AddComponent<MapPanZoom>();
            panZoom.Initialize(mainlandContent, 1.0f, MaxZoom);
            panZoom.ZoomChanged += _ => RefreshStyles();

            controls = ScreenUIFactory.CreateRectObject("MapControls", viewport.transform, Vector2.zero, size);
            BuildMapControls(controls.transform, size);
            BuildLegend(controls.transform, size);
            ScreenUIFactory.CreateFrame(viewport.transform, "MapFrame", Vector2.zero, size);
        }

        private void BuildMapControls(Transform parent, Vector2 size)
        {
            const float height = 76.0f;
            const float gap = 8.0f;
            float y = -size.y * 0.5f + height * 0.5f + 12.0f;
            // In a row along the bottom, where the map shows the sea.
            float right = size.x * 0.5f - 12.0f;
            CreateMapButton("＋", ref right, y, 84.0f, () => panZoom.ZoomAroundCenter(1.5f), 34);
            CreateMapButton("－", ref right, y, 84.0f, () => panZoom.ZoomAroundCenter(1.0f / 1.5f), 34);
            CreateMapButton("全体", ref right, y, 96.0f, ShowWholeMainland, 26);
            ScreenUIFactory.CreateButton(parent, "ランキング",
                new Vector2(size.x * 0.5f - 92.0f, size.y * 0.5f - height * 0.5f - 12.0f), new Vector2(160.0f, height),
                () => RankingRequested?.Invoke(), 24);
            ScreenUIFactory.CreateButton(parent, "凡例", new Vector2(-size.x * 0.5f + 60.0f, y),
                new Vector2(96.0f, height), () => legend.SetActive(!legend.activeSelf), 26);

            void CreateMapButton(string label, ref float rightEdge, float centerY, float width,
                UnityEngine.Events.UnityAction action, int fontSize)
            {
                ScreenUIFactory.CreateButton(parent, label, new Vector2(rightEdge - width * 0.5f, centerY),
                    new Vector2(width, height), action, fontSize);
                rightEdge -= width + gap;
            }
        }

        /// <summary>What the colours mean, above the 凡例 button that opens and closes it.</summary>
        private void BuildLegend(Transform parent, Vector2 size)
        {
            var entries = new[]
            {
                (PlayerColor, "自勢力"),
                (FactionPalette[1], "他の勢力"),
                (OtherColor, "独立自治体"),
                (AttackableBorderColor, "侵攻できる"),
                (AllyBorderColor, "同盟"),
                (NonAggressionBorderColor, "不可侵条約"),
            };

            var legendSize = new Vector2(210.0f, 36.0f * (entries.Length + 1) + 20.0f);
            Image card = ScreenUIFactory.CreateCard(parent, "Legend",
                new Vector2(-size.x * 0.5f + legendSize.x * 0.5f + 12.0f, -size.y * 0.5f + legendSize.y * 0.5f + 96.0f),
                legendSize, UITheme.Card);
            legend = card.gameObject;
            legend.SetActive(false);
            float y = legendSize.y * 0.5f - 28.0f;
            foreach ((Color color, string label) in entries)
            {
                ScreenUIFactory.CreateImage(card.transform, label + "Swatch", new Vector2(-75.0f, y),
                    new Vector2(24.0f, 24.0f), color);
                Text text = ScreenUIFactory.CreateText(card.transform, label + "Text", label,
                    new Vector2(25.0f, y), new Vector2(150.0f, 34.0f), 20, TextAnchor.MiddleLeft);
                text.raycastTarget = false;
                y -= 36.0f;
            }

            Text number = ScreenUIFactory.CreateText(card.transform, "StrengthSwatch", "123", new Vector2(-75.0f, y),
                new Vector2(50.0f, 34.0f), StrengthFontSize, TextAnchor.MiddleCenter, true);
            number.color = StrengthTextColor;
            ScreenUIFactory.CreateText(card.transform, "StrengthText", "勢力の戦闘力", new Vector2(25.0f, y),
                new Vector2(150.0f, 34.0f), 20, TextAnchor.MiddleLeft);
        }

        private void BuildIslandStrip(Vector2 position, Vector2 size)
        {
            Image strip = ScreenUIFactory.CreatePanel(transform, "IslandStrip", position, size);
            Text caption = ScreenUIFactory.CreateText(strip.transform, "IslandCaption",
                "島部（縮尺は島ごと。港区の竹芝桟橋と航路で結ばれています）",
                new Vector2(8.0f, (size.y - IslandCaptionHeight) * 0.5f - 2.0f), new Vector2(size.x - 44.0f, IslandCaptionHeight),
                18, TextAnchor.MiddleLeft);
            caption.raycastTarget = false;

            List<MunicipalityShape> islands = shapes.GetByArea(MunicipalityShape.AreaIslands);
            if (islands.Count == 0)
            {
                return;
            }

            const float cellGap = 8.0f;
            float cellWidth = (size.x - cellGap * (islands.Count + 1)) / islands.Count;
            float cellHeight = size.y - IslandCaptionHeight - cellGap;
            float cellY = -IslandCaptionHeight * 0.5f;
            float x = -size.x * 0.5f + cellGap + cellWidth * 0.5f;
            foreach (MunicipalityShape shape in islands)
            {
                string municipalityId = shape.Id;
                municipalities.TryGetById(municipalityId, out MunicipalityData municipality);

                Image cell = ScreenUIFactory.CreateCard(strip.transform, municipalityId + "Cell",
                    new Vector2(x, cellY), new Vector2(cellWidth, cellHeight), IslandCellColor);
                cell.raycastTarget = true;
                GameObject cellObject = cell.gameObject;
                Button button = cellObject.AddComponent<Button>();
                button.targetGraphic = cell;
                ScreenUIFactory.SetTints(button);
                button.onClick.AddListener(() => Select(municipalityId));
                islandCells[municipalityId] = cell;

                Text name = ScreenUIFactory.CreateText(cellObject.transform, municipalityId + "Name",
                    municipality != null ? municipality.Name : municipalityId,
                    new Vector2(0.0f, cellHeight * 0.5f - 18.0f), new Vector2(cellWidth, 30.0f), 18,
                    TextAnchor.MiddleCenter, true);
                name.raycastTarget = false;

                var shapeArea = new Vector2(cellWidth - 16.0f, cellHeight - 48.0f);
                float scale = Mathf.Min(shapeArea.x / shape.Bounds.Width, shapeArea.y / shape.Bounds.Height);
                GameObject shapeObject = ScreenUIFactory.CreateRectObject(municipalityId + "Shape", cellObject.transform,
                    new Vector2(0.0f, -16.0f), shapeArea);
                MunicipalityShapeGraphic graphic = AddShapeGraphic(shapeObject, shape, shape.Bounds.Center, scale);
                graphic.raycastTarget = false;
                x += cellWidth + cellGap;
            }
        }

        private MunicipalityShapeGraphic CreateShapeGraphic(Transform parent, MunicipalityShape shape, Vector2 center,
            float scale)
        {
            GameObject shapeObject = ScreenUIFactory.CreateRectObject(shape.Id + "Shape", parent, Vector2.zero,
                Vector2.zero);
            return AddShapeGraphic(shapeObject, shape, center, scale);
        }

        private MunicipalityShapeGraphic AddShapeGraphic(GameObject shapeObject, MunicipalityShape shape, Vector2 center,
            float scale)
        {
            MunicipalityShapeGraphic graphic = shapeObject.AddComponent<MunicipalityShapeGraphic>();
            graphic.Setup(shape, center, scale);
            graphics[shape.Id] = graphic;
            return graphic;
        }

        private void RefreshStyles()
        {
            float zoom = panZoom == null ? 1.0f : panZoom.Zoom;
            foreach (KeyValuePair<string, MunicipalityShapeGraphic> entry in graphics)
            {
                bool selected = entry.Key == selectedId;
                Color fill = fillColors.TryGetValue(entry.Key, out Color relationColor) ? relationColor : OtherColor;
                if (selected && isSelectionLit)
                {
                    fill = Color.Lerp(fill, Color.white, 0.25f);
                }

                bool mainland = entry.Value.Shape.IsMainland;
                float width = mainland
                    ? (selected ? SelectedBorderWidth : BorderWidth) / zoom
                    : (selected ? SelectedBorderWidth * 0.5f : IslandBorderWidth);
                Color border = BorderColor;
                if (selected)
                {
                    border = SelectedBorderColor;
                }
                else if (standingBorders.TryGetValue(entry.Key, out Color standing))
                {
                    border = standing;
                    width = mainland ? SelectedBorderWidth * 0.6f / zoom : SelectedBorderWidth * 0.4f;
                }

                entry.Value.SetStyle(fill, border, width);

                if (islandCells.TryGetValue(entry.Key, out Image cell))
                {
                    cell.color = selected ? SelectedIslandCellColor : IslandCellColor;
                }
            }

            RefreshLabels(zoom);
        }

        private void RefreshLabels(float zoom)
        {
            takenLabelAreas.Clear();
            foreach (KeyValuePair<string, Text> entry in labels)
            {
                Text label = entry.Value;
                // Keep the label the same size on screen at any zoom.
                label.rectTransform.localScale = new Vector3(1.0f / zoom, 1.0f / zoom, 1.0f);

                bool visible = entry.Key == selectedId || entry.Key == playerId;
                if (!visible && shapes.TryGetShape(entry.Key, out MunicipalityShape shape))
                {
                    float shapeWidth = shape.Bounds.Width * pixelsPerKm * zoom;
                    float shapeHeight = shape.Bounds.Height * pixelsPerKm * zoom;
                    visible = shapeWidth >= GetNameWidth(label) && shapeHeight >= LabelFontSize * 1.6f;
                }

                label.enabled = visible;
                if (visible)
                {
                    takenLabelAreas.Add(GetLabelArea(entry.Key, zoom, 0.0f, GetNameWidth(label), LabelFontSize));
                }
            }

            RefreshStrengthLabels(zoom);
        }

        /// <summary>
        /// Puts each faction's 戦闘力 below its capital's name. Where they would overlap, the player and
        /// the larger factions come first; the others appear when the map is zoomed in.
        /// </summary>
        private void RefreshStrengthLabels(float zoom)
        {
            foreach (Text label in strengthLabels.Values)
            {
                label.enabled = false;
            }

            if (!areStrengthsVisible)
            {
                return;
            }

            strengthOrder.Clear();
            strengthOrder.AddRange(strengths.Values);
            strengthOrder.Sort((a, b) =>
            {
                int player = b.IsPlayer.CompareTo(a.IsPlayer);
                int territories = b.Territories.CompareTo(a.Territories);
                return player != 0 ? player : territories != 0 ? territories : b.Value.CompareTo(a.Value);
            });
            foreach (FactionStrength strength in strengthOrder)
            {
                // The islands have no room for a number.
                if (strength.CapitalId == null || !strengthLabels.TryGetValue(strength.CapitalId, out Text label))
                {
                    continue;
                }

                // A number alone says little, except on the coloured land of a larger faction.
                bool isNamed = labels[strength.CapitalId].enabled;
                if (!isNamed && strength.Territories < 2)
                {
                    continue;
                }

                string text = $"{strength.Value:N0}";
                float drop = isNamed ? (LabelFontSize + StrengthFontSize) * 0.5f + 3.0f : 0.0f;
                Rect area = GetLabelArea(strength.CapitalId, zoom, drop, text.Length * StrengthFontSize * 0.62f,
                    StrengthFontSize);
                if (!strength.IsPlayer && OverlapsLabel(area))
                {
                    continue;
                }

                takenLabelAreas.Add(area);
                label.text = text;
                label.enabled = true;
                label.rectTransform.localScale = new Vector3(1.0f / zoom, 1.0f / zoom, 1.0f);
                label.rectTransform.anchoredPosition =
                    (shapes.TryGetShape(strength.CapitalId, out MunicipalityShape shape)
                        ? (shape.LabelPoint - mainlandCenter) * pixelsPerKm
                        : Vector2.zero) - new Vector2(0.0f, drop / zoom);
            }
        }

        private static float GetNameWidth(Text label)
        {
            return label.text.Length * LabelFontSize * 1.05f;
        }

        /// <summary>The area of a label at a municipality, in screen-sized units around the map's centre.</summary>
        private Rect GetLabelArea(string municipalityId, float zoom, float drop, float width, float height)
        {
            shapes.TryGetShape(municipalityId, out MunicipalityShape shape);
            Vector2 center = (shape.LabelPoint - mainlandCenter) * (pixelsPerKm * zoom);
            return new Rect(center.x - width * 0.5f, center.y - drop - height * 0.5f, width, height);
        }

        private bool OverlapsLabel(Rect area)
        {
            foreach (Rect taken in takenLabelAreas)
            {
                if (taken.Overlaps(area))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
