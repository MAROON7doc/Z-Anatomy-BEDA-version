using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Attaches a sleek runtime System Filter Chip strip, result count/timing readout,
    /// and Recent Structures quick-jump bar anchored near the Lexicon search area.
    /// Click a chip to filter; Shift+Click to multi-select systems.
    /// </summary>
    public class LexiconSearchEnhancer : MonoBehaviour
    {
        public static LexiconSearchEnhancer Instance { get; private set; }

        private struct FilterSpec
        {
            public string Tag;
            public string Label;
        }

        private static readonly FilterSpec[] Filters =
        {
            new FilterSpec { Tag = "ALL", Label = "All" },
            new FilterSpec { Tag = "Skeleton", Label = "Bone" },
            new FilterSpec { Tag = "Muscles", Label = "Muscle" },
            new FilterSpec { Tag = "Joints", Label = "Joint" },
            new FilterSpec { Tag = "Arteries", Label = "Artery" },
            new FilterSpec { Tag = "Veins", Label = "Vein" },
            new FilterSpec { Tag = "Nervous", Label = "Nerve" },
            new FilterSpec { Tag = "Visceral", Label = "Viscera" },
            new FilterSpec { Tag = "Lymph", Label = "Lymph" },
            new FilterSpec { Tag = "Fascia", Label = "Fascia" },
            new FilterSpec { Tag = "BodyParts", Label = "Skin" }
        };

        private class ChipView
        {
            public string Tag;
            public Image Background;
            public Image Border;
            public TextMeshProUGUI Label;
        }

        private Canvas overlayCanvas;
        private Image stripBg;
        private Image stripBorder;
        private RectTransform stripRt;
        private TextMeshProUGUI statusText;
        private TextMeshProUGUI recentHeader;
        private RectTransform recentRow;

        private readonly List<ChipView> chips = new List<ChipView>();
        private readonly List<Image> recentChipBgs = new List<Image>();
        private readonly List<TextMeshProUGUI> recentChipLabels = new List<TextMeshProUGUI>();
        private float nextSyncTime;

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
            SelectionHUD.OnStructureRecorded += HandleStructureRecorded;
            if (SearchEngine.Instance != null)
                SearchEngine.Instance.OnSearchCompleted += HandleSearchCompleted;
        }

        private void OnDestroy()
        {
            UIThemeManager.OnThemeChanged -= HandleThemeChanged;
            SelectionHUD.OnStructureRecorded -= HandleStructureRecorded;
            if (SearchEngine.Instance != null)
                SearchEngine.Instance.OnSearchCompleted -= HandleSearchCompleted;
        }

        private void BuildUI()
        {
            UIThemePalette palette = GetPalette();
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("LexiconFilterBarCanvas", 310, transform);

            stripBg = RuntimeUIStyle.CreateRoundedPanel("FilterStrip", overlayCanvas.transform, palette.Surface, 12, true, palette.Border);
            stripBorder = RuntimeUIStyle.GetBorderImage(stripBg);
            stripRt = stripBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(stripRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            stripRt.anchoredPosition = new Vector2(0f, -18f);
            stripRt.sizeDelta = new Vector2(690f, 76f);

            VerticalLayoutGroup vlg = stripBg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 7, 7);
            vlg.spacing = 5f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Row 1: Filter chips
            RectTransform chipsRow = RuntimeUIStyle.CreateRect("ChipsRow", stripRt);
            chipsRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            HorizontalLayoutGroup chipsLayout = chipsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipsLayout.spacing = 5f;
            chipsLayout.childAlignment = TextAnchor.MiddleCenter;
            chipsLayout.childControlWidth = true;
            chipsLayout.childControlHeight = true;
            chipsLayout.childForceExpandWidth = false;
            chipsLayout.childForceExpandHeight = false;

            for (int i = 0; i < Filters.Length; i++)
            {
                FilterSpec spec = Filters[i];
                Image chipBg = RuntimeUIStyle.CreateRoundedPanel("Chip_" + spec.Tag, chipsRow, palette.SurfaceElevated, 7, true, palette.Border);
                LayoutElement le = chipBg.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = spec.Tag == "ALL" ? 42f : (spec.Label.Length * 7.6f + 18f);
                le.preferredHeight = 26f;

                TextMeshProUGUI label = RuntimeUIStyle.CreateText("Label", chipBg.transform, spec.Label, 11.5f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
                RuntimeUIStyle.StretchFill(label.rectTransform, 4f, 0f, 4f, 0f);

                Button btn = chipBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = chipBg;
                string capturedTag = spec.Tag;
                btn.onClick.AddListener(() => OnChipClicked(capturedTag));

                chips.Add(new ChipView
                {
                    Tag = spec.Tag,
                    Background = chipBg,
                    Border = RuntimeUIStyle.GetBorderImage(chipBg),
                    Label = label
                });
            }

            // Row 2: Live search status + recent structure chips
            RectTransform infoRow = RuntimeUIStyle.CreateRect("InfoRow", stripRt);
            infoRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
            HorizontalLayoutGroup infoLayout = infoRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            infoLayout.spacing = 8f;
            infoLayout.childAlignment = TextAnchor.MiddleLeft;
            infoLayout.childControlWidth = true;
            infoLayout.childControlHeight = true;
            infoLayout.childForceExpandWidth = false;
            infoLayout.childForceExpandHeight = false;

            statusText = RuntimeUIStyle.CreateText("Status", infoRow, "Filter by system  •  Shift+Click to combine", 11.5f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            LayoutElement statusLe = statusText.gameObject.AddComponent<LayoutElement>();
            statusLe.preferredWidth = 250f;
            statusLe.flexibleWidth = 0f;

            recentHeader = RuntimeUIStyle.CreateText("RecentLabel", infoRow, "Recent:", 11f, palette.TextMuted, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LayoutElement rhLe = recentHeader.gameObject.AddComponent<LayoutElement>();
            rhLe.preferredWidth = 52f;
            recentHeader.gameObject.SetActive(false);

            recentRow = RuntimeUIStyle.CreateRect("RecentRow", infoRow);
            LayoutElement rrLe = recentRow.gameObject.AddComponent<LayoutElement>();
            rrLe.flexibleWidth = 1f;
            rrLe.preferredHeight = 24f;
            HorizontalLayoutGroup rrLayout = recentRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rrLayout.spacing = 5f;
            rrLayout.childAlignment = TextAnchor.MiddleLeft;
            rrLayout.childControlWidth = true;
            rrLayout.childControlHeight = true;
            rrLayout.childForceExpandWidth = false;
            rrLayout.childForceExpandHeight = false;

            RefreshChipVisuals();
        }

        private void OnChipClicked(string tag)
        {
            if (SearchEngine.Instance == null)
                return;

            bool shiftHeld = Keyboard.current != null &&
                             (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

            if (tag == "ALL")
            {
                SearchEngine.Instance.ActiveSystemFilters.Clear();
            }
            else if (shiftHeld)
            {
                if (!SearchEngine.Instance.ActiveSystemFilters.Remove(tag))
                    SearchEngine.Instance.ActiveSystemFilters.Add(tag);
            }
            else
            {
                if (SearchEngine.Instance.ActiveSystemFilters.Count == 1 &&
                    SearchEngine.Instance.ActiveSystemFilters.Contains(tag))
                {
                    SearchEngine.Instance.ActiveSystemFilters.Clear();
                }
                else
                {
                    SearchEngine.Instance.ActiveSystemFilters.Clear();
                    SearchEngine.Instance.ActiveSystemFilters.Add(tag);
                }
            }

            RefreshChipVisuals();
            SearchEngine.Instance.ApplyExternalFilters();
        }

        private void HandleSearchCompleted(int count, float elapsedMs, bool capped)
        {
            UIThemePalette palette = GetPalette();
            if (SearchEngine.Instance == null)
                return;

            bool hasFilters = SearchEngine.Instance.ActiveSystemFilters.Count > 0;
            bool hasQuery = SearchEngine.Instance.mainInputField != null &&
                            SearchEngine.Instance.mainInputField.text.Trim().Length >= 2;

            if (!hasQuery && !hasFilters)
            {
                statusText.text = "Filter by system  •  Shift+Click to combine";
                statusText.color = palette.TextMuted;
                return;
            }

            string capLabel = capped ? $"{SearchEngine.MaxRenderedResults}+ of {count}" : count.ToString();
            string noun = count == 1 ? "match" : "matches";
            statusText.text = $"{capLabel} {noun}  •  {elapsedMs:F1} ms";
            statusText.color = count > 0 ? palette.Accent : palette.Warning;
        }

        private void HandleStructureRecorded(GameObject go)
        {
            RebuildRecentChips();
        }

        private void RebuildRecentChips()
        {
            if (recentRow == null) return;

            for (int i = recentRow.childCount - 1; i >= 0; i--)
                Destroy(recentRow.GetChild(i).gameObject);

            recentChipBgs.Clear();
            recentChipLabels.Clear();

            UIThemePalette palette = GetPalette();
            int showCount = Mathf.Min(3, SelectionHUD.RecentStructures.Count);
            recentHeader.gameObject.SetActive(showCount > 0);

            for (int i = 0; i < showCount; i++)
            {
                GameObject target = SelectionHUD.RecentStructures[i];
                if (target == null) continue;

                string name = target.name.RemoveSuffix();
                if (name.Length > 18)
                    name = name.Substring(0, 17) + "…";

                Color sysColor = RuntimeUIStyle.GetSystemColor(target.tag, palette.IsLight);
                TextMeshProUGUI tmp;
                Button btn = RuntimeUIStyle.CreatePillButton("Recent_" + i, recentRow, name, 11f,
                    new Color(sysColor.r, sysColor.g, sysColor.b, palette.IsLight ? 0.14f : 0.15f),
                    palette.OnSurface, palette.SurfaceHover, out tmp, 6);
                LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = Mathf.Clamp(name.Length * 6.8f + 16f, 52f, 124f);
                le.preferredHeight = 22f;

                GameObject captured = target;
                btn.onClick.AddListener(() => CommandPaletteUI.JumpToStructure(captured));

                recentChipBgs.Add(btn.GetComponent<Image>());
                recentChipLabels.Add(tmp);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextSyncTime)
                return;
            nextSyncTime = Time.unscaledTime + 0.15f;

            // Hide strip cleanly when welcome modal / command palette blocks input
            bool visible = !CommandPaletteUI.IsOpen && !ActionControl.blockedInput;
            if (stripBg != null && stripBg.gameObject.activeSelf != visible)
                stripBg.gameObject.SetActive(visible);
        }

        private void RefreshChipVisuals()
        {
            UIThemePalette palette = GetPalette();
            HashSet<string> active = SearchEngine.Instance != null
                ? SearchEngine.Instance.ActiveSystemFilters
                : new HashSet<string>();

            for (int i = 0; i < chips.Count; i++)
            {
                ChipView chip = chips[i];
                bool isSelected = chip.Tag == "ALL" ? active.Count == 0 : active.Contains(chip.Tag);
                Color chipAccent = chip.Tag == "ALL"
                    ? palette.Accent
                    : RuntimeUIStyle.GetSystemColor(chip.Tag, palette.IsLight);

                if (isSelected)
                {
                    chip.Background.color = new Color(chipAccent.r, chipAccent.g, chipAccent.b, palette.IsLight ? 0.18f : 0.22f);
                    if (chip.Border != null)
                        chip.Border.color = new Color(chipAccent.r, chipAccent.g, chipAccent.b, 0.72f);
                    chip.Label.color = chipAccent;
                }
                else
                {
                    chip.Background.color = palette.SurfaceElevated;
                    if (chip.Border != null)
                        chip.Border.color = palette.Border;
                    chip.Label.color = palette.TextMuted;
                }
            }
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            stripBg.color = palette.Surface;
            if (stripBorder != null) stripBorder.color = palette.Border;
            recentHeader.color = palette.TextMuted;
            statusText.color = palette.TextMuted;
            RefreshChipVisuals();
            RebuildRecentChips();
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
