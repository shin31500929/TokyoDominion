using System.Collections.Generic;
using TokyoDominion.Audio;
using TokyoDominion.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>The settings window, opened from the title menu and from the system menu of the game.</summary>
    internal sealed class SettingsDialogView : MonoBehaviour
    {
        private const float DialogWidth = 1120.0f;
        private const float DialogHeight = 716.0f;
        private const float Padding = 32.0f;
        private const float HeaderY = 296.0f;
        private const float FirstRowY = 172.0f;
        private const float RowHeight = 132.0f;
        private const float RowPitch = 144.0f;
        private const float FooterY = -298.0f;
        private const float RowPadding = 26.0f;
        private const float ControlWidth = 510.0f;
        private const float ControlHeight = 84.0f;
        private const float ControlGap = 12.0f;
        private const float StepButtonWidth = 84.0f;
        private const float VolumeTextWidth = 84.0f;

        private const float RowWidth = DialogWidth - Padding * 2.0f;
        private const float ControlLeft = RowWidth * 0.5f - RowPadding - ControlWidth;

        private static readonly (string Label, float Speed)[] Speeds =
        {
            ("ふつう", 1.0f),
            ("1.5倍", 1.5f),
            ("2倍", 2.0f),
        };

        private readonly List<Image> volumeBars = new List<Image>();
        private readonly List<Button> speedButtons = new List<Button>();
        private Text volumeText;
        private Text volumeNoteText;
        private Button quieterButton;
        private Button louderButton;
        private Button showBattlesButton;
        private Button skipBattlesButton;

        public static SettingsDialogView Create(Transform parent)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("SettingsOverlay", parent, Vector2.zero,
                new Vector2(3840.0f, 2160.0f));
            SettingsDialogView view = root.AddComponent<SettingsDialogView>();
            view.Build();
            root.SetActive(false);
            return view;
        }

        public void Show()
        {
            Refresh();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void Hide()
        {
            GameSettings.Save();
            gameObject.SetActive(false);
        }

        private void Build()
        {
            // The shade is beside the dialog, not around it: a tap inside the dialog must not close it.
            Image shade = ScreenUIFactory.CreateImage(transform, "Shade", Vector2.zero, Vector2.zero, UITheme.Shade,
                true);
            ScreenUIFactory.Stretch(shade.rectTransform);
            Button shadeButton = shade.gameObject.AddComponent<Button>();
            shadeButton.transition = Selectable.Transition.None;
            shadeButton.onClick.AddListener(Hide);

            Image dialog = ScreenUIFactory.CreatePanel(transform, "SettingsDialog", Vector2.zero,
                new Vector2(DialogWidth, DialogHeight));
            dialog.raycastTarget = true;
            Transform dialogTransform = dialog.transform;
            float left = -DialogWidth * 0.5f + Padding;
            float right = DialogWidth * 0.5f - Padding;

            ScreenUIFactory.CreateImage(dialogTransform, "TitleAccent", new Vector2(left + 4.0f, HeaderY),
                new Vector2(8.0f, 44.0f), UITheme.Primary);
            ScreenUIFactory.CreateText(dialogTransform, "Title", "設定", new Vector2(left + 270.0f, HeaderY),
                new Vector2(500.0f, 56.0f), 34, TextAnchor.MiddleLeft, true);
            ScreenUIFactory.CreateButton(dialogTransform, "閉じる", new Vector2(right - 90.0f, HeaderY),
                new Vector2(180.0f, 76.0f), Hide, 26);

            BuildVolume(CreateRow(dialogTransform, 0, "BGMの音量", string.Empty, out volumeNoteText));

            Transform speedRow = CreateRow(dialogTransform, 1, "演出の速さ", "侵攻のアニメーションとルーレット", out _);
            for (int index = 0; index < Speeds.Length; index++)
            {
                float speed = Speeds[index].Speed;
                speedButtons.Add(CreateChoice(speedRow, Speeds[index].Label, index, Speeds.Length,
                    () => GameSettings.EffectSpeed = speed));
            }

            Transform battleRow = CreateRow(dialogTransform, 2, "他勢力どうしの合戦",
                "「省略」では自分が関わる合戦だけ再生", out _);
            showBattlesButton = CreateChoice(battleRow, "見る", 0, 2, () => GameSettings.ShowOtherBattles = true);
            skipBattlesButton = CreateChoice(battleRow, "省略", 1, 2, () => GameSettings.ShowOtherBattles = false);

            ScreenUIFactory.CreateButton(dialogTransform, "初期設定に戻す", new Vector2(left + 130.0f, FooterY),
                new Vector2(260.0f, 76.0f), () => Apply(GameSettings.ResetToDefaults), 24);
            Text footer = ScreenUIFactory.CreateText(dialogTransform, "Footer", "変更はすぐに反映され、この端末に保存されます",
                new Vector2(right - 340.0f, FooterY), new Vector2(680.0f, 40.0f), 21, TextAnchor.MiddleRight);
            footer.color = UITheme.SubtleText;
        }

        /// <summary>A card with the setting's name and note on the left and room for its control on the right.</summary>
        private static Transform CreateRow(Transform dialog, int index, string label, string note, out Text noteText)
        {
            Transform row = ScreenUIFactory.CreateCard(dialog, label + "Row",
                new Vector2(0.0f, FirstRowY - RowPitch * index), new Vector2(RowWidth, RowHeight), UITheme.Card).transform;
            float width = RowWidth - RowPadding * 2.0f - ControlWidth - ControlGap;
            float x = -RowWidth * 0.5f + RowPadding + width * 0.5f;
            ScreenUIFactory.CreateText(row, "Label", label, new Vector2(x, 20.0f), new Vector2(width, 44.0f), 29,
                TextAnchor.MiddleLeft, true);
            noteText = ScreenUIFactory.CreateText(row, "Note", note, new Vector2(x, -24.0f), new Vector2(width, 34.0f),
                20, TextAnchor.MiddleLeft);
            noteText.color = UITheme.SubtleText;
            return row;
        }

        private Button CreateChoice(Transform row, string label, int index, int count, System.Action choose)
        {
            float width = (ControlWidth - ControlGap * (count - 1)) / count;
            return ScreenUIFactory.CreateButton(row, label,
                new Vector2(ControlLeft + width * 0.5f + (width + ControlGap) * index, 0.0f),
                new Vector2(width, ControlHeight), () => Apply(choose), 26);
        }

        /// <summary>Minus and plus around a row of bars. A tap on a bar sets the volume to it.</summary>
        private void BuildVolume(Transform row)
        {
            quieterButton = ScreenUIFactory.CreateButton(row, "－",
                new Vector2(ControlLeft + StepButtonWidth * 0.5f, 0.0f), new Vector2(StepButtonWidth, ControlHeight),
                () => Apply(() => GameSettings.BgmVolume--), 34);
            float plusRight = ControlLeft + ControlWidth - VolumeTextWidth;
            louderButton = ScreenUIFactory.CreateButton(row, "＋",
                new Vector2(plusRight - StepButtonWidth * 0.5f, 0.0f), new Vector2(StepButtonWidth, ControlHeight),
                () => Apply(() => GameSettings.BgmVolume++), 34);

            float barsLeft = ControlLeft + StepButtonWidth + ControlGap;
            float pitch = (plusRight - StepButtonWidth - ControlGap - barsLeft) / GameSettings.MaxBgmVolume;
            for (int step = 1; step <= GameSettings.MaxBgmVolume; step++)
            {
                int volume = step;
                var position = new Vector2(barsLeft + pitch * (step - 0.5f), 0.0f);
                volumeBars.Add(ScreenUIFactory.CreateImage(row, "VolumeBar", position, new Vector2(pitch - 7.0f, 44.0f),
                    UITheme.Inset));
                // Wider than the bar, so that there are no gaps between them to miss.
                GameObject area = ScreenUIFactory.CreateRectObject("VolumeBarArea", row, position,
                    new Vector2(pitch, ControlHeight));
                ScreenUIFactory.MakeTappable(area, () => Apply(() => GameSettings.BgmVolume = volume));
            }

            volumeText = ScreenUIFactory.CreateText(row, "VolumeValue", string.Empty,
                new Vector2(ControlLeft + ControlWidth - VolumeTextWidth * 0.5f, 0.0f),
                new Vector2(VolumeTextWidth, 44.0f), 26, TextAnchor.MiddleRight, true);
        }

        private void Apply(System.Action change)
        {
            change();
            Refresh();
        }

        private void Refresh()
        {
            int volume = GameSettings.BgmVolume;
            for (int index = 0; index < volumeBars.Count; index++)
            {
                volumeBars[index].color = index < volume ? UITheme.Primary : UITheme.Inset;
            }

            volumeText.text = volume == 0 ? "オフ" : $"{volume * 100 / GameSettings.MaxBgmVolume}%";
            quieterButton.interactable = volume > 0;
            louderButton.interactable = volume < GameSettings.MaxBgmVolume;
            volumeNoteText.text = BgmPlayer.IsPlaying ? "全画面で流れる曲の大きさ" : "曲のファイルがないため、音は出ません";

            for (int index = 0; index < Speeds.Length; index++)
            {
                ScreenUIFactory.SetButtonState(speedButtons[index],
                    Mathf.Approximately(GameSettings.EffectSpeed, Speeds[index].Speed), true);
            }

            ScreenUIFactory.SetButtonState(showBattlesButton, GameSettings.ShowOtherBattles, true);
            ScreenUIFactory.SetButtonState(skipBattlesButton, !GameSettings.ShowOtherBattles, true);
        }
    }
}
