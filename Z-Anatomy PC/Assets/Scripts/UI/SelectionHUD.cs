using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Sleek floating selection inspector HUD anchored at the bottom-center of the viewport.
    /// Appears smoothly when anatomical structures are selected and provides one-click actions
    /// (Focus, Isolate, Partial Isolate, Hide, Labels, Key Color, Parent Hierarchy, Clear),
    /// while tracking recent selections for Search & Command Palette quick-jump.
    /// </summary>
    public class SelectionHUD : MonoBehaviour
    {
        public static SelectionHUD Instance { get; private set; }
        public static readonly List<GameObject> RecentStructures = new List<GameObject>();
        public static event Action<GameObject> OnStructureRecorded;

        private const int MaxRecent = 10;
        private const float HiddenY = 26f;
        private const float VisibleY = 74f;
        private const float PollInterval = 0.08f;

        private Canvas overlayCanvas;
        private RectTransform hudRoot;
        private CanvasGroup canvasGroup;
        private Image background;
        private Image border;
        private Image systemDot;
        private Image badgeBg;
        private TextMeshProUGUI badgeText;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI sideText;
        private Image sideBg;
        private Image divider;

        private Button focusBtn;
        private Button isolateBtn;
        private Button partialBtn;
        private Button hideBtn;
        private Button labelsBtn;
        private Button keyColorBtn;
        private Button upBtn;
        private Button clearBtn;

        private readonly List<Image> buttonBackgrounds = new List<Image>();
        private readonly List<TextMeshProUGUI> buttonLabels = new List<TextMeshProUGUI>();

        private float nextPollTime;
        private int lastSignature;
        private bool isVisible;
        private string currentPrimaryTag = "";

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
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("SelectionHUDCanvas", 320, transform);

            background = RuntimeUIStyle.CreateRoundedPanel("SelectionHUD", overlayCanvas.transform, palette.SurfaceElevated, 14, true, palette.Border);
            hudRoot = background.rectTransform;
            border = RuntimeUIStyle.GetBorderImage(background);
            RuntimeUIStyle.SetPivotAndAnchor(hudRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hudRoot.anchoredPosition = new Vector2(0f, HiddenY);
            hudRoot.sizeDelta = new Vector2(760f, 52f);

            canvasGroup = background.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            HorizontalLayoutGroup hlg = background.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 10, 8, 8);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = background.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            // System color dot + badge
            badgeBg = RuntimeUIStyle.CreateRoundedPanel("SystemBadge", hudRoot, palette.AccentSoft, 7, false);
            badgeBg.raycastTarget = false;
            LayoutElement badgeLe = badgeBg.gameObject.AddComponent<LayoutElement>();
            badgeLe.minWidth = 58f;
            badgeLe.preferredHeight = 26f;

            HorizontalLayoutGroup badgeLayout = badgeBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            badgeLayout.padding = new RectOffset(8, 8, 2, 2);
            badgeLayout.spacing = 5f;
            badgeLayout.childAlignment = TextAnchor.MiddleCenter;
            badgeLayout.childControlWidth = true;
            badgeLayout.childControlHeight = true;
            badgeLayout.childForceExpandWidth = false;
            badgeLayout.childForceExpandHeight = false;

            systemDot = RuntimeUIStyle.CreateRoundedPanel("Dot", badgeBg.transform, palette.Accent, 4, false);
            systemDot.raycastTarget = false;
            LayoutElement dotLe = systemDot.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 7f;
            dotLe.preferredHeight = 7f;

            badgeText = RuntimeUIStyle.CreateText("Text", badgeBg.transform, "BONE", 11f, palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.gameObject.AddComponent<LayoutElement>().minWidth = 34f;

            // Title
            titleText = RuntimeUIStyle.CreateText("Title", hudRoot, "Structure", 14f, palette.OnSurface, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LayoutElement titleLe = titleText.gameObject.AddComponent<LayoutElement>();
            titleLe.preferredWidth = 180f;
            titleLe.minWidth = 90f;
            titleLe.preferredHeight = 32f;

            // Side chip (L/R)
            sideBg = RuntimeUIStyle.CreateRoundedPanel("SideBadge", hudRoot, palette.SurfaceHover, 5, false);
            sideBg.raycastTarget = false;
            LayoutElement sideLe = sideBg.gameObject.AddComponent<LayoutElement>();
            sideLe.preferredWidth = 24f;
            sideLe.preferredHeight = 22f;
            sideText = RuntimeUIStyle.CreateText("Side", sideBg.transform, "R", 11f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(sideText.rectTransform);
            sideBg.gameObject.SetActive(false);

            // Divider
            divider = RuntimeUIStyle.CreateRoundedPanel("Divider", hudRoot, palette.Border, 1, false);
            divider.raycastTarget = false;
            LayoutElement divLe = divider.gameObject.AddComponent<LayoutElement>();
            divLe.preferredWidth = 1f;
            divLe.preferredHeight = 24f;

            // Action buttons
            focusBtn = AddActionButton("Focus", 56f, palette, () =>
            {
                if (CameraController.instance != null)
                    CameraController.instance.CenterView(true);
            });

            isolateBtn = AddActionButton("Isolate", 62f, palette, () =>
            {
                if (MeshManagement.Instance != null)
                    MeshManagement.Instance.IsolationClick();
            });

            partialBtn = AddActionButton("Partial", 60f, palette, () =>
            {
                if (MeshManagement.Instance != null)
                    MeshManagement.Instance.PartialIsolationClick();
            });

            labelsBtn = AddActionButton("Labels", 58f, palette, ToggleSelectedLabels);

            keyColorBtn = AddActionButton("Color", 54f, palette, () =>
            {
                if (!string.IsNullOrEmpty(currentPrimaryTag) && KeyColors.Instance != null && KeyColors.Instance.HasKeyColor(currentPrimaryTag))
                {
                    KeyColors.Instance.EnableByTag(currentPrimaryTag);
                    if (AdvancedToastManager.Instance != null)
                    {
                        bool active = KeyColors.Instance.IsActiveByTag(currentPrimaryTag);
                        AdvancedToastManager.Instance.Show(
                            RuntimeUIStyle.GetSystemShortLabel(currentPrimaryTag) + " key colors " + (active ? "enabled" : "reset"),
                            ToastSeverity.Info, 2f);
                    }
                }
            });

            upBtn = AddActionButton("Parent", 58f, palette, () =>
            {
                if (SelectedObjectsManagement.Instance != null)
                    SelectedObjectsManagement.Instance.UpHierarchyClick();
            });

            hideBtn = AddActionButton("Hide", 52f, palette, () =>
            {
                if (SelectedObjectsManagement.Instance != null)
                    SelectedObjectsManagement.Instance.DeleteSelected();
            });

            clearBtn = AddActionButton("×", 30f, palette, () =>
            {
                if (SelectedObjectsManagement.Instance != null)
                    SelectedObjectsManagement.Instance.DeselectAllObjects();
            });
        }

        private Button AddActionButton(string label, float width, UIThemePalette palette, Action onClick)
        {
            TextMeshProUGUI tmp;
            Button btn = RuntimeUIStyle.CreatePillButton(label + "Btn", hudRoot, label, 12.5f,
                palette.SurfaceHover, palette.OnSurface, palette.AccentSoft, out tmp, 8);
            LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 32f;
            btn.onClick.AddListener(() => onClick?.Invoke());

            buttonBackgrounds.Add(btn.GetComponent<Image>());
            buttonLabels.Add(tmp);
            return btn;
        }

        private void ToggleSelectedLabels()
        {
            if (SelectedObjectsManagement.Instance == null || SelectedObjectsManagement.Instance.selectedObjects.Count == 0)
                return;

            GameObject go = SelectedObjectsManagement.Instance.selectedObjects[0];
            BodyPartVisibility vis = go.GetComponent<BodyPartVisibility>();
            if (vis == null || !vis.HasLabels())
                return;

            if (vis.labelsOn)
                vis.HideLabels(true);
            else
                vis.ShowLabels(true);

            if (Lexicon.Instance != null)
                Lexicon.Instance.UpdateTreeViewCheckboxes();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (Time.unscaledTime >= nextPollTime)
            {
                nextPollTime = Time.unscaledTime + PollInterval;
                RefreshSelectionState();
            }

            float targetAlpha = isVisible ? 1f : 0f;
            float targetY = isVisible ? VisibleY : HiddenY;
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, dt * 13f);
            hudRoot.anchoredPosition = new Vector2(
                hudRoot.anchoredPosition.x,
                Mathf.Lerp(hudRoot.anchoredPosition.y, targetY, dt * 13f));
        }

        private void RefreshSelectionState()
        {
            if (SelectedObjectsManagement.Instance == null)
                return;

            List<GameObject> sel = SelectedObjectsManagement.Instance.selectedObjects;
            int count = sel.Count;
            bool shouldShow = count > 0 && !ActionControl.blockedInput;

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

            // Lightweight signature to avoid unnecessary layout rebuilds
            int sig = count * 397 ^ sel[0].GetInstanceID();
            if (sel[count - 1] != null) sig ^= sel[count - 1].GetInstanceID() << 2;
            BodyPartVisibility firstVis = sel[0].GetComponent<BodyPartVisibility>();
            if (firstVis != null && firstVis.labelsOn) sig ^= 1 << 19;
            if (KeyColors.Instance != null && KeyColors.Instance.IsActiveByTag(sel[0].tag)) sig ^= 1 << 20;

            if (sig == lastSignature)
                return;

            lastSignature = sig;
            RecordRecent(sel[0]);

            UIThemePalette palette = GetPalette();
            currentPrimaryTag = sel[0].tag;
            bool mixedTags = sel.Any(o => o != null && o.tag != currentPrimaryTag);

            if (count == 1)
            {
                GameObject target = sel[0];
                string cleanName = target.name.RemoveSuffix().Replace("(R)", "").Replace("(L)", "").Trim();
                titleText.text = cleanName;

                bool isRight = target.name.Contains("(R)") || target.name.IsRight();
                bool isLeft = target.name.Contains("(L)") || target.name.IsLeft();
                sideBg.gameObject.SetActive(isRight || isLeft);
                if (isRight || isLeft)
                    sideText.text = isRight ? "R" : "L";
            }
            else
            {
                titleText.text = count + " structures selected";
                sideBg.gameObject.SetActive(false);
            }

            LayoutElement titleLe = titleText.GetComponent<LayoutElement>();
            if (titleLe != null)
                titleLe.preferredWidth = Mathf.Clamp(titleText.preferredWidth + 8f, 90f, 270f);

            Color sysColor = mixedTags ? palette.Accent : RuntimeUIStyle.GetSystemColor(currentPrimaryTag, palette.IsLight);
            badgeText.text = mixedTags ? "MIXED" : RuntimeUIStyle.GetSystemShortLabel(currentPrimaryTag).ToUpperInvariant();
            badgeText.color = sysColor;
            systemDot.color = sysColor;
            badgeBg.color = new Color(sysColor.r, sysColor.g, sysColor.b, palette.IsLight ? 0.14f : 0.17f);

            bool canPartial = ActionControl.Instance != null && ActionControl.Instance.IsPartialIsolationEnabled();
            partialBtn.gameObject.SetActive(canPartial);

            bool canLabels = count == 1 && firstVis != null && firstVis.HasLabels();
            labelsBtn.gameObject.SetActive(canLabels);

            bool canKeyColor = !mixedTags && KeyColors.Instance != null && KeyColors.Instance.HasKeyColor(currentPrimaryTag);
            keyColorBtn.gameObject.SetActive(canKeyColor);

            bool canUp = false;
            if (SelectedObjectsManagement.Instance.lastParentSelected != null && SelectedObjectsManagement.Instance.lastParentSelected.parent != null)
                canUp = !SelectedObjectsManagement.Instance.lastParentSelected.parent.CompareTag("GlobalParent");
            else if (count == 1 && sel[0].transform.parent != null)
                canUp = !sel[0].transform.parent.CompareTag("GlobalParent");
            upBtn.gameObject.SetActive(canUp);

            LayoutRebuilder.ForceRebuildLayoutImmediate(hudRoot);
        }

        public static void RecordRecent(GameObject go)
        {
            if (go == null)
                return;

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
            divider.color = palette.Border;

            for (int i = 0; i < buttonBackgrounds.Count; i++)
            {
                buttonBackgrounds[i].color = palette.SurfaceHover;
                buttonLabels[i].color = palette.OnSurface;
            }

            // Force badge tint refresh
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
