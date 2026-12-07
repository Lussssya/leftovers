using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Leftovers
{
    static class KitchenOptions
    {
        const string VolumePreference = "Leftovers.SoundVolume";
        const string SensitivityPreference = "Leftovers.MouseSensitivity";
        const float MinimumSensitivity = .5f;
        const float MaximumSensitivity = 10f;

        public static VisualElement MakeMenuPanel(float defaultSensitivity, Action goBack)
        {
            VisualElement optionsPanel = new VisualElement();
            optionsPanel.name = "Options panel";
            optionsPanel.pickingMode = PickingMode.Ignore;
            optionsPanel.style.position = Position.Absolute;
            optionsPanel.style.left = 0;
            optionsPanel.style.right = 0;
            optionsPanel.style.top = 0;
            optionsPanel.style.bottom = 0;
            optionsPanel.style.alignItems = Align.Center;
            optionsPanel.style.justifyContent = Justify.Center;
            optionsPanel.style.display = DisplayStyle.None;

            VisualElement card = MakeSettingsPanel(defaultSensitivity, null, "Back to menu", goBack);
            card.style.width = Length.Percent(90);
            card.style.maxWidth = 360;
            card.style.maxHeight = Length.Percent(94);
            card.style.paddingLeft = 24;
            card.style.paddingRight = 24;
            card.style.paddingTop = 12;
            card.style.paddingBottom = 12;
            card.style.backgroundColor = new Color(.035f, .04f, .045f, .94f);
            optionsPanel.Add(card);
            return optionsPanel;
        }

        public static VisualElement MakePausePanel(float defaultSensitivity, Action<float> applySensitivity, Action goBack)
        {
            VisualElement panel = MakeSettingsPanel(defaultSensitivity, applySensitivity, "Back to pause", goBack);
            panel.name = "Options panel";
            panel.AddToClassList("kitchen-pause__settings");
            panel.style.display = DisplayStyle.None;
            return panel;
        }

        static VisualElement MakeSettingsPanel(float defaultSensitivity, Action<float> applySensitivity, string backLabel, Action goBack)
        {
            VisualElement panel = new VisualElement();
            panel.styleSheets.Add(Resources.Load<StyleSheet>("KitchenOptions"));

            Label title = new Label("Options");
            title.AddToClassList("kitchen-options__title");
            panel.Add(title);

            ScrollView settings = MakeSettingsScrollView();
            settings.Add(MakeStyledSlider(MakeVolumeSlider(), value => Mathf.RoundToInt(value * 100f) + "%"));
            settings.Add(MakeStyledSlider(MakeSensitivitySlider(defaultSensitivity, applySensitivity), value => value.ToString("0.0")));
            panel.Add(settings);

            Button back = new Button(goBack) { text = backLabel };
            back.AddToClassList("kitchen-options__back");
            panel.Add(back);
            return panel;
        }

        static ScrollView MakeSettingsScrollView()
        {
            ScrollView settings = new ScrollView(ScrollViewMode.Vertical);
            settings.style.flexShrink = 1;
            settings.contentViewport.RegisterCallback<GeometryChangedEvent>(change =>
            {
                float maxScroll = Mathf.Max(0f, settings.contentContainer.layout.height - change.newRect.height);
                if (settings.scrollOffset.y > maxScroll)
                {
                    settings.scrollOffset = new Vector2(0f, maxScroll);
                }
            });
            return settings;
        }

        static Slider MakeVolumeSlider()
        {
            Slider slider = new Slider("Sound volume", 0f, 1f);
            slider.name = "Sound";
            slider.SetValueWithoutNotify(PlayerPrefs.GetFloat(VolumePreference, AudioListener.volume));
            slider.RegisterValueChangedCallback(ChangeVolume);
            return slider;
        }

        static Slider MakeSensitivitySlider(float defaultSensitivity, Action<float> applySensitivity)
        {
            Slider slider = new Slider("Mouse sensitivity", MinimumSensitivity, MaximumSensitivity);
            slider.name = "Sensitivity";
            slider.SetValueWithoutNotify(GetSavedSensitivity(defaultSensitivity));
            slider.RegisterValueChangedCallback(change =>
            {
                PlayerPrefs.SetFloat(SensitivityPreference, change.newValue);
                if (applySensitivity != null)
                {
                    applySensitivity(change.newValue);
                }
            });
            return slider;
        }

        static VisualElement MakeStyledSlider(Slider slider, Func<float, string> formatValue)
        {
            VisualElement field = new VisualElement();
            field.AddToClassList("kitchen-options__field");
            StyleOptionsSlider(slider);
            slider.AddToClassList("kitchen-options__slider");
            field.Add(slider);

            Label value = new Label();
            value.pickingMode = PickingMode.Ignore;
            value.AddToClassList("kitchen-options__value");
            field.Add(value);

            VisualElement fill = new VisualElement();
            fill.pickingMode = PickingMode.Ignore;
            fill.AddToClassList("kitchen-options__slider-fill");
            slider.Q("unity-tracker").Add(fill);

            void UpdateValue(float newValue)
            {
                value.text = formatValue(newValue);
                float fraction = Mathf.InverseLerp(slider.lowValue, slider.highValue, newValue);
                fill.style.width = Length.Percent(fraction * 100f);
            }

            UpdateValue(slider.value);
            slider.RegisterValueChangedCallback(change => UpdateValue(change.newValue));
            return field;
        }

        static void StyleOptionsSlider(Slider slider)
        {
            slider.style.flexDirection = FlexDirection.Column;
            slider.style.alignItems = Align.Stretch;
            slider.style.flexShrink = 0;
            slider.style.marginBottom = 6;
            slider.labelElement.style.minWidth = 0;
            slider.labelElement.style.marginRight = 0;
            slider.labelElement.style.fontSize = 16;
            slider.labelElement.style.color = Color.white;

            VisualElement trackArea = slider.Q(className: BaseField<float>.inputUssClassName);
            trackArea.style.height = 24;
            trackArea.style.flexGrow = 0;
        }

        static void ChangeVolume(ChangeEvent<float> change)
        {
            AudioListener.volume = change.newValue;
            PlayerPrefs.SetFloat(VolumePreference, change.newValue);
        }

        public static float GetSavedSensitivity(float sceneSensitivity)
        {
            float savedSensitivity = PlayerPrefs.GetFloat(SensitivityPreference, sceneSensitivity);
            if (savedSensitivity < MinimumSensitivity || savedSensitivity > MaximumSensitivity)
            {
                return sceneSensitivity;
            }

            return savedSensitivity;
        }

        public static void ApplySavedVolume()
        {
            if (PlayerPrefs.HasKey(VolumePreference))
            {
                AudioListener.volume = PlayerPrefs.GetFloat(VolumePreference);
            }
        }
    }
}
