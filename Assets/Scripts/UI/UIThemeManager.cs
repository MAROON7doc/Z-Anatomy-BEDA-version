using System;
using UnityEngine;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Persisted mobile theme manager supporting Clinical Slate, Dark Obsidian, and Clinical Light.
    /// Updates camera background, cross-section accent color, and all runtime UI overlays live.
    /// </summary>
    public class UIThemeManager : MonoBehaviour
    {
        public static UIThemeManager Instance { get; private set; }

        public const string PlayerPrefsKey = "ZAnatomy_Mobile_UIThemePreset";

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

            if (Camera.main != null)
                Camera.main.backgroundColor = CurrentPalette.Background;

            if (CrossPlanesCube.instance != null)
                CrossPlanesCube.instance.selectedColor = CurrentPalette.Accent;

            OnThemeChanged?.Invoke(CurrentPalette, CurrentPreset);

            if (showToast && AdvancedToastManager.Instance != null)
                AdvancedToastManager.Instance.Show("Theme: " + CurrentPalette.DisplayName, ToastSeverity.Info, 2.2f);
        }
    }
}
