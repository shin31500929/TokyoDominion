using System;
using System.Collections.Generic;

namespace TokyoDominion.Economy
{
    /// <summary>What a local ability (ご当地の特殊能力) changes for its whole faction.</summary>
    public enum LocalAbilityKind
    {
        /// <summary>More strength in attack and in defence.</summary>
        Strength,
        Attack,
        Defense,

        /// <summary>Points added to the win chance when attacking, and taken from the enemy's when defending.</summary>
        WinChance,

        /// <summary>Bad events on the way to a battle hurt less.</summary>
        BadEvents,

        /// <summary>Troops recover every turn.</summary>
        Recovery,
        PolicyCost,
        RecruitCost,

        /// <summary>Fewer losses from a failed invasion and the counterattack after it.</summary>
        DefeatLosses,

        /// <summary>Fewer troops lost to the cost of governing (統治コスト).</summary>
        GoverningCost,
    }

    /// <summary>
    /// What is special about one municipality: an ability that works for its whole faction while it is the
    /// capital, and a policy that only it can carry out. Both rest on real public figures.
    /// </summary>
    public sealed class LocalSpecialty
    {
        internal LocalSpecialty(string municipalityId, string abilityName, LocalAbilityKind ability, float abilityAmount,
            string rank, string basis, PolicyDefinition policy, float policyStrength, string factLabel, string fact,
            string factComment)
        {
            MunicipalityId = municipalityId;
            AbilityName = abilityName;
            Ability = ability;
            AbilityAmount = abilityAmount;
            Rank = rank;
            Basis = basis;
            Policy = policy;
            PolicyStrength = policyStrength;
            FactLabel = factLabel;
            Fact = fact;
            FactComment = factComment;
        }

        public string MunicipalityId { get; }
        public string AbilityName { get; }
        public LocalAbilityKind Ability { get; }

        /// <summary>The ability's size at an industry rating of 50, e.g. 0.08 for 8%.</summary>
        public float AbilityAmount { get; }

        /// <summary>Where the real figure behind the ability ranks, e.g. "23区で1位".</summary>
        public string Rank { get; }

        /// <summary>The real figure behind the ability.</summary>
        public string Basis { get; }

        public PolicyDefinition Policy { get; }

        /// <summary>Strength the policy adds to the troops there, at an industry rating of 50.</summary>
        public float PolicyStrength { get; }

        /// <summary>The policy checked against real figures: what is counted, the result, and a remark.</summary>
        public string FactLabel { get; }
        public string Fact { get; }
        public string FactComment { get; }
    }

    /// <summary>
    /// The municipalities with something special. The sources of the figures are in README.md;
    /// the sizes of the effects are the game's own.
    /// </summary>
    public static class LocalCatalog
    {
        public static readonly IReadOnlyList<LocalSpecialty> All = new[]
        {
            Create("tokyo_chiyoda", "昼の大軍勢", LocalAbilityKind.Defense, 0.15f,
                "都内で1位", "昼間人口は夜間人口の約13.6倍",
                "通勤者にも住民票を", "昼だけ千代田区にいる人たちに、まとめて引っ越してもらいます。", 0.030f, 0.12f,
                "昼だけ増える人", "約83万7,100人", "全員が移り住むと、人口は一気に10倍以上です"),
            Create("tokyo_minato", "富豪の後ろ盾", LocalAbilityKind.PolicyCost, 0.20f,
                "都内で1位", "納税義務者1人当たりの課税対象所得 1,781万円",
                "毎晩 花火大会", "港区の夜空に、毎晩花火を打ち上げます。", 0.012f, 0.08f,
                "1年の打ち上げ", "365夜", "雨の日も風の日も休みません"),
            Create("tokyo_ota", "町工場の意地", LocalAbilityKind.Attack, 0.08f,
                "23区で1位", "製造品出荷額等 6,070億円",
                "町工場で巨大ロボを建造", "町工場の技を集めて、守り神の巨大ロボを造ります。", 0.007f, 0.15f,
                "区民1人当たりの出荷額", "約80万円", "ものづくりの街なら、造れないとは言い切れません"),
            Create("tokyo_setagaya", "九十万の大軍", LocalAbilityKind.Strength, 0.10f,
                "都内で1位", "国勢調査人口 94万3,664人",
                "全区民 大パレード", "すべての区民が並んで、区内を練り歩きます。", 0.006f, 0.10f,
                "4列・1m間隔で並ぶと", "約239km", "先頭が着いても、最後尾はまだ出発できません"),
            Create("tokyo_suginami", "アニメの聖地", LocalAbilityKind.WinChance, 0.05f,
                "全国で1位", "アニメ制作会社 149社",
                "区民全員 アニメに出演", "区民を一人残らず描いた、超大作アニメを作ります。", 0.010f, 0.10f,
                "制作会社1社の受け持ち", "約4,026人", "1社でこの人数を描き分けることになります"),
            Create("tokyo_toshima", "密集陣形", LocalAbilityKind.Defense, 0.08f,
                "都内で1位", "人口密度 1km²に2万3,182人",
                "屋上をぜんぶ庭園に", "区内の屋上という屋上に、苗木を植えます。", 0.008f, 0.08f,
                "区民1人当たりの土地", "約43㎡", "地上に空きがないなら、上に植えるしかありません"),
            Create("tokyo_nerima", "大根の底力", LocalAbilityKind.BadEvents, 0.50f,
                "23区で1位", "農地面積 177.7ha",
                "練馬大根 毎月1本プレゼント", "すべての区民に、練馬大根を毎月1本配ります。", 0.010f, 0.12f,
                "1年に必要な大根", "約916万本", "1年の生産量 約1.4万本の636倍。まったく足りません"),
            Create("tokyo_edogawa", "小松菜の活力", LocalAbilityKind.Recovery, 0.03f,
                "都内で1位", "小松菜の収穫量 2,631トン",
                "小松菜 食べ放題", "区でとれた小松菜を、区民が好きなだけ食べられます。", 0.008f, 0.10f,
                "区民1人が食べられる量", "1日 約10g", "食べ放題のはずが、ほぼひと口です"),
            Create("tokyo_hachioji", "広大な退路", LocalAbilityKind.DefeatLosses, 0.50f,
                "都内の市で1位", "面積 186.38km²",
                "市民全員に秘密基地", "山と森に、市民の数だけ秘密基地を建てます。", 0.008f, 0.10f,
                "市民1人当たりの土地", "約324㎡", "山や道路も含みますが、広さは足ります"),
            Create("tokyo_fuchu", "大工場の補給線", LocalAbilityKind.RecruitCost, 0.20f,
                "都内で1位", "製造品出荷額等 9,636億円",
                "地元製品を全市民に", "府中の工場で作った製品を、市民に配ります。", 0.010f, 0.10f,
                "市民1人当たりの出荷額", "約364万円", "配っても配っても、まだまだ余ります"),
            Create("tokyo_inagi", "鉄壁の治安", LocalAbilityKind.GoverningCost, 0.50f,
                "都内の市で最少", "刑法犯の認知件数 人口千人当たり約4.1件",
                "防犯灯で夜も真昼に", "街じゅうを防犯灯で照らし、夜をなくします。", 0.010f, 0.08f,
                "1日に起きる刑法犯", "約1件", "もともと少ないので、ほとんど飾りです"),
            Create("tokyo_okutama", "山の砦", LocalAbilityKind.Defense, 0.25f,
                "都内で1位", "住める土地以外が面積の94%",
                "移住者に山をプレゼント", "引っ越してきた人に、山を1つずつ贈ります。", 0.050f, 0.15f,
                "町民1人当たりの山林など", "約5.2ha", "東京ドーム1個分より広い山が手に入ります"),
        };

        private static readonly Dictionary<string, LocalSpecialty> ById = Index();

        /// <summary>The municipality's specialty, or null when it has none.</summary>
        public static LocalSpecialty Find(string municipalityId)
        {
            return municipalityId != null && ById.TryGetValue(municipalityId, out LocalSpecialty specialty)
                ? specialty
                : null;
        }

        private static LocalSpecialty Create(string municipalityId, string abilityName, LocalAbilityKind ability,
            float abilityAmount, string rank, string basis, string policyName, string policyDescription,
            float populationRate, float policyStrength, string factLabel, string fact, string factComment)
        {
            var policy = new PolicyDefinition("local_" + municipalityId, PolicyCategory.Local, policyName,
                policyDescription, LocalBalance.PolicyCostRate, populationRate);
            return new LocalSpecialty(municipalityId, abilityName, ability, abilityAmount, rank, basis, policy,
                policyStrength, factLabel, fact, factComment);
        }

        private static Dictionary<string, LocalSpecialty> Index()
        {
            var index = new Dictionary<string, LocalSpecialty>(StringComparer.Ordinal);
            foreach (LocalSpecialty specialty in All)
            {
                index.Add(specialty.MunicipalityId, specialty);
            }

            return index;
        }
    }
}
