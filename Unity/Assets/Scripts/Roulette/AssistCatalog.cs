using System.Collections.Generic;

namespace TokyoDominion.Roulette
{
    /// <summary>How good a slot of the special assist roulette is.</summary>
    public enum AssistGrade
    {
        Miss,
        Small,
        Medium,
        Large,
    }

    public enum AssistKind
    {
        None,

        /// <summary>Money, as a share of the faction's annual budget.</summary>
        Money,

        /// <summary>Troops at the capital, even beyond its cap.</summary>
        Troops,

        /// <summary>The capital's 練度.</summary>
        Training,

        /// <summary>The capital's 安定.</summary>
        Stability,

        /// <summary>Every territory's defence is multiplied for some turns.</summary>
        Guard,

        /// <summary>Nobody may invade the faction for some turns, unless it attacks first.</summary>
        Truce,
    }

    /// <summary>How strong a faction is compared with the others, which decides its assist wheel.</summary>
    public enum StrengthTier
    {
        VeryWeak,
        Weak,
        Average,
        Strong,
    }

    public sealed class AssistDefinition
    {
        internal AssistDefinition(string id, AssistGrade grade, AssistKind kind, string name, string shortName,
            float amount, float averageShare = 0.0f, int turns = 0)
        {
            Id = id;
            Grade = grade;
            Kind = kind;
            Name = name;
            ShortName = shortName;
            Amount = amount;
            AverageShare = averageShare;
            Turns = turns;
        }

        public string Id { get; }
        public AssistGrade Grade { get; }
        public AssistKind Kind { get; }
        public string Name { get; }

        /// <summary>The name written on the wheel.</summary>
        public string ShortName { get; }

        /// <summary>A share, points or a multiplier, depending on the kind.</summary>
        public float Amount { get; }

        /// <summary>
        /// Troops only: at least this share of the average municipality's cap arrives, so that help
        /// from outside matters most to the smallest villages.
        /// </summary>
        public float AverageShare { get; }

        /// <summary>How long a guard or a truce lasts.</summary>
        public int Turns { get; }
    }

    public static class AssistCatalog
    {
        public const int SlotCount = 12;

        public static readonly AssistDefinition Miss =
            new AssistDefinition("miss", AssistGrade.Miss, AssistKind.None, "ハズレ", "ハズレ", 0.0f);

        private static readonly AssistDefinition[] Large =
        {
            new AssistDefinition("truce", AssistGrade.Large, AssistKind.Truce, "停戦の仲介", "停戦", 0.0f, 0.0f, 8),
            new AssistDefinition("great_volunteers", AssistGrade.Large, AssistKind.Troops, "義勇兵の大集結", "義勇兵",
                0.60f, 0.25f),
            new AssistDefinition("fortress", AssistGrade.Large, AssistKind.Guard, "鉄壁の守り", "鉄壁", 2.5f, 0.0f, 8),
            new AssistDefinition("special_grant", AssistGrade.Large, AssistKind.Money, "都の特別交付金", "交付金", 0.12f),
        };

        private static readonly AssistDefinition[] Medium =
        {
            new AssistDefinition("reinforcements", AssistGrade.Medium, AssistKind.Troops, "応援部隊の到着", "応援部隊",
                0.30f, 0.10f),
            new AssistDefinition("guard", AssistGrade.Medium, AssistKind.Guard, "守りの強化", "守り強化", 1.4f, 0.0f, 4),
            new AssistDefinition("subsidy", AssistGrade.Medium, AssistKind.Money, "補助金", "補助金", 0.06f),
            new AssistDefinition("advisor", AssistGrade.Medium, AssistKind.Training, "軍事顧問の派遣", "軍事顧問", 6.0f),
        };

        private static readonly AssistDefinition[] Small =
        {
            new AssistDefinition("donation", AssistGrade.Small, AssistKind.Money, "住民の寄付", "寄付", 0.02f),
            new AssistDefinition("volunteers", AssistGrade.Small, AssistKind.Troops, "志願兵", "志願兵", 0.10f, 0.03f),
            new AssistDefinition("cheers", AssistGrade.Small, AssistKind.Stability, "住民の声援", "声援", 4.0f),
        };

        /// <summary>Slots of each grade on a tier's wheel. The weaker the faction, the more strong assists.</summary>
        public static int CountSlots(StrengthTier tier, AssistGrade grade)
        {
            int large;
            int medium;
            int small;
            switch (tier)
            {
                case StrengthTier.VeryWeak: (large, medium, small) = (6, 3, 1); break;
                case StrengthTier.Weak: (large, medium, small) = (3, 4, 2); break;
                case StrengthTier.Average: (large, medium, small) = (2, 3, 3); break;
                default: (large, medium, small) = (1, 2, 3); break;
            }

            switch (grade)
            {
                case AssistGrade.Large: return large;
                case AssistGrade.Medium: return medium;
                case AssistGrade.Small: return small;
                default: return SlotCount - large - medium - small;
            }
        }

        /// <summary>
        /// The wheel of a tier, clockwise from the top, with each grade spread around it.
        /// <paramref name="variant"/> changes which assists of a grade take part.
        /// </summary>
        public static IReadOnlyList<AssistDefinition> BuildWheel(StrengthTier tier, int variant)
        {
            var ordered = new List<AssistDefinition>(SlotCount);
            AddSlots(ordered, Large, CountSlots(tier, AssistGrade.Large), variant);
            AddSlots(ordered, Medium, CountSlots(tier, AssistGrade.Medium), variant);
            AddSlots(ordered, Small, CountSlots(tier, AssistGrade.Small), variant);
            AddSlots(ordered, new[] { Miss }, CountSlots(tier, AssistGrade.Miss), 0);

            // Taking every fifth slot visits all twelve, and keeps slots of one grade apart.
            const int step = 5;
            var wheel = new AssistDefinition[SlotCount];
            for (int index = 0; index < SlotCount; index++)
            {
                wheel[index * step % SlotCount] = ordered[index];
            }

            return wheel;
        }

        private static void AddSlots(List<AssistDefinition> slots, AssistDefinition[] choices, int count, int variant)
        {
            for (int index = 0; index < count; index++)
            {
                slots.Add(choices[(index + variant) % choices.Length]);
            }
        }
    }
}
