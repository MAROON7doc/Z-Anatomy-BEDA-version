using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Touch-friendly floating selection HUD anchored inside the Android safe area bottom edge.
    /// Provides instant Focus, Isolate, Partial Isolate, Labels, Parent, Hide, and Clear actions.
    /// </summary>
    public class SelectionHUD : MonoBehaviour
    {
        public static SelectionHUD Instance { get; private set; }
        public static readonly List<GameObject> RecentStructures = new List<GameObject>();
        public static event Action<GameObject> OnStructureRecorded;

        private const int MaxRecent = 10;
        private const float HiddenY = -120f;
        private const float VisibleY = 26f;
        private const float PollInterval = 0.08f;

        private Canvas overlayCanvas;
        private RectTransform safeRoot;
        private RectTransform hudRoot;
        private CanvasGroup canvasGroup;
        private Image background;
        private Image border;
        private Image badgeBg;
        private Image systemDot;
        private TextMeshProUGUI badgeText;
        private TextMeshProUGUI titleText;
        private Image sideBg;
        private TextMeshProUGUI sideText;

        private Button partialBtn;
        private Button labelsBtn;
        private Button upBtn;

        private readonly List<Image> buttonBgs = new List<Image>();
        private readonly List<TextMeshProUGUI> buttonLabels = new List<TextMeshProUGUI>();

        private Rect lastSafeArea;
        private float nextPollTime;
        private int lastSignature;
        private bool isVisible;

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
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("MobileSelectionHUDCanvas", 320, transform);
            safeRoot = RuntimeUIStyle.CreateSafeAreaRoot("SafeArea", overlayCanvas.transform);
            lastSafeArea = Screen.safeArea;

            background = RuntimeUIStyle.CreateRoundedPanel("SelectionHUD", safeRoot, palette.SurfaceElevated, 20, true, palette.Border);
            hudRoot = background.rectTransform;
            border = RuntimeUIStyle.GetBorderImage(background);
            RuntimeUIStyle.SetPivotAndAnchor(hudRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hudRoot.anchoredPosition = new Vector2(0f, HiddenY);
            hudRoot.sizeDelta = new Vector2(820f, 128f);

            canvasGroup = background.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            VerticalLayoutGroup vlg = background.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(18, 18, 12, 12);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Row 1: Badge + Title + Side + Close
            RectTransform headerRow = RuntimeUIStyle.CreateRect("HeaderRow", hudRoot);
            headerRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            HorizontalLayoutGroup hLayout = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 10f;
            hLayout.childAlignment = TextAnchor.MiddleLeft;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = false;
            hLayout.childForceExpandHeight = false;

            badgeBg = RuntimeUIStyle.CreateRoundedPanel("SystemBadge", headerRow, palette.AccentSoft, 8, false);
            badgeBg.raycastTarget = false;
            LayoutElement badgeLe = badgeBg.gameObject.AddComponent<LayoutElement>();
            badgeLe.minWidth = 98f;
            badgeLe.preferredHeight = 32f;

            HorizontalLayoutGroup bLayout = badgeBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            bLayout.padding = new RectOffset(10, 10, 2, 2);
            bLayout.spacing = 6f;
            bLayout.childAlignment = TextAnchor.MiddleCenter;
            bLayout.childControlWidth = true;
            bLayout.childControlHeight = true;
            bLayout.childForceExpandWidth = false;
            bLayout.childForceExpandHeight = false;

            systemDot = RuntimeUIStyle.CreateRoundedPanel("Dot", badgeBg.transform, palette.Accent, 5, false);
            systemDot.raycastTarget = false;
            LayoutElement dotLe = systemDot.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 10f;
            dotLe.preferredHeight = 10f;

            badgeText = RuntimeUIStyle.CreateText("Text", badgeBg.transform, "BONE", 15f, palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.gameObject.AddComponent<LayoutElement>().minWidth = 54f;

            titleText = RuntimeUIStyle.CreateText("Title", headerRow, "Structure", 22f, palette.OnSurface, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LayoutElement titleLe = titleText.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;
            titleLe.minWidth = 120f;

            sideBg = RuntimeUIStyle.CreateRoundedPanel("SideBadge", headerRow, palette.SurfaceHover, 7, false);
            sideBg.raycastTarget = false;
            LayoutElement sideLe = sideBg.gameObject.AddComponent<LayoutElement>();
            sideLe.preferredWidth = 34f;
            sideLe.preferredHeight = 30f;
            sideText = RuntimeUIStyle.CreateText("Side", sideBg.transform, "R", 16f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(sideText.rectTransform);
            sideBg.gameObject.SetActive(false);

            TextMeshProUGUI closeTmp;
            Button clearBtn = RuntimeUIStyle.CreatePillButton("ClearBtn", headerRow, "×", 26f,
                palette.SurfaceHover, palette.OnSurface, out closeTmp, 10);
            LayoutElement clearLe = clearBtn.gameObject.AddComponent<LayoutElement>();
            clearLe.preferredWidth = 44f;
            clearLe.preferredHeight = 38f;
            clearBtn.onClick.AddListener(() => SelectedObjectsManagement.instance?.DeselectAllObjects());
            buttonBgs.Add(clearBtn.GetComponent<Image>());
            buttonLabels.Add(closeTmp);

            // Row 2: Action Buttons (touch-sized)
            RectTransform actionsRow = RuntimeUIStyle.CreateRect("ActionsRow", hudRoot);
            actionsRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
            HorizontalLayoutGroup aLayout = actionsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            aLayout.spacing = 8f;
            aLayout.childAlignment = TextAnchor.MiddleCenter;
            aLayout.childControlWidth = true;
            aLayout.childControlHeight = true;
            aLayout.childForceExpandWidth = true;
            aLayout.childForceExpandHeight = true;

            AddActionButton(actionsRow, "Focus", palette, () =>
            {
                CameraController cam = SelectedObjectsManagement.instance != null ? SelectedObjectsManagement.instance.cam : null;
                if (cam != null) cam.CenterView(true);
            });

            AddActionButton(actionsRow, "Isolate", palette, () => MeshManagement.instance?.IsolationClick());

            partialBtn = AddActionButton(actionsRow, "Partial", palette, () => MeshManagement.instance?.PartialIsolationClick());
            labelsBtn = AddActionButton(actionsRow, "Labels", palette, ToggleSelectedLabels);
            upBtn = AddActionButton(actionsRow, "Parent", palette, () => SelectedObjectsManagement.instance?.UpHierarchyClick());

            AddActionButton(actionsRow, "Hide", palette, () => SelectedObjectsManagement.instance?.DeleteSelected());
        }

        private Button AddActionButton(Transform parent, string label, UIThemePalette palette, Action onClick)
        {
            TextMeshProUGUI tmp;
            Button btn = RuntimeUIStyle.CreatePillButton(label + "Btn", parent, label, 18f,
                palette.SurfaceHover, palette.OnSurface, out tmp, 12);
            LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 84f;
            le.preferredHeight = 52f;
            btn.onClick.AddListener(() => onClick?.Invoke());

            buttonBgs.Add(btn.GetComponent<Image>());
            buttonLabels.Add(tmp);
            return btn;
        }

        private void ToggleSelectedLabels()
        {
            if (SelectedObjectsManagement.instance == null || SelectedObjectsManagement.instance.selectedObjects.Count == 0)
                return;
            GameObject go = SelectedObjectsManagement.instance.selectedObjects[0];
            IsVisible vis = go.GetComponent<IsVisible>();
            if (vis == null || vis.labels == null)
                return;

            if (vis.labels.activeSelf)
            {
                vis.HideLabels();
                AdvancedToastManager.Instance?.Show("Labels hidden", ToastSeverity.Info, 1.6f);
            }
            else
            {
                vis.ShowLabels();
                AdvancedToastManager.Instance?.Show("Labels shown", ToastSeverity.Info, 1.6f);
            }
        }

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                RuntimeUIStyle.ApplySafeArea(safeRoot);
            }

            float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime >= nextPollTime)
            {
                nextPollTime = Time.unscaledTime + PollInterval;
                RefreshSelectionState();
            }

            // Clamp width cleanly for portrait vs landscape phones
            float targetWidth = Mathf.Clamp(safeRoot.rect.width - 36f, 480f, 880f);
            if (Mathf.Abs(hudRoot.sizeDelta.x - targetWidth) > 2f)
                hudRoot.sizeDelta = new Vector2(targetWidth, hudRoot.sizeDelta.y);

            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, isVisible ? 1f : 0f, dt * 13f);
            hudRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(hudRoot.anchoredPosition.y, isVisible ? VisibleY : HiddenY, dt * 13f));
        }

        private void RefreshSelectionState()
        {
            if (SelectedObjectsManagement.instance == null)
                return;

            List<GameObject> sel = SelectedObjectsManagement.instance.selectedObjects;
            int count = sel.Count;
            bool blockedByOverlay = CommandPaletteUI.IsOpen ||
                                    (ActionControl.instance != null &&
                                     ((ActionControl.instance.settingsPanel != null && ActionControl.instance.settingsPanel.activeInHierarchy) ||
                                      (ActionControl.instance.helpPanel != null && ActionControl.instance.helpPanel.activeInHierarchy)));

            bool shouldShow = count > 0 && !blockedByOverlay;
            if (shouldShow != isVisible)
            {
                isVisible = shouldShow;
                canvasGroup.interactable = isVisible;
                canvasGroup.blocksRaycasts = isVisible;
            }

            if (count == 0)
            {
                lastSignature = 0;
                return;
            }

            int sig = count * 397 ^ sel[0].GetInstanceID();
            if (sel[count - 1] != null) sig ^= sel[count - 1].GetInstanceID() << 2;
            if (sig == lastSignature)
                return;
            lastSignature = sig;

            RecordRecent(sel[0]);
            UIThemePalette palette = GetPalette();
            string tag = sel[0].tag;
            bool mixedTags = sel.Any(o => o != null && o.tag != tag);

            if (count == 1)
            {
                string raw = sel[0].name;
                titleText.text = RuntimeUIStyle.CleanName(raw).Replace("(R)", "").Replace("(L)", "").Trim();
                bool isRight = raw.Contains("(R)") || raw.EndsWith(".r", StringComparison.OrdinalIgnoreCase) || raw.EndsWith("_r", StringComparison.OrdinalIgnoreCase);
                bool isLeft = raw.Contains("(L)") || raw.EndsWith(".l", StringComparison.OrdinalIgnoreCase) || raw.EndsWith("_l", StringComparison.OrdinalIgnoreCase);
                sideBg.gameObject.SetActive(isRight || isLeft);
                if (isRight || isLeft)
                    sideText.text = isRight ? "R" : "L";
            }
            else
            {
                titleText.text = count + " structures selected";
                sideBg.gameObject.SetActive(false);
            }

            Color sysColor = mixedTags ? palette.Accent : RuntimeUIStyle.GetSystemColor(tag, palette.IsLight);
            badgeText.text = mixedTags ? "MIXED" : RuntimeUIStyle.GetSystemShortLabel(tag).ToUpperInvariant();
            badgeText.color = sysColor;
            systemDot.color = sysColor;
            badgeBg.color = new Color(sysColor.r, sysColor.g, sysColor.b, palette.IsLight ? 0.14f : 0.18f);

            bool multiActiveTags = SelectedObjectsManagement.instance.activeObjects
                .Where(o => o != null).Select(o => o.tag).Distinct().Count() > 1;
            partialBtn.gameObject.SetActive(!mixedTags && multiActiveTags);

            IsVisible firstVis = sel[0].GetComponent<IsVisible>();
            labelsBtn.gameObject.SetActive(count == 1 && firstVis != null && firstVis.labels != null);
            upBtn.gameObject.SetActive(count == 1 && sel[0].transform.parent != null && !sel[0].transform.parent.CompareTag("GlobalParent"));
        }

        public static void RecordRecent(GameObject go)
        {
            if (go == null) return;
            RecentStructures.Remove(go);
            RecentStructures.Insert(0, go);
            while (RecentStructures.Count > MaxRecent)
                RecentStructures.RemoveAt(RecentStructures.Count - 1);
            OnStructureRecorded?.Invoke(go);
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            background.color = palette.SurfaceElevated;
            if (border != null) border.color = palette.Border;
            titleText.color = palette.OnSurface;
            sideBg.color = palette.SurfaceHover;
            sideText.color = palette.TextMuted;
            for (int i = 0; i < buttonBgs.Count; i++)
            {
                buttonBgs[i].color = palette.SurfaceHover;
                buttonLabels[i].color = palette.OnSurface;
            }
            lastSignature = 0;
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
