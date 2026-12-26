using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Safe-area top-right touch pill giving instant access to Quick Search, System Layers
    /// (with live visible/total counts), Camera Views, and live Theme switching.
    /// </summary>
    public class FloatingQuickDock : MonoBehaviour
    {
        public static FloatingQuickDock Instance { get; private set; }

        private static readonly string[] LayerTags =
        {
            "Skeleton", "Joints", "Muscles", "Fascia",
            "Vascular", "Nervous", "Visceral", "BodyParts", "References"
        };

        private class LayerRow
        {
            public string Tag;
            public Image Bg;
            public Image Dot;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI CountText;
            public Image TogglePill;
            public TextMeshProUGUI ToggleText;
        }

        private Canvas overlayCanvas;
        private RectTransform safeRoot;
        private Image dockBg;
        private Image dockBorder;
        private Button searchBtn;
        private Button layersBtn;
        private Button viewsBtn;
        private Button themeBtn;
        private TextMeshProUGUI searchLabel;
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
        private readonly List<TextMeshProUGUI> viewBtnLabels = new List<TextMeshProUGUI>();
        private readonly Dictionary<string, List<GameObject>> cachedTagObjects = new Dictionary<string, List<GameObject>>();

        private Rect lastSafeArea;
        private float nextRefreshTime;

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
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("MobileQuickDockCanvas", 340, transform);
            safeRoot = RuntimeUIStyle.CreateSafeAreaRoot("SafeArea", overlayCanvas.transform);
            lastSafeArea = Screen.safeArea;

            dockBg = RuntimeUIStyle.CreateRoundedPanel("QuickDock", safeRoot, palette.Surface, 18, true, palette.Border);
            dockBorder = RuntimeUIStyle.GetBorderImage(dockBg);
            RectTransform dockRt = dockBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(dockRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            dockRt.anchoredPosition = new Vector2(0f, -18f);
            dockRt.sizeDelta = new Vector2(560f, 68f);

            HorizontalLayoutGroup hlg = dockBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 8, 8);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            ContentSizeFitter csf = dockBg.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            searchBtn = RuntimeUIStyle.CreatePillButton("SearchBtn", dockRt, "Search", 19f,
                palette.SurfaceElevated, palette.OnSurface, out searchLabel, 12);
            searchBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 128f;
            searchBtn.onClick.AddListener(() => { ClosePopovers(); CommandPaletteUI.Instance?.Toggle(); });

            layersBtn = RuntimeUIStyle.CreatePillButton("LayersBtn", dockRt, "Layers", 19f,
                palette.SurfaceElevated, palette.OnSurface, out layersLabel, 12);
            layersBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 114f;
            layersBtn.onClick.AddListener(ToggleLayersPopover);

            viewsBtn = RuntimeUIStyle.CreatePillButton("ViewsBtn", dockRt, "Views", 19f,
                palette.SurfaceElevated, palette.OnSurface, out viewsLabel, 12);
            viewsBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 104f;
            viewsBtn.onClick.AddListener(ToggleViewsPopover);

            themeBtn = RuntimeUIStyle.CreatePillButton("ThemeBtn", dockRt, GetShortThemeName(), 19f,
                palette.AccentSoft, palette.Accent, out themeLabel, 12);
            themeBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 118f;
            themeBtn.onClick.AddListener(() => UIThemeManager.Instance?.CycleTheme());

            themeDot = RuntimeUIStyle.CreateRoundedPanel("Dot", themeBtn.transform, palette.Accent, 5, false);
            themeDot.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(themeDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            themeDot.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            themeDot.rectTransform.sizeDelta = new Vector2(10f, 10f);
            themeLabel.rectTransform.offsetMin = new Vector2(26f, 0f);

            BuildLayersPopover(palette);
            BuildViewsPopover(palette);
        }

        private void BuildLayersPopover(UIThemePalette palette)
        {
            layersPopover = RuntimeUIStyle.CreateRoundedPanel("LayersPopover", safeRoot, palette.SurfaceElevated, 18, true, palette.Border);
            layersPopoverBorder = RuntimeUIStyle.GetBorderImage(layersPopover);
            RectTransform rt = layersPopover.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            rt.anchoredPosition = new Vector2(0f, -98f);
            rt.sizeDelta = new Vector2(460f, 560f);

            VerticalLayoutGroup vlg = layersPopover.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TextMeshProUGUI header = RuntimeUIStyle.CreateText("Header", rt, "ANATOMICAL SYSTEMS", 15f, palette.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            for (int i = 0; i < LayerTags.Length; i++)
            {
                string tag = LayerTags[i];
                Color sysColor = RuntimeUIStyle.GetSystemColor(tag, palette.IsLight);

                Image rowBg = RuntimeUIStyle.CreateRoundedPanel("Layer_" + tag, rt, palette.Surface, 12, false);
                rowBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

                Image dot = RuntimeUIStyle.CreateRoundedPanel("Dot", rowBg.transform, sysColor, 6, false);
                dot.raycastTarget = false;
                RuntimeUIStyle.SetPivotAndAnchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                dot.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                dot.rectTransform.sizeDelta = new Vector2(12f, 12f);

                TextMeshProUGUI nameTmp = RuntimeUIStyle.CreateText("Name", rowBg.transform, RuntimeUIStyle.GetSystemShortLabel(tag), 19f, palette.OnSurface, TextAlignmentOptions.MidlineLeft);
                RuntimeUIStyle.StretchFill(nameTmp.rectTransform, 38f, 0f, 152f, 0f);

                TextMeshProUGUI countTmp = RuntimeUIStyle.CreateText("Count", rowBg.transform, "0/0", 16f, palette.TextMuted, TextAlignmentOptions.MidlineRight);
                RuntimeUIStyle.StretchFill(countTmp.rectTransform, 180f, 0f, 76f, 0f);

                Image pill = RuntimeUIStyle.CreateRoundedPanel("Toggle", rowBg.transform, palette.SurfaceHover, 8, false);
                pill.raycastTarget = false;
                RuntimeUIStyle.SetPivotAndAnchor(pill.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
                pill.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
                pill.rectTransform.sizeDelta = new Vector2(54f, 28f);

                TextMeshProUGUI pillText = RuntimeUIStyle.CreateText("State", pill.transform, "OFF", 14f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
                RuntimeUIStyle.StretchFill(pillText.rectTransform);

                Button btn = rowBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                string captured = tag;
                btn.onClick.AddListener(() => ToggleLayer(captured));

                layerRows.Add(new LayerRow
                {
                    Tag = tag,
                    Bg = rowBg,
                    Dot = dot,
                    NameText = nameTmp,
                    CountText = countTmp,
                    TogglePill = pill,
                    ToggleText = pillText
                });
            }

            layersPopover.gameObject.SetActive(false);
        }

        private void BuildViewsPopover(UIThemePalette palette)
        {
            viewsPopover = RuntimeUIStyle.CreateRoundedPanel("ViewsPopover", safeRoot, palette.SurfaceElevated, 18, true, palette.Border);
            viewsPopoverBorder = RuntimeUIStyle.GetBorderImage(viewsPopover);
            RectTransform rt = viewsPopover.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            rt.anchoredPosition = new Vector2(0f, -98f);
            rt.sizeDelta = new Vector2(360f, 444f);

            VerticalLayoutGroup vlg = viewsPopover.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TextMeshProUGUI header = RuntimeUIStyle.CreateText("Header", rt, "CAMERA PRESETS", 15f, palette.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            AddViewButton(rt, "Anterior (Front)", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Front));
            AddViewButton(rt, "Posterior (Back)", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Back));
            AddViewButton(rt, "Left Lateral", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Left));
            AddViewButton(rt, "Right Lateral", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Right));
            AddViewButton(rt, "Superior (Top)", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Up));
            AddViewButton(rt, "Inferior (Bottom)", palette, () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Down));
            AddViewButton(rt, "Reset Camera", palette, () => SelectedObjectsManagement.instance?.cam?.ResetCamera());

            viewsPopover.gameObject.SetActive(false);
        }

        private void AddViewButton(RectTransform parent, string label, UIThemePalette palette, System.Action onClick)
        {
            TextMeshProUGUI tmp;
            Button btn = RuntimeUIStyle.CreatePillButton(label + "Btn", parent, label, 19f,
                palette.Surface, palette.OnSurface, out tmp, 12);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            btn.onClick.AddListener(() => { onClick?.Invoke(); ClosePopovers(); });
            viewBtnBgs.Add(btn.GetComponent<Image>());
            viewBtnLabels.Add(tmp);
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
            if (Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                RuntimeUIStyle.ApplySafeArea(safeRoot);
            }

            if (layersPopover != null && layersPopover.gameObject.activeSelf && Time.unscaledTime >= nextRefreshTime)
            {
                nextRefreshTime = Time.unscaledTime + 0.35f;
                RefreshLayerCounts();
            }
        }

        public void RefreshLayerCounts()
        {
            if (MeshManagement.instance == null || MeshManagement.instance.bodyPartsRenderers == null)
                return;

            UIThemePalette palette = GetPalette();
            for (int i = 0; i < layerRows.Count; i++)
            {
                LayerRow row = layerRows[i];
                List<GameObject> list = GetObjectsForTag(row.Tag);
                int total = list.Count;
                int visible = 0;
                for (int p = 0; p < total; p++)
                    if (list[p] != null && list[p].activeInHierarchy) visible++;

                bool isOn = visible > 0;
                Color sysColor = RuntimeUIStyle.GetSystemColor(row.Tag, palette.IsLight);
                row.Dot.color = isOn ? sysColor : palette.TextMuted;
                row.CountText.text = visible + "/" + total;
                row.ToggleText.text = isOn ? "ON" : "OFF";
                row.ToggleText.color = isOn ? palette.AccentText : palette.TextMuted;
                row.TogglePill.color = isOn ? sysColor : palette.SurfaceHover;
                row.Bg.color = palette.Surface;
                row.NameText.color = isOn ? palette.OnSurface : palette.TextMuted;
            }
        }

        private List<GameObject> GetObjectsForTag(string tag)
        {
            List<GameObject> cached;
            if (!cachedTagObjects.TryGetValue(tag, out cached) || cached == null || (cached.Count > 0 && cached[0] == null))
            {
                cached = MeshManagement.instance.bodyPartsRenderers
                    .Where(mr => mr != null && mr.gameObject.CompareTag(tag))
                    .Select(mr => mr.gameObject)
                    .ToList();
                cachedTagObjects[tag] = cached;
            }
            return cached;
        }

        private void ToggleLayer(string tag)
        {
            if (MeshManagement.instance == null || MeshManagement.instance.bodySections == null)
                return;

            GameObject section = MeshManagement.instance.bodySections.FirstOrDefault(s => s != null && s.CompareTag(tag));
            if (section == null)
                return;

            bool nextState = !section.activeInHierarchy;
            StaticMethods.SetActiveRecursively(section.transform, nextState);
            SelectedObjectsManagement.instance?.GetActiveObjects();
            TreeViewCanvas.instance?.UpdateTreeViewCheckboxes();
            MeshManagement.instance.RefreshReflections();
            RefreshLayerCounts();

            AdvancedToastManager.Instance?.Show(
                RuntimeUIStyle.GetSystemShortLabel(tag) + (nextState ? " layer shown" : " layer hidden"),
                ToastSeverity.Info, 1.8f);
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

            searchBtn.GetComponent<Image>().color = palette.SurfaceElevated;
            searchLabel.color = palette.OnSurface;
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
                viewBtnLabels[i].color = palette.OnSurface;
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
