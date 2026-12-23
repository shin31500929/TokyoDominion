using TokyoDominion.Military;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The VS bar at the top of a battle: the attacker on the left, the defender on the right, and
    /// both sides' 戦闘力, which runs down as they fight.
    /// </summary>
    internal sealed class BattleScoreboard : MonoBehaviour
    {
        public const float Width = 800.0f;
        public const float Height = 156.0f;

        private const float BarWidth = Width - 48.0f;
        private const float BarHeight = 20.0f;
        private const float BarY = -24.0f;
        private const float SideWidth = BarWidth * 0.5f - 46.0f;

        private static readonly Color NumberColor = new Color(0.96f, 0.94f, 0.93f);

        private static readonly Color VersusColor = new Color(1.0f, 0.24f, 0.25f);

        /// <summary>The two sides meet at the angle of the cut through the logo.</summary>
        private const float SplitTilt = -35.0f;

        private Text title;
        private Side left;
        private Side right;
        private RectTransform split;
        private BattleResult battle;

        /// <summary>The texts and the part of the bar of one army.</summary>
        private sealed class Side
        {
            public Text Name;
            public Text Strength;
            public Text Troops;
            public Image Bar;
        }

        public static BattleScoreboard Create(Transform parent, Vector2 position, Color color)
        {
            Image card = ScreenUIFactory.CreateCard(parent, "BattleScoreboard", position, new Vector2(Width, Height),
                color);
            BattleScoreboard board = card.gameObject.AddComponent<BattleScoreboard>();
            board.Build();
            return board;
        }

        public void Show(BattleResult result, Faction attacker, Faction defender, Faction coalition, string heading)
        {
            battle = result;
            title.text = heading;
            Color attackColor = TokyoMapView.GetArmyColor(attacker);
            Color defenseColor = TokyoMapView.GetArmyColor(defender);
            if (attackColor == defenseColor)
            {
                // The palette is shared, so two factions can have the same colour.
                defenseColor = Color.Lerp(defenseColor, Color.white, 0.45f);
            }

            left.Name.text = attacker.DisplayName;
            left.Troops.text = AddMark($"出撃 {result.AttackingTroops:N0}人{DescribeSupport(result.AttackSupport)}",
                result.IsSurprise, "奇襲");
            left.Bar.color = attackColor;
            right.Name.text = coalition == null ? defender.DisplayName : defender.Name + "連合軍";
            right.Troops.text = AddMark(
                $"守備 {result.DefendingTroops:N0}人{DescribeSupport(result.AllySupport + result.CoalitionSupport)}",
                result.OnHomeGround, "地の利");
            right.Bar.color = defenseColor;
            gameObject.SetActive(true);
            SetProgress(0.0f);
        }

        /// <summary>The strength lent by others, or an empty text for none.</summary>
        private static string DescribeSupport(float support)
        {
            return support >= 0.5f ? $"　援軍 +{support:N0}" : string.Empty;
        }

        /// <summary>Adds a special rule at work to the line, which is then a little smaller to fit.</summary>
        private static string AddMark(string text, bool applies, string mark)
        {
            return applies ? $"<size=17>{text}　{EconomyFormat.Colored(mark, UITheme.Notice)}</size>" : text;
        }

        /// <summary>Replaces the troops with how many were lost, once the battle is decided.</summary>
        public void ShowLosses()
        {
            left.Troops.text = $"損害 {battle.AttackerLosses:N0}人";
            right.Troops.text = $"損害 {battle.DefenderLosses:N0}人";
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Shows how far the fight has worn both sides down, 0 (before it) to 1 (decided).</summary>
        public void SetProgress(float progress)
        {
            float attack = Mathf.Lerp(battle.AttackStrength, battle.AttackStrengthLeft, progress);
            float defense = Mathf.Lerp(battle.DefenseStrength, battle.DefenseStrengthLeft, progress);
            left.Strength.text = $"{attack:N0}";
            right.Strength.text = $"{defense:N0}";
            // The numbers jump a little while they fall.
            bool falling = progress > 0.0f && progress < 1.0f;
            float size = falling ? 1.0f + 0.08f * Mathf.Abs(Mathf.Sin(progress * 34.0f)) : 1.0f;
            left.Strength.rectTransform.localScale = new Vector3(size, size, 1.0f);
            right.Strength.rectTransform.localScale = new Vector3(size, size, 1.0f);

            float share = Mathf.Clamp01(attack / Mathf.Max(0.0001f, attack + defense));
            PlaceBar(left.Bar, -BarWidth * 0.5f, BarWidth * share);
            PlaceBar(right.Bar, -BarWidth * 0.5f + BarWidth * share, BarWidth * (1.0f - share));
            split.anchoredPosition = new Vector2(BarWidth * (share - 0.5f), BarY);
        }

        private static void PlaceBar(Image bar, float start, float width)
        {
            bar.rectTransform.anchoredPosition = new Vector2(start + width * 0.5f, BarY);
            bar.rectTransform.sizeDelta = new Vector2(width, BarHeight);
        }

        private void Build()
        {
            title = ScreenUIFactory.CreateText(transform, "Heading", string.Empty, new Vector2(0.0f, 56.0f),
                new Vector2(BarWidth, 34.0f), 23, TextAnchor.MiddleCenter, true);
            left = CreateSide("Attacker", -1.0f);
            right = CreateSide("Defender", 1.0f);
            Text versus = ScreenUIFactory.CreateText(transform, "Versus", "VS", new Vector2(0.0f, 14.0f),
                new Vector2(80.0f, 46.0f), 34, TextAnchor.MiddleCenter, true);
            versus.color = VersusColor;
            split = ScreenUIFactory.CreateImage(transform, "BarSplit", new Vector2(0.0f, BarY),
                new Vector2(6.0f, BarHeight + 22.0f), Color.white).rectTransform;
            split.localEulerAngles = new Vector3(0.0f, 0.0f, SplitTilt);
            Text caption = ScreenUIFactory.CreateText(transform, "StrengthCaption", "戦闘力", new Vector2(0.0f, -56.0f),
                new Vector2(100.0f, 28.0f), 18, TextAnchor.MiddleCenter);
            caption.color = UITheme.SubtleText;
        }

        private Side CreateSide(string sideName, float direction)
        {
            bool isLeft = direction < 0.0f;
            float center = direction * (BarWidth - SideWidth) * 0.5f;
            var side = new Side
            {
                Name = ScreenUIFactory.CreateText(transform, sideName + "Name", string.Empty,
                    new Vector2(center, 14.0f), new Vector2(SideWidth, 40.0f), 24,
                    isLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, true),
                // Its middle is the point it grows from, so it stays clear of the name.
                Strength = ScreenUIFactory.CreateText(transform, sideName + "Strength", string.Empty,
                    new Vector2(direction * 118.0f, 14.0f), new Vector2(150.0f, 48.0f), 38, TextAnchor.MiddleCenter, true),
                Troops = ScreenUIFactory.CreateText(transform, sideName + "Troops", string.Empty,
                    new Vector2(center, -56.0f), new Vector2(SideWidth, 28.0f), 19,
                    isLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight),
                Bar = ScreenUIFactory.CreateImage(transform, sideName + "Bar", new Vector2(0.0f, BarY),
                    new Vector2(BarWidth, BarHeight), Color.white),
            };
            side.Strength.color = NumberColor;
            side.Strength.horizontalOverflow = HorizontalWrapMode.Overflow;
            side.Troops.color = UITheme.SubtleText;
            return side;
        }
    }
}
