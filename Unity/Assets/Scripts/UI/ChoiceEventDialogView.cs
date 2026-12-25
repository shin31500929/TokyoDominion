using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Events;
using TokyoDominion.Military;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The window of an event that asks the player to decide. The choices show what they change before one is
    /// picked, and a second button confirms, so that a tap meant to skip an animation decides nothing.
    /// </summary>
    internal sealed class ChoiceEventDialogView : MonoBehaviour
    {
        private const float DialogWidth = 1200.0f;
        private const float DialogHeight = 745.0f;
        private const float InnerWidth = DialogWidth - 80.0f;
        private const int MaxOptions = 3;
        private const float OptionTop = 142.0f;
        private const float OptionHeight = 112.0f;
        private const float OptionGap = 10.0f;

        private sealed class OptionCard
        {
            public Button Button;
            public Text Label;
            public Text Effects;
        }

        private readonly List<OptionCard> cards = new List<OptionCard>();

        private MilitarySystem military;
        private EconomySystem economy;
        private PendingChoiceEvent pending;
        private EventOption selected;
        private Action finished;
        private bool isDone;

        private Text titleText;
        private Text bodyText;
        private Text statusText;
        private Text noteText;
        private Text headlineText;
        private Text changesText;
        private Button mainButton;
        private Text mainLabel;

        public static ChoiceEventDialogView Create(Transform parent)
        {
            Image shade = ScreenUIFactory.CreateImage(parent, "ChoiceEventOverlay", Vector2.zero,
                new Vector2(3840.0f, 2160.0f), UITheme.Shade, true);
            ChoiceEventDialogView view = shade.gameObject.AddComponent<ChoiceEventDialogView>();
            view.Build();
            shade.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Opens the waiting event. It has to be answered.</summary>
        public void Show(MilitarySystem newMilitary, EconomySystem newEconomy, Action onFinished)
        {
            military = newMilitary;
            economy = newEconomy;
            pending = military.Events.Pending;
            finished = onFinished;
            selected = null;
            isDone = false;

            titleText.text = pending.Definition.Title;
            bodyText.text = FillIn(pending.Definition.Body);
            headlineText.text = string.Empty;
            changesText.text = string.Empty;
            string playerId = military.PlayerFaction.Id;
            statusText.text = $"いまの資金 {EconomyFormat.Money(military.GetTreasury(playerId))}　" +
                              $"兵力 {military.GetTotalTroops(playerId):N0}人　" +
                              $"経済 {economy.Player.Economy:0}　治安 {economy.Player.Security:0}　" +
                              $"安定 {economy.Player.Stability:0}";
            noteText.text = military.CountTerritories(playerId) > 1
                ? "能力値・人口・兵力の効果は、すべての領土に及びます"
                : string.Empty;
            RefreshOptions();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void Build()
        {
            Image dialog = ScreenUIFactory.CreatePanel(transform, "ChoiceEventDialog", Vector2.zero,
                new Vector2(DialogWidth, DialogHeight));
            Transform root = dialog.transform;

            Text tag = ScreenUIFactory.CreateText(root, "EventTag", "選択イベント", new Vector2(0.0f, 338.0f),
                new Vector2(InnerWidth, 30.0f), 21, TextAnchor.MiddleCenter, true);
            tag.color = UITheme.Notice;
            titleText = ScreenUIFactory.CreateText(root, "EventTitle", string.Empty, new Vector2(0.0f, 296.0f),
                new Vector2(InnerWidth, 56.0f), 38, TextAnchor.MiddleCenter, true);
            bodyText = ScreenUIFactory.CreateText(root, "EventBody", string.Empty, new Vector2(0.0f, 224.0f),
                new Vector2(InnerWidth, 72.0f), 24, TextAnchor.MiddleCenter);
            bodyText.lineSpacing = 1.15f;
            statusText = ScreenUIFactory.CreateText(root, "EventStatus", string.Empty, new Vector2(0.0f, 166.0f),
                new Vector2(InnerWidth, 30.0f), 20, TextAnchor.MiddleCenter);
            statusText.color = UITheme.SubtleText;

            for (int index = 0; index < MaxOptions; index++)
            {
                cards.Add(BuildCard(root, index));
            }

            headlineText = ScreenUIFactory.CreateText(root, "EventHeadline", string.Empty, new Vector2(0.0f, 90.0f),
                new Vector2(InnerWidth, 60.0f), 42, TextAnchor.MiddleCenter, true);
            changesText = ScreenUIFactory.CreateText(root, "EventChanges", string.Empty, new Vector2(0.0f, -80.0f),
                new Vector2(InnerWidth, 240.0f), 30, TextAnchor.MiddleCenter, true);
            changesText.lineSpacing = 1.25f;

            noteText = ScreenUIFactory.CreateText(root, "EventNote", string.Empty, new Vector2(0.0f, -235.0f),
                new Vector2(InnerWidth, 28.0f), 19, TextAnchor.MiddleCenter);
            noteText.color = UITheme.SubtleText;
            mainButton = ScreenUIFactory.CreateButton(root, "決定", new Vector2(0.0f, -304.0f),
                new Vector2(480.0f, 86.0f), PressMain, 30);
            mainLabel = mainButton.GetComponentInChildren<Text>();
        }

        private OptionCard BuildCard(Transform root, int index)
        {
            float y = OptionTop - OptionHeight * 0.5f - index * (OptionHeight + OptionGap);
            Button button = ScreenUIFactory.CreateButton(root, $"EventOption{index}", new Vector2(0.0f, y),
                new Vector2(InnerWidth, OptionHeight), () => Select(index), 27);
            Text label = button.GetComponentInChildren<Text>();
            const float textWidth = InnerWidth - 56.0f;
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.anchoredPosition = new Vector2(0.0f, 32.0f);
            label.rectTransform.sizeDelta = new Vector2(textWidth, 38.0f);
            Text effects = ScreenUIFactory.CreateText(button.transform, "Effects", string.Empty,
                new Vector2(0.0f, -19.0f), new Vector2(textWidth, 60.0f), 21, TextAnchor.MiddleLeft);
            effects.lineSpacing = 1.15f;
            effects.raycastTarget = false;
            return new OptionCard { Button = button, Label = label, Effects = effects };
        }

        private void RefreshOptions()
        {
            IReadOnlyList<EventOption> options = pending.Definition.Options;
            for (int index = 0; index < cards.Count; index++)
            {
                OptionCard card = cards[index];
                bool shown = !isDone && index < options.Count;
                card.Button.gameObject.SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                EventOption option = options[index];
                string blocker = military.Events.GetBlocker(option);
                card.Button.interactable = blocker == null;
                card.Button.targetGraphic.color = option == selected ? UITheme.SelectedCard : UITheme.Card;
                card.Label.text = (option == selected ? EconomyFormat.Colored("● ", UITheme.Notice) : string.Empty) +
                                  option.Label +
                                  (blocker == null
                                      ? string.Empty
                                      : "　" + EconomyFormat.Colored($"<size=20>{blocker}</size>", UITheme.Loss));
                card.Label.color = blocker == null ? Color.white : UITheme.SubtleText;
                card.Effects.text = DescribeOption(option);
            }

            statusText.gameObject.SetActive(!isDone);
            mainButton.interactable = isDone || selected != null;
            mainLabel.text = isDone ? "閉じる" : selected != null ? "これに決める" : "答えを選んでください";
            ScreenUIFactory.SetButtonState(mainButton, mainButton.interactable, true);
        }

        private void Select(int index)
        {
            selected = pending.Definition.Options[index];
            RefreshOptions();
        }

        private void PressMain()
        {
            if (isDone)
            {
                gameObject.SetActive(false);
                finished?.Invoke();
                return;
            }

            if (selected == null)
            {
                return;
            }

            if (!military.Events.TryChoose(selected, out ChoiceEventResult result, out string error))
            {
                Debug.LogError($"Could not answer the event: {error}");
                return;
            }

            isDone = true;
            bodyText.text = FillIn(result.Text);
            headlineText.text = !selected.IsGamble ? selected.Label
                : result.Success ? EconomyFormat.Colored("成功！", EconomyFormat.GainColor)
                : EconomyFormat.Colored("失敗…", EconomyFormat.LossColor);
            var lines = new List<string>();
            foreach (EventChange change in result.Changes)
            {
                lines.Add(Describe(change));
            }

            changesText.text = lines.Count == 0 ? "変化なし" : string.Join("\n", lines);
            RefreshOptions();
        }

        /// <summary>What an option changes for certain, then the two ways its gamble can end.</summary>
        private string DescribeOption(EventOption option)
        {
            var lines = new List<string>();
            if (option.Effects.Count > 0)
            {
                lines.Add((option.IsGamble ? "必ず　" : string.Empty) + DescribeAll(option.Effects));
            }

            if (option.IsGamble)
            {
                lines.Add($"成功 {option.Chance * 100.0f:0}%　{DescribeAll(option.SuccessEffects)}　／　" +
                          $"失敗 {(1.0f - option.Chance) * 100.0f:0}%　{DescribeAll(option.FailureEffects)}");
            }

            return string.Join("\n", lines);
        }

        private string DescribeAll(IReadOnlyList<EventEffect> effects)
        {
            var parts = new List<string>();
            foreach (EventEffect effect in effects)
            {
                parts.Add(Describe(military.Events.Preview(effect)));
            }

            return parts.Count == 0 ? "変化なし" : string.Join("　", parts);
        }

        private string Describe(EventChange change)
        {
            return EconomyFormat.Colored(DescribePlain(change),
                change.Effect.Amount >= 0.0f ? EconomyFormat.GainColor : EconomyFormat.LossColor);
        }

        private string DescribePlain(EventChange change)
        {
            switch (change.Effect.Kind)
            {
                case EventEffectKind.Money: return "資金 " + EconomyFormat.SignedMoney(change.Value);
                case EventEffectKind.Troops: return "兵力 " + EconomyFormat.SignedPeople((int)change.Value);
                case EventEffectKind.Population: return "人口 " + EconomyFormat.SignedPeople((int)change.Value);
                case EventEffectKind.Trust: return "信用 " + EconomyFormat.SignedRating(change.Value);
                case EventEffectKind.NonAggression: return FillIn("{neighbor}と不可侵条約");
                default:
                    // The rating of the troops is called 練度 on the other screens.
                    string label = change.Effect.Stat == PolicyStat.Military
                        ? StatGuide.GetLabel(StatTopic.Training)
                        : EconomyFormat.GetStatLabel(change.Effect.Stat);
                    return $"{label} {EconomyFormat.SignedRating(change.Value)}";
            }
        }

        private string FillIn(string text)
        {
            string place = economy.TryGetState(pending.PlaceId, out MunicipalityState state) ? state.Name : string.Empty;
            string neighbor = military.TryGetFaction(pending.NeighborId, out Faction faction)
                ? faction.DisplayName
                : string.Empty;
            return text.Replace("{place}", place).Replace("{neighbor}", neighbor);
        }
    }
}
