using System;
using System.Collections.Generic;
using TokyoDominion.Core;
using TokyoDominion.Military;
using TokyoDominion.Roulette;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>How a roulette ended, for the dialog to show once the wheel has stopped.</summary>
    internal sealed class RouletteOutcome
    {
        public RouletteOutcome(RouletteRoll roll, string headline, string detail)
        {
            Roll = roll;
            Headline = headline;
            Detail = detail;
        }

        /// <summary>
        /// For an action that spins once for each of several places: every draw. The wheel ends up with a slice
        /// for each of them.
        /// </summary>
        public RouletteOutcome(IReadOnlyList<RouletteRoll> rolls, string headline, string detail)
            : this(rolls[0], headline, detail)
        {
            Rolls = rolls;
        }

        public RouletteRoll Roll { get; }

        /// <summary>Every draw when there were several, otherwise null.</summary>
        public IReadOnlyList<RouletteRoll> Rolls { get; }

        /// <summary>True when the action, or at least one of its draws, succeeded.</summary>
        public bool Success
        {
            get
            {
                if (Rolls == null)
                {
                    return Roll.Success;
                }

                foreach (RouletteRoll roll in Rolls)
                {
                    if (roll.Success)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>True when nothing succeeded but part of the effect was still achieved.</summary>
        private bool IsPartial
        {
            get
            {
                if (Rolls == null)
                {
                    return Roll.IsPartial;
                }

                foreach (RouletteRoll roll in Rolls)
                {
                    if (roll.IsPartial)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public Color Color => Success ? EconomyFormat.GainColor : IsPartial ? UITheme.Notice : EconomyFormat.LossColor;

        public string Headline { get; }
        public string Detail { get; }
    }

    /// <summary>
    /// An action the player wants to try. The functions take the number of boost steps (0 to
    /// <see cref="RouletteBalance.MaxBoost"/>), so the dialog can show what more money would change.
    /// </summary>
    internal sealed class RouletteRequest
    {
        public string Title { get; set; }
        public string Description { get; set; }

        /// <summary>
        /// True when some of the misses still have part of the effect (小成功), which the wheel shows as △.
        /// </summary>
        public bool HasPartialEffect { get; set; }

        /// <summary>What the extra money buys when that is not the chance itself, e.g. "戦力 +10%".</summary>
        public Func<int, string> GetBoostEffect { get; set; }
        public Func<int, float> GetChance { get; set; }
        public Func<int, float> GetCost { get; set; }

        /// <summary>
        /// What the button for an amount of extra money says instead of that amount. Null, or returning null,
        /// for the amount.
        /// </summary>
        public Func<int, string> GetPriceLabel { get; set; }

        /// <summary>Text to put before the note below the cost, e.g. what would be left. None by default.</summary>
        public Func<int, string> GetCostNote { get; set; }

        /// <summary>Why the action cannot be done with this much extra money, or null when it can.</summary>
        public Func<int, string> GetBlocker { get; set; }

        /// <summary>Carries out the action. Null when it turned out to be impossible.</summary>
        public Func<int, RouletteOutcome> Execute { get; set; }

        /// <summary>Called when the player closes the result, to refresh the screen behind.</summary>
        public Action Finished { get; set; }

        /// <summary>
        /// The button that gives the action up, and what doing so costs. By default nothing happens. Without a
        /// label there is no such button, and the roulette has to be spun.
        /// </summary>
        public string CancelLabel { get; set; } = "やめる";
        public Action Cancelled { get; set; }
    }

    /// <summary>The event roulette before an invasion.</summary>
    internal sealed class InvasionEventRequest
    {
        public string Title { get; set; }
        public string Description { get; set; }

        /// <summary>What the player should know before setting out.</summary>
        public string Outlook { get; set; }

        /// <summary>Sets out. Null when it turned out to be impossible.</summary>
        public Func<InvasionPlan> Spin { get; set; }

        /// <summary>What the event and a coalition mean for the battle.</summary>
        public Func<InvasionPlan, string> Describe { get; set; }

        /// <summary>Called when the player closes the result, to decide whether to fight.</summary>
        public Action<InvasionPlan> Finished { get; set; }
    }

    /// <summary>
    /// The roulette window, used for actions (success or failure), for the event before an invasion and
    /// for the special assist. The
    /// game decides the result the moment the player presses 回す; the wheel then turns to where
    /// that draw landed.
    /// </summary>
    internal sealed class RouletteDialogView : MonoBehaviour
    {
        private static readonly Color SubtleTextColor = UITheme.SubtleText;
        private static readonly Color BoxColor = UITheme.Card;
        private static readonly Color SuccessColor = new Color(0.10f, 0.47f, 0.37f);
        private static readonly Color PartialColor = new Color(0.62f, 0.45f, 0.12f);
        private static readonly Color FailureColor = new Color(0.46f, 0.07f, 0.12f);
        private static readonly Color LargeColor = new Color(0.76f, 0.50f, 0.14f);
        private static readonly Color MediumColor = new Color(0.42f, 0.27f, 0.64f);
        private static readonly Color SmallColor = new Color(0.16f, 0.35f, 0.66f);
        private static readonly Color MissColor = new Color(0.20f, 0.21f, 0.31f);

        private const float DialogWidth = 1120.0f;
        private const float DialogHeight = 740.0f;
        private const float WheelSize = 480.0f;
        private const float WheelX = -280.0f;
        private const float WheelY = -50.0f;
        private const float ColumnX = 275.0f;
        private const float ColumnWidth = 480.0f;

        /// <summary>The success and failure shares are each split into this many slices around the wheel.</summary>
        private const int Repeats = 4;

        /// <summary>With three outcomes, fewer and wider slices keep the failing ones easy to see.</summary>
        private const int PartialRepeats = 2;
        private const float SpinSeconds = 2.6f;
        private const int SpinTurns = 5;

        /// <summary>A button for one amount of extra money, with the chance that it buys.</summary>
        private sealed class BoostOption
        {
            public Button Button;
            public Text Price;
            public Text Chance;
        }

        private enum Phase
        {
            Ready,
            Spinning,
            Done,
        }

        private readonly List<GameObject> wheelLabels = new List<GameObject>();
        private readonly List<BoostOption> boostOptions = new List<BoostOption>();

        private Phase phase;
        private RouletteRequest request;
        private InvasionEventRequest eventRequest;
        private string doneLabel;
        private AssistSystem assist;
        private Action finished;
        private int boost;
        private float spinTime;
        private float targetAngle;
        private string resultHeadline;
        private string resultDetail;
        private Color resultColor;
        private IReadOnlyList<RouletteRoll> resultRolls;
        private int wheelRepeats = Repeats;

        private Text titleText;
        private Text descriptionText;
        private Text hubText;
        private Text pointerText;
        private Text resultText;
        private Text resultDetailText;
        private GameObject boostBox;
        private Text costText;
        private Button mainButton;
        private Button cancelButton;
        private RouletteWheelGraphic wheel;

        public static RouletteDialogView Create(Transform parent)
        {
            Image shade = ScreenUIFactory.CreateImage(parent, "RouletteOverlay", Vector2.zero,
                new Vector2(3840.0f, 2160.0f), UITheme.Shade, true);
            RouletteDialogView view = shade.gameObject.AddComponent<RouletteDialogView>();
            view.Build();
            shade.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Opens the window for an action, where extra money can be added before the spin.</summary>
        public void ShowAction(RouletteRequest newRequest)
        {
            request = newRequest;
            eventRequest = null;
            assist = null;
            finished = newRequest.Finished;
            boost = 0;
            boostBox.SetActive(true);
            Open(newRequest.Title, newRequest.Description);
            SetLabel(cancelButton, newRequest.CancelLabel ?? string.Empty);
            cancelButton.gameObject.SetActive(newRequest.CancelLabel != null);
            RefreshAction();
        }

        /// <summary>Opens the event roulette that is spun when an army sets out.</summary>
        public void ShowEvent(InvasionEventRequest newRequest)
        {
            request = null;
            eventRequest = newRequest;
            assist = null;
            boostBox.SetActive(false);
            Open(newRequest.Title, newRequest.Description);
            doneLabel = "作戦を決める";
            ShowEventWheel();
            resultDetailText.text = newRequest.Outlook;
            SetMainButton("出陣する", null);
        }

        /// <summary>Opens the player's waiting special assist roulette. It has to be spun.</summary>
        public void ShowAssist(MilitarySystem military, Action onFinished)
        {
            request = null;
            eventRequest = null;
            assist = military.Assist;
            finished = onFinished;
            boostBox.SetActive(false);

            StrengthTier tier = assist.GetTier(military.PlayerFaction.Id);
            Open(EconomyFormat.Colored("特別アシストルーレット発生！", UITheme.Notice),
                $"勢力の強さ: <b>{AssistSystem.GetTierLabel(tier)}</b>　弱い勢力ほど強いアシストが多くなります");
            ShowAssistWheel(assist.GetWheel(military.PlayerFaction.Id));
            resultDetailText.text =
                Legend(LargeColor, "強いアシスト", tier, AssistGrade.Large) + "\n" +
                Legend(MediumColor, "中くらいのアシスト", tier, AssistGrade.Medium) + "\n" +
                Legend(SmallColor, "小さなアシスト", tier, AssistGrade.Small) + "\n" +
                Legend(MissColor, "ハズレ", tier, AssistGrade.Miss);
            cancelButton.gameObject.SetActive(false);
            SetMainButton("回す", null);
        }

        private static string Legend(Color color, string label, StrengthTier tier, AssistGrade grade)
        {
            return $"{EconomyFormat.Colored("■", color)} {label}　{AssistCatalog.CountSlots(tier, grade)}枠";
        }

        private void Build()
        {
            Image dialog = ScreenUIFactory.CreatePanel(transform, "RouletteDialog", Vector2.zero,
                new Vector2(DialogWidth, DialogHeight));
            Transform root = dialog.transform;
            float top = DialogHeight * 0.5f;

            titleText = ScreenUIFactory.CreateText(root, "RouletteTitle", string.Empty,
                new Vector2(0.0f, top - 48.0f), new Vector2(DialogWidth - 80.0f, 56.0f), 36,
                TextAnchor.MiddleCenter, true);
            descriptionText = ScreenUIFactory.CreateText(root, "RouletteDescription", string.Empty,
                new Vector2(0.0f, top - 98.0f), new Vector2(DialogWidth - 80.0f, 40.0f), 22, TextAnchor.MiddleCenter);
            descriptionText.color = SubtleTextColor;

            GameObject wheelObject = ScreenUIFactory.CreateRectObject("Wheel", root, new Vector2(WheelX, WheelY),
                new Vector2(WheelSize, WheelSize));
            wheel = wheelObject.AddComponent<RouletteWheelGraphic>();
            wheel.raycastTarget = false;
            hubText = ScreenUIFactory.CreateText(root, "WheelHub", string.Empty, new Vector2(WheelX, WheelY),
                new Vector2(160.0f, 100.0f), 24, TextAnchor.MiddleCenter, true);
            pointerText = ScreenUIFactory.CreateText(root, "WheelPointer", "▼", new Vector2(WheelX, WheelY + WheelSize * 0.5f + 6.0f),
                new Vector2(80.0f, 60.0f), 48, TextAnchor.MiddleCenter, true);

            BuildBoostBox(root);
            resultText = ScreenUIFactory.CreateText(root, "RouletteResult", string.Empty,
                new Vector2(ColumnX, 175.0f), new Vector2(ColumnWidth, 70.0f), 44, TextAnchor.MiddleCenter, true);
            resultDetailText = ScreenUIFactory.CreateText(root, "RouletteResultDetail", string.Empty,
                new Vector2(ColumnX, 30.0f), new Vector2(ColumnWidth, 200.0f), 25, TextAnchor.MiddleCenter);

            mainButton = ScreenUIFactory.CreateButton(root, "回す", new Vector2(ColumnX, -192.0f),
                new Vector2(ColumnWidth, 92.0f), PressMain, 32);
            cancelButton = ScreenUIFactory.CreateButton(root, "やめる", new Vector2(ColumnX, -292.0f),
                new Vector2(ColumnWidth, 84.0f), Cancel, 24);
            ScreenUIFactory.SetButtonState(cancelButton, false, true);
        }

        private void BuildBoostBox(Transform root)
        {
            const float boxHeight = 368.0f;
            const float optionHeight = 118.0f;
            const float optionGap = 8.0f;
            const int optionColumns = 2;
            float optionWidth = (ColumnWidth - 32.0f - optionGap) / optionColumns;
            Image box = ScreenUIFactory.CreateCard(root, "BoostBox", new Vector2(ColumnX, 50.0f),
                new Vector2(ColumnWidth, boxHeight), BoxColor);
            boostBox = box.gameObject;
            float top = boxHeight * 0.5f;
            ScreenUIFactory.CreateText(box.transform, "BoostTitle", "追加資金で成功率アップ", new Vector2(0.0f, top - 28.0f),
                new Vector2(ColumnWidth - 40.0f, 40.0f), 26, TextAnchor.MiddleCenter, true);
            for (int step = 0; step <= RouletteBalance.MaxBoost; step++)
            {
                int chosen = step;
                float x = (step % optionColumns - 0.5f) * (optionWidth + optionGap);
                float y = top - 50.0f - optionHeight * 0.5f - (optionHeight + optionGap) * (step / optionColumns);
                Button button = ScreenUIFactory.CreateButton(box.transform, string.Empty, new Vector2(x, y),
                    new Vector2(optionWidth, optionHeight), () => SelectBoost(chosen), 22);
                button.gameObject.name = $"BoostOption{step}";
                Text price = button.GetComponentInChildren<Text>();
                // The chance on top, and below it what it costs.
                price.rectTransform.anchoredPosition = new Vector2(0.0f, -20.0f);
                price.rectTransform.sizeDelta = new Vector2(optionWidth - 16.0f, 60.0f);
                Text chance = ScreenUIFactory.CreateText(button.transform, "Chance", string.Empty, new Vector2(0.0f, 34.0f),
                    new Vector2(optionWidth - 16.0f, 40.0f), 32, TextAnchor.MiddleCenter, true);
                chance.raycastTarget = false;
                boostOptions.Add(new BoostOption { Button = button, Price = price, Chance = chance });
            }

            costText = ScreenUIFactory.CreateText(box.transform, "BoostCost", string.Empty,
                new Vector2(0.0f, -top + 34.0f), new Vector2(ColumnWidth - 40.0f, 56.0f), 24, TextAnchor.MiddleCenter);
        }

        private void Open(string title, string description)
        {
            phase = Phase.Ready;
            doneLabel = "閉じる";
            SetLabel(cancelButton, "やめる");
            titleText.text = title;
            descriptionText.text = description;
            resultText.text = string.Empty;
            resultDetailText.text = string.Empty;
            hubText.text = string.Empty;
            resultRolls = null;
            pointerText.gameObject.SetActive(true);
            wheel.rectTransform.localEulerAngles = Vector3.zero;
            cancelButton.gameObject.SetActive(true);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        // ----- Before the spin -----

        private void SelectBoost(int step)
        {
            if (phase == Phase.Ready && request != null)
            {
                boost = RouletteBalance.ClampBoost(step);
                RefreshAction();
            }
        }

        private void RefreshAction()
        {
            float chance = request.GetChance(boost);
            ShowActionWheel(chance);
            hubText.text = $"<size=20>成功率</size>\n<size=40>{chance * 100.0f:0}%</size>";
            for (int step = 0; step < boostOptions.Count; step++)
            {
                RefreshBoostOption(step);
            }

            float cost = request.GetCost(boost);
            costText.text = $"費用の合計 <b>{(cost > 0.0f ? EconomyFormat.Money(cost) : "なし")}</b>" +
                            (cost > 0.0f
                                ? $"\n<size=18>{request.GetCostNote?.Invoke(boost)}{(request.HasPartialEffect ? DescribeMisses(chance) : "失敗しても費用は戻りません")}</size>"
                                : string.Empty);
            SetMainButton("回す", request.GetBlocker(boost));
        }

        private void RefreshBoostOption(int step)
        {
            BoostOption option = boostOptions[step];
            string note = request.GetBoostEffect?.Invoke(step);
            bool available = true;
            if (step > 0)
            {
                string blocker = request.GetBlocker(step);
                // Beyond the highest chance more money would buy nothing.
                bool useless = request.GetChance(step - 1) >= RouletteBalance.MaxChance;
                available = blocker == null && !useless;
                note = useless ? "成功率は上限です" : blocker ?? note;
            }

            string price = step == 0
                ? "追加なし"
                : request.GetPriceLabel?.Invoke(step) ??
                  $"追加 {EconomyFormat.Money(request.GetCost(step) - request.GetCost(0))}";
            option.Price.text = step == 0 || string.IsNullOrEmpty(note) ? price : $"{price}\n<size=18>{note}</size>";
            option.Chance.text = $"{request.GetChance(step) * 100.0f:0}%";
            Color textColor = available ? Color.white : SubtleTextColor;
            option.Price.color = textColor;
            option.Chance.color = textColor;
            option.Button.interactable = available;
            ScreenUIFactory.SetButtonState(option.Button, step == boost, !available);
        }

        /// <summary>What the slices other than a success mean.</summary>
        private static string DescribeMisses(float chance)
        {
            float failure = RouletteBalance.FailureChance(chance);
            string partial = 1.0f - chance - failure > 0.0001f
                ? $"△は効果{RouletteBalance.PartialEffect * 100.0f:0}%・" : string.Empty;
            return $"{partial}×は失敗（{failure * 100.0f:0}%）";
        }

        private void SetMainButton(string label, string blocker)
        {
            mainButton.interactable = blocker == null;
            SetLabel(mainButton, blocker ?? label);
            ScreenUIFactory.SetButtonState(mainButton, blocker == null, true);
        }

        private static void SetLabel(Button button, string label)
        {
            button.GetComponentInChildren<Text>().text = label;
        }

        // ----- Drawing the wheel -----

        private void ShowActionWheel(float chance)
        {
            ClearLabels();
            var slices = new List<WheelSlice>();
            wheelRepeats = request.HasPartialEffect ? PartialRepeats : Repeats;
            float failure = request.HasPartialEffect ? RouletteBalance.FailureChance(chance) : 1.0f - chance;
            for (int index = 0; index < wheelRepeats; index++)
            {
                float start = (float)index / wheelRepeats;
                float end = (index + 1.0f) / wheelRepeats;
                float middle = start + chance / wheelRepeats;
                float failing = Mathf.Max(middle, end - failure / wheelRepeats);
                AddActionSlice(slices, start, middle, "○", SuccessColor);
                // Rounding can leave a sliver between the two when there is no 小成功.
                if (failing - middle < 0.0001f)
                {
                    failing = middle;
                }

                AddActionSlice(slices, middle, failing, "△", PartialColor);
                AddActionSlice(slices, failing, end, "×", FailureColor);
            }

            wheel.SetSlices(slices);
        }

        /// <summary>The wheel after several draws: a slice for each, in order, clockwise from the top.</summary>
        private void ShowTallyWheel(IReadOnlyList<RouletteRoll> rolls)
        {
            ClearLabels();
            int successes = 0;
            var slices = new List<WheelSlice>();
            for (int index = 0; index < rolls.Count; index++)
            {
                bool success = rolls[index].Success;
                bool partial = rolls[index].IsPartial;
                successes += success ? 1 : 0;
                AddActionSlice(slices, (float)index / rolls.Count, (index + 1.0f) / rolls.Count,
                    success ? "○" : partial ? "△" : "×", success ? SuccessColor : partial ? PartialColor : FailureColor);
            }

            wheel.SetSlices(slices);
            wheel.rectTransform.localEulerAngles = Vector3.zero;
            // No single place on this wheel was drawn.
            pointerText.gameObject.SetActive(false);
            hubText.text = $"<size=20>成功</size>\n<size=36>{successes}</size><size=22>/{rolls.Count}</size>";
        }

        private void AddActionSlice(List<WheelSlice> slices, float start, float end, string mark, Color color)
        {
            if (end <= start)
            {
                return;
            }

            slices.Add(new WheelSlice(start, end, color));
            // A mark needs room; thin slices are told apart by colour alone.
            if (end - start >= 0.024f)
            {
                AddLabel((start + end) * 0.5f, mark, 36, 60.0f);
            }
        }

        private void ShowAssistWheel(IReadOnlyList<AssistDefinition> slots)
        {
            ClearLabels();
            var slices = new List<WheelSlice>();
            for (int index = 0; index < slots.Count; index++)
            {
                slices.Add(new WheelSlice((float)index / slots.Count, (index + 1.0f) / slots.Count,
                    GetGradeColor(slots[index].Grade)));
                AddLabel((index + 0.5f) / slots.Count, slots[index].ShortName, 20, 100.0f);
            }

            wheel.SetSlices(slices);
        }

        private void ShowEventWheel()
        {
            ClearLabels();
            IReadOnlyList<BattleEventDefinition> slots = BattleEventCatalog.Wheel;
            var slices = new List<WheelSlice>();
            for (int index = 0; index < slots.Count; index++)
            {
                float change = slots[index].StrengthChange;
                slices.Add(new WheelSlice((float)index / slots.Count, (index + 1.0f) / slots.Count,
                    change > 0.0f ? SuccessColor : change < 0.0f ? FailureColor : MissColor));
                AddLabel((index + 0.5f) / slots.Count, slots[index].ShortName, 24, 130.0f);
            }

            wheel.SetSlices(slices);
        }

        private static Color GetGradeColor(AssistGrade grade)
        {
            switch (grade)
            {
                case AssistGrade.Large: return LargeColor;
                case AssistGrade.Medium: return MediumColor;
                case AssistGrade.Small: return SmallColor;
                default: return MissColor;
            }
        }

        private void AddLabel(float position, string value, int fontSize, float width)
        {
            Text label = ScreenUIFactory.CreateText(wheel.transform, "WheelLabel", value,
                RouletteWheelGraphic.GetDirection(position) * (WheelSize * 0.385f), new Vector2(width, 44.0f), fontSize,
                TextAnchor.MiddleCenter, true);
            label.raycastTarget = false;
            label.rectTransform.localEulerAngles = new Vector3(0.0f, 0.0f, -360.0f * position);
            wheelLabels.Add(label.gameObject);
        }

        private void ClearLabels()
        {
            foreach (GameObject label in wheelLabels)
            {
                Destroy(label);
            }

            wheelLabels.Clear();
        }

        // ----- Spinning -----

        private void PressMain()
        {
            switch (phase)
            {
                case Phase.Ready:
                    if (request != null)
                    {
                        SpinAction();
                    }
                    else if (eventRequest != null)
                    {
                        SpinEvent();
                    }
                    else
                    {
                        SpinAssist();
                    }

                    break;
                case Phase.Spinning:
                    Stop();
                    break;
                default:
                    Close();
                    break;
            }
        }

        private void SpinAction()
        {
            RouletteOutcome outcome = request.Execute(boost);
            if (outcome == null)
            {
                Close();
                return;
            }

            resultHeadline = outcome.Headline;
            resultDetail = outcome.Detail;
            resultRolls = outcome.Rolls;
            resultColor = outcome.Color;
            boostBox.SetActive(false);
            StartSpin(GetWheelPosition(outcome.Roll));
        }

        /// <summary>Where a draw lies on a wheel whose shares are split into several slices.</summary>
        private float GetWheelPosition(RouletteRoll roll)
        {
            float from = roll.Success ? 0.0f : roll.IsPartial ? roll.Chance : roll.FailureStart;
            float to = roll.Success ? roll.Chance : roll.IsPartial ? roll.FailureStart : 1.0f;
            float share = to - from;
            float slice = (roll.Position - from) / share * wheelRepeats;
            int index = Mathf.Min(wheelRepeats - 1, Mathf.FloorToInt(slice));
            // Stay clear of the lines, so that it is plain which side the wheel stopped on.
            float inside = Mathf.Lerp(0.04f, 0.96f, slice - index) * share;
            return (index + from + inside) / wheelRepeats;
        }

        private void SpinEvent()
        {
            InvasionPlan plan = eventRequest.Spin();
            if (plan == null)
            {
                Close();
                return;
            }

            float change = plan.Event.StrengthChange;
            resultHeadline = plan.Event.Name;
            resultDetail = eventRequest.Describe(plan);
            resultColor = change > 0.0f ? EconomyFormat.GainColor
                : change < 0.0f ? EconomyFormat.LossColor : Color.white;
            Action<InvasionPlan> decide = eventRequest.Finished;
            finished = () => decide(plan);
            resultDetailText.text = string.Empty;
            StartSpin((plan.EventSlot + 0.5f) / BattleEventCatalog.Wheel.Count);
        }

        private void SpinAssist()
        {
            if (!assist.TrySpin(out AssistResult result))
            {
                Close();
                return;
            }

            bool miss = result.Assist.Grade == AssistGrade.Miss;
            resultHeadline = miss ? "ハズレ…" : $"{result.Assist.Name}！";
            resultDetail = result.Effect;
            resultColor = miss ? SubtleTextColor : UITheme.Notice;
            StartSpin((result.Slot + 0.5f) / AssistCatalog.SlotCount);
        }

        private void StartSpin(float position)
        {
            phase = Phase.Spinning;
            spinTime = 0.0f;
            // Turning clockwise is a negative angle; the last part brings the position to the top.
            targetAngle = 360.0f * (position - SpinTurns);
            cancelButton.gameObject.SetActive(false);
            SetMainButton("結果を見る", null);
        }

        private void Update()
        {
            if (phase != Phase.Spinning)
            {
                return;
            }

            spinTime += Time.unscaledDeltaTime * GameSettings.EffectSpeed;
            float remaining = 1.0f - Mathf.Clamp01(spinTime / SpinSeconds);
            if (remaining <= 0.0f)
            {
                Stop();
                return;
            }

            float eased = 1.0f - remaining * remaining * remaining;
            wheel.rectTransform.localEulerAngles = new Vector3(0.0f, 0.0f, targetAngle * eased);
        }

        private void Stop()
        {
            phase = Phase.Done;
            wheel.rectTransform.localEulerAngles = new Vector3(0.0f, 0.0f, targetAngle);
            if (resultRolls != null)
            {
                ShowTallyWheel(resultRolls);
            }

            resultText.text = EconomyFormat.Colored(resultHeadline, resultColor);
            resultDetailText.text = resultDetail;
            SetMainButton(doneLabel, null);
        }

        private void Cancel()
        {
            Action cancelled = request?.Cancelled;
            Close();
            cancelled?.Invoke();
        }

        private void Close()
        {
            bool spun = phase != Phase.Ready;
            phase = Phase.Ready;
            gameObject.SetActive(false);
            if (spun)
            {
                finished?.Invoke();
            }
        }
    }
}
