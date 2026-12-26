using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    /// <summary>
    /// Ctrl+K / Cmd+K Command Palette for jumping instantaneously to any anatomical structure,
    /// camera angle, cross-section plane, tool mode, panel, or UI theme.
    /// Uses Unity Input System and creates its entire modal hierarchy dynamically at runtime.
    /// </summary>
    public class CommandPaletteUI : MonoBehaviour
    {
        public static CommandPaletteUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.isOpen;

        private const int MaxVisibleResults = 8;
        private const float ModalWidth = 640f;
        private const float RowHeight = 46f;

        private enum EntryKind { Action, Structure }

        private class PaletteEntry
        {
            public EntryKind Kind;
            public string Title;
            public string Subtitle;
            public string Shortcut;
            public string Category;
            public Color AccentColor;
            public GameObject TargetObject;
            public Action Execute;
            public int Score;
        }

        private class RowView
        {
            public RectTransform Rect;
            public Image Background;
            public Image Dot;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Subtitle;
            public Image BadgeBg;
            public TextMeshProUGUI BadgeText;
            public Image ShortcutBg;
            public TextMeshProUGUI ShortcutText;
            public Button Button;
        }

        private Canvas overlayCanvas;
        private Image backdrop;
        private Image modalBg;
        private Image modalBorder;
        private Image inputBg;
        private TMP_InputField inputField;
        private TextMeshProUGUI placeholderText;
        private TextMeshProUGUI inputText;
        private TextMeshProUGUI promptIcon;
        private Image divider;
        private RectTransform resultsContainer;
        private TextMeshProUGUI emptyLabel;
        private TextMeshProUGUI footerHint;

        private readonly List<PaletteEntry> baseActions = new List<PaletteEntry>();
        private readonly List<PaletteEntry> filteredEntries = new List<PaletteEntry>();
        private readonly List<RowView> rows = new List<RowView>();

        private bool isOpen;
        private bool previousBlockedInput;
        private int selectedIndex;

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
            if (isOpen)
                ActionControl.blockedInput = previousBlockedInput;
        }

        private void RegisterBaseActions()
        {
            baseActions.Clear();

            AddAction("Theme: Clinical Slate", "Refined dark slate with cyan-teal accents", "", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.ClinicalSlate));
            AddAction("Theme: Dark Obsidian", "Deep low-glare reading mode", "", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.Dark));
            AddAction("Theme: Clinical Light", "Bright porcelain daylight theme", "", "Theme",
                () => UIThemeManager.Instance?.ApplyTheme(UIThemePreset.Light));
            AddAction("Cycle UI Theme", "Switch between Slate, Obsidian, and Light", "", "Theme",
                () => UIThemeManager.Instance?.CycleTheme());

            AddAction("Isolate Selected", "Hide all other anatomical structures", "I", "Visibility",
                () => MeshManagement.Instance?.IsolationClick());
            AddAction("Partial Isolate", "Isolate selected items within their system", "Shift+I", "Visibility",
                () => MeshManagement.Instance?.PartialIsolationClick());
            AddAction("Hide Selected", "Remove selected structures from view", "H", "Visibility",
                () => SelectedObjectsManagement.Instance?.DeleteSelected());
            AddAction("Select All Active", "Select every visible structure in scene", "Ctrl+A", "Selection",
                () => ActionControl.Instance?.SelectAll());
            AddAction("Invert Selection", "Swap selected and unselected active structures", "", "Selection",
                () => SelectedObjectsManagement.Instance?.InvertSelection());
            AddAction("Clear Selection", "Deselect all structures", "", "Selection",
                () => SelectedObjectsManagement.Instance?.DeselectAllObjects());
            AddAction("Hide All Labels", "Turn off all visible anatomical callouts", "", "Visibility",
                () => MeshManagement.Instance?.HideAllLabels());
            AddAction("Show Muscle Insertions", "Reveal origin & insertion markers", "", "Visibility",
                () => MeshManagement.Instance?.EnableInsertions());
            AddAction("Hide Muscle Insertions", "Conceal origin & insertion markers", "", "Visibility",
                () => MeshManagement.Instance?.DisableInsertions());

            AddAction("Undo Last Action", "Revert the most recent edit or selection", "Ctrl+Z", "Edit",
                () => ActionControl.Instance?.Undo());
            AddAction("Redo Action", "Reapply the last undone command", "Ctrl+Y", "Edit",
                () => ActionControl.Instance?.Redo());
            AddAction("Reset Scene", "Restore default skeleton, camera, and panels", "R", "Scene",
                () => ActionControl.Instance?.ResetAll());

            AddAction("View: Anterior", "Rotate camera to front anatomical view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Front));
            AddAction("View: Posterior", "Rotate camera to back anatomical view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Back));
            AddAction("View: Left Lateral", "Rotate camera to left side view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Left));
            AddAction("View: Right Lateral", "Rotate camera to right side view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Right));
            AddAction("View: Superior", "Rotate camera to top view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Up));
            AddAction("View: Inferior", "Rotate camera to bottom view", "", "Camera",
                () => GizmoBehaviour.instance?.SetCameraRotation(GizmoFace.Down));
            AddAction("Center View on Selection", "Frame active or selected anatomy", "F", "Camera",
                () => CameraController.instance?.CenterView(true));

            AddAction("Tool: Box Selection", "Rectangular drag selection", "B", "Tools",
                () => ActionControl.Instance?.BoxSelectionClick());
            AddAction("Tool: Brush Selection", "Paint across structures to select", "", "Tools",
                () => ActionControl.Instance?.BrushSelectionClick());
            AddAction("Tool: Lasso Selection", "Freeform loop selection", "", "Tools",
                () => ActionControl.Instance?.LassoSelectionClick());

            AddAction("Cross-Section: Sagittal (X)", "Slice along left-right plane", "X", "Section",
                () => ToggleCrossPlane(GizmoFace.Left));
            AddAction("Cross-Section: Coronal (Y)", "Slice along anterior-posterior plane", "Y", "Section",
                () => ToggleCrossPlane(GizmoFace.Front));
            AddAction("Cross-Section: Transverse (Z)", "Slice along superior-inferior plane", "Z", "Section",
                () => ToggleCrossPlane(GizmoFace.Up));
            AddAction("Cross-Section: Close Planes", "Disable active clipping planes", "", "Section",
                () =>
                {
                    if (CrossPlanesGizmo.Instance != null && CrossPlanesGizmo.Instance.opened)
                        CrossPlanesGizmo.Instance.OpenClosePlanesClick();
                });

            AddAction("Toggle Lexicon Panel", "Open or close anatomical hierarchy tree", "", "Panels",
                () => PanelsManagement.instance?.ShowLexicon());
            AddAction("Toggle Description Panel", "Open or close clinical description reader", "", "Panels",
                () => PanelsManagement.instance?.ShowDescription());
            AddAction("Toggle Settings Panel", "Open graphics, language, and controls", "", "Panels",
                () => PanelsManagement.instance?.ShowSettings());
            AddAction("Toggle Help Panel", "Show documentation and controls", "", "Panels",
                () => PanelsManagement.instance?.ShowHelp());
            AddAction("Collapse Lexicon Tree", "Fold all expanded branches in Lexicon", "", "Panels",
                () => Lexicon.Instance?.CollapseAll());
            AddAction("Reset Key Colors", "Restore original anatomical materials", "", "Visibility",
                () => KeyColors.Instance?.ResetAll());
        }

        private void AddAction(string title, string subtitle, string shortcut, string category, Action execute)
        {
            baseActions.Add(new PaletteEntry
            {
                Kind = EntryKind.Action,
                Title = title,
                Subtitle = subtitle,
                Shortcut = shortcut,
                Category = category,
                Execute = execute
            });
        }

        private static void ToggleCrossPlane(GizmoFace face)
        {
            if (CrossPlanesGizmo.Instance == null) return;
            CrossPlanesGizmo.Instance.SetPlane(face);
            if (!CrossPlanesGizmo.Instance.opened)
                CrossPlanesGizmo.Instance.OpenClosePlanesClick();
        }

        private void BuildUI()
        {
            UIThemePalette palette = GetPalette();
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("CommandPaletteCanvas", 600, transform);

            // Dimmed backdrop
            RectTransform bdRt = RuntimeUIStyle.CreateRect("Backdrop", overlayCanvas.transform);
            RuntimeUIStyle.StretchFill(bdRt);
            backdrop = bdRt.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.02f, 0.04f, 0.07f, 0.56f);
            Button bdBtn = bdRt.gameObject.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(Close);

            // Modal card
            modalBg = RuntimeUIStyle.CreateRoundedPanel("PaletteModal", overlayCanvas.transform, palette.SurfaceElevated, 14, true, palette.Border);
            modalBorder = RuntimeUIStyle.GetBorderImage(modalBg);
            RectTransform modalRt = modalBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(modalRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            modalRt.anchoredPosition = new Vector2(0f, -120f);
            modalRt.sizeDelta = new Vector2(ModalWidth, 492f);

            // Input header
            inputBg = RuntimeUIStyle.CreateRoundedPanel("SearchBox", modalRt, palette.Surface, 10, false);
            RectTransform inputBgRt = inputBg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(inputBgRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            inputBgRt.offsetMin = new Vector2(14f, -64f);
            inputBgRt.offsetMax = new Vector2(-14f, -14f);

            promptIcon = RuntimeUIStyle.CreateText("Prompt", inputBgRt, ">", 18f, palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.SetPivotAndAnchor(promptIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            promptIcon.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            promptIcon.rectTransform.sizeDelta = new Vector2(24f, 34f);

            RectTransform viewport = RuntimeUIStyle.CreateRect("TextViewport", inputBgRt);
            RuntimeUIStyle.StretchFill(viewport, 42f, 4f, 16f, 4f);
            viewport.gameObject.AddComponent<RectMask2D>();

            placeholderText = RuntimeUIStyle.CreateText("Placeholder", viewport, "Search commands or anatomical structures…", 16f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(placeholderText.rectTransform);

            inputText = RuntimeUIStyle.CreateText("Text", viewport, "", 16f, palette.OnSurface, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(inputText.rectTransform);

            inputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            inputField.textViewport = viewport;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholderText;
            inputField.fontAsset = RuntimeUIStyle.GetSceneFont();
            inputField.pointSize = 16f;
            inputField.caretColor = palette.Accent;
            inputField.customCaretColor = true;
            inputField.selectionColor = palette.AccentSoft;
            inputField.onValueChanged.AddListener(OnQueryChanged);

            // Divider line
            divider = RuntimeUIStyle.CreateRoundedPanel("Divider", modalRt, palette.Border, 1, false);
            divider.raycastTarget = false;
            RectTransform divRt = divider.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(divRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            divRt.offsetMin = new Vector2(14f, -75f);
            divRt.offsetMax = new Vector2(-14f, -74f);

            // Results container
            resultsContainer = RuntimeUIStyle.CreateRect("Results", modalRt);
            RuntimeUIStyle.SetPivotAndAnchor(resultsContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            resultsContainer.offsetMin = new Vector2(12f, 38f);
            resultsContainer.offsetMax = new Vector2(-12f, -84f);

            VerticalLayoutGroup vlg = resultsContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            for (int i = 0; i < MaxVisibleResults; i++)
            {
                rows.Add(CreateRowView(i, palette));
            }

            emptyLabel = RuntimeUIStyle.CreateText("Empty", resultsContainer, "No matching commands or structures.", 14f, palette.TextMuted, TextAlignmentOptions.Center);
            LayoutElement emptyLe = emptyLabel.gameObject.AddComponent<LayoutElement>();
            emptyLe.preferredHeight = 72f;
            emptyLabel.gameObject.SetActive(false);

            // Footer hint strip
            footerHint = RuntimeUIStyle.CreateText("Footer", modalRt,
                "↑ ↓ Navigate    Enter Run    Esc Close    •    Tip: Type any bone, muscle, nerve, or action",
                11.5f, palette.TextMuted, TextAlignmentOptions.Center);
            RectTransform footerRt = footerHint.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(footerRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            footerRt.offsetMin = new Vector2(14f, 8f);
            footerRt.offsetMax = new Vector2(-14f, 32f);

            overlayCanvas.gameObject.SetActive(false);
        }

        private RowView CreateRowView(int index, UIThemePalette palette)
        {
            Image bg = RuntimeUIStyle.CreateRoundedPanel("Row_" + index, resultsContainer, Color.clear, 8, false);
            LayoutElement le = bg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = RowHeight;

            Image dot = RuntimeUIStyle.CreateRoundedPanel("Dot", bg.transform, palette.Accent, 4, false);
            dot.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            dot.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            dot.rectTransform.sizeDelta = new Vector2(8f, 8f);

            TextMeshProUGUI title = RuntimeUIStyle.CreateText("Title", bg.transform, "", 14f, palette.OnSurface, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(title.rectTransform, 30f, 20f, 146f, 4f);

            TextMeshProUGUI subtitle = RuntimeUIStyle.CreateText("Subtitle", bg.transform, "", 11.5f, palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(subtitle.rectTransform, 30f, 4f, 146f, 24f);

            Image badgeBg = RuntimeUIStyle.CreateRoundedPanel("Badge", bg.transform, palette.AccentSoft, 5, false);
            badgeBg.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(badgeBg.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            badgeBg.rectTransform.anchoredPosition = new Vector2(-72f, 0f);
            badgeBg.rectTransform.sizeDelta = new Vector2(68f, 22f);
            TextMeshProUGUI badgeText = RuntimeUIStyle.CreateText("Text", badgeBg.transform, "", 10.5f, palette.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(badgeText.rectTransform, 4f, 0f, 4f, 0f);

            Image shortcutBg = RuntimeUIStyle.CreateRoundedPanel("Shortcut", bg.transform, palette.Surface, 5, false);
            shortcutBg.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(shortcutBg.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            shortcutBg.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            shortcutBg.rectTransform.sizeDelta = new Vector2(54f, 22f);
            TextMeshProUGUI shortcutText = RuntimeUIStyle.CreateText("Text", shortcutBg.transform, "", 10.5f, palette.TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUIStyle.StretchFill(shortcutText.rectTransform, 2f, 0f, 2f, 0f);

            Button btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int capturedIndex = index;
            btn.onClick.AddListener(() => ExecuteIndex(capturedIndex));

            EventTrigger trigger = bg.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                if (capturedIndex < filteredEntries.Count)
                {
                    selectedIndex = capturedIndex;
                    UpdateRowHighlight();
                }
            });
            trigger.triggers.Add(enterEntry);

            return new RowView
            {
                Rect = bg.rectTransform,
                Background = bg,
                Dot = dot,
                Title = title,
                Subtitle = subtitle,
                BadgeBg = badgeBg,
                BadgeText = badgeText,
                ShortcutBg = shortcutBg,
                ShortcutText = shortcutText,
                Button = btn
            };
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            bool ctrlOrCmd = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed ||
                             kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;

            if (ctrlOrCmd && kb.kKey.wasPressedThisFrame)
            {
                Toggle();
                return;
            }

            if (!isOpen)
                return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
            else if (kb.downArrowKey.wasPressedThisFrame)
            {
                if (filteredEntries.Count > 0)
                {
                    selectedIndex = (selectedIndex + 1) % filteredEntries.Count;
                    UpdateRowHighlight();
                }
            }
            else if (kb.upArrowKey.wasPressedThisFrame)
            {
                if (filteredEntries.Count > 0)
                {
                    selectedIndex = (selectedIndex - 1 + filteredEntries.Count) % filteredEntries.Count;
                    UpdateRowHighlight();
                }
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                ExecuteIndex(selectedIndex);
            }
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
            previousBlockedInput = ActionControl.blockedInput;
            ActionControl.blockedInput = true;

            overlayCanvas.gameObject.SetActive(true);
            inputField.SetTextWithoutNotify("");
            selectedIndex = 0;
            RebuildResults("");
            inputField.Select();
            inputField.ActivateInputField();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            ActionControl.blockedInput = previousBlockedInput;
            overlayCanvas.gameObject.SetActive(false);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnQueryChanged(string query)
        {
            selectedIndex = 0;
            RebuildResults(query);
        }

        private void RebuildResults(string rawQuery)
        {
            filteredEntries.Clear();
            string query = (rawQuery ?? "").Trim().ToLowerInvariant().RemoveAccents();
            UIThemePalette palette = GetPalette();

            if (string.IsNullOrEmpty(query))
            {
                // Show recent structures first (up to 3), then curated top actions
                for (int i = 0; i < Mathf.Min(3, SelectionHUD.RecentStructures.Count); i++)
                {
                    GameObject go = SelectionHUD.RecentStructures[i];
                    if (go == null) continue;
                    filteredEntries.Add(new PaletteEntry
                    {
                        Kind = EntryKind.Structure,
                        Title = go.name.RemoveSuffix(),
                        Subtitle = "Recent structure",
                        Category = RuntimeUIStyle.GetSystemShortLabel(go.tag),
                        AccentColor = RuntimeUIStyle.GetSystemColor(go.tag, palette.IsLight),
                        TargetObject = go,
                        Shortcut = ""
                    });
                }

                for (int i = 0; i < baseActions.Count && filteredEntries.Count < MaxVisibleResults; i++)
                    filteredEntries.Add(baseActions[i]);
            }
            else
            {
                List<PaletteEntry> scored = new List<PaletteEntry>();

                for (int i = 0; i < baseActions.Count; i++)
                {
                    PaletteEntry action = baseActions[i];
                    int score = ScoreMatch(action.Title, query);
                    int subScore = ScoreMatch(action.Subtitle + " " + action.Category, query) - 18;
                    int best = Mathf.Max(score, subScore);
                    if (best > 0)
                    {
                        action.Score = best + 12; // slight tie-break toward explicit commands
                        scored.Add(action);
                    }
                }

                if (query.Length >= 2 && GlobalVariables.Instance != null && GlobalVariables.Instance.allNameScripts != null)
                {
                    int structureMatches = 0;
                    for (int i = 0; i < GlobalVariables.Instance.allNameScripts.Count && structureMatches < 80; i++)
                    {
                        NameAndDescription ns = GlobalVariables.Instance.allNameScripts[i];
                        if (ns == null || ns.CompareTag("Insertions") || ns.CompareTag("Debug"))
                            continue;

                        string clean = ns.gameObject.name.RemoveSuffix();
                        int score = ScoreMatch(clean, query);
                        string matchedSynonym = null;

                        if (score <= 0 && ns.allSynonyms != null && Settings.languageIndex < ns.allSynonyms.Count && ns.HasSynonims())
                        {
                            string[] syns = ns.allSynonyms[Settings.languageIndex];
                            for (int s = 0; s < syns.Length; s++)
                            {
                                int synScore = ScoreMatch(syns[s], query);
                                if (synScore > 0)
                                {
                                    score = synScore - 10;
                                    matchedSynonym = syns[s];
                                    break;
                                }
                            }
                        }

                        if (score > 0)
                        {
                            structureMatches++;
                            scored.Add(new PaletteEntry
                            {
                                Kind = EntryKind.Structure,
                                Title = clean,
                                Subtitle = matchedSynonym != null ? "aka " + matchedSynonym : "Jump to anatomical structure",
                                Category = RuntimeUIStyle.GetSystemShortLabel(ns.tag),
                                AccentColor = RuntimeUIStyle.GetSystemColor(ns.tag, palette.IsLight),
                                TargetObject = ns.gameObject,
                                Shortcut = "Go",
                                Score = score
                            });
                        }
                    }
                }

                filteredEntries.AddRange(scored.OrderByDescending(e => e.Score).ThenBy(e => e.Title).Take(MaxVisibleResults));
            }

            emptyLabel.gameObject.SetActive(filteredEntries.Count == 0);
            for (int i = 0; i < rows.Count; i++)
            {
                bool active = i < filteredEntries.Count;
                rows[i].Rect.gameObject.SetActive(active);
                if (!active) continue;

                PaletteEntry entry = filteredEntries[i];
                Color catColor = entry.Kind == EntryKind.Structure ? entry.AccentColor : palette.Accent;
                rows[i].Dot.color = catColor;
                rows[i].Title.text = entry.Title;
                rows[i].Title.color = palette.OnSurface;
                rows[i].Subtitle.text = entry.Subtitle;
                rows[i].Subtitle.color = palette.TextMuted;
                rows[i].BadgeText.text = entry.Category.ToUpperInvariant();
                rows[i].BadgeText.color = catColor;
                rows[i].BadgeBg.color = new Color(catColor.r, catColor.g, catColor.b, palette.IsLight ? 0.14f : 0.17f);

                bool hasShortcut = !string.IsNullOrEmpty(entry.Shortcut);
                rows[i].ShortcutBg.gameObject.SetActive(hasShortcut);
                if (hasShortcut)
                {
                    rows[i].ShortcutText.text = entry.Shortcut;
                    rows[i].ShortcutText.color = palette.TextMuted;
                    rows[i].ShortcutBg.color = palette.Surface;
                }
            }

            UpdateRowHighlight();
        }

        private void UpdateRowHighlight()
        {
            UIThemePalette palette = GetPalette();
            for (int i = 0; i < filteredEntries.Count && i < rows.Count; i++)
            {
                rows[i].Background.color = (i == selectedIndex) ? palette.SurfaceHover : Color.clear;
            }
        }

        private void ExecuteIndex(int idx)
        {
            if (idx < 0 || idx >= filteredEntries.Count)
                return;

            PaletteEntry entry = filteredEntries[idx];
            Close();

            if (entry.Kind == EntryKind.Structure && entry.TargetObject != null)
            {
                JumpToStructure(entry.TargetObject);
            }
            else
            {
                entry.Execute?.Invoke();
            }
        }

        public static void JumpToStructure(GameObject target)
        {
            if (target == null || SelectedObjectsManagement.Instance == null)
                return;

            target.transform.SetActiveParentsRecursively(true, null);
            target.SetActive(true);
            BodyPartVisibility vis = target.GetComponent<BodyPartVisibility>();
            if (vis != null)
                vis.isVisible = true;

            SelectedObjectsManagement.Instance.DeselectAllObjects();
            SelectedObjectsManagement.Instance.SelectObject(target);
            SelectedObjectsManagement.Instance.ShowBodyPartInfo(target);
            SelectedObjectsManagement.Instance.lastParentSelected = null;

            if (CameraController.instance != null)
            {
                CameraController.instance.SetTarget(target);
                if (ActionControl.zoomSelected)
                    CameraController.instance.CenterView(true);
            }

            SelectionHUD.RecordRecent(target);
            ActionControl.Instance?.UpdateButtons();
            Lexicon.Instance?.UpdateTreeViewCheckboxes();
        }

        /// <summary>
        /// Multi-tier fuzzy scorer: Exact > Prefix > Word-Start > Contains > Subsequence.
        /// </summary>
        public static int ScoreMatch(string candidate, string normalizedQuery)
        {
            if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(normalizedQuery))
                return 0;

            string text = candidate.ToLowerInvariant().RemoveAccents();
            if (text == normalizedQuery)
                return 120;
            if (text.StartsWith(normalizedQuery, StringComparison.Ordinal))
                return 95 - Mathf.Min(20, text.Length - normalizedQuery.Length);

            int wordIdx = text.IndexOf(" " + normalizedQuery, StringComparison.Ordinal);
            if (wordIdx >= 0)
                return 80 - Mathf.Min(20, wordIdx);

            int idx = text.IndexOf(normalizedQuery, StringComparison.Ordinal);
            if (idx >= 0)
                return 60 - Mathf.Min(25, idx);

            // Fuzzy subsequence match for multi-token medical abbreviations (e.g. "bic br")
            int qi = 0;
            int consecutive = 0;
            int bonus = 0;
            for (int ti = 0; ti < text.Length && qi < normalizedQuery.Length; ti++)
            {
                char qc = normalizedQuery[qi];
                if (qc == ' ')
                {
                    qi++;
                    ti--;
                    continue;
                }
                if (text[ti] == qc)
                {
                    qi++;
                    consecutive++;
                    bonus += consecutive > 1 ? 3 : 1;
                    if (ti == 0 || text[ti - 1] == ' ')
                        bonus += 4;
                }
                else
                {
                    consecutive = 0;
                }
            }

            if (qi == normalizedQuery.Length)
                return Mathf.Clamp(20 + bonus, 10, 48);

            return 0;
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            modalBg.color = palette.SurfaceElevated;
            if (modalBorder != null) modalBorder.color = palette.Border;
            inputBg.color = palette.Surface;
            promptIcon.color = palette.Accent;
            placeholderText.color = palette.TextMuted;
            inputText.color = palette.OnSurface;
            inputField.caretColor = palette.Accent;
            inputField.selectionColor = palette.AccentSoft;
            divider.color = palette.Border;
            emptyLabel.color = palette.TextMuted;
            footerHint.color = palette.TextMuted;

            if (isOpen)
                RebuildResults(inputField.text);
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
