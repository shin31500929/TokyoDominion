using TokyoDominion.Economy;

namespace TokyoDominion.UI
{
    /// <summary>Texts for the local abilities and policies, at a municipality's current industry.</summary>
    internal static class LocalFormat
    {
        /// <summary>The ability's effect with its size, e.g. "攻めるときの戦闘力 +11%".</summary>
        public static string DescribeAbility(LocalSpecialty specialty, float industry)
        {
            float amount = LocalBalance.AbilityAmount(specialty, industry) * 100.0f;
            switch (specialty.Ability)
            {
                case LocalAbilityKind.Strength: return $"戦闘力 +{amount:0}%";
                case LocalAbilityKind.Attack: return $"攻めるときの戦闘力 +{amount:0}%";
                case LocalAbilityKind.Defense: return $"守るときの戦闘力 +{amount:0}%";
                case LocalAbilityKind.WinChance: return $"合戦の勝率 +{amount:0}ポイント";
                case LocalAbilityKind.BadEvents: return $"悪いイベントの影響 −{amount:0}%";
                case LocalAbilityKind.Recovery: return $"毎ターン、兵が{amount:0.0}%回復";
                case LocalAbilityKind.PolicyCost: return $"政策の費用 −{amount:0}%";
                case LocalAbilityKind.RecruitCost: return $"部隊編成の費用 −{amount:0}%";
                case LocalAbilityKind.DefeatLosses: return $"侵攻に失敗したときの損害 −{amount:0}%";
                case LocalAbilityKind.GoverningCost: return $"統治コスト −{amount:0}%";
                default: return string.Empty;
            }
        }

        public static string Percent(float share)
        {
            return $"{share * 100.0f:0}%";
        }
    }
}
