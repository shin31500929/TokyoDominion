using System.Collections.Generic;

namespace TokyoDominion.Military
{
    /// <summary>Something that happens on the way to a battle and changes the attack for better or worse.</summary>
    public sealed class BattleEventDefinition
    {
        internal BattleEventDefinition(string name, string shortName, float strengthChange, string description)
        {
            Name = name;
            ShortName = shortName;
            StrengthChange = strengthChange;
            Description = description;
        }

        public string Name { get; }

        /// <summary>Fits on a slice of the wheel.</summary>
        public string ShortName { get; }

        /// <summary>Change of the attack's strength in this battle, e.g. 0.02 for +2%.</summary>
        public float StrengthChange { get; }
        public string Description { get; }
    }

    /// <summary>
    /// The slots of the event roulette that is spun before every invasion. All are equally likely, and
    /// together they favour neither side.
    /// </summary>
    public static class BattleEventCatalog
    {
        private static readonly BattleEventDefinition Calm =
            new BattleEventDefinition("異常なし", "異常なし", 0.0f, "予定どおりに進軍");

        private static readonly BattleEventDefinition[] Slots =
        {
            new BattleEventDefinition("お祭り開催", "お祭り", 0.02f, "地元の祭りで士気が上がった"),
            new BattleEventDefinition("大雪", "大雪", -0.02f, "雪で進軍が遅れた"),
            Calm,
            new BattleEventDefinition("アニメの聖地化", "聖地化", 0.05f, "全国からファンの応援が集まった"),
            new BattleEventDefinition("交通まひ", "交通まひ", -0.02f, "電車が止まり、集合が遅れた"),
            new BattleEventDefinition("快晴", "快晴", 0.02f, "絶好の進軍びより"),
            new BattleEventDefinition("感染症の流行", "感染症", -0.05f, "体調を崩す兵が続出した"),
            Calm,
        };

        public static IReadOnlyList<BattleEventDefinition> Wheel => Slots;
    }
}
