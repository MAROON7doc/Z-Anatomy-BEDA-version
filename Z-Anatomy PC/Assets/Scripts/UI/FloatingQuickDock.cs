using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Commands;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Compact top-right floating utility dock providing instant access to:
    /// - Command Palette (Ctrl+K)
    /// - Quick System Layer Visibility Popover (with live visible/total counts)
    /// - Camera View Presets Popover (Anterior/Posterior/Left/Right/Superior/Inferior/Reset)
    /// - Live Theme Switcher (Clinical Slate / Dark Obsidian / Clinical Light)
    /// </summary>
    public class FloatingQuickDock : MonoBehaviour
    {
        public static FloatingQuickDock Instance { get; private set; }

        private static readonly string[] LayerTags =
        {
            "Skeleton", "Joints", "Muscles", "Fascia",
            "Arteries", "Veins", "Lymph", "Nervous",
            "Visceral", "BodyParts", "References"
        };

        private class LayerRow
        {
            public string Tag;
            public Image Background;
            public Image Dot;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI CountText;
            public Image TogglePill;
            public TextMeshProUGUI ToggleText;
        }

        private Canvas overlayCanvas;
        private Image dockBg;
        private Image dockBorder;
        private Button paletteBtn;
        private Button layersBtn;
        private Button viewsBtn;
        private Button themeBtn;
        private TextMeshProUGUI paletteLabel;
        private TextMeshProUGUI layersLabel;
        private TextMeshProUGUI viewsLabel;
        private TextMeshProUGUI themeLabel;
        private Image themeDot;

        private Image layersPopover;
        private Image layersPopoverBorder;
        private Image viewsPopover;
        private Image viewsPopoverBorder;

        private readonly List<LayerRow> layerRows = new List<LayerRow>();
        private readonly List<Image> viewBtnBgs = new List<Image>();
        private readonly List<TextMeshProUGUI> viewBtnTexts = new List<TextMeshProUGUI>();

        private float nextLayerRefresh;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            BuildUI();
            UIThemeManager.OnThemeChanged += HandleThemeChanged;
        }

        private void OnDestroy()
        {
            UIThemeManager.OnThemeChanged -= HandleThemeChanged;
        }

        private void BuildUI()
        {
            UIThemePalette palette = GetPalette();
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("FloatingQuickDockCanvas", 340, transform);

            dockBg = RuntimeUIStyle.CreateRoundedPanel("QuickDock", overlayCanvas.transform, palette.Surface, 12, true, palette.Border);
            dockBorder = RuntimeUIStyle.GetBorderImage(dockBg);
            RectTransform dockRt = dockBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(dockRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            dockRt.anchoredPosition = new Vector2(-20f, -18f);
            dockRt.sizeDelta = new Vector2(390f, 44f);

            HorizontalLayoutGroup hlg = dockBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 5, 5);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = dockBg.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            // Command Palette Trigger
            paletteBtn = RuntimeUIStyle.CreatePillButton("PaletteBtn", dockRt, "Search  Ctrl+K", 12.5f,
                palette.SurfaceElevated, palette.OnSurface, palette.SurfaceHover, out paletteLabel, 8);
            LayoutElement palLe = paletteBtn.gameObject.AddComponent<LayoutElement>();
            palLe.preferredWidth = 122f;
            palLe.preferredHeight = 32f;
            paletteBtn.onClick.AddListener(() =>
            {
                ClosePopovers();
                CommandPaletteUI.Instance?.Toggle();
            });

            // Layers Popover Trigger
            layersBtn = RuntimeUIStyle.CreatePillButton("LayersBtn", dockRt, "Layers", 12.5f,
                palette.SurfaceElevated, palette.OnSurface, palette.SurfaceHover, out layersLabel, 8);
            LayoutElement layLe = layersBtn.gameObject.AddComponent<LayoutElement>();
            layLe.preferredWidth = 68f;
            layLe.preferredHeight = 32f;
            layersBtn.onClick.AddListener(ToggleLayersPopover);

            // Views Popover Trigger
            viewsBtn = RuntimeUIStyle.CreatePillButton("ViewsBtn", dockRt, "Views", 12.5f,
                palette.SurfaceElevated, palette.OnSurface, palette.SurfaceHover, out viewsLabel, 8);
            LayoutElement viewLe = viewsBtn.gameObject.AddComponent<LayoutElement>();
            viewLe.preferredWidth = 64f;
            viewLe.preferredHeight = 32f;
            viewsBtn.onClick.AddListener(ToggleViewsPopover);

            // Theme Switcher Trigger
            themeBtn = RuntimeUIStyle.CreatePillButton("ThemeBtn", dockRt, GetShortThemeName(), 12.5f,
                palette.AccentSoft, palette.Accent, palette.SurfaceHover, out themeLabel, 8);
            LayoutElement thLe = themeBtn.gameObject.AddComponent<LayoutElement>();
            thLe.preferredWidth = 76f;
            thLe.preferredHeight = 32f;
            themeBtn.onClick.AddListener(() => UIThemeManager.Instance?.CycleTheme());

            themeDot = RuntimeUIStyle.CreateRoundedPanel("Dot", themeBtn.transform, palette.Accent, 4, false);
            themeDot.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(themeDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            themeDot.rectTransform.anchoredPosition = new Vector2(9f, 0f);
            themeDot.rectTransform.sizeDelta = new Vector2(7f, 7f);
            themeLabel.rectTransform.offsetMin = new Vector2(18f, 0f);

            BuildLayersPopover(palette);
            BuildViewsPopover(palette);
        }

        private void BuildLayersPopover(UIThemePalette palette)
        {
            layersPopover = RuntimeUIStyle.CreateRoundedPanel("LayersPopover", overlayCanvas.transform, palette.SurfaceElevated, 12, true, palette.Border);
            layersPopoverBorder = RuntimeUIStyle.GetBorderImage(layersPopover);
            RectTransform rt = layersPopover.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            rt.anchoredPosition = new Vector2(-20f, -68f);
            rt.sizeDelta = new Vector2(268f, 408f);

            VerticalLayoutGroup vlg = layersPopover.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TextMeshProUGUI header = RuntimeUIStyle.CreateText("Header", rt, "ANATOMICAL SYSTEMS", 11f, palette.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            for (int i = 0; i < LayerTags.Length; i++)
            {
                string tag = LayerTags[i];
                Color sysColor = RuntimeUIStyle.GetSystemColor(tag, palette.IsLight);

                Image rowBg = RuntimeUIStyle.CreateRoundedPanel("Layer_" + tag, rt, palette.Surface, 7, false);
                rowBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

                Image dot = RuntimeUIStyle.CreateRoundedPanel("Dot", rowBg.transform, sysColor, 4, false);
                dot.raycastTarget = false;
                RuntimeUIStyle.SetPivotAndAnchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                dot.rectTransform.anchoredPosition = new Vector2(10f, 0f);
                dot.rectTransform.sizeDelta = new Vector2(8f, 8f);

                TextMeshProUGUI nameTmp = RuntimeUIStyle.CreateText("Name", rowBg.transform, RuntimeUIStyle.GetSystemShortLabel(tag), 12.5f, palette.OnSurface, TextAlignmentOptions.MidlineLeft);
                RuntimeUIStyle.StretchFill(nameTmp.rectTransform, 26f, 0f, 96f, 0f);

                TextMeshProUGUI countTmp = RuntimeUIStyle.CreateText("Count", rowBg.transform, "0/0", 11f, palette.TextMuted, TextAlignmentOptions.MidlineRight);
                RuntimeUIStyle.StretchFill(countTmp.rectTransform, 110f, 0f, 48f, 0f);

                Image togglePill = RuntimeUIStyle.CreateRoundedPanel("Toggle", rowBg.transform, palette.SurfaceHover, 5, false);
                togglePill.raycastTarget = false;
                RuntimeUIStyle.SetPivotAndAnchor(togglePill.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
                togglePill.rectTransform.anchoredPosition = new Vector2(-6f, 0f);
                togglePill.rectTransform.sizeDelta = new Vector2(36f, 19f);

                TextMeshProUGUI toggleText = RuntimeUIStyle.CreateText("State", togglePill.transform, "OFF", 9.5f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
                RuntimeUIStyle.StretchFill(toggleText.rectTransform);

                Button rowBtn = rowBg.gameObject.AddComponent<Button>();
                rowBtn.targetGraphic = rowBg;
                string capturedTag = tag;
                rowBtn.onClick.AddListener(() => ToggleLayer(capturedTag));

                layerRows.Add(new LayerRow
                {
                    Tag = tag,
                    Background = rowBg,
                    Dot = dot,
                    NameText = nameTmp,
                    CountText = countTmp,
                    TogglePill = togglePill,
                    ToggleText = toggleText
                });
            }

            layersPopover.gameObject.SetActive(false);
        }

        private void BuildViewsPopover(UIThemePalette palette)
        {
            viewsPopover = RuntimeUIStyle.CreateRoundedPanel("ViewsPopover", overlayCanvas.transform, palette.SurfaceElevated, 12, true, palette.Border);
            viewsPopoverBorder = RuntimeUIStyle.GetBorderImage(viewsPopover);
            RectTransform rt = viewsPopover.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            rt.anchoredPosition = new Vector2(-20f, -68f);
            rt.sizeDelta = new Vector2(216f, 258f);

            VerticalLayoutGroup vlg = viewsPopover.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TextMeshProUGUI header = RuntimeUIStyle.CreateText("Header", rt, "CAMERA PRESETS", 11f, palette.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            AddViewButton(rt, "Anterior (Front)", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Front));
            AddViewButton(rt, "Posterior (Back)", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Back));
            AddViewButton(rt, "Left Lateral", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Left));
            AddViewButton(rt, "Right Lateral", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Right));
            AddViewButton(rt, "Superior (Top)", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Up));
            AddViewButton(rt, "Inferior (Bottom)", palette, () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Down));
            AddViewButton(rt, "Reset Camera", palette, () => CameraController.instance?.ResetCamera());

            viewsPopover.gameObject.SetActive(false);
        }

        private void AddViewButton(RectTransform parent, string label, UIThemePalette palette, System.Action onClick)
        {
            TextMeshProUGUI tmp;
            Button btn = RuntimeUIStyle.CreatePillButton(label + "Btn", parent, label, 12.5f,
                palette.Surface, palette.OnSurface, palette.SurfaceHover, out tmp, 7);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            btn.onClick.AddListener(() =>
            {
                onClick?.Invoke();
                ClosePopovers();
            });
            viewBtnBgs.Add(btn.GetComponent<Image>());
            viewBtnTexts.Add(tmp);
        }

        private void ToggleLayersPopover()
        {
            bool next = !layersPopover.gameObject.activeSelf;
            ClosePopovers();
            layersPopover.gameObject.SetActive(next);
            if (next) RefreshLayerCounts();
        }

        private void ToggleViewsPopover()
        {
            bool next = !viewsPopover.gameObject.activeSelf;
            ClosePopovers();
            viewsPopover.gameObject.SetActive(next);
        }

        public void ClosePopovers()
        {
            if (layersPopover != null) layersPopover.gameObject.SetActive(false);
            if (viewsPopover != null) viewsPopover.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (layersPopover != null && layersPopover.gameObject.activeSelf && Time.unscaledTime >= nextLayerRefresh)
            {
                nextLayerRefresh = Time.unscaledTime + 0.35f;
                RefreshLayerCounts();
            }
        }

        public void RefreshLayerCounts()
        {
            if (GlobalVariables.Instance == null)
                return;

            UIThemePalette palette = GetPalette();
            for (int i = 0; i < layerRows.Count; i++)
            {
                LayerRow row = layerRows[i];
                List<TangibleBodyPart> list = GetPartsForTag(row.Tag);
                int total = list != null ? list.Count : 0;
                int visible = 0;
                if (list != null)
                {
                    for (int p = 0; p < list.Count; p++)
                    {
                        if (list[p] != null && list[p].gameObject.activeInHierarchy)
                            visible++;
                    }
                }

                bool isOn = visible > 0;
                Color sysColor = RuntimeUIStyle.GetSystemColor(row.Tag, palette.IsLight);
                row.Dot.color = isOn ? sysColor : palette.DisabledIcon;
                row.CountText.text = visible + "/" + total;
                row.ToggleText.text = isOn ? "ON" : "OFF";
                row.ToggleText.color = isOn ? palette.AccentText : palette.TextMuted;
                row.TogglePill.color = isOn ? sysColor : palette.SurfaceHover;
                row.Background.color = palette.Surface;
                row.NameText.color = isOn ? palette.OnSurface : palette.TextMuted;
            }
        }

        private void ToggleLayer(string tag)
        {
            if (GlobalVariables.Instance == null || GlobalVariables.Instance.bodySections == null)
                return;

            GameObject section = GlobalVariables.Instance.bodySections.FirstOrDefault(s => s != null && s.CompareTag(tag));
            if (section == null)
                return;

            bool currentlyOn = section.activeInHierarchy;
            List<GameObject> changed = new List<GameObject>();
            section.transform.SetActiveRecursively(!currentlyOn, changed);

            if (changed.Count > 0 && ActionControl.Instance != null)
            {
                if (currentlyOn)
                    ActionControl.Instance.AddCommand(new DeleteCommand(changed), false);
                else
                    ActionControl.Instance.AddCommand(new ShowCommand(changed), false);
            }

            SelectedObjectsManagement.Instance?.GetActiveObjects();
            Lexicon.Instance?.UpdateTreeViewCheckboxes();
            RefreshLayerCounts();

            if (AdvancedToastManager.Instance != null)
            {
                AdvancedToastManager.Instance.Show(
                    RuntimeUIStyle.GetSystemShortLabel(tag) + (!currentlyOn ? " layer shown" : " layer hidden"),
                    ToastSeverity.Info, 1.8f);
            }
        }

        private static readonly Dictionary<string, List<TangibleBodyPart>> CachedTagParts = new Dictionary<string, List<TangibleBodyPart>>();

        private static List<TangibleBodyPart> GetPartsForTag(string tag)
        {
            GlobalVariables gv = GlobalVariables.Instance;
            if (gv == null) return null;
            switch (tag)
            {
                case "Skeleton": return gv.bones;
                case "Joints": return gv.joints;
                case "Muscles": return gv.muscles;
                case "Lymph": return gv.lymphs;
                case "Arteries": return gv.arteries;
                case "Veins": return gv.veins;
                case "Nervous": return gv.nerves;
                case "Visceral": return gv.viscera;
                case "BodyParts": return gv.regions;
                case "References": return gv.references;
                default:
                    List<TangibleBodyPart> cached;
                    if (!CachedTagParts.TryGetValue(tag, out cached) || cached == null || (cached.Count > 0 && cached[0] == null))
                    {
                        cached = gv.allBodyParts.Where(p => p != null && p.CompareTag(tag)).ToList();
                        CachedTagParts[tag] = cached;
                    }
                    return cached;
            }
        }

        private string GetShortThemeName()
        {
            UIThemePreset preset = UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPreset
                : UIThemePreset.ClinicalSlate;
            switch (preset)
            {
                case UIThemePreset.Dark: return "Dark";
                case UIThemePreset.Light: return "Light";
                default: return "Slate";
            }
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            dockBg.color = palette.Surface;
            if (dockBorder != null) dockBorder.color = palette.Border;

            paletteBtn.GetComponent<Image>().color = palette.SurfaceElevated;
            paletteLabel.color = palette.OnSurface;
            layersBtn.GetComponent<Image>().color = palette.SurfaceElevated;
            layersLabel.color = palette.OnSurface;
            viewsBtn.GetComponent<Image>().color = palette.SurfaceElevated;
            viewsLabel.color = palette.OnSurface;

            themeBtn.GetComponent<Image>().color = palette.AccentSoft;
            themeLabel.color = palette.Accent;
            themeLabel.text = GetShortThemeName();
            themeDot.color = palette.Accent;

            layersPopover.color = palette.SurfaceElevated;
            if (layersPopoverBorder != null) layersPopoverBorder.color = palette.Border;
            viewsPopover.color = palette.SurfaceElevated;
            if (viewsPopoverBorder != null) viewsPopoverBorder.color = palette.Border;

            for (int i = 0; i < viewBtnBgs.Count; i++)
            {
                viewBtnBgs[i].color = palette.Surface;
                viewBtnTexts[i].color = palette.OnSurface;
            }

            RefreshLayerCounts();
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
