using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// Plays invasions that have already been decided on the map: an arrow, marching troops or ships,
    /// the fight, and the winner's colour spreading over the land. Invasions with the player are played
    /// one at a time from close up; those among other factions are short and overlap. A tap anywhere
    /// skips to the end.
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
            public bool Featured;
            public MapCamera Camera;
            public float Start;
            public int Seed;
            public bool Announced;
            public bool Resolved;
            public Color PreviousFill;
            public Vector2 RevealCenter;
            public float RevealRadius;
        }

        private static readonly Timing FeaturedTiming = new Timing(0.45f, 0.95f, 1.15f, 0.9f, 0.9f);
        private static readonly Timing QuickTiming = new Timing(0.22f, 0.36f, 0.42f, 0.4f, 0.25f);
        private static readonly Color BannerColor = new Color(0.03f, 0.05f, 0.09f, 0.88f);
        private static readonly Color SubtleTextColor = new Color(0.78f, 0.83f, 0.90f);

        private const float CameraSeconds = 0.4f;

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
        private const float BannerWidth = 740.0f;
        private const float BannerHeight = 96.0f;

        private readonly List<Clip> clips = new List<Clip>();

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

        private EffectGraphic effects;
        private GameObject overlay;
        private Image bannerStripe;
        private Text bannerTitle;
        private Text bannerDetail;
        private Text stamp;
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
        /// Plays the battles in order. The map must be showing how things stood before the first of
        /// them. Calls <paramref name="onFinished"/> at the end, also when skipped.
        /// </summary>
        public void Play(MilitarySystem militarySystem, EconomySystem economy, IReadOnlyList<BattleResult> battles,
            Action onFinished)
        {
            military = militarySystem;
            finished = onFinished;
            clock = 0.0f;
            cameraBefore = map.CurrentCamera;
            cameraFrom = cameraBefore;
            cameraTo = cameraBefore;
            cameraStart = 0.0f;
            bannerClip = null;
            Schedule(economy, battles);

            bannerStripe.transform.parent.gameObject.SetActive(false);
            stamp.gameObject.SetActive(false);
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

            stamp = ScreenUIFactory.CreateText(overlay.transform, "InvasionStamp", string.Empty, Vector2.zero,
                new Vector2(700.0f, 110.0f), 76, TextAnchor.MiddleCenter, true);
            stamp.raycastTarget = false;
            Outline outline = stamp.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.03f, 0.05f, 0.09f, 0.95f);
            outline.effectDistance = new Vector2(4.0f, -4.0f);

            Image banner = ScreenUIFactory.CreateImage(overlay.transform, "InvasionBanner",
                new Vector2(0.0f, size.y * 0.5f - BannerHeight * 0.5f - 12.0f), new Vector2(BannerWidth, BannerHeight),
                BannerColor);
            bannerStripe = ScreenUIFactory.CreateImage(banner.transform, "BannerStripe",
                new Vector2(-BannerWidth * 0.5f + 6.0f, 0.0f), new Vector2(12.0f, BannerHeight), Color.white);
            bannerTitle = ScreenUIFactory.CreateText(banner.transform, "BannerTitle", string.Empty,
                new Vector2(6.0f, 18.0f), new Vector2(BannerWidth - 48.0f, 46.0f), 32, TextAnchor.MiddleCenter, true);
            bannerDetail = ScreenUIFactory.CreateText(banner.transform, "BannerDetail", string.Empty,
                new Vector2(6.0f, -24.0f), new Vector2(BannerWidth - 48.0f, 34.0f), 21, TextAnchor.MiddleCenter);
            bannerDetail.color = SubtleTextColor;

            Image hint = ScreenUIFactory.CreateImage(overlay.transform, "SkipHint",
                new Vector2(size.x * 0.5f - 98.0f, size.y * 0.5f - 40.0f), new Vector2(172.0f, 52.0f), BannerColor);
            ScreenUIFactory.CreateText(hint.transform, "SkipHintText", "タップでスキップ", Vector2.zero,
                new Vector2(166.0f, 48.0f), 19, TextAnchor.MiddleCenter, true);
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
                    Featured = attacker.IsPlayer || defender.IsPlayer,
                    Seed = clips.Count * 100 + attacker.Index,
                };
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

        private static Timing GetTiming(Clip clip)
        {
            return clip.Featured ? FeaturedTiming : QuickTiming;
        }

        // ----- Playing -----

        private void Update()
        {
            clock += Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds) * (IsFeaturedPlaying() ? 1.0f : quickSpeed);
            if (clock >= endTime)
            {
                Finish();
                return;
            }

            Draw();
        }

        private bool IsFeaturedPlaying()
        {
            foreach (Clip clip in clips)
            {
                if (clip.Featured && clock >= clip.Start && clock < clip.Start + FeaturedTiming.End)
                {
                    return true;
                }
            }

            return false;
        }

        private void Skip()
        {
            if (clock >= SkipGuardSeconds)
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

            clips.Clear();
            effects.Clear();
            effects.Apply();
            map.CurrentCamera = cameraBefore;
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
                if (time >= 0.0f)
                {
                    DrawClip(clip, time);
                }
            }

            effects.Apply();
        }

        private void MoveCamera()
        {
            // The view turns to a clip just before it starts.
            foreach (Clip clip in clips)
            {
                if (clock >= clip.Start - CameraSeconds && clock < clip.Start && !clip.Camera.IsSameAs(cameraTo))
                {
                    cameraFrom = map.CurrentCamera;
                    cameraTo = clip.Camera;
                    cameraStart = clip.Start - CameraSeconds;
                }
            }

            if (!map.CurrentCamera.IsSameAs(cameraTo))
            {
                float amount = Mathf.SmoothStep(0.0f, 1.0f, (clock - cameraStart) / CameraSeconds);
                map.CurrentCamera = MapCamera.Lerp(cameraFrom, cameraTo, amount);
            }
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
                UpdateStamp(clip, path.End, time - timing.ClashEnd, fade);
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
                    map.ShowConquest(military, battle.TargetId, battle.AttackerFactionId);
                }
            }

            ShowBannerResult(clip);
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

        private void ShowBanner(Clip clip)
        {
            BattleResult battle = clip.Battle;
            // Among quick clips the banner stays with the newest result until the next one.
            if (!clip.Featured && bannerClip != null && !bannerClip.Featured)
            {
                return;
            }

            bannerClip = clip;
            bannerStripe.transform.parent.gameObject.SetActive(true);
            bannerStripe.color = TokyoMapView.GetArmyColor(clip.Attacker);
            stamp.gameObject.SetActive(false);
            if (!clip.Featured)
            {
                bannerTitle.text = "他勢力の動き";
                bannerDetail.text = $"{clip.Attacker.DisplayName}が{clip.TargetName}へ侵攻";
                return;
            }

            bannerTitle.text = clip.Attacker.IsPlayer
                ? $"{clip.SourceName}　→　{clip.TargetName}へ侵攻！"
                : EconomyFormat.Colored($"敵襲！　{clip.TargetName}が攻め込まれています", EconomyFormat.LossColor);
            string route = battle.BySea ? "海路　" : string.Empty;
            bannerDetail.text = $"{route}{clip.Attacker.DisplayName} {battle.AttackingTroops:N0}人　対　" +
                                $"{clip.Defender.DisplayName} {battle.DefendingTroops:N0}人";
        }

        private void ShowBannerResult(Clip clip)
        {
            BattleResult battle = clip.Battle;
            bannerStripe.color = TokyoMapView.GetArmyColor(clip.Attacker);
            if (!clip.Featured)
            {
                bannerDetail.text = battle.Summary;
                return;
            }

            bool playerWon = battle.AttackerWon == clip.Attacker.IsPlayer;
            string title = clip.Attacker.IsPlayer
                ? playerWon ? $"勝利！　{clip.TargetName}を占領" : $"敗北…　{clip.TargetName}から撤退"
                : playerWon ? $"防衛成功！　{clip.TargetName}を守り切りました" : $"{clip.TargetName}を奪われました";
            Color color = playerWon ? EconomyFormat.GainColor : EconomyFormat.LossColor;
            bannerTitle.text = EconomyFormat.Colored(title, color);
            bannerDetail.text = $"損害　{clip.Attacker.DisplayName} {battle.AttackerLosses:N0}人　／　" +
                                $"{clip.Defender.DisplayName} {battle.DefenderLosses:N0}人";

            stamp.text = clip.Attacker.IsPlayer
                ? playerWon ? "占領！" : "撃退された…"
                : playerWon ? "防衛成功！" : "陥落…";
            stamp.color = playerWon ? new Color(1.0f, 0.86f, 0.35f) : new Color(0.78f, 0.84f, 0.95f);
            stamp.gameObject.SetActive(true);
        }

        /// <summary>The big word below the target, which lands from large to its own size.</summary>
        private void UpdateStamp(Clip clip, Vector2 target, float time, float fade)
        {
            if (!clip.Resolved || bannerClip != clip)
            {
                return;
            }

            Vector2 half = ((RectTransform)overlay.transform).sizeDelta * 0.5f;
            stamp.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(target.x, -half.x + 280.0f, half.x - 280.0f),
                Mathf.Clamp(target.y - 95.0f, -half.y + 60.0f, half.y - 180.0f));
            float landed = Mathf.Clamp01(time / 0.22f);
            float size = Mathf.Lerp(2.2f, 1.0f, landed * landed);
            stamp.rectTransform.localScale = new Vector3(size, size, 1.0f);
            Color color = stamp.color;
            color.a = landed * fade;
            stamp.color = color;
        }
    }
}
