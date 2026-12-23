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
    /// What is special about each of the 62 municipalities. The sources of the figures are in README.md;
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
            Create("tokyo_chuo", "伸び盛りの街", LocalAbilityKind.Recovery, 0.03f,
                "都内で1位", "2020年の国勢調査から人口が8.9%増",
                "歩行者天国を毎日", "中央区の道という道を、毎日歩行者に開放します。", 0.012f, 0.08f,
                "昼にいる人 1人当たりの土地", "約16㎡", "車がいなくなっても、やっぱり混んでいます"),
            Create("tokyo_minato", "富豪の後ろ盾", LocalAbilityKind.PolicyCost, 0.20f,
                "都内で1位", "納税義務者1人当たりの課税対象所得 1,781万円",
                "毎晩 花火大会", "港区の夜空に、毎晩花火を打ち上げます。", 0.012f, 0.08f,
                "1年の打ち上げ", "365夜", "雨の日も風の日も休みません"),
            Create("tokyo_shinjuku", "人の渦", LocalAbilityKind.RecruitCost, 0.20f,
                "23区で1位", "1年間に区外へ引っ越す人が人口の約10.8%",
                "駅で迷わない地図を全員に", "巨大な駅で迷わないよう、昼にいる人全員に地図を配ります。", 0.012f, 0.10f,
                "配る地図", "約79万枚", "地図を受け取る場所で、もう迷いそうです"),
            Create("tokyo_bunkyo", "文の都の静けさ", LocalAbilityKind.GoverningCost, 0.50f,
                "23区で最少", "刑法犯の認知件数 1年に1,329件",
                "区民全員に家庭教師", "働く世代の区民が、残りの区民に勉強を教えます。", 0.010f, 0.08f,
                "先生1人が受け持つ生徒", "約0.6人", "先生のほうが余ってしまいます"),
            Create("tokyo_taito", "下町の結束", LocalAbilityKind.Defense, 0.10f,
                "23区で最小", "面積 10.11km²",
                "毎日が下町のお祭り", "365日、区内のどこかでおみこしを担ぎます。", 0.012f, 0.10f,
                "区民1人当たりの土地", "約48㎡", "全員でおみこしを担ぐと、もう身動きがとれません"),
            Create("tokyo_sumida", "職人の手", LocalAbilityKind.Attack, 0.08f,
                "23区で1位", "1km²当たりの製造品出荷額等 約178億円",
                "スカイツリーをもう1本", "町の職人が総出で、2本目の塔を建てます。", 0.010f, 0.12f,
                "1年間の製造品出荷額等", "2,456億円", "1年分の稼ぎを、まるごと建設費に回します"),
            Create("tokyo_koto", "運河の補給路", LocalAbilityKind.RecruitCost, 0.20f,
                "23区で3位", "製造品出荷額等 3,610億円",
                "運河を渡し船だらけに", "通勤も買い物も、渡し船で行けるようにします。", 0.010f, 0.10f,
                "10人乗りの船で必要な数", "約52,431隻", "区民が一度に乗ると、水面が見えなくなります"),
            Create("tokyo_shinagawa", "一番宿の備え", LocalAbilityKind.BadEvents, 0.50f,
                "東海道で最初の宿場", "江戸の入り口「四宿」の一つ、品川宿",
                "旅人は全員1泊無料", "昼に区の外から来る人にも、宿を無料で用意します。", 0.012f, 0.08f,
                "昼に増える人", "約16万人", "全員が泊まると、布団がまったく足りません"),
            Create("tokyo_meguro", "穏やかな街並み", LocalAbilityKind.GoverningCost, 0.45f,
                "23区で2番目に少ない", "刑法犯の認知件数 人口千人当たり約4.8件",
                "さんまを毎月1匹", "すべての区民に、焼きたてのさんまを毎月配ります。", 0.010f, 0.10f,
                "1年に必要なさんま", "約346万匹", "区内のどこにいても、いい匂いがします"),
            Create("tokyo_ota", "町工場の意地", LocalAbilityKind.Attack, 0.08f,
                "23区で1位", "製造品出荷額等 6,070億円",
                "町工場で巨大ロボを建造", "町工場の技を集めて、守り神の巨大ロボを造ります。", 0.007f, 0.15f,
                "区民1人当たりの出荷額", "約80万円", "ものづくりの街なら、造れないとは言い切れません"),
            Create("tokyo_setagaya", "九十万の大軍", LocalAbilityKind.Strength, 0.10f,
                "都内で1位", "国勢調査人口 94万3,664人",
                "全区民 大パレード", "すべての区民が並んで、区内を練り歩きます。", 0.006f, 0.10f,
                "4列・1m間隔で並ぶと", "約239km", "先頭が着いても、最後尾はまだ出発できません"),
            Create("tokyo_shibuya", "流行の発信力", LocalAbilityKind.PolicyCost, 0.18f,
                "都内で3位", "納税義務者1人当たりの課税対象所得 1,165万円",
                "全部の交差点をスクランブルに", "区内の交差点を、すべてななめに渡れるようにします。", 0.012f, 0.08f,
                "昼の人口密度", "1km²に約3.6万人", "どの交差点も、駅前のような混み具合です"),
            Create("tokyo_nakano", "路地の迷宮", LocalAbilityKind.Defense, 0.08f,
                "都内で2位", "人口密度 1km²に2万2,122人",
                "全区民に趣味の展示室", "集めたお宝を飾る部屋を、1人に1つ用意します。", 0.012f, 0.08f,
                "区民1人当たりの土地", "約45㎡", "展示室を置くと、寝る場所がなくなります"),
            Create("tokyo_suginami", "アニメの聖地", LocalAbilityKind.WinChance, 0.05f,
                "全国で1位", "アニメ制作会社 149社",
                "区民全員 アニメに出演", "区民を一人残らず描いた、超大作アニメを作ります。", 0.010f, 0.10f,
                "制作会社1社の受け持ち", "約4,026人", "1社でこの人数を描き分けることになります"),
            Create("tokyo_toshima", "密集陣形", LocalAbilityKind.Defense, 0.08f,
                "都内で1位", "人口密度 1km²に2万3,182人",
                "屋上をぜんぶ庭園に", "区内の屋上という屋上に、苗木を植えます。", 0.008f, 0.08f,
                "区民1人当たりの土地", "約43㎡", "地上に空きがないなら、上に植えるしかありません"),
            Create("tokyo_kita", "桜の陣", LocalAbilityKind.Strength, 0.08f,
                "江戸からの花見の名所", "徳川吉宗が飛鳥山に植えさせた桜 約1,000本",
                "区民1人に桜を1本", "飛鳥山に続けと、区民の数だけ桜を植えます。", 0.010f, 0.10f,
                "必要な桜", "約36万本", "江戸時代に植えた桜の約355倍です"),
            Create("tokyo_arakawa", "軒先の団結", LocalAbilityKind.Defense, 0.08f,
                "都内で3位", "人口密度 1km²に2万1,405人",
                "路面電車を全部の路地に", "どの家の前にも、路面電車が止まるようにします。", 0.010f, 0.08f,
                "区を正方形にした1辺", "約3.2km", "電車を待つより、歩いたほうが早そうです"),
            Create("tokyo_itabashi", "工場街の火力", LocalAbilityKind.Attack, 0.07f,
                "23区で2位", "製造品出荷額等 3,973億円",
                "全区民に望遠鏡", "夜空も敵の動きも見える望遠鏡を、1人に1台配ります。", 0.008f, 0.12f,
                "区民1人当たりの出荷額", "約68万円", "1人1台でも、おつりがきます"),
            Create("tokyo_nerima", "大根の底力", LocalAbilityKind.BadEvents, 0.50f,
                "23区で1位", "農地面積 177.7ha",
                "練馬大根 毎月1本プレゼント", "すべての区民に、練馬大根を毎月1本配ります。", 0.010f, 0.12f,
                "1年に必要な大根", "約916万本", "1年の生産量 約1.4万本の636倍。まったく足りません"),
            Create("tokyo_adachi", "根を張る人々", LocalAbilityKind.DefeatLosses, 0.50f,
                "23区で最少", "1年間に区外へ引っ越す人が人口の約5.0%",
                "河川敷で全区民運動会", "すべての区民が、河川敷で100m走に挑みます。", 0.008f, 0.12f,
                "8人ずつ30秒おきに走ると", "約30日", "昼も夜も走り続けて、この日数です"),
            Create("tokyo_katsushika", "水郷の守り", LocalAbilityKind.Defense, 0.10f,
                "都内で唯一", "水郷の景観を残す水元公園 約96.7ha",
                "花菖蒲を区民に1本ずつ", "水元公園に咲く花菖蒲を、区民みんなに配ります。", 0.010f, 0.10f,
                "足りない花菖蒲", "約25万本", "公園の約20万本を配っても、半分に届きません"),
            Create("tokyo_edogawa", "小松菜の活力", LocalAbilityKind.Recovery, 0.03f,
                "都内で1位", "小松菜の収穫量 2,631トン",
                "小松菜 食べ放題", "区でとれた小松菜を、区民が好きなだけ食べられます。", 0.008f, 0.10f,
                "区民1人が食べられる量", "1日 約10g", "食べ放題のはずが、ほぼひと口です"),
            Create("tokyo_hachioji", "広大な退路", LocalAbilityKind.DefeatLosses, 0.50f,
                "都内の市で1位", "面積 186.38km²",
                "市民全員に秘密基地", "山と森に、市民の数だけ秘密基地を建てます。", 0.008f, 0.10f,
                "市民1人当たりの土地", "約324㎡", "山や道路も含みますが、広さは足ります"),
            Create("tokyo_tachikawa", "多摩の集結地", LocalAbilityKind.Strength, 0.08f,
                "都内の市で1位", "昼間人口は夜間人口の約1.13倍",
                "モノレールを玄関の前に", "市内のすべての家の前に、駅をつくります。", 0.012f, 0.10f,
                "昼に市内にいる人", "約21万人", "玄関を開けたら、もう満員です"),
            Create("tokyo_musashino", "豊かな後ろ盾", LocalAbilityKind.PolicyCost, 0.18f,
                "都内の市で1位", "納税義務者1人当たりの課税対象所得 616万円",
                "白鳥のボートで通勤", "市民全員に、白鳥の形をした2人乗りボートを貸します。", 0.012f, 0.08f,
                "必要なボート", "約7.5万そう", "池に浮かべると、水面が見えなくなります"),
            Create("tokyo_mitaka", "頼れる働き手", LocalAbilityKind.RecruitCost, 0.18f,
                "都内の市で2番目に低い", "完全失業率 3.4%",
                "全市民に小さな天文台", "市民1人に1つ、星を見るドームを建てます。", 0.010f, 0.10f,
                "市民1人当たりの土地", "約84㎡", "ドームを建てても、まだ寝転ぶ場所があります"),
            Create("tokyo_ome", "山あいの隠れ里", LocalAbilityKind.Defense, 0.15f,
                "都内の市で1位", "住める土地以外が面積の63%",
                "梅の木を1人に10本", "市民みんなで、山も庭も梅の木でいっぱいにします。", 0.012f, 0.10f,
                "梅の木1本当たりの土地", "約77㎡", "意外なことに、本当に植えられそうです"),
            Create("tokyo_fuchu", "大工場の補給線", LocalAbilityKind.RecruitCost, 0.20f,
                "都内で1位", "製造品出荷額等 9,636億円",
                "地元製品を全市民に", "府中の工場で作った製品を、市民に配ります。", 0.010f, 0.10f,
                "市民1人当たりの出荷額", "約364万円", "配っても配っても、まだまだ余ります"),
            Create("tokyo_akishima", "地下水の恵み", LocalAbilityKind.Recovery, 0.03f,
                "昭島市の自慢", "水道水は深層地下水100%",
                "全市民にクジラのぬいぐるみ", "市内で化石が見つかったクジラを、1人に1頭贈ります。", 0.010f, 0.10f,
                "配るクジラ", "約11万頭", "海のない街が、クジラだらけになります"),
            Create("tokyo_chofu", "銀幕の演出", LocalAbilityKind.WinChance, 0.05f,
                "「東洋のハリウッド」と呼ばれた街", "映画・映像関連の事業所 約40社",
                "全市民が主役の映画", "市民1人に1分ずつ、主役の場面をつくります。", 0.012f, 0.10f,
                "上映時間", "約168日", "休まず観ても、約半年かかります"),
            Create("tokyo_machida", "四十万の軍勢", LocalAbilityKind.Strength, 0.09f,
                "都内の市で2位", "国勢調査人口 43万1,079人",
                "市民全員で手をつなぐ日", "すべての市民が手をつなぎ、長い列をつくります。", 0.008f, 0.10f,
                "1人1.5mで並ぶと", "約647km", "市の中には、とても収まりません"),
            Create("tokyo_koganei", "働き盛りの布陣", LocalAbilityKind.Strength, 0.08f,
                "都内の市で1位", "15〜64歳が人口の63.8%",
                "全部の道を桜並木に", "市民が1人1本、道ばたに桜を植えます。", 0.010f, 0.08f,
                "10m間隔で並べると", "約1,261km", "市の外まで、ずっと桜が続きます"),
            Create("tokyo_kodaira", "果実の活力", LocalAbilityKind.Recovery, 0.03f,
                "日本での発祥の地", "ブルーベリーの栽培が始まった街",
                "ブルーベリー 毎日100粒", "市民全員に、ブルーベリーを毎日配ります。", 0.010f, 0.10f,
                "1日に必要な粒", "約1,987万粒", "市内の畑を総動員しても、追いつきません"),
            Create("tokyo_hino", "新選組の剣", LocalAbilityKind.Attack, 0.09f,
                "新選組のふるさと", "副長・土方歳三が生まれ育った地",
                "市民全員が新選組に入隊", "だんだら模様の羽織を、市民みんなで着ます。", 0.010f, 0.15f,
                "10人で1隊にすると", "約19,044隊", "隊長の名前を覚えるだけで、日が暮れます"),
            Create("tokyo_higashimurayama", "国宝の加護", LocalAbilityKind.Defense, 0.12f,
                "都内で唯一の木造の国宝建造物", "1407年に建てられた正福寺地蔵堂",
                "お地蔵さんを1人に1体", "市民の数だけ、お地蔵さんを街に置きます。", 0.010f, 0.10f,
                "1km²当たりのお地蔵さん", "約8,857体", "どこを歩いても、お地蔵さんと目が合います"),
            Create("tokyo_kokubunji", "ロケット発祥の誇り", LocalAbilityKind.Attack, 0.09f,
                "日本初の発射実験", "全長23cmのペンシルロケット",
                "全市民でロケット打ち上げ", "市民が1人1本、ペンシルロケットを飛ばします。", 0.010f, 0.12f,
                "全部を縦につなぐと", "約30km", "宇宙の入り口とされる高度100kmには、まだ届きません"),
            Create("tokyo_kunitachi", "小回りの利く布陣", LocalAbilityKind.WinChance, 0.05f,
                "都内の市で2番目に小さい", "面積 8.15km²",
                "一年中お花見", "季節を問わず、市をまるごと花見の会場にします。", 0.010f, 0.08f,
                "市民1人当たりの席", "約106㎡", "市ごと会場にすれば、ゆったり座れます"),
            Create("tokyo_fussa", "多国籍の助っ人", LocalAbilityKind.RecruitCost, 0.20f,
                "多摩地域で1位（2020年）", "外国人の住民が人口の6%超",
                "毎日が国際まつり", "市に住む人たちの国を、1日に1か国ずつお祝いします。", 0.012f, 0.08f,
                "約60の国と地域を祝うと", "約2か月", "1年で6周できます"),
            Create("tokyo_komae", "小さな街の目配り", LocalAbilityKind.GoverningCost, 0.50f,
                "都内の市で最少", "刑法犯の認知件数 1年に354件",
                "市民全員と文通", "すべての市民が、ほかの市民全員に手紙を書きます。", 0.010f, 0.08f,
                "届く手紙", "約72億通", "郵便受けが、家より大きくなりそうです"),
            Create("tokyo_higashiyamato", "湖畔の備え", LocalAbilityKind.Defense, 0.10f,
                "ダム湖百選", "市の北部に広がる多摩湖（村山貯水池）",
                "市民全員で湖畔マラソン", "すべての市民が、多摩湖のほとりを走ります。", 0.010f, 0.10f,
                "1m間隔で1列に並ぶと", "約84km", "フルマラソンの約2倍の行列です"),
            Create("tokyo_kiyose", "医療の砦", LocalAbilityKind.DefeatLosses, 0.50f,
                "都内の市部平均の約2.4倍", "人口10万人当たりの病床数 2,694.6床",
                "毎週の健康診断", "市民全員が、毎週健康診断を受けます。", 0.010f, 0.10f,
                "1年間の健診", "約396万回", "健診の待ち時間で、体がなまりそうです"),
            Create("tokyo_higashikurume", "湧き水の癒やし", LocalAbilityKind.Recovery, 0.03f,
                "都内で唯一の「平成の名水百選」", "南沢湧水群の湧き水 1日約1万トン",
                "湧き水のお風呂を毎日", "市民全員のお風呂を、湧き水で沸かします。", 0.010f, 0.10f,
                "市民1人が使える湧き水", "1日 約87L", "湯船いっぱいには、少し足りません"),
            Create("tokyo_musashimurayama", "鍛えた健脚", LocalAbilityKind.Attack, 0.08f,
                "都内の市で唯一", "市内の鉄道駅 0駅",
                "1人に1つ マイ駅", "市民全員に、自分の名前の駅を贈ります。", 0.012f, 0.10f,
                "新しくできる駅", "約7.1万駅", "0駅から、一気に世界一です"),
            Create("tokyo_tama", "丘に集う人々", LocalAbilityKind.Strength, 0.07f,
                "昼夜の比は都内の市で3位", "昼間人口 14万6,247人で、夜間人口とほぼ同じ",
                "団地の階段をすべり台に", "丘の街の階段を、全部すべり台に変えます。", 0.012f, 0.08f,
                "1人1分ずつ滑ると", "約102日", "自分の番が来るまでに、季節が変わります"),
            Create("tokyo_inagi", "鉄壁の治安", LocalAbilityKind.GoverningCost, 0.50f,
                "都内の市で最少", "刑法犯の認知件数 人口千人当たり約4.1件",
                "防犯灯で夜も真昼に", "街じゅうを防犯灯で照らし、夜をなくします。", 0.010f, 0.08f,
                "1日に起きる刑法犯", "約1件", "もともと少ないので、ほとんど飾りです"),
            Create("tokyo_hamura", "工場の集中砲火", LocalAbilityKind.Attack, 0.09f,
                "都内で1位", "1km²当たりの製造品出荷額等 約724億円",
                "工場の屋根をチューリップ畑に", "市内の工場の屋根を、花でうめつくします。", 0.012f, 0.12f,
                "市民1人当たりの出荷額", "約1,319万円", "球根代には困りません"),
            Create("tokyo_akiruno", "離れがたい里", LocalAbilityKind.Recovery, 0.03f,
                "都内の市で最少", "1年間に市外へ引っ越す人が人口の約3.1%",
                "川遊び 一年中無料", "真冬でも、川遊びとバーベキューを楽しめます。", 0.012f, 0.08f,
                "市民1人当たりの土地", "約927㎡", "場所は十分ですが、冬の川は冷たいです"),
            Create("tokyo_nishitokyo", "満天の星読み", LocalAbilityKind.WinChance, 0.05f,
                "世界最大級", "多摩六都科学館のプラネタリウム 直径27.5m",
                "星に市民の名前を", "プラネタリウムの星に、市民の名前をつけます。", 0.010f, 0.08f,
                "1人が名づける星", "約675個", "1億4,000万個もあるので、名前が先に尽きます"),
            Create("tokyo_mizuho", "都内随一の生産力", LocalAbilityKind.Attack, 0.10f,
                "都内で1位", "人口1人当たりの製造品出荷額等 約2,261万円",
                "山より大きなだるま", "必勝を願って、巨大なだるまをつくります。", 0.020f, 0.15f,
                "1年間の製造品出荷額等", "7,181億円", "材料費より、目を入れる足場が心配です"),
            Create("tokyo_hinode", "離れない町", LocalAbilityKind.DefeatLosses, 0.50f,
                "都内で最少", "1年間に町外へ引っ越す人が人口の約2.9%",
                "毎朝みんなで日の出を見る", "町民全員が早起きして、日の出を拝みます。", 0.020f, 0.12f,
                "1年間の早起き", "約619万回", "町の名前に、いちばんふさわしい日課です"),
            Create("tokyo_hinohara", "滝と森の守り", LocalAbilityKind.Defense, 0.25f,
                "都内で唯一の「日本の滝百選」", "払沢の滝 落差約60m",
                "滝を村民の数だけ", "村じゅうの沢に、1人に1つずつ滝をつくります。", 0.050f, 0.15f,
                "となりの滝までの距離", "約229m", "どこにいても、水の音が聞こえます"),
            Create("tokyo_okutama", "山の砦", LocalAbilityKind.Defense, 0.25f,
                "都内で1位", "住める土地以外が面積の94%",
                "移住者に山をプレゼント", "引っ越してきた人に、山を1つずつ贈ります。", 0.050f, 0.15f,
                "町民1人当たりの山林など", "約5.2ha", "東京ドーム1個分より広い山が手に入ります"),
            Create("tokyo_oshima", "砂漠の足止め", LocalAbilityKind.Defense, 0.20f,
                "地図に「砂漠」とあるのは日本で唯一", "三原山のふもとに広がる裏砂漠",
                "ラクダで通勤", "町民全員に、砂漠を渡るラクダを1頭ずつ贈ります。", 0.030f, 0.12f,
                "必要なラクダ", "7,102頭", "島じゅうの駐車場が、ラクダでうまります"),
            Create("tokyo_toshima_village", "椿の恵み", LocalAbilityKind.Recovery, 0.06f,
                "人口327人の島", "島をおおう椿 約20万本",
                "椿油で毎日つやつや", "村民全員が、椿油を好きなだけ使えます。", 0.050f, 0.15f,
                "村民1人当たりの椿", "約612本", "髪も床も、刀の手入れもおまかせです"),
            Create("tokyo_niijima", "コーガ石の城壁", LocalAbilityKind.Defense, 0.22f,
                "ほかはイタリアのリパリ島だけ", "島で採れる火山岩、コーガ石",
                "村民全員の石像を建てる", "コーガ石で、村民そっくりの像を彫ります。", 0.040f, 0.12f,
                "並ぶ石像", "2,441体", "遠くから見ると、人口が2倍に見えます"),
            Create("tokyo_kozushima", "星空の導き", LocalAbilityKind.WinChance, 0.08f,
                "都内の区市町村で初めて", "2020年に「星空保護区」に認定",
                "毎晩 島じゅう消灯", "星がもっと見えるよう、夜は明かりを全部消します。", 0.040f, 0.12f,
                "声をかける村民", "1,855人", "一軒ずつ回っても、なんとかなる人数です"),
            Create("tokyo_miyake", "島に帰る力", LocalAbilityKind.DefeatLosses, 0.80f,
                "2005年に避難指示を解除", "約4年半の全島避難を乗り越えた",
                "野鳥の巣箱を1人10個", "島の森に、村民みんなで巣箱をかけます。", 0.040f, 0.12f,
                "1km²当たりの巣箱", "約411個", "朝は目覚まし時計がいりません"),
            Create("tokyo_mikurashima", "イルカの援軍", LocalAbilityKind.Strength, 0.15f,
                "イルカと泳げる島", "島の周りにすむ野生のミナミハンドウイルカ",
                "イルカに乗って通学", "島の子どもたちの通学路を、海に変えます。", 0.050f, 0.15f,
                "村民1人当たりの土地", "約6.3ha", "陸も十分に広いので、歩いても通えます"),
            Create("tokyo_hachijo", "溶岩の砦", LocalAbilityKind.Defense, 0.20f,
                "長さ500m・幅100m", "溶岩が冷え固まった南原千畳岩海岸",
                "全町民に黄八丈", "島に伝わる織物の着物を、1人に1着仕立てます。", 0.030f, 0.10f,
                "1着12mで必要な布", "約85km", "織り上がるころには、流行が何周もしています"),
            Create("tokyo_aogashima", "二重カルデラの要塞", LocalAbilityKind.Defense, 0.35f,
                "世界でも珍しい地形", "火山の中に火山がある二重カルデラの島",
                "村民全員に大臣の座を", "村民1人に1つ、大臣の役職を用意します。", 0.050f, 0.15f,
                "必要な大臣の席", "169席", "都内でいちばん少ない人口だからできる政策です"),
            Create("tokyo_ogasawara", "働き盛りの島", LocalAbilityKind.Strength, 0.15f,
                "都内で1位", "15〜64歳が人口の71.7%",
                "全員にクジラの見える家", "海を見わたす家を、村民みんなに用意します。", 0.050f, 0.12f,
                "都心までの距離", "約1,000km", "通勤は、船で片道24時間です"),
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
