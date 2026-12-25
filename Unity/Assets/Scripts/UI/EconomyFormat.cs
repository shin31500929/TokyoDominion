using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Roulette;
using UnityEngine;

namespace TokyoDominion.UI
{
    /// <summary>Text formats shared by the status bar, the detail panel and the policy panel.</summary>
    internal static class EconomyFormat
    {
        public static readonly Color GainColor = UITheme.Gain;
        public static readonly Color LossColor = UITheme.Loss;

        public static string GetStatLabel(PolicyStat stat)
        {
            switch (stat)
            {
                case PolicyStat.Economy: return "経済";
                case PolicyStat.Industry: return "産業";
                case PolicyStat.Infrastructure: return "インフラ";
                case PolicyStat.Security: return "治安";
                case PolicyStat.Military: return "軍事";
                case PolicyStat.Diplomacy: return "外交";
                case PolicyStat.Stability: return "安定";
                default: return stat.ToString();
            }
        }

        public static string GetCategoryLabel(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Domestic: return "内政";
                case PolicyCategory.Economic: return "経済";
                default: return "ご当地";
            }
        }

        /// <summary>Money in 100 million yen (億円), with 兆円 for very large sums.</summary>
        public static string Money(float oku)
        {
            float absolute = Mathf.Abs(oku);
            if (absolute >= 10000.0f)
            {
                return $"{oku / 10000.0f:0.00}兆円";
            }

            return absolute >= 100.0f ? $"{oku:N0}億円" : $"{oku:0.0}億円";
        }

        public static string Population(int population)
        {
            return population >= 10000 ? $"{population / 10000.0f:0.0}万人" : $"{population:N0}人";
        }

        public static string SignedMoney(float oku)
        {
            return (oku >= 0.0f ? "+" : "−") + Money(Mathf.Abs(oku));
        }

        public static string SignedPeople(int people)
        {
            return (people >= 0 ? "+" : "−") + $"{Mathf.Abs(people):N0}人";
        }

        public static string SignedRating(float value)
        {
            return (value >= 0.0f ? "+" : "−") + $"{Mathf.Abs(value):0.0}";
        }

        /// <summary>A coloured change for the status bar, or "±0" when the value did not change.</summary>
        public static string Delta(string text, float change, float threshold)
        {
            if (Mathf.Abs(change) < threshold)
            {
                return Colored("±0", new Color(0.55f, 0.60f, 0.68f));
            }

            // The text starts with its sign; show it as an arrow instead.
            string arrow = change > 0.0f ? "▲" : "▼";
            return Colored(arrow + text.Substring(1), change > 0.0f ? GainColor : LossColor);
        }

        /// <summary>How far extra money can raise an action's chance, or "" when it is already at its highest.</summary>
        public static string BoostHint(float chance)
        {
            float highest = RouletteBalance.BoostedChance(chance, RouletteBalance.MaxBoost);
            return highest > chance ? Colored($"追加資金で最大{highest * 100.0f:0}%", UITheme.Notice) : string.Empty;
        }

        /// <summary>A chance (0-1) in green, yellow or red.</summary>
        public static string ColoredChance(float chance)
        {
            return Colored(Percent(chance), GetChanceColor(chance));
        }

        public static Color GetChanceColor(float chance)
        {
            return chance >= 0.6f ? GainColor : chance >= 0.3f ? UITheme.Warning : LossColor;
        }

        /// <summary>A share or a chance (0-1) as a whole percentage.</summary>
        public static string Percent(float share)
        {
            return $"{share * 100.0f:0}%";
        }

        /// <summary>A reason for or against success with its points, e.g. "外交力 +12".</summary>
        public static string Factor(AcceptanceFactor factor)
        {
            string points = (factor.Points > 0.0f ? "+" : "−") + $"{Mathf.Abs(factor.Points):0}";
            return $"{factor.Label} {Colored(points, factor.Points > 0.0f ? GainColor : LossColor)}";
        }

        /// <summary>How an action went that can also have part of its effect.</summary>
        public static string PartialHeadline(RouletteRoll roll)
        {
            return roll.Success ? "成功！"
                : !roll.IsPartial ? "失敗…"
                : $"小成功（効果{RouletteBalance.PartialEffect * 100.0f:0}%）";
        }

        /// <summary>A change of strength without its sign, e.g. "5%" or "0.4%".</summary>
        public static string Change(float share)
        {
            return $"{Mathf.Abs(share) * 100.0f:0.#}%";
        }

        public static string Colored(string text, Color color)
        {
            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
        }
    }
}
