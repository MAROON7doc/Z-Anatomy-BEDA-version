using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Touch-first Quick Search, System Filter, and Command Palette sheet for Android.
    /// Also responds to Escape/Back and Ctrl+K/Cmd+K on attached hardware keyboards.
    /// </summary>
    public class CommandPaletteUI : MonoBehaviour
    {
        public static CommandPaletteUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.isOpen;

        private const int MaxVisibleResults = 36;

        private static readonly string[] FilterTags =
        {
            "ALL", "Skeleton", "Muscles", "Joints", "Vascular", "Nervous", "Visceral", "Fascia", "BodyParts"
        };

        private enum EntryKind { Action, Structure }

        private class PaletteEntry
        {
            public EntryKind Kind;
            public string Title;
            public string Subtitle;
            public string Category;
            public Color AccentColor;
            public GameObject TargetObject;
            public Action Execute;
            public int Score;
        }

        private class ChipView
        {
            public string Tag;
            public Image Bg;
            public Image Border;
            public TextMeshProUGUI Label;
        }

        private Canvas overlayCanvas;
        private RectTransform safeRoot;
        private Image modalBg;
        private Image modalBorder;
        private Image inputBg;
        private TMP_InputField inputField;
        private TextMeshProUGUI inputText;
        private TextMeshProUGUI placeholderText;
        private TextMeshProUGUI statusText;
        private RectTransform resultsContent;
        private ScrollRect scrollRect;
        private Button closeBtn;
        private TextMeshProUGUI closeLabel;

        private readonly List<PaletteEntry> baseActions = new List<PaletteEntry>();
        private readonly List<ChipView> filterChips = new List<ChipView>();
        private readonly HashSet<string> activeFilters = new HashSet<string>();

        private Rect lastSafeArea;
        private bool isOpen;
        private bool prevDraggingUI;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            RegisterBaseActions();
            BuildUI();
            UIThemeManager.OnThemeChanged += HandleThemeChanged;
        }

        private void OnDestroy()
        {
            UIThemeManager.OnThemeChanged -= HandleThemeChanged;
            if (isOpen) UIManager.draggingUI = prevDraggingUI;
        }

        private void RegisterBaseActions()
        {
            baseActions.Clear();

            AddAction("Theme: Clinical Slate", "Dark slate with cyan-teal accents", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.ClinicalSlate));
            AddAction("Theme: Dark Obsidian", "Low-glare OLED dark reading mode", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.Dark));
            AddAction("Theme: Clinical Light", "Bright porcelain daylight mode", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.Light));

            AddAction("Isolate Selected", "Hide all other structures", "View",
                () => MeshManagement.instance?.IsolationClick());
            AddAction("Partial Isolate", "Isolate inside same anatomical system", "View",
                () => MeshManagement.instance?.PartialIsolationClick());
            AddAction("Hide Selected", "Remove selected structures from view", "View",
                () => SelectedObjectsManagement.instance?.DeleteSelected());
            AddAction("Undo Hide", "Restore most recently hidden objects", "Edit",
                () => SelectedObjectsManagement.instance?.UndoDelete());
            AddAction("Restore All Hidden", "Undo every delete action", "Edit",
                () => SelectedObjectsManagement.instance?.UndoAll());
            AddAction("Reset Scene", "Restore default skeleton and camera", "Scene",
                () => ActionControl.instance?.Reset());

            AddAction("View: Anterior", "Front anatomical view", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Front));
            AddAction("View: Posterior", "Back anatomical view", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Back));
            AddAction("View: Left Lateral", "Left side profile", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Left));
            AddAction("View: Right Lateral", "Right side profile", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Right));
            AddAction("View: Superior", "Top-down view", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Up));
            AddAction("View: Inferior", "Bottom-up view", "Camera",
                () => CubeBehaviour.instance?.SetCameraRotation(CubeFace.Down));
            AddAction("Center on Selection", "Frame selected anatomy", "Camera",
                () => SelectedObjectsManagement.instance?.cam?.CenterView(true));

            AddAction("Toggle Cross-Sections", "Enable or disable slicing cube", "Section",
                () => CrossPlanesCube.instance?.OnClick());
            AddAction("Tool: Box Selection", "Rectangular drag select", "Tool",
                () => ActionControl.instance?.BoxSelectionClick());
            AddAction("Tool: Brush Selection", "Paint select across meshes", "Tool",
                () => ActionControl.instance?.BrushSelectionClick());
            AddAction("Tool: Multi-Select", "Tap to add/remove selections", "Tool",
                () => ActionControl.instance?.MultipleSelectionClick());
            AddAction("Tool: Erase Mode", "Tap any structure to hide it", "Tool",
                () => ActionControl.instance?.EraseClick());

            AddAction("Toggle Hierarchy Tree", "Open or close anatomy tree", "Panel",
                () => TreeViewCanvas.instance?.expandScript?.ExpandButtonClick());
            AddAction("Toggle Description Panel", "Open or close clinical description", "Panel",
                () => NamesManagement.instance?.expandScript?.ExpandButtonClick());
            AddAction("Collapse Hierarchy Tree", "Fold all open tree items", "Panel",
                () => TreeViewCanvas.instance?.CollapseAll());
            AddAction("Toggle Settings", "Open or close app settings", "Panel", ToggleSettingsPanel);
            AddAction("Toggle Help", "Open or close help overlay", "Panel", ToggleHelpPanel);
        }

        private void AddAction(string title, string subtitle, string category, Action execute)
        {
            baseActions.Add(new PaletteEntry
            {
                Kind = EntryKind.Action,
                Title = title,
                Subtitle = subtitle,
                Category = category,
                Execute = execute
            });
        }

        private static void ToggleSettingsPanel()
        {
            if (ActionControl.instance == null || ActionControl.instance.settingsPanel == null) return;
            bool next = !ActionControl.instance.settingsPanel.activeSelf;
            ActionControl.instance.settingsPanel.SetActive(next);
            if (MeshManagement.instance != null && MeshManagement.instance.globalParent != null)
                MeshManagement.instance.globalParent.SetActive(!next);
        }

        private static void ToggleHelpPanel()
        {
            if (ActionControl.instance == null || ActionControl.instance.helpPanel == null) return;
            bool next = !ActionControl.instance.helpPanel.activeSelf;
            ActionControl.instance.helpPanel.SetActive(next);
            if (MeshManagement.instance != null && MeshManagement.instance.globalParent != null)
                MeshManagement.instance.globalParent.SetActive(!next);
        }

        private void BuildUI()
        {
            UIThemePalette palette = GetPalette();
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("MobileCommandPaletteCanvas", 600, transform);

            RectTransform bdRt = RuntimeUIStyle.CreateRect("Backdrop", overlayCanvas.transform);
            RuntimeUIStyle.StretchFill(bdRt);
            Image backdrop = bdRt.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.02f, 0.04f, 0.07f, 0.62f);
            Button bdBtn = bdRt.gameObject.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(Close);

            safeRoot = RuntimeUIStyle.CreateSafeAreaRoot("SafeArea", overlayCanvas.transform);
            lastSafeArea = Screen.safeArea;

            modalBg = RuntimeUIStyle.CreateRoundedPanel("PaletteSheet", safeRoot, palette.SurfaceElevated, 22, true, palette.Border);
            modalBorder = RuntimeUIStyle.GetBorderImage(modalBg);
            RectTransform modalRt = modalBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(modalRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            modalRt.anchoredPosition = new Vector2(0f, -24f);
            modalRt.sizeDelta = new Vector2(920f, 1120f);

            VerticalLayoutGroup vlg = modalBg.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 18, 16);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Search header row
            RectTransform searchRow = RuntimeUIStyle.CreateRect("SearchRow", modalRt);
            searchRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;
            HorizontalLayoutGroup sLayout = searchRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sLayout.spacing = 10f;
            sLayout.childAlignment = TextAnchor.MiddleCenter;
            sLayout.childControlWidth = true;
            sLayout.childControlHeight = true;
            sLayout.childForceExpandWidth = false;
            sLayout.childForceExpandHeight = true;

            inputBg = RuntimeUIStyle.CreateRoundedPanel("InputBox", searchRow, palette.Surface, 14, false);
            LayoutElement inLe = inputBg.gameObject.AddComponent<LayoutElement>();
            inLe.flexibleWidth = 1f;

            RectTransform viewport = RuntimeUIStyle.CreateRect("Viewport", inputBg.transform);
            RuntimeUIStyle.StretchFill(viewport, 20f, 6f, 16f, 6f);
            viewport.gameObject.AddComponent<RectMask2D>();

            placeholderText = RuntimeUIStyle.CreateText("Placeholder", viewport, "Search structures or commands…", 23f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(placeholderText.rectTransform);

            inputText = RuntimeUIStyle.CreateText("Text", viewport, "", 23f, palette.OnSurface, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(inputText.rectTransform);

            inputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            inputField.textViewport = viewport;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholderText;
            inputField.fontAsset = RuntimeUIStyle.GetSceneFont();
            inputField.pointSize = 23f;
            inputField.caretColor = palette.Accent;
            inputField.customCaretColor = true;
            inputField.selectionColor = palette.AccentSoft;
            inputField.onValueChanged.AddListener(_ => RebuildResults());

            closeBtn = RuntimeUIStyle.CreatePillButton("CloseBtn", searchRow, "Close", 20f,
                palette.SurfaceHover, palette.OnSurface, out closeLabel, 14);
            closeBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 110f;
            closeBtn.onClick.AddListener(Close);

            // Horizontally scrollable system filter chips
            RectTransform chipsScrollRt = RuntimeUIStyle.CreateRect("ChipsScroll", modalRt);
            chipsScrollRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            chipsScrollRt.gameObject.AddComponent<RectMask2D>();

            RectTransform chipsContent = RuntimeUIStyle.CreateRect("ChipsContent", chipsScrollRt);
            RuntimeUIStyle.SetPivotAndAnchor(chipsContent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            chipsContent.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup chLayout = chipsContent.gameObject.AddComponent<HorizontalLayoutGroup>();
            chLayout.spacing = 8f;
            chLayout.childAlignment = TextAnchor.MiddleLeft;
            chLayout.childControlWidth = true;
            chLayout.childControlHeight = true;
            chLayout.childForceExpandWidth = false;
            chLayout.childForceExpandHeight = false;

            ContentSizeFitter chFit = chipsContent.gameObject.AddComponent<ContentSizeFitter>();
            chFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            chFit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            ScrollRect chipScroll = chipsScrollRt.gameObject.AddComponent<ScrollRect>();
            chipScroll.content = chipsContent;
            chipScroll.horizontal = true;
            chipScroll.vertical = false;
            chipScroll.viewport = chipsScrollRt;

            for (int i = 0; i < FilterTags.Length; i++)
            {
                string tag = FilterTags[i];
                string label = tag == "ALL" ? "All" : RuntimeUIStyle.GetSystemShortLabel(tag);
                Image cBg = RuntimeUIStyle.CreateRoundedPanel("Chip_" + tag, chipsContent, palette.Surface, 12, true, palette.Border);
                LayoutElement cLe = cBg.gameObject.AddComponent<LayoutElement>();
                cLe.preferredWidth = Mathf.Max(82f, label.Length * 13f + 34f);
                cLe.preferredHeight = 46f;

                TextMeshProUGUI cTmp = RuntimeUIStyle.CreateText("Label", cBg.transform, label, 18f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
                RuntimeUIStyle.StretchFill(cTmp.rectTransform, 6f, 0f, 6f, 0f);

                Button btn = cBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = cBg;
                string captured = tag;
                btn.onClick.AddListener(() => ToggleFilter(captured));

                filterChips.Add(new ChipView
                {
                    Tag = tag,
                    Bg = cBg,
                    Border = RuntimeUIStyle.GetBorderImage(cBg),
                    Label = cTmp
                });
            }

            // Status / latency line
            statusText = RuntimeUIStyle.CreateText("Status", modalRt, "Recent structures & quick actions", 17f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            statusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            // Scrollable results list
            RectTransform scrollGo = RuntimeUIStyle.CreateRect("ResultsScroll", modalRt);
            LayoutElement scrollLe = scrollGo.gameObject.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 240f;
            scrollGo.gameObject.AddComponent<RectMask2D>();
            Image scrollBg = scrollGo.gameObject.AddComponent<Image>();
            scrollBg.color = Color.clear;

            resultsContent = RuntimeUIStyle.CreateRect("Content", scrollGo);
            RuntimeUIStyle.SetPivotAndAnchor(resultsContent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            resultsContent.offsetMin = Vector2.zero;
            resultsContent.offsetMax = Vector2.zero;

            VerticalLayoutGroup rVlg = resultsContent.gameObject.AddComponent<VerticalLayoutGroup>();
            rVlg.spacing = 8f;
            rVlg.childAlignment = TextAnchor.UpperCenter;
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = false;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;

            ContentSizeFitter rFit = resultsContent.gameObject.AddComponent<ContentSizeFitter>();
            rFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect = scrollGo.gameObject.AddComponent<ScrollRect>();
            scrollRect.content = resultsContent;
            scrollRect.viewport = scrollGo;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 28f;

            RefreshFilterChipVisuals();
            overlayCanvas.gameObject.SetActive(false);
        }

        private void ToggleFilter(string tag)
        {
            if (tag == "ALL")
                activeFilters.Clear();
            else if (!activeFilters.Remove(tag))
            {
                activeFilters.Clear();
                activeFilters.Add(tag);
            }

            RefreshFilterChipVisuals();
            RebuildResults();
        }

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                RuntimeUIStyle.ApplySafeArea(safeRoot);
            }

            if (isOpen)
            {
                float maxW = Mathf.Clamp(safeRoot.rect.width - 40f, 520f, 920f);
                float maxH = Mathf.Clamp(safeRoot.rect.height - 60f, 480f, 1180f);
                modalBg.rectTransform.sizeDelta = new Vector2(maxW, maxH);
            }

            // Hardware keyboard support (optional Bluetooth keyboard on tablet/Android)
            bool ctrlOrCmd = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                             Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (ctrlOrCmd && Input.GetKeyDown(KeyCode.K))
            {
                Toggle();
                return;
            }

            if (isOpen && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        public void Toggle()
        {
            if (isOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (isOpen) return;
            isOpen = true;
            prevDraggingUI = UIManager.draggingUI;
            UIManager.draggingUI = true;

            overlayCanvas.gameObject.SetActive(true);
            inputField.SetTextWithoutNotify("");
            RebuildResults();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            UIManager.draggingUI = prevDraggingUI;
            overlayCanvas.gameObject.SetActive(false);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void RebuildResults()
        {
            for (int i = resultsContent.childCount - 1; i >= 0; i--)
                Destroy(resultsContent.GetChild(i).gameObject);

            Stopwatch sw = Stopwatch.StartNew();
            string query = (inputField.text ?? "").Trim().ToLowerInvariant();
            if (query.Length > 0) query = StaticMethods.RemoveAccents(query);
            bool hasFilter = activeFilters.Count > 0;
            UIThemePalette palette = GetPalette();

            List<PaletteEntry> entries = new List<PaletteEntry>();
            int totalMatched = 0;

            if (query.Length == 0 && !hasFilter)
            {
                for (int i = 0; i < Mathf.Min(4, SelectionHUD.RecentStructures.Count); i++)
                {
                    GameObject go = SelectionHUD.RecentStructures[i];
                    if (go == null) continue;
                    entries.Add(new PaletteEntry
                    {
                        Kind = EntryKind.Structure,
                        Title = RuntimeUIStyle.CleanName(go.name),
                        Subtitle = "Recent structure",
                        Category = RuntimeUIStyle.GetSystemShortLabel(go.tag),
                        AccentColor = RuntimeUIStyle.GetSystemColor(go.tag, palette.IsLight),
                        TargetObject = go
                    });
                }
                for (int i = 0; i < baseActions.Count; i++)
                    entries.Add(baseActions[i]);
                totalMatched = entries.Count;
                statusText.text = "Recent structures & quick actions";
            }
            else
            {
                if (!hasFilter)
                {
                    for (int i = 0; i < baseActions.Count; i++)
                    {
                        PaletteEntry action = baseActions[i];
                        int sc = Mathf.Max(ScoreMatch(action.Title, query), ScoreMatch(action.Subtitle + " " + action.Category, query) - 18);
                        if (sc > 0)
                        {
                            action.Score = sc + 12;
                            entries.Add(action);
                        }
                    }
                }

                if (MeshManagement.instance != null && MeshManagement.instance.bodyPartsRenderers != null)
                {
                    HashSet<GameObject> seen = new HashSet<GameObject>();
                    List<MeshRenderer> renderers = MeshManagement.instance.bodyPartsRenderers;
                    for (int i = 0; i < renderers.Count; i++)
                    {
                        MeshRenderer mr = renderers[i];
                        if (mr == null) continue;
                        GameObject go = mr.gameObject;
                        if (go.CompareTag("Insertions") || go.CompareTag("Debug"))
                            continue;
                        if (hasFilter && !activeFilters.Contains(go.tag))
                            continue;
                        if (!seen.Add(go))
                            continue;

                        string clean = RuntimeUIStyle.CleanName(go.name);
                        int sc = query.Length == 0 ? 10 : ScoreMatch(clean, query);
                        if (sc > 0)
                        {
                            entries.Add(new PaletteEntry
                            {
                                Kind = EntryKind.Structure,
                                Title = clean,
                                Subtitle = go.activeInHierarchy ? "Visible in scene" : "Hidden — tap to reveal",
                                Category = RuntimeUIStyle.GetSystemShortLabel(go.tag),
                                AccentColor = RuntimeUIStyle.GetSystemColor(go.tag, palette.IsLight),
                                TargetObject = go,
                                Score = sc
                            });
                        }
                    }
                }

                entries = entries.OrderByDescending(e => e.Score).ThenBy(e => e.Title).ToList();
                totalMatched = entries.Count;
                if (entries.Count > MaxVisibleResults)
                    entries = entries.Take(MaxVisibleResults).ToList();

                sw.Stop();
                statusText.text = totalMatched > MaxVisibleResults
                    ? $"Showing {MaxVisibleResults} of {totalMatched} matches  •  {sw.Elapsed.TotalMilliseconds:F1} ms"
                    : $"{totalMatched} match{(totalMatched == 1 ? "" : "es")}  •  {sw.Elapsed.TotalMilliseconds:F1} ms";
            }

            if (entries.Count == 0)
            {
                TextMeshProUGUI empty = RuntimeUIStyle.CreateText("Empty", resultsContent, "No matching commands or structures.", 20f, palette.TextMuted, TextAlignmentOptions.Center);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
            }
            else
            {
                for (int i = 0; i < entries.Count; i++)
                    CreateRow(entries[i], palette);
            }

            scrollRect.verticalNormalizedPosition = 1f;
        }

        private void CreateRow(PaletteEntry entry, UIThemePalette palette)
        {
            Color catColor = entry.Kind == EntryKind.Structure ? entry.AccentColor : palette.Accent;
            Image rowBg = RuntimeUIStyle.CreateRoundedPanel("Row", resultsContent, palette.Surface, 12, false);
            rowBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;

            Image dot = RuntimeUIStyle.CreateRoundedPanel("Dot", rowBg.transform, catColor, 6, false);
            dot.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            dot.rectTransform.anchoredPosition = new Vector2(18f, 0f);
            dot.rectTransform.sizeDelta = new Vector2(12f, 12f);

            TextMeshProUGUI title = RuntimeUIStyle.CreateText("Title", rowBg.transform, entry.Title, 21f, palette.OnSurface, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(title.rectTransform, 44f, 34f, 132f, 8f);

            TextMeshProUGUI subtitle = RuntimeUIStyle.CreateText("Subtitle", rowBg.transform, entry.Subtitle, 16f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(subtitle.rectTransform, 44f, 8f, 132f, 40f);

            Image badgeBg = RuntimeUIStyle.CreateRoundedPanel("Badge", rowBg.transform, new Color(catColor.r, catColor.g, catColor.b, palette.IsLight ? 0.14f : 0.18f), 8, false);
            badgeBg.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(badgeBg.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            badgeBg.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            badgeBg.rectTransform.sizeDelta = new Vector2(108f, 34f);

            TextMeshProUGUI badgeText = RuntimeUIStyle.CreateText("Text", badgeBg.transform, entry.Category.ToUpperInvariant(), 14f, catColor, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(badgeText.rectTransform, 4f, 0f, 4f, 0f);

            Button btn = rowBg.gameObject.AddComponent<Button>();
            btn.targetGraphic = rowBg;
            PaletteEntry captured = entry;
            btn.onClick.AddListener(() =>
            {
                Close();
                if (captured.Kind == EntryKind.Structure && captured.TargetObject != null)
                    JumpToStructure(captured.TargetObject);
                else
                    captured.Execute?.Invoke();
            });
        }

        public static void JumpToStructure(GameObject target)
        {
            if (target == null || SelectedObjectsManagement.instance == null)
                return;

            StaticMethods.SetActiveParentsRecursively(target.transform, true);
            target.SetActive(true);
            IsVisible vis = target.GetComponent<IsVisible>();
            if (vis != null) vis.isVisible = true;

            SelectedObjectsManagement.instance.DeselectAllObjects();
            SelectedObjectsManagement.instance.SelectObject(target);
            SelectedObjectsManagement.instance.EnableDisableButtons();

            NameAndDescription nameScript = target.GetComponent<NameAndDescription>();
            if (NamesManagement.instance != null)
            {
                NamesManagement.instance.SetTitle(target.name);
                if (nameScript != null)
                    NamesManagement.instance.SetDescription(nameScript.Description(), target);
            }

            CameraController cam = SelectedObjectsManagement.instance.cam;
            if (cam != null)
            {
                cam.target = target;
                cam.CenterView(true);
            }

            SelectionHUD.RecordRecent(target);
            TreeViewCanvas.instance?.UpdateTreeViewCheckboxes();
        }

        public static int ScoreMatch(string candidate, string normalizedQuery)
        {
            if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(normalizedQuery))
                return 0;

            string text = StaticMethods.RemoveAccents(candidate.ToLowerInvariant());
            if (text == normalizedQuery) return 120;
            if (text.StartsWith(normalizedQuery, StringComparison.Ordinal))
                return 95 - Mathf.Min(20, text.Length - normalizedQuery.Length);

            int wordIdx = text.IndexOf(" " + normalizedQuery, StringComparison.Ordinal);
            if (wordIdx >= 0) return 80 - Mathf.Min(20, wordIdx);

            int idx = text.IndexOf(normalizedQuery, StringComparison.Ordinal);
            if (idx >= 0) return 60 - Mathf.Min(25, idx);

            int qi = 0, consecutive = 0, bonus = 0;
            for (int ti = 0; ti < text.Length && qi < normalizedQuery.Length; ti++)
            {
                char qc = normalizedQuery[qi];
                if (qc == ' ') { qi++; ti--; continue; }
                if (text[ti] == qc)
                {
                    qi++; consecutive++;
                    bonus += consecutive > 1 ? 3 : 1;
                    if (ti == 0 || text[ti - 1] == ' ') bonus += 4;
                }
                else consecutive = 0;
            }
            return qi == normalizedQuery.Length ? Mathf.Clamp(20 + bonus, 10, 48) : 0;
        }

        private void RefreshFilterChipVisuals()
        {
            UIThemePalette palette = GetPalette();
            for (int i = 0; i < filterChips.Count; i++)
            {
                ChipView chip = filterChips[i];
                bool selected = chip.Tag == "ALL" ? activeFilters.Count == 0 : activeFilters.Contains(chip.Tag);
                Color accent = chip.Tag == "ALL" ? palette.Accent : RuntimeUIStyle.GetSystemColor(chip.Tag, palette.IsLight);
                if (selected)
                {
                    chip.Bg.color = new Color(accent.r, accent.g, accent.b, palette.IsLight ? 0.18f : 0.22f);
                    if (chip.Border != null) chip.Border.color = new Color(accent.r, accent.g, accent.b, 0.78f);
                    chip.Label.color = accent;
                }
                else
                {
                    chip.Bg.color = palette.Surface;
                    if (chip.Border != null) chip.Border.color = palette.Border;
                    chip.Label.color = palette.TextMuted;
                }
            }
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            modalBg.color = palette.SurfaceElevated;
            if (modalBorder != null) modalBorder.color = palette.Border;
            inputBg.color = palette.Surface;
            inputText.color = palette.OnSurface;
            placeholderText.color = palette.TextMuted;
            inputField.caretColor = palette.Accent;
            inputField.selectionColor = palette.AccentSoft;
            closeBtn.GetComponent<Image>().color = palette.SurfaceHover;
            closeLabel.color = palette.OnSurface;
            statusText.color = palette.TextMuted;
            RefreshFilterChipVisuals();
            if (isOpen) RebuildResults();
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
