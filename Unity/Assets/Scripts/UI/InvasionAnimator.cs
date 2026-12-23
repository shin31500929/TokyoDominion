using System;
using System.Collections.Generic;
using TokyoDominion.Core;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// Plays invasions that have already been decided on the map: an arrow, marching troops or ships,
    /// the fight, and the winner's colour spreading over the land. Invasions with the player are played
    /// one at a time from close up, with a VS bar, captions and a stamp; those among other factions are
    /// short and overlap. It ends with the next targets after the player's conquest, or with the
    /// ranking of the factions after a turn. A tap anywhere skips to the end.
    /// </summary>
    internal sealed class InvasionAnimator : MonoBehaviour
    {
        /// <summary>Seconds of each part of one invasion.</summary>
        private readonly struct Timing
        {
            public Timing(float arrow, float march, float clash, float outcome, float hold)
            {
                Arrow = arrow;
                MarchEnd = arrow + march;
                ClashEnd = MarchEnd + clash;
                OutcomeEnd = ClashEnd + outcome;
                End = OutcomeEnd + hold;
            }

            public float Arrow { get; }
            public float MarchEnd { get; }
            public float ClashEnd { get; }
            public float OutcomeEnd { get; }
            public float End { get; }
        }

        private sealed class Clip
        {
            public BattleResult Battle;
            public Faction Attacker;
            public Faction Defender;
            public string SourceName;
            public string TargetName;
            public Faction Coalition;
            public string AttackAllies;
            public string DefenseAllies;

            /// <summary>More happens after the battle: a counterattack that succeeds, or the attacker's fall.</summary>
            public bool HasAftermath;
            public bool AftermathShown;
            public float StampTime;
            public bool Featured;

            /// <summary>Not played, by the player's settings. The map only takes on its result in its turn.</summary>
            public bool Omitted;
            public MapCamera Camera;
            public float Start;
            public int Seed;
            public bool Announced;
            public bool Resolved;
            public Color PreviousFill;
            public Vector2 RevealCenter;
            public float RevealRadius;
        }

        /// <summary>A municipality that the player can attack next, marked at the end.</summary>
        private sealed class NextTarget
        {
            public string Id;
            public string Name;
            public float WinChance;
        }

        private static readonly Timing FeaturedTiming = new Timing(0.45f, 0.95f, 1.6f, 0.9f, 1.1f);
        private static readonly Timing QuickTiming = new Timing(0.22f, 0.36f, 0.42f, 0.4f, 0.25f);

        /// <summary>The same, held longer for what follows the battle.</summary>
        private static readonly Timing AftermathTiming = new Timing(0.45f, 0.95f, 1.6f, 0.9f, 3.0f);
        private static readonly Color BannerColor = new Color(0.020f, 0.022f, 0.050f, 0.92f);
        private static readonly Color TargetColor = new Color(1.0f, 0.83f, 0.20f);
        private static readonly Color WonStampColor = new Color(0.72f, 0.06f, 0.10f, 0.96f);
        private static readonly Color LostStampColor = new Color(0.10f, 0.12f, 0.22f, 0.96f);

        private const float CameraSeconds = 0.4f;

        /// <summary>From the end of the battle's outcome until a counterattack or a fall is shown.</summary>
        private const float AftermathDelay = 0.6f;

        /// <summary>Quick invasions start this far apart, or closer when there are many.</summary>
        private const float QuickInterval = 0.3f;
        private const float QuickTotalSeconds = 2.4f;

        /// <summary>
        /// Battles over the same land have to wait for each other. When that makes the quick ones
        /// take longer than this together, they are played faster.
        /// </summary>
        private const float MaxQuickSeconds = 4.5f;

        /// <summary>Taps this soon are more likely left over from the button that started it.</summary>
        private const float SkipGuardSeconds = 0.3f;

        /// <summary>The longest step per frame, so that a slow frame does not swallow the start.</summary>
        private const float MaxFrameSeconds = 0.05f;
        private const float BannerWidth = BattleScoreboard.Width;
        private const float BannerHeight = BattleScoreboard.Height;
        private const float CaptionWidth = 700.0f;
        private const float CaptionHeight = 62.0f;
        private const int CaptionLineLength = 25;

        /// <summary>From the bottom of the whole map, so that it lies above the islands.</summary>
        private const float CaptionBottom = 262.0f;
        private const float StampTilt = 6.0f;
        private const int StampFontSize = 72;
        private const int NewsLines = 3;

        /// <summary>A win below this chance is called a comeback.</summary>
        private const float ComebackChance = 0.4f;

        /// <summary>With no target above this chance, the captions tell the player to build up first.</summary>
        private const float GoodChance = 0.3f;

        private const float MinTargetSize = 0.32f;

        /// <summary>The sight takes this long for each target, or less when there are many.</summary>
        private const float MaxTargetStep = 0.65f;
        private const float MaxAimingSeconds = 9.0f;

        /// <summary>The share of that time in which the sight flies to the target.</summary>
        private const float AimShare = 0.55f;
        private const float TargetsHoldSeconds = 1.8f;
        private const float RankingSeconds = 2.6f;
        private const int RankingPlaces = 5;

        private readonly List<Clip> clips = new List<Clip>();
        private readonly List<NextTarget> nextTargets = new List<NextTarget>();
        private readonly List<Text> targetTags = new List<Text>();
        private readonly List<string> frontNews = new List<string>();

        private TokyoMapView map;
        private MilitarySystem military;
        private Action finished;
        private MapCamera cameraBefore;
        private MapCamera cameraFrom;
        private MapCamera cameraTo;
        private float cameraStart;
        private float clock;
        private float endTime;
        private float quickSpeed;

        /// <summary>When the battles are over and the next targets or the ranking come up.</summary>
        private float epilogueStart;
        private float targetStep;
        private int aimedTarget;
        private MapCamera epilogueCamera;
        private FactionRanking rankingBefore;
        private bool isEpilogueShown;

        private EffectGraphic effects;
        private GameObject overlay;
        private Image banner;
        private Text bannerDetail;
        private BattleScoreboard scoreboard;
        private Image caption;
        private Text captionText;
        private Image stamp;
        private Text stampText;
        private FactionRankingView rankingView;
        private Clip bannerClip;

        public static InvasionAnimator Create(Transform canvas, TokyoMapView mapView)
        {
            // Clear, but catches every tap while an animation plays.
            Image shade = ScreenUIFactory.CreateImage(canvas, "InvasionInput", Vector2.zero,
                new Vector2(3840.0f, 2160.0f), Color.clear, true);
            InvasionAnimator animator = shade.gameObject.AddComponent<InvasionAnimator>();
            Button skip = shade.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(animator.Skip);
            animator.map = mapView;
            animator.Build();
            shade.gameObject.SetActive(false);
            animator.overlay.SetActive(false);
            return animator;
        }

        /// <summary>
        /// False when there are no battles, or only ones that the player's settings leave out.
        /// </summary>
        public static bool HasBattleToShow(MilitarySystem military, IReadOnlyList<BattleResult> battles)
        {
            if (GameSettings.ShowOtherBattles)
            {
                return battles.Count > 0;
            }

            string playerId = military.PlayerFaction.Id;
            foreach (BattleResult battle in battles)
            {
                if (battle.AttackerFactionId == playerId || battle.DefenderFactionId == playerId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Plays the battles in order. The map must be showing how things stood before the first of
        /// them. Calls <paramref name="onFinished"/> at the end, also when skipped.
        /// </summary>
        /// <param name="rankingBeforeTurn">
        /// For the battles of a turn end: the ranking before it, to end with the new one. Null for the
        /// player's own invasion.
        /// </param>
        public void Play(MilitarySystem militarySystem, EconomySystem economy, IReadOnlyList<BattleResult> battles,
            FactionRanking rankingBeforeTurn, Action onFinished)
        {
            military = militarySystem;
            rankingBefore = rankingBeforeTurn;
            finished = onFinished;
            clock = 0.0f;
            cameraBefore = map.CurrentCamera;
            cameraFrom = cameraBefore;
            cameraTo = cameraBefore;
            cameraStart = 0.0f;
            bannerClip = null;
            frontNews.Clear();
            Schedule(economy, battles);
            ScheduleEpilogue(economy, battles);
            HideTexts();
            map.SetRankingButtonVisible(false);
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Draw();
        }

        // ----- Setting up -----

        private void Build()
        {
            Vector2 size = ((RectTransform)map.transform).sizeDelta;
            overlay = ScreenUIFactory.CreateRectObject("InvasionOverlay", map.transform, Vector2.zero, size);
            // Arrows to the islands leave the mainland's frame, so the layer covers the whole map.
            overlay.AddComponent<RectMask2D>();

            effects = ScreenUIFactory.CreateRectObject("InvasionEffects", overlay.transform, Vector2.zero, size)
                .AddComponent<EffectGraphic>();
            effects.raycastTarget = false;

            stamp = ScreenUIFactory.CreateCard(overlay.transform, "InvasionStamp", Vector2.zero,
                new Vector2(100.0f, 116.0f), WonStampColor);
            stamp.rectTransform.localEulerAngles = new Vector3(0.0f, 0.0f, StampTilt);
            stampText = ScreenUIFactory.CreateText(stamp.transform, "InvasionStampText", string.Empty, Vector2.zero,
                new Vector2(900.0f, 110.0f), StampFontSize, TextAnchor.MiddleCenter, true);
            stampText.raycastTarget = false;
            Outline outline = stampText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.01f, 0.012f, 0.03f, 0.95f);
            outline.effectDistance = new Vector2(3.0f, -3.0f);

            var topPosition = new Vector2(0.0f, size.y * 0.5f - BannerHeight * 0.5f - 12.0f);
            scoreboard = BattleScoreboard.Create(overlay.transform, topPosition, BannerColor);
            banner = ScreenUIFactory.CreateCard(overlay.transform, "FrontNews", topPosition,
                new Vector2(BannerWidth, BannerHeight), BannerColor);
            Text bannerTitle = ScreenUIFactory.CreateText(banner.transform, "FrontNewsTitle", "その頃、他の戦線では…",
                new Vector2(0.0f, 50.0f), new Vector2(BannerWidth - 48.0f, 40.0f), 27, TextAnchor.MiddleCenter, true);
            bannerTitle.color = UITheme.Notice;
            bannerDetail = ScreenUIFactory.CreateText(banner.transform, "FrontNewsLines", string.Empty,
                new Vector2(0.0f, -24.0f), new Vector2(BannerWidth - 48.0f, 96.0f), 21, TextAnchor.UpperCenter);
            bannerDetail.lineSpacing = 1.15f;

            caption = ScreenUIFactory.CreateCard(overlay.transform, "InvasionCaption",
                new Vector2(0.0f, -size.y * 0.5f + CaptionBottom), new Vector2(CaptionWidth, CaptionHeight), BannerColor);
            captionText = ScreenUIFactory.CreateText(caption.transform, "InvasionCaptionText", string.Empty,
                Vector2.zero, new Vector2(CaptionWidth - 24.0f, CaptionHeight - 8.0f), 26, TextAnchor.MiddleCenter, true);

            rankingView = FactionRankingView.Create(overlay.transform, Vector2.zero, RankingPlaces);

            Image hint = ScreenUIFactory.CreateCard(overlay.transform, "SkipHint",
                new Vector2(size.x * 0.5f - 98.0f, size.y * 0.5f - 40.0f), new Vector2(172.0f, 52.0f), BannerColor);
            ScreenUIFactory.CreateText(hint.transform, "SkipHintText", "タップでスキップ", Vector2.zero,
                new Vector2(166.0f, 48.0f), 19, TextAnchor.MiddleCenter, true);
        }

        /// <summary>The win chance shown at a target. More are made as the player's borders grow.</summary>
        private Text GetTargetTag(int index)
        {
            while (targetTags.Count <= index)
            {
                Text tag = ScreenUIFactory.CreateText(overlay.transform, "TargetTag", string.Empty, Vector2.zero,
                    new Vector2(180.0f, 36.0f), 26, TextAnchor.MiddleCenter, true);
                tag.raycastTarget = false;
                tag.color = TargetColor;
                Outline outline = tag.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.01f, 0.012f, 0.03f, 0.95f);
                outline.effectDistance = new Vector2(2.5f, -2.5f);
                targetTags.Add(tag);
            }

            return targetTags[index];
        }

        /// <summary>Gives every battle its start time and its view of the map.</summary>
        private void Schedule(EconomySystem economy, IReadOnlyList<BattleResult> battles)
        {
            clips.Clear();
            endTime = 0.0f;
            float featuredSeconds = 0.0f;
            float interval = Mathf.Min(QuickInterval, QuickTotalSeconds / battles.Count);
            MapCamera view = cameraBefore;
            float next = 0.0f;
            // When the last battle over each municipality is settled.
            var settled = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (BattleResult battle in battles)
            {
                if (!military.TryGetFaction(battle.AttackerFactionId, out Faction attacker) ||
                    !military.TryGetFaction(battle.DefenderFactionId, out Faction defender) ||
                    !economy.TryGetState(battle.SourceId, out MunicipalityState source) ||
                    !economy.TryGetState(battle.TargetId, out MunicipalityState target))
                {
                    continue;
                }

                var clip = new Clip
                {
                    Battle = battle,
                    Attacker = attacker,
                    Defender = defender,
                    SourceName = source.Name,
                    TargetName = target.Name,
                    Coalition = military.TryGetFaction(battle.CoalitionFactionId, out Faction coalition) ? coalition : null,
                    AttackAllies = JoinNames(battle.AttackAllyIds),
                    DefenseAllies = JoinNames(battle.DefenseAllyIds),
                    HasAftermath = battle.Collapse != null || battle.CounterRoll?.Success == true,
                    Featured = attacker.IsPlayer || defender.IsPlayer,
                    Seed = clips.Count * 100 + attacker.Index,
                };
                if (!clip.Featured && !GameSettings.ShowOtherBattles)
                {
                    clip.Omitted = true;
                    clip.Camera = view;
                    clip.Start = endTime;
                    clips.Add(clip);
                    continue;
                }

                clip.Camera = clip.Featured
                    ? map.GetCameraFor(battle.SourceId, battle.TargetId)
                    : map.WholeMainlandCamera;
                Timing timing = GetTiming(clip);

                // A battle with the player, or one seen from elsewhere, waits for all the earlier ones.
                bool moves = !clip.Camera.IsSameAs(view);
                clip.Start = clip.Featured || moves ? endTime : next;
                foreach (string id in new[] { battle.SourceId, battle.TargetId })
                {
                    if (settled.TryGetValue(id, out float time))
                    {
                        clip.Start = Mathf.Max(clip.Start, time);
                    }
                }

                if (moves)
                {
                    clip.Start += CameraSeconds;
                    view = clip.Camera;
                }

                settled[battle.SourceId] = clip.Start + timing.OutcomeEnd;
                settled[battle.TargetId] = clip.Start + timing.OutcomeEnd;
                endTime = Mathf.Max(endTime, clip.Start + timing.End);
                next = clip.Featured ? endTime : clip.Start + interval;
                clips.Add(clip);
                if (clip.Featured)
                {
                    featuredSeconds += timing.End;
                }
            }

            quickSpeed = Mathf.Max(1.0f, (endTime - featuredSeconds) / MaxQuickSeconds);
        }

        /// <summary>Adds what follows the battles: the ranking after a turn, or the player's next targets.</summary>
        private void ScheduleEpilogue(EconomySystem economy, IReadOnlyList<BattleResult> battles)
        {
            nextTargets.Clear();
            isEpilogueShown = false;
            aimedTarget = -1;
            epilogueStart = endTime;
            epilogueCamera = clips.Count > 0 ? clips[clips.Count - 1].Camera : cameraBefore;
            if (rankingBefore != null)
            {
                endTime += RankingSeconds;
                return;
            }

            BattleResult last = battles[battles.Count - 1];
            if (!last.AttackerWon || last.AttackerFactionId != military.PlayerFaction.Id)
            {
                return;
            }

            FindNextTargets(economy);
            if (nextTargets.Count == 0)
            {
                return;
            }

            var ids = new List<string> { last.TargetId };
            foreach (NextTarget target in nextTargets)
            {
                ids.Add(target.Id);
            }

            epilogueCamera = map.GetCameraForTargets(ids);
            epilogueStart += CameraSeconds;
            targetStep = Mathf.Min(MaxTargetStep, MaxAimingSeconds / nextTargets.Count);
            endTime = epilogueStart + targetStep * nextTargets.Count + TargetsHoldSeconds;
        }

        /// <summary>Finds every municipality that the player can attack from any territory, the easiest last.</summary>
        private void FindNextTargets(EconomySystem economy)
        {
            foreach (MunicipalityState target in economy.AllStates)
            {
                if (military.FindBestPlayerSource(target.Id) == null)
                {
                    continue;
                }

                // The chance from whichever of the player's territories around it is best placed.
                float chance = 0.0f;
                foreach (AdjacencyLink way in military.Adjacency.GetLinks(target.Id))
                {
                    if (economy.TryGetState(way.GetOther(target.Id), out MunicipalityState source) &&
                        source.OwnerId == military.PlayerFaction.Id)
                    {
                        chance = Mathf.Max(chance, military.EstimateWinChance(source, target));
                    }
                }

                nextTargets.Add(new NextTarget { Id = target.Id, Name = target.Name, WinChance = chance });
            }

            nextTargets.Sort((a, b) =>
            {
                int chance = a.WinChance.CompareTo(b.WinChance);
                return chance != 0 ? chance : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        private static Timing GetTiming(Clip clip)
        {
            return !clip.Featured ? QuickTiming : clip.HasAftermath ? AftermathTiming : FeaturedTiming;
        }

        // ----- Playing -----

        private void Update()
        {
            clock += Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds) * GameSettings.EffectSpeed *
                (IsAtNormalSpeed() ? 1.0f : quickSpeed);
            if (clock >= endTime)
            {
                Finish();
                return;
            }

            Draw();
        }

        /// <summary>Only the quick battles are sped up.</summary>
        private bool IsAtNormalSpeed()
        {
            if (clock >= epilogueStart)
            {
                return true;
            }

            foreach (Clip clip in clips)
            {
                if (clip.Featured && clock >= clip.Start && clock < clip.Start + GetTiming(clip).End)
                {
                    return true;
                }
            }

            return false;
        }

        private void Skip()
        {
            if (clock >= SkipGuardSeconds * GameSettings.EffectSpeed)
            {
                Finish();
            }
        }

        private void Finish()
        {
            foreach (Clip clip in clips)
            {
                if (map.TryGetGraphic(clip.Battle.TargetId, out MunicipalityShapeGraphic graphic))
                {
                    graphic.ClearEffects();
                }
            }

            foreach (NextTarget target in nextTargets)
            {
                if (map.TryGetGraphic(target.Id, out MunicipalityShapeGraphic graphic))
                {
                    graphic.ClearEffects();
                }
            }

            clips.Clear();
            nextTargets.Clear();
            effects.Clear();
            effects.Apply();
            map.CurrentCamera = cameraBefore;
            map.SetRankingButtonVisible(true);
            map.SetStrengthsVisible(true);
            overlay.SetActive(false);
            gameObject.SetActive(false);

            Action callback = finished;
            finished = null;
            callback?.Invoke();
        }

        private void Draw()
        {
            MoveCamera();
            effects.Clear();
            foreach (Clip clip in clips)
            {
                float time = clock - clip.Start;
                if (time < 0.0f)
                {
                    continue;
                }

                if (clip.Omitted)
                {
                    ApplyOmitted(clip);
                }
                else
                {
                    DrawClip(clip, time);
                }
            }

            if (clock >= epilogueStart && endTime > epilogueStart)
            {
                DrawEpilogue(clock - epilogueStart);
            }

            effects.Apply();
        }

        private void MoveCamera()
        {
            // The view turns to a clip just before it starts.
            foreach (Clip clip in clips)
            {
                if (clock < clip.Start)
                {
                    TurnCamera(clip.Camera, clip.Start);
                }
            }

            TurnCamera(epilogueCamera, epilogueStart);

            if (!map.CurrentCamera.IsSameAs(cameraTo))
            {
                float amount = Mathf.SmoothStep(0.0f, 1.0f, (clock - cameraStart) / CameraSeconds);
                map.CurrentCamera = MapCamera.Lerp(cameraFrom, cameraTo, amount);
            }
        }

        /// <summary>Starts moving to a view in time to be there at <paramref name="arrival"/>.</summary>
        private void TurnCamera(MapCamera view, float arrival)
        {
            if (clock >= arrival - CameraSeconds && !view.IsSameAs(cameraTo))
            {
                cameraFrom = map.CurrentCamera;
                cameraTo = view;
                cameraStart = arrival - CameraSeconds;
            }
        }

        private void DrawEpilogue(float time)
        {
            if (!isEpilogueShown)
            {
                isEpilogueShown = true;
                HideTexts();
                if (rankingBefore != null)
                {
                    rankingView.Show(new FactionRanking(military), rankingBefore);
                }
                else
                {
                    map.SetStrengthsVisible(false);
                }
            }

            if (rankingBefore != null)
            {
                float size = Mathf.Lerp(0.85f, 1.0f, InvasionEffects.EaseOutBack(time / 0.3f));
                rankingView.transform.localScale = new Vector3(size, size, 1.0f);
                return;
            }

            DrawNextTargets(time);
        }

        /// <summary>
        /// One sight goes from target to target. Each that it has hit keeps its own sight and win
        /// chance, and once all are hit the caption names the best one.
        /// </summary>
        private void DrawNextTargets(float time)
        {
            int current = Mathf.Min(Mathf.FloorToInt(time / targetStep), nextTargets.Count);
            for (int index = 0; index < nextTargets.Count && index <= current; index++)
            {
                NextTarget target = nextTargets[index];
                Vector2 position = map.GetPosition(target.Id);
                float size = GetSightSize(target);
                float sinceHit = time - targetStep * (index + AimShare);
                if (sinceHit < 0.0f)
                {
                    // Still on its way here, from the last target or, for the first, from far out.
                    float way = Mathf.SmoothStep(0.0f, 1.0f, 1.0f + sinceHit / (targetStep * AimShare));
                    Vector2 from = index == 0 ? Vector2.zero : map.GetPosition(nextTargets[index - 1].Id);
                    float fromSize = index == 0 ? 2.5f : GetSightSize(nextTargets[index - 1]);
                    InvasionEffects.DrawTarget(effects, Vector2.Lerp(from, position, way),
                        Mathf.Lerp(fromSize, size, way) * 1.2f, Color.white, time);
                    continue;
                }

                if (index > aimedTarget)
                {
                    aimedTarget = index;
                    ShowCaption($"標的 {index + 1}/{nextTargets.Count}　{target.Name}（勝率 {target.WinChance * 100.0f:0}%）");
                }

                // A white flash as it hits, then a steady glow.
                float hit = Mathf.Clamp01(1.0f - sinceHit / 0.25f);
                if (map.TryGetGraphic(target.Id, out MunicipalityShapeGraphic graphic))
                {
                    graphic.SetFlash(Color.Lerp(TargetColor, Color.white, hit),
                        Mathf.Lerp(0.42f + 0.10f * Mathf.Sin(sinceHit * 6.0f), 0.95f, hit));
                }

                InvasionEffects.DrawTarget(effects, position, size * (1.0f + 0.35f * hit),
                    Color.Lerp(TargetColor, Color.white, hit), time);

                Text tag = GetTargetTag(index);
                tag.fontSize = Mathf.RoundToInt(Mathf.Lerp(18.0f, 26.0f, size));
                tag.text = $"{target.WinChance * 100.0f:0}%";
                tag.rectTransform.anchoredPosition = position + new Vector2(0.0f, 20.0f + 10.0f * size);
                tag.gameObject.SetActive(true);
            }

            if (current == nextTargets.Count && aimedTarget < current)
            {
                aimedTarget = current;
                NextTarget best = nextTargets[nextTargets.Count - 1];
                string chance = $"勝率 {best.WinChance * 100.0f:0}%";
                ShowCaption(best.WinChance >= GoodChance
                    ? $"狙える標的は{nextTargets.Count}か所！　一番は{best.Name}（{chance}）"
                    : $"標的{nextTargets.Count}か所は強敵ぞろい…　狙うなら{best.Name}（{chance}）");
            }
        }

        /// <summary>The sight fits the land, so that those of small neighbours stay apart.</summary>
        private float GetSightSize(NextTarget target)
        {
            return Mathf.Clamp(map.GetShownSize(target.Id) * 0.34f / InvasionEffects.TargetRadius, MinTargetSize, 1.0f);
        }

        private void DrawClip(Clip clip, float time)
        {
            Timing timing = GetTiming(clip);
            BattleResult battle = clip.Battle;
            if (!clip.Announced)
            {
                clip.Announced = true;
                ShowBanner(clip);
            }

            if (!clip.Resolved && time >= timing.ClashEnd)
            {
                Resolve(clip);
            }

            if (clip.HasAftermath && !clip.AftermathShown &&
                time >= (clip.Featured ? timing.OutcomeEnd + AftermathDelay : timing.ClashEnd))
            {
                ShowAftermath(clip, time);
            }

            UpdateLand(clip, time, timing);
            if (time >= timing.End)
            {
                return;
            }

            float scale = clip.Featured ? 1.35f : 0.72f;
            Color color = TokyoMapView.GetArmyColor(clip.Attacker);
            var path = new InvasionPath(map.GetPosition(battle.SourceId), map.GetPosition(battle.TargetId));
            float outcome = Mathf.Clamp01((time - timing.ClashEnd) / (timing.OutcomeEnd - timing.ClashEnd));
            float fade = Mathf.Clamp01((timing.End - time) / 0.25f);

            float arrow = Mathf.SmoothStep(0.0f, 1.0f, time / timing.Arrow);
            InvasionEffects.DrawArrow(effects, path, arrow, clip.Featured ? 26.0f : 14.0f, color,
                0.9f * (1.0f - outcome), time, battle.BySea);
            DrawArmy(clip, path, time, timing, outcome, scale, color);

            float clash = (time - timing.MarchEnd) / (timing.ClashEnd - timing.MarchEnd);
            if (clip.Featured && bannerClip == clip)
            {
                scoreboard.SetProgress(Mathf.SmoothStep(0.0f, 1.0f, clash));
                if (clash >= 0.0f && !clip.Resolved)
                {
                    ShowCaption($"{clip.TargetName}で両軍が激突！");
                }
            }

            InvasionEffects.DrawClash(effects, path.End, clash, scale, clip.Featured ? 7 : 2, clip.Seed);
            if (battle.AttackerWon)
            {
                InvasionEffects.DrawVictory(effects, path.End, outcome, scale, color, fade, time);
            }
            else
            {
                InvasionEffects.DrawDefence(effects, path.End, outcome, scale,
                    TokyoMapView.GetArmyColor(clip.Defender), fade);
            }

            if (clip.Featured)
            {
                UpdateStamp(clip, path.End, time - clip.StampTime, fade);
            }
        }

        private void DrawArmy(Clip clip, InvasionPath path, float time, Timing timing, float outcome, float scale,
            Color color)
        {
            BattleResult battle = clip.Battle;
            int most = clip.Featured ? (battle.BySea ? 5 : 10) : (battle.BySea ? 2 : 4);
            // About one figure per 500 troops, but never a lone one.
            int count = Mathf.Clamp(2 + battle.AttackingTroops / 500, Mathf.Min(4, most), most);
            float march = Mathf.Clamp01((time - timing.Arrow) / (timing.MarchEnd - timing.Arrow));
            if (outcome <= 0.0f)
            {
                if (march > 0.0f)
                {
                    // They stop just short of the middle of the fight.
                    InvasionEffects.DrawTroops(effects, path, march * 0.88f, count, scale, color, 1.0f, time,
                        battle.BySea, false);
                }
            }
            else if (battle.AttackerWon)
            {
                InvasionEffects.DrawTroops(effects, path, Mathf.Lerp(0.88f, 1.0f, outcome), count, scale, color,
                    1.0f - outcome, time, battle.BySea, false);
            }
            else
            {
                // The beaten attackers that are left run home.
                InvasionEffects.DrawTroops(effects, path, Mathf.Lerp(0.8f, 0.1f, outcome), Mathf.Max(1, count / 2),
                    scale, color, 1.0f - outcome * outcome, time * 1.5f, battle.BySea, true);
            }
        }

        /// <summary>Flashes the land that is fought over, then lets the winner's colour spread.</summary>
        private void UpdateLand(Clip clip, float time, Timing timing)
        {
            if (time < timing.MarchEnd || !map.TryGetGraphic(clip.Battle.TargetId, out MunicipalityShapeGraphic graphic))
            {
                return;
            }

            if (time < timing.ClashEnd)
            {
                float pulse = Mathf.Abs(Mathf.Sin((time - timing.MarchEnd) * 13.0f));
                graphic.SetFlash(new Color(1.0f, 0.45f, 0.30f), pulse * 0.55f);
            }
            else if (clip.Battle.AttackerWon && time < timing.OutcomeEnd)
            {
                float spread = Mathf.SmoothStep(0.0f, 1.0f, (time - timing.ClashEnd) / (timing.OutcomeEnd - timing.ClashEnd));
                graphic.SetReveal(clip.PreviousFill, clip.RevealCenter, clip.RevealRadius * spread,
                    clip.RevealRadius * 0.07f);
            }
            else
            {
                graphic.ClearEffects();
            }
        }

        /// <summary>The moment the fight is decided: the map and the texts show who won.</summary>
        private void Resolve(Clip clip)
        {
            clip.Resolved = true;
            BattleResult battle = clip.Battle;
            if (map.TryGetGraphic(battle.TargetId, out MunicipalityShapeGraphic graphic))
            {
                graphic.ClearEffects();
                if (battle.AttackerWon)
                {
                    clip.PreviousFill = graphic.FillColor;
                    SetRevealArea(clip, graphic);
                    ShowConquest(battle);
                }
            }

            clip.StampTime = GetTiming(clip).ClashEnd;
            if (!clip.HasAftermath)
            {
                map.ShowStrengthsAfter(battle);
            }

            ShowResult(clip);
        }

        /// <summary>Puts the result of a battle that is not played on the map, so that later ones start from it.</summary>
        private void ApplyOmitted(Clip clip)
        {
            if (clip.Resolved)
            {
                return;
            }

            clip.Resolved = true;
            if (clip.Battle.AttackerWon)
            {
                ShowConquest(clip.Battle);
            }

            ShowAftermathOwners(clip.Battle);
            map.ShowStrengthsAfter(clip.Battle);
        }

        /// <summary>The target and the rest of the beaten faction's land change hands at the same moment.</summary>
        private void ShowConquest(BattleResult battle)
        {
            var newOwners = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [battle.TargetId] = battle.AttackerFactionId,
            };
            foreach (string id in battle.AbsorbedIds)
            {
                newOwners[id] = battle.AttackerFactionId;
            }

            map.ShowNewOwners(military, newOwners);
        }

        /// <summary>What a counterattack took, and the land set free by the attacker's fall.</summary>
        private void ShowAftermathOwners(BattleResult battle)
        {
            var newOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            if (battle.CounterTookSource)
            {
                newOwners[battle.SourceId] = battle.DefenderFactionId;
            }

            if (battle.Collapse != null)
            {
                foreach (string id in battle.Collapse.FreedIds)
                {
                    // Every municipality goes back to the faction it founded, which has its id.
                    newOwners[id] = id;
                }
            }

            map.ShowNewOwners(military, newOwners);
        }

        /// <summary>The counterattack took its toll, and perhaps the attacker's whole empire fell with it.</summary>
        private void ShowAftermath(Clip clip, float time)
        {
            clip.AftermathShown = true;
            BattleResult battle = clip.Battle;
            ShowAftermathOwners(battle);
            map.ShowStrengthsAfter(battle);
            bool isPlayerHit = clip.Attacker.IsPlayer;
            string text = battle.Collapse != null
                ? $"{clip.Attacker.DisplayName}が崩壊、{battle.Collapse.FreedIds.Count}自治体が独立！"
                : battle.CounterTookSource ? $"{clip.Defender.DisplayName}が反撃、{clip.SourceName}を奪取！"
                : $"{clip.Defender.DisplayName}の反撃！　兵 −{battle.CounterLosses:N0}人";
            if (!clip.Featured)
            {
                frontNews.Add(text);
                bannerDetail.text = DescribeFrontNews();
                return;
            }

            if (bannerClip != clip)
            {
                return;
            }

            ShowCaption(EconomyFormat.Colored(text, isPlayerHit ? EconomyFormat.LossColor : UITheme.Notice));
            ShowStamp(battle.Collapse != null ? isPlayerHit ? "帝国崩壊…" : "敵国崩壊！"
                : battle.CounterTookSource ? isPlayerHit ? $"{clip.SourceName} 陥落…" : $"{clip.SourceName} GET！"
                : isPlayerHit ? "反撃された…" : "反撃成功！", !isPlayerHit);
            clip.StampTime = time;
        }

        /// <summary>The colour spreads from the border that the attackers crossed to the far end.</summary>
        private void SetRevealArea(Clip clip, MunicipalityShapeGraphic graphic)
        {
            Vector3 source = map.transform.TransformPoint(map.GetPosition(clip.Battle.SourceId));
            Vector2 from = graphic.LocalToMap(graphic.transform.InverseTransformPoint(source));
            float nearest = float.MaxValue;
            foreach (MapOutline outline in graphic.Shape.Outlines)
            {
                for (int index = 0; index < outline.PointCount; index++)
                {
                    float distance = Vector2.Distance(from, outline.GetPoint(index));
                    if (distance < nearest)
                    {
                        nearest = distance;
                        clip.RevealCenter = outline.GetPoint(index);
                    }
                }
            }

            clip.RevealRadius = 0.0f;
            foreach (MapOutline outline in graphic.Shape.Outlines)
            {
                for (int index = 0; index < outline.PointCount; index++)
                {
                    clip.RevealRadius = Mathf.Max(clip.RevealRadius,
                        Vector2.Distance(clip.RevealCenter, outline.GetPoint(index)));
                }
            }

            // The circle is cut with straight sides, so go a little beyond the farthest point.
            clip.RevealRadius *= 1.02f;
        }

        // ----- Texts -----

        private void HideTexts()
        {
            scoreboard.Hide();
            banner.gameObject.SetActive(false);
            caption.gameObject.SetActive(false);
            stamp.gameObject.SetActive(false);
            rankingView.Hide();
            foreach (Text tag in targetTags)
            {
                tag.gameObject.SetActive(false);
            }
        }

        private void ShowCaption(string text)
        {
            captionText.text = text;
            caption.gameObject.SetActive(true);
        }

        private void ShowBanner(Clip clip)
        {
            // Among quick clips the news stay up and only grow.
            if (!clip.Featured && bannerClip != null && !bannerClip.Featured)
            {
                return;
            }

            bannerClip = clip;
            HideTexts();
            if (!clip.Featured)
            {
                bannerDetail.text = frontNews.Count > 0
                    ? DescribeFrontNews()
                    : $"{ColoredName(clip.Attacker)}が{clip.TargetName}へ侵攻";
                banner.gameObject.SetActive(true);
                return;
            }

            BattleResult battle = clip.Battle;
            string route = battle.BySea ? "海路で" : string.Empty;
            scoreboard.Show(battle, clip.Attacker, clip.Defender, clip.Coalition, clip.Attacker.IsPlayer
                ? $"{clip.SourceName}　→　{clip.TargetName}"
                : EconomyFormat.Colored($"敵襲！　{clip.TargetName}防衛戦", EconomyFormat.LossColor));
            string conditions = DescribeConditions(clip);
            ShowCaption(conditions.Length > 0 ? conditions
                : clip.Attacker.IsPlayer
                ? $"{clip.SourceName}から{route}{clip.TargetName}へ進軍開始！"
                : $"{clip.Attacker.DisplayName}が{route}{clip.TargetName}に迫る！");
        }

        private void ShowResult(Clip clip)
        {
            BattleResult battle = clip.Battle;
            if (!clip.Featured)
            {
                string news = battle.AttackerWon
                    ? battle.AbsorbedIds.Count > 0
                        ? $"{ColoredName(clip.Attacker)}が{clip.Defender.DisplayName}の{battle.AbsorbedIds.Count + 1}自治体を吸収"
                        : $"{ColoredName(clip.Attacker)}が{clip.TargetName}を占領　{clip.Defender.DisplayName}は滅亡"
                    : $"{ColoredName(clip.Defender)}{(clip.Coalition != null ? "の連合軍" : string.Empty)}が{clip.TargetName}を守り切る";
                frontNews.Add(news);
                bannerDetail.text = DescribeFrontNews();
                return;
            }

            if (bannerClip != clip)
            {
                return;
            }

            bool playerWon = battle.AttackerWon == clip.Attacker.IsPlayer;
            scoreboard.ShowLosses();
            ShowCaption(EconomyFormat.Colored(DescribeOutcome(clip, playerWon),
                playerWon ? UITheme.Notice : EconomyFormat.LossColor));

            ShowStamp(clip.Attacker.IsPlayer
                ? !playerWon ? "敗北…"
                : battle.AbsorbedIds.Count > 0 ? $"{battle.AbsorbedIds.Count + 1}領土 GET！" : $"{clip.TargetName} GET！"
                : playerWon ? "防衛成功！" : $"{clip.TargetName} 陥落…", playerWon);
        }

        private void ShowStamp(string text, bool playerWon)
        {
            stampText.text = text;
            stampText.color = playerWon ? new Color(1.0f, 0.88f, 0.42f) : new Color(0.80f, 0.85f, 0.95f);
            stamp.color = playerWon ? WonStampColor : LostStampColor;
            stamp.rectTransform.sizeDelta = new Vector2(MeasureStamp(stampText.text) + 80.0f, 116.0f);
            stamp.gameObject.SetActive(true);
        }

        private string JoinNames(IReadOnlyList<string> factionIds)
        {
            var names = new List<string>();
            foreach (string id in factionIds)
            {
                if (military.TryGetFaction(id, out Faction faction))
                {
                    names.Add(faction.Name);
                }
            }

            return string.Join("・", names);
        }

        /// <summary>The event on the way and who came to help, or an empty text when there was neither.</summary>
        private static string DescribeConditions(Clip clip)
        {
            float change = clip.Battle.Event.StrengthChange;
            string attack = change == 0.0f ? string.Empty
                : $"{clip.Battle.Event.Name}で攻撃側{(change > 0.0f ? "+" : "−")}{Mathf.Abs(change) * 100.0f:0}%！";
            if (clip.AttackAllies.Length > 0)
            {
                attack += (attack.Length > 0 ? "　" : string.Empty) + $"{clip.AttackAllies}が攻撃側に加勢！";
            }

            string defense = clip.DefenseAllies;
            if (clip.Coalition != null)
            {
                defense += (defense.Length > 0 ? "・" : string.Empty) + clip.Coalition.Name;
            }

            if (defense.Length > 0)
            {
                defense += "が守備側に加勢！";
            }

            // Everything on one line where it fits, or else smaller, with a line for each side.
            string line = attack.Length > 0 && defense.Length > 0 ? $"{attack}　{defense}" : attack + defense;
            return line.Length <= CaptionLineLength ? line
                : $"<size=20>{(attack.Length > 0 && defense.Length > 0 ? $"{attack}\n{defense}" : line)}</size>";
        }

        private static string DescribeOutcome(Clip clip, bool playerWon)
        {
            BattleResult battle = clip.Battle;
            if (!battle.AttackerWon)
            {
                return playerWon
                    ? $"{clip.Attacker.DisplayName}を撃退し、{clip.TargetName}を守り切った！"
                    : $"{clip.TargetName}の守りを崩せず敗北…" +
                      (battle.CounterRoll?.Success == false ? "　反撃は食い止めた" : string.Empty);
            }

            if (playerWon && battle.Roll.Chance < ComebackChance)
            {
                return $"勝率{battle.Roll.Chance * 100.0f:0}%からの大逆転勝利！";
            }

            return battle.AbsorbedIds.Count > 0
                ? $"{clip.Defender.DisplayName}の{battle.AbsorbedIds.Count + 1}領土をまるごと吸収！"
                : $"{clip.TargetName}が陥落、{clip.Defender.DisplayName}は滅亡！";
        }

        private string DescribeFrontNews()
        {
            int first = Mathf.Max(0, frontNews.Count - NewsLines);
            return string.Join("\n", frontNews.GetRange(first, frontNews.Count - first));
        }

        private static string ColoredName(Faction faction)
        {
            // The army colours are too deep for text on a dark card.
            return EconomyFormat.Colored(faction.DisplayName,
                Color.Lerp(TokyoMapView.GetArmyColor(faction), Color.white, 0.4f));
        }

        /// <summary>About how wide the stamp's text is: Latin letters take less room.</summary>
        private static float MeasureStamp(string text)
        {
            float width = 0.0f;
            foreach (char letter in text)
            {
                width += letter < 128 ? StampFontSize * 0.62f : StampFontSize;
            }

            return width;
        }

        /// <summary>The big stamp below the target, which lands from large to its own size.</summary>
        private void UpdateStamp(Clip clip, Vector2 target, float time, float fade)
        {
            if (!clip.Resolved || bannerClip != clip)
            {
                return;
            }

            Vector2 half = ((RectTransform)overlay.transform).sizeDelta * 0.5f;
            float reach = stamp.rectTransform.sizeDelta.x * 0.5f + 20.0f;
            stamp.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(target.x, -half.x + reach, half.x - reach),
                Mathf.Clamp(target.y - 125.0f, -half.y + CaptionBottom + 130.0f, half.y - BannerHeight - 110.0f));
            float landed = Mathf.Clamp01(time / 0.22f);
            float size = Mathf.Lerp(2.2f, 1.0f, landed * landed);
            stamp.rectTransform.localScale = new Vector3(size, size, 1.0f);
            SetAlpha(stamp, landed * fade * 0.96f);
            SetAlpha(stampText, landed * fade);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
