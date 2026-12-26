using System;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Live runtime theme manager supporting Clinical Slate (default), Dark Obsidian, and Clinical Light.
    /// Updates GlobalVariables tokens, camera background, existing scene tint markers, Neumorphism shaders,
    /// TabGroups, and broadcasts palette changes to all runtime UI modules.
    /// </summary>
    public class UIThemeManager : MonoBehaviour
    {
        public static UIThemeManager Instance { get; private set; }

        public const string PlayerPrefsKey = "ZAnatomy_UIThemePreset";

        public UIThemePreset CurrentPreset { get; private set; } = UIThemePreset.ClinicalSlate;
        public UIThemePalette CurrentPalette { get; private set; }

        public static event Action<UIThemePalette, UIThemePreset> OnThemeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            int saved = PlayerPrefs.GetInt(PlayerPrefsKey, (int)UIThemePreset.ClinicalSlate);
            if (!Enum.IsDefined(typeof(UIThemePreset), saved))
                saved = (int)UIThemePreset.ClinicalSlate;
            CurrentPreset = (UIThemePreset)saved;
            CurrentPalette = RuntimeUIStyle.GetPalette(CurrentPreset);
        }

        private void Start()
        {
            ApplyTheme(CurrentPreset, false);
        }

        public void CycleTheme()
        {
            int next = ((int)CurrentPreset + 1) % 3;
            ApplyTheme((UIThemePreset)next, true);
        }

        public void ApplyTheme(UIThemePreset preset, bool showToast = true)
        {
            CurrentPreset = preset;
            CurrentPalette = RuntimeUIStyle.GetPalette(preset);
            PlayerPrefs.SetInt(PlayerPrefsKey, (int)preset);
            PlayerPrefs.Save();

            // Update global color tokens consumed by existing Z-Anatomy scripts
            GlobalVariables.HighligthColor = CurrentPalette.Accent;
            GlobalVariables.SecondaryColor = CurrentPalette.Secondary;
            GlobalVariables.SurfaceColor = CurrentPalette.Surface;
            GlobalVariables.OnSurfaceColor = CurrentPalette.OnSurface;
            GlobalVariables.BackgroundColor = CurrentPalette.Background;
            GlobalVariables.IconColor = CurrentPalette.Icon;
            GlobalVariables.DisabledIconColor = CurrentPalette.DisabledIcon;
            GlobalVariables.TaskBarColor = CurrentPalette.TaskBar;

            if (Camera.main != null)
                Camera.main.backgroundColor = CurrentPalette.Background;

            ApplyToSceneComponents(CurrentPalette);

            OnThemeChanged?.Invoke(CurrentPalette, CurrentPreset);

            if (showToast && AdvancedToastManager.Instance != null)
                AdvancedToastManager.Instance.Show("Theme: " + CurrentPalette.DisplayName, ToastSeverity.Info, 2.2f);
        }

        private static void ApplyToSceneComponents(UIThemePalette palette)
        {
            SetSurfaceColor[] surfaces = FindObjectsOfType<SetSurfaceColor>(true);
            for (int i = 0; i < surfaces.Length; i++)
            {
                Image img = surfaces[i].GetComponent<Image>();
                if (img == null) continue;
                img.color = surfaces[i].ignoreAlpha
                    ? new Color(palette.Surface.r, palette.Surface.g, palette.Surface.b, 1f)
                    : palette.Surface;
            }

            SetSecondaryColor[] secondaries = FindObjectsOfType<SetSecondaryColor>(true);
            for (int i = 0; i < secondaries.Length; i++)
            {
                Image img = secondaries[i].GetComponent<Image>();
                if (img == null) continue;
                img.color = secondaries[i].ignoreAlpha
                    ? new Color(palette.Secondary.r, palette.Secondary.g, palette.Secondary.b, 1f)
                    : palette.Secondary;
            }

            SetBackgroundColor[] backgrounds = FindObjectsOfType<SetBackgroundColor>(true);
            for (int i = 0; i < backgrounds.Length; i++)
            {
                Image img = backgrounds[i].GetComponent<Image>();
                if (img != null)
                    img.color = palette.Background;
            }

            SetTaskbarColor[] taskbars = FindObjectsOfType<SetTaskbarColor>(true);
            for (int i = 0; i < taskbars.Length; i++)
            {
                Image img = taskbars[i].GetComponent<Image>();
                if (img != null)
                    img.color = palette.TaskBar;
            }

            NeumorphismUI.Neumorphism[] neuros = FindObjectsOfType<NeumorphismUI.Neumorphism>(true);
            for (int i = 0; i < neuros.Length; i++)
            {
                neuros[i].lightColor = palette.NeumorphismLight;
                neuros[i].shadowColor = palette.NeumorphismShadow;
            }

            TabGroup[] tabGroups = FindObjectsOfType<TabGroup>(true);
            for (int i = 0; i < tabGroups.Length; i++)
            {
                TabGroup tg = tabGroups[i];
                tg.backgroundSelectedColor = palette.SurfaceElevated;
                tg.backgroundDeselectedColor = new Color(palette.Surface.r, palette.Surface.g, palette.Surface.b, palette.IsLight ? 0.65f : 0.45f);
                tg.textSelectedColor = palette.Accent;
                tg.textDeselectedColor = palette.TextMuted;
                tg.shadowSelectedColor = palette.NeumorphismShadow;
                tg.shadowDeselectedColor = new Color(palette.NeumorphismShadow.r, palette.NeumorphismShadow.g, palette.NeumorphismShadow.b, 0.2f);

                if (tg.positionBar != null)
                {
                    Image barImg = tg.positionBar.GetComponent<Image>();
                    if (barImg != null)
                        barImg.color = palette.Accent;
                }

                if (tg.tabs != null)
                {
                    for (int t = 0; t < tg.tabs.Count; t++)
                    {
                        if (tg.tabs[t] == null || !tg.tabs[t].isActiveAndEnabled) continue;
                        if (tg.tabs[t].selected)
                            tg.tabs[t].Select();
                        else
                            tg.tabs[t].Deselect();
                    }
                }
            }

            ToggleChangeColor[] toggles = FindObjectsOfType<ToggleChangeColor>(true);
            for (int i = 0; i < toggles.Length; i++)
            {
                ToggleChangeColor t = toggles[i];
                if (t.imgToChange == null) continue;
                if (t.pressed && !t.overrideEnabledColor)
                    t.imgToChange.color = palette.Accent;
                else if (!t.pressed && !t.overrideDisabledColor)
                    t.imgToChange.color = palette.Icon;
            }
        }
    }
}
