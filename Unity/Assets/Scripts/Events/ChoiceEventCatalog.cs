using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Municipality;

namespace TokyoDominion.Events
{
    /// <summary>
    /// Every event and what its choices do. As a guide, 1% of the budget is worth about one point of a rating:
    /// a little better than a policy, because the player does not pick when it comes. Every event has at least
    /// one choice that costs no money, so that a faction without any can still answer.
    /// </summary>
    public static class ChoiceEventCatalog
    {
        private static readonly ChoiceEventDefinition[] Definitions =
        {
            // ----- The season -----
            new ChoiceEventDefinition("typhoon", "台風が接近",
                "大型の台風が東京に近づいています。{place}でも川の水位が上がり始めました。\n限られた時間で、何を優先しますか。",
                new EventOption("早めに避難所を開く", "住民は落ち着いて避難し、けが人は出ませんでした。",
                    Money(-2.0f), Stability(2), Security(1)),
                new EventOption("水門と堤防を固める", "夜通しの作業で、街は水につかりませんでした。",
                    Money(-3.0f), Infrastructure(3), Stability(1)),
                new EventOption("進路がそれるのを待つ", "台風は海へそれました。店は休まずに済みました。")
                    .Gamble(0.6f, Of(Economy(1)), "台風が直撃し、道路や公共施設に被害が出ました。",
                        Of(Infrastructure(-3), Stability(-2)))).In(8, 9, 10),
            new ChoiceEventDefinition("snow", "東京に大雪",
                "一晩で雪が積もり、{place}では電車もバスも止まっています。朝までに道を開けたいところです。",
                new EventOption("業者を総動員して除雪", "朝には大きな通りが元どおりになりました。",
                    Money(-2.0f), Stability(2), Infrastructure(1)),
                new EventOption("兵を雪かきに出す", "兵は疲れましたが、住民から温かい飲み物が届きました。",
                    Training(-1), Stability(3)),
                new EventOption("住民に雪かきを呼びかける", "近所どうしで助け合い、街に雪だるまが並びました。")
                    .Gamble(0.6f, Of(Stability(2)), "人手が足りず、凍った道で街が動かなくなりました。",
                        Of(Infrastructure(-2), Economy(-1)))).In(1, 2),
            new ChoiceEventDefinition("heat", "記録的な猛暑",
                "猛暑日が続き、{place}では熱中症で運ばれる人が増えています。",
                new EventOption("涼める場所を増やす", "図書館や公民館が、みんなの避暑地になりました。",
                    Money(-2.0f), Stability(3)),
                new EventOption("電気代を補助する", "家でも店でも、安心して冷房を使えるようになりました。",
                    Money(-4.0f), Stability(3), Economy(2)),
                new EventOption("打ち水を呼びかける", "夕方の商店街に、少しだけ涼しい風が吹きました。",
                    Stability(1))).In(7, 8),
            new ChoiceEventDefinition("drill", "防災の日の大訓練",
                "9月1日は防災の日です。首都直下地震に備えて、{place}で訓練を開くことになりました。",
                new EventOption("住民みんなで訓練する", "店を閉めて参加した人も多く、街の結束が強まりました。",
                    Money(-1.0f), Stability(2), Security(1), Economy(-1)),
                new EventOption("兵を主役にする", "救助の訓練で、兵の動きが見違えるほど良くなりました。",
                    Money(-1.0f), Training(2)),
                new EventOption("放送で呼びかけるだけにする", "手間はかかりませんでしたが、参加した人はわずかでした。",
                    Economy(1), Stability(-1))).In(9),
            new ChoiceEventDefinition("furusato", "ふるさと納税で税が流出",
                "ほかの地域へのふるさと納税で、{place}に入るはずの税が減っています。",
                new EventOption("豪華な返礼品で勝負する", "返礼品が話題になり、全国から寄付が集まりました。",
                    Money(-2.0f)).Gamble(0.55f, Of(Money(5.0f), Industry(1)),
                    "思ったほど寄付は集まらず、返礼品の在庫が残りました。", Of(Stability(-1))),
                new EventOption("制度の見直しを国に訴える", "ほかの区と声をそろえ、存在感を示しました。",
                    Money(-1.0f), Diplomacy(2)),
                new EventOption("税の使い道を住民に伝える", "「それなら地元に納めたい」という声が増えました。",
                    Stability(1))).In(11, 12).Within(MunicipalityData.RegionWards),

            // ----- Certain places -----
            new ChoiceEventDefinition("fireworks", "隅田川の花火大会",
                "今年も隅田川花火大会の季節です。{place}に大勢の見物客がやって来ます。",
                new EventOption("見物の場所を増やす", "川沿いは過去最高の人出で、店も大忙しでした。",
                    Money(-1.0f), Economy(4), Security(-2)),
                new EventOption("警備を厚くする", "誰もけがをせず、静かに余韻の残る夜になりました。",
                    Money(-2.0f), Security(2), Stability(2)),
                new EventOption("有料席を大きく増やす", "席は完売しましたが、地元の人はよく見えませんでした。",
                    Money(2.0f), Stability(-2))).In(7).At("tokyo_taito", "tokyo_sumida"),
            new ChoiceEventDefinition("sanja", "三社祭の担ぎ手が足りない",
                "浅草の三社祭が近づいていますが、神輿の担ぎ手が足りません。{place}の町会が困っています。",
                new EventOption("全国から担ぎ手を募る", "威勢のいい声が全国から集まり、浅草は人であふれました。",
                    Money(-1.0f), Economy(3), Security(-1)),
                new EventOption("兵を担ぎ手に出す", "神輿で足腰が鍛えられ、町の人とも打ち解けました。",
                    Troops(-0.03f), Training(2), Stability(1)),
                new EventOption("地元だけで担ぐ", "数は少なくても、心のこもった祭りになりました。",
                    Stability(1))).In(5).At("tokyo_taito"),
            new ChoiceEventDefinition("marathon", "東京マラソンが街を走る",
                "東京マラソンの日がやって来ます。{place}もコースになり、国内外からランナーが集まります。",
                new EventOption("沿道の応援を盛り上げる", "途切れない声援に、ランナーも店も笑顔になりました。",
                    Money(-2.0f), Economy(3), Stability(1)),
                new EventOption("兵をランナーとして送り出す", "全員が完走し、自信をつけて帰ってきました。")
                    .Gamble(0.6f, Of(Training(3)), "張り切りすぎて、足を痛める兵が続出しました。",
                        Of(Troops(-0.05f))),
                new EventOption("交通規制を短くしてもらう", "暮らしへの影響は小さく済みましたが、盛り上がりを逃しました。",
                    Infrastructure(1), Economy(-1), Stability(1))).In(2, 3).At("tokyo_shinjuku", "tokyo_chiyoda"),
            new ChoiceEventDefinition("sakura", "桜の名所にごみの山",
                "お花見の人出は上々ですが、{place}の桜の名所にごみがあふれています。",
                new EventOption("清掃員を増やす", "朝にはきれいな花びらのじゅうたんだけが残りました。",
                    Money(-1.0f), Stability(2)),
                new EventOption("屋台を増やしてにぎわいを取る", "売り上げは伸びましたが、夜の騒ぎも増えました。",
                    Money(1.5f), Economy(1), Security(-2), Stability(-1)),
                new EventOption("夜の宴会をやめてもらう", "静かに桜を楽しむ名所として評判になりました。",
                    Security(2), Economy(-1))).In(3, 4).At("tokyo_meguro", "tokyo_taito"),
            new ChoiceEventDefinition("halloween", "ハロウィーンの夜",
                "仮装した人たちが{place}の駅前に集まり始めました。路上での飲酒や混雑が心配されています。",
                new EventOption("「来ないで」と呼びかける", "街は静かな夜を迎え、店も早じまいしました。",
                    Security(3), Economy(-2)),
                new EventOption("公式のパレードにする", "整然としたパレードが、海外でも話題になりました。",
                    Money(-2.0f)).Gamble(0.6f, Of(Economy(5), Diplomacy(1)),
                    "人が集まりすぎて混乱し、途中で中止になりました。", Of(Security(-2), Stability(-1))),
                new EventOption("警備員を増やして見守る", "大きな騒ぎは起きず、店もそこそこにぎわいました。",
                    Money(-2.0f), Security(2), Economy(1))).In(10).At("tokyo_shibuya", "tokyo_shinjuku"),
            new ChoiceEventDefinition("takao", "紅葉の高尾山が大混雑",
                "紅葉の見ごろを迎え、{place}の高尾山に登山客の長い列ができています。",
                new EventOption("臨時のバスと案内を増やす", "人の流れがよくなり、ふもとの店もにぎわいました。",
                    Money(-2.0f), Infrastructure(2), Economy(2)),
                new EventOption("混む日は人数を絞る", "山は静けさを取り戻し、地元の人に喜ばれました。",
                    Stability(2), Economy(-1)),
                new EventOption("もっと宣伝して稼ぐ", "売店は大もうけでしたが、住民はため息をついています。",
                    Money(2.0f), Economy(1), Stability(-3))).In(11).At("tokyo_hachioji"),
            new ChoiceEventDefinition("bear", "里にクマが出没",
                "{place}の人里近くで、ツキノワグマの目撃が続いています。",
                new EventOption("見回り隊をつくる", "鈴の音が絶えず響き、クマは山へ戻りました。",
                    Money(-2.0f), Security(3)),
                new EventOption("兵の山岳訓練を兼ねて見回る", "山道で鍛えられ、クマも近寄らなくなりました。")
                    .Gamble(0.6f, Of(Training(2), Security(1)), "険しい山道で、けがをする兵が続出しました。",
                        Of(Troops(-0.05f))),
                new EventOption("柿や栗を早めに収穫してもらう", "クマの目当てがなくなり、軒先に干し柿が並びました。",
                    Security(1))).In(5, 6, 9, 10, 11)
                .At("tokyo_okutama", "tokyo_hinohara", "tokyo_ome", "tokyo_akiruno", "tokyo_hinode", "tokyo_hachioji"),
            new ChoiceEventDefinition("ferry", "定期船が欠航",
                "海が荒れて、{place}への定期船が何日も止まっています。店の棚が空になってきました。",
                new EventOption("空から荷物を運ぶ", "ヘリコプターが着くたびに、島に拍手が起こりました。",
                    Money(-2.0f), Stability(3)),
                new EventOption("地元の漁船に頼む", "漁師たちが沖で獲った魚を、島じゅうに配ってくれました。",
                    Troops(-0.03f), Industry(2)),
                new EventOption("備蓄を分け合ってしのぐ", "3日後に船が着き、島の絆が深まりました。")
                    .Gamble(0.55f, Of(Stability(2)), "欠航が長引き、不安が広がりました。", Of(Stability(-3))))
                .Within(MunicipalityData.RegionIslands),
            new ChoiceEventDefinition("island-summer", "夏の島が大人気",
                "夏休みの旅行先として{place}が人気です。宿の予約が取れないほどになっています。",
                new EventOption("民宿を増やす", "新しい宿がにぎわい、港は毎日お祭りのようです。",
                    Money(-2.0f), Economy(4), Stability(-1)),
                new EventOption("移住を呼びかける", "「ここで暮らしたい」という家族がやって来ました。",
                    Money(-1.0f), Population(0.01f)),
                new EventOption("人数を絞って自然を守る", "きれいな海が残り、島の人はほっとしています。",
                    Stability(2), Economy(-1))).In(7, 8).Within(MunicipalityData.RegionIslands),

            // ----- Any time -----
            new ChoiceEventDefinition("big-event", "大型イベントの誘致",
                "国際的な大型イベントの会場を探していると、{place}に打診がありました。",
                new EventOption("全力で誘致する", "見事に開催が決まり、世界中から人がやって来ました。",
                    Money(-3.0f)).Gamble(0.6f, Of(Economy(5), Diplomacy(2)),
                    "ほかの都市に決まり、準備の費用だけが残りました。", Of(Stability(-1))),
                new EventOption("自前の小さな催しにする", "手づくりの催しに、近所の人が集まりました。",
                    Money(-1.0f), Stability(1), Economy(1)),
                new EventOption("見送って治安に力を注ぐ", "いつもどおりの、落ち着いた毎日が続きます。",
                    Security(1))),
            new ChoiceEventDefinition("neighbor", "隣からの頼みごと",
                "隣の{neighbor}から「人手もお金も足りない。力を貸してほしい」と頼まれました。",
                new EventOption("お金と人手を貸す", "深く感謝され、不可侵条約を結ぶことになりました。",
                    Money(-3.0f)).Gamble(0.7f, Of(NonAggression(), Diplomacy(1)),
                    "感謝はされましたが、条約の話はまとまりませんでした。", Of(Diplomacy(2))),
                new EventOption("高い利子をつけて貸す", "もうかりましたが、足元を見たと噂になりました。",
                    Money(1.5f), Diplomacy(-1), Trust(-8)),
                new EventOption("自分の街を優先する", "住民は納得しましたが、隣とは少し気まずくなりました。",
                    Stability(1), Diplomacy(-1))).WithNeighbor(),
            new ChoiceEventDefinition("vacant-houses", "空き家が増えている",
                "{place}で空き家が目立つようになりました。防犯の面でも心配の声が出ています。",
                new EventOption("直して若い世帯に貸す", "窓に明かりが戻り、子どもの声が聞こえるようになりました。",
                    Money(-2.0f), Population(0.004f), Stability(1)),
                new EventOption("取り壊して広場にする", "見通しのよい広場が、街の自慢になりました。",
                    Money(-3.0f), Infrastructure(2), Security(2)),
                new EventOption("持ち主に任せる", "少しずつ荒れて、夜道が不安になりました。",
                    Security(-1))),
            new ChoiceEventDefinition("filming", "映画の撮影をしたい",
                "人気監督が「{place}を舞台に映画を撮りたい」とやって来ました。大通りを何日も使いたいそうです。",
                new EventOption("街をあげて協力する", "映画は大ヒットし、ロケ地めぐりの人が訪れています。",
                    Economy(3), Infrastructure(-1), Stability(-1)),
                new EventOption("撮影料をしっかりもらう", "資金は潤いましたが、通行止めに苦情が出ました。",
                    Money(1.5f), Stability(-1)),
                new EventOption("静かな暮らしを守る", "撮影はほかの街へ行き、いつもの毎日が続きます。",
                    Stability(1))),
            new ChoiceEventDefinition("redevelopment", "駅前の再開発",
                "{place}の駅前を建て替える計画が持ち上がりました。古い商店街には反対の声もあります。",
                new EventOption("高層ビルを建てる", "新しいビルに人が集まる一方、なじみの店は消えました。",
                    Money(-4.0f), Infrastructure(4), Economy(3), Stability(-2)),
                new EventOption("昔ながらの街並みを残す", "路地の風情が守られ、住民は胸をなで下ろしました。",
                    Stability(2), Economy(-1)),
                new EventOption("住民と一から話し合う", "全員が納得する案ができ、街づくりの手本になりました。",
                    Money(-1.0f)).Gamble(0.5f, Of(Stability(3), Infrastructure(2)),
                    "意見がまとまらず、計画は宙に浮きました。", Of(Stability(-2))))
                .Within(MunicipalityData.RegionWards, MunicipalityData.RegionTama),
            new ChoiceEventDefinition("sento", "老舗の銭湯が廃業の危機",
                "{place}で長く愛されてきた銭湯が、燃料代の高騰で店をたたもうとしています。",
                new EventOption("補助金で支える", "のれんが守られ、番台に笑顔が戻りました。",
                    Money(-1.5f), Stability(2)),
                new EventOption("兵のお風呂として契約する", "訓練のあとの一風呂が、兵の何よりの楽しみになりました。",
                    Money(-1.0f), Training(2)),
                new EventOption("静かに見送る", "最後の日には、別れを惜しむ長い列ができました。",
                    Stability(-1))),
            new ChoiceEventDefinition("scam", "特殊詐欺が多発",
                "{place}の高齢者に、家族や役所をかたる怪しい電話が相次いでいます。",
                new EventOption("専門の見回り隊をつくる", "犯人グループは手を引き、街に安心が戻りました。",
                    Money(-1.5f), Security(3)),
                new EventOption("兵に一軒ずつ訪ねてもらう", "訓練の時間は減りましたが、お年寄りに喜ばれました。",
                    Training(-1), Security(2)),
                new EventOption("放送で注意を呼びかける", "合言葉を決める家族が増え、被害が減りました。")
                    .Gamble(0.6f, Of(Security(1)), "被害は止まらず、不安が広がりました。", Of(Security(-3)))),
            new ChoiceEventDefinition("bus", "路線バスの運転手が足りない",
                "運転手不足で、{place}を走るバスの本数を減らすしかないと相談がありました。",
                new EventOption("給料を補助して人を集める", "新しい運転手が集まり、時刻表が守られました。",
                    Money(-3.0f), Infrastructure(3), Stability(1)),
                new EventOption("自動運転バスを試す", "事故もなく走り、全国から視察が来ています。",
                    Money(-2.0f)).Gamble(0.5f, Of(Infrastructure(4), Industry(2)),
                    "何度も止まってしまい、実験は中断しました。", Of(Stability(-1))),
                new EventOption("本数を減らす", "費用は浮きましたが、買い物に困る人が出ました。",
                    Money(1.0f), Infrastructure(-2)))
                .Within(MunicipalityData.RegionWards, MunicipalityData.RegionTama),
            new ChoiceEventDefinition("data-center", "データセンターの建設計画",
                "{place}に巨大なデータセンターを建てたいという企業が現れました。\n住民には騒音や景観への不安もあります。",
                new EventOption("受け入れる", "大きな税収が入りましたが、近所の不満は残りました。",
                    Money(2.0f), Industry(3), Stability(-3)),
                new EventOption("緑地をつくる条件で認める", "工事費を分け合い、木々に囲まれた施設になりました。",
                    Money(-1.0f), Industry(2)),
                new EventOption("断る", "静かな住宅街が守られました。",
                    Stability(1))).Within(MunicipalityData.RegionWards, MunicipalityData.RegionTama),
            new ChoiceEventDefinition("headquarters", "大企業が本社の移転先を探している",
                "名の知れた大企業が、本社の移転先として{place}に関心を示しています。",
                new EventOption("優遇を約束して招く", "移転が決まり、駅前の昼がにぎやかになりました。",
                    Money(-3.0f)).Gamble(0.65f, Of(Economy(4), Industry(3)),
                    "別の街に決まりましたが、顔つなぎはできました。", Of(Diplomacy(1))),
                new EventOption("地元の会社を応援する", "町の工場や店が、新しい商品を売り出しました。",
                    Money(-1.5f), Industry(2)),
                new EventOption("特別扱いはしない", "公平な姿勢が、住民に好まれました。",
                    Stability(1))),
            new ChoiceEventDefinition("soldiers", "兵士たちの不満",
                "「訓練はきついのに、ごはんがおいしくない」。{place}の兵たちが不満をためています。",
                new EventOption("食堂の献立を豪華にする", "おかわりの列ができ、訓練にも熱が入りました。",
                    Money(-1.5f), Training(2)),
                new EventOption("交代で休みを取らせる", "一部の兵はそのまま故郷に残りましたが、残った兵は元気です。",
                    Troops(-0.04f), Training(1), Stability(1)),
                new EventOption("気合いで乗り切らせる", "不思議と一体感が生まれ、部隊が引き締まりました。")
                    .Gamble(0.5f, Of(Training(2)), "嫌気がさした兵が、次々と去っていきました。",
                        Of(Troops(-0.08f)))),
            new ChoiceEventDefinition("volunteers", "志願者が集まってきた",
                "評判を聞いた若者たちが「一緒に戦わせてほしい」と{place}に集まってきました。",
                new EventOption("全員を迎え入れる", "にぎやかになりましたが、隊列はまだばらばらです。",
                    Money(-1.5f), Troops(0.15f), Training(-1)),
                new EventOption("腕の立つ者だけを選ぶ", "少数ですが、頼もしい仲間が加わりました。",
                    Money(-1.0f), Troops(0.04f), Training(1)),
                new EventOption("街の仕事を紹介する", "人手不足の店や工場が、大喜びで迎えました。",
                    Industry(1), Economy(1))),
            new ChoiceEventDefinition("mascot", "ご当地キャラをつくろう",
                "「{place}にも有名なキャラクターがほしい」と、役所に提案が届きました。",
                new EventOption("有名デザイナーに頼む", "子どもから大人まで夢中になり、全国区の人気者になりました。",
                    Money(-1.5f)).Gamble(0.5f, Of(Economy(4), Diplomacy(1)),
                    "「かわいくない」と言われ、着ぐるみは倉庫へ…。", Of(Stability(-1))),
                new EventOption("住民から募集する", "小学生の描いた絵が選ばれ、街じゅうが温かい気持ちになりました。",
                    Money(-0.5f), Stability(1), Economy(1)),
                new EventOption("今はそれどころではない", "職員はいつもの仕事に集中しました。",
                    Security(1))),
        };

        public static IReadOnlyList<ChoiceEventDefinition> All => Definitions;

        public static ChoiceEventDefinition Find(string id)
        {
            return Array.Find(Definitions, definition => definition.Id == id);
        }

        /// <summary>Money in percent of the annual budget of all the territories.</summary>
        private static EventEffect Money(float percent) => EventEffect.Money(percent / 100.0f);
        private static EventEffect Economy(float points) => EventEffect.Rating(PolicyStat.Economy, points);
        private static EventEffect Industry(float points) => EventEffect.Rating(PolicyStat.Industry, points);
        private static EventEffect Infrastructure(float points) => EventEffect.Rating(PolicyStat.Infrastructure, points);
        private static EventEffect Security(float points) => EventEffect.Rating(PolicyStat.Security, points);
        private static EventEffect Training(float points) => EventEffect.Rating(PolicyStat.Military, points);
        private static EventEffect Diplomacy(float points) => EventEffect.Rating(PolicyStat.Diplomacy, points);
        private static EventEffect Stability(float points) => EventEffect.Rating(PolicyStat.Stability, points);
        private static EventEffect Troops(float share) => EventEffect.Troops(share);
        private static EventEffect Population(float share) => EventEffect.Population(share);
        private static EventEffect Trust(float points) => EventEffect.Trust(points);
        private static EventEffect NonAggression() => EventEffect.NonAggression();
        private static EventEffect[] Of(params EventEffect[] effects) => effects;
    }
}
