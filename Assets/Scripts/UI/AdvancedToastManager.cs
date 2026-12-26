using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    public enum ToastSeverity
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>
    /// Mobile-safe non-overlapping toast stack respecting Android safe area insets.
    /// </summary>
    public class AdvancedToastManager : MonoBehaviour
    {
        public static AdvancedToastManager Instance { get; private set; }

        private const int MaxVisibleToasts = 3;
        private const float ToastWidth = 520f;
        private const float ToastHeight = 68f;
        private const float ToastGap = 12f;
        private const float TopOffset = 104f;

        private class ToastItem
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Background;
            public Image Border;
            public Image AccentBar;
            public Image ProgressFill;
            public TextMeshProUGUI MessageText;
            public TextMeshProUGUI DismissText;
            public ToastSeverity Severity;
            public float Duration;
            public float Elapsed;
            public float TargetY;
            public float CurrentY;
            public bool Dismissing;
            public float DismissTimer;
        }

        private Canvas overlayCanvas;
        private RectTransform safeRoot;
        private RectTransform stackRoot;
        private readonly List<ToastItem> activeToasts = new List<ToastItem>();
        private Rect lastSafeArea;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            BuildCanvas();
            UIThemeManager.OnThemeChanged += HandleThemeChanged;
        }

        private void OnDestroy()
        {
            UIThemeManager.OnThemeChanged -= HandleThemeChanged;
        }

        private void BuildCanvas()
        {
            overlayCanvas = RuntimeUIStyle.CreateOverlayCanvas("MobileToastCanvas", 500, transform);
            safeRoot = RuntimeUIStyle.CreateSafeAreaRoot("SafeArea", overlayCanvas.transform);
            lastSafeArea = Screen.safeArea;

            stackRoot = RuntimeUIStyle.CreateRect("ToastStackRoot", safeRoot);
            RuntimeUIStyle.SetPivotAndAnchor(stackRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            stackRoot.anchoredPosition = new Vector2(0f, -TopOffset);
            stackRoot.sizeDelta = new Vector2(ToastWidth, 280f);
        }

        public static ToastSeverity InferSeverity(string message)
        {
            if (string.IsNullOrEmpty(message))
                return ToastSeverity.Info;

            string lower = message.ToLowerInvariant();
            if (lower.Contains("error") || lower.Contains("fail") || lower.Contains("unable"))
                return ToastSeverity.Error;
            if (lower.Contains("can't") || lower.Contains("cannot") || lower.Contains("empty") ||
                lower.Contains("already") || lower.Contains("warning") || lower.Contains("not found"))
                return ToastSeverity.Warning;
            if (lower.Contains("copied") || lower.Contains("saved") || lower.Contains("created") ||
                lower.Contains("success") || lower.Contains("restored") || lower.Contains("cleared"))
                return ToastSeverity.Success;
            return ToastSeverity.Info;
        }

        public void Show(string message, ToastSeverity severity = ToastSeverity.Info, float duration = 2.8f)
        {
            if (stackRoot == null || string.IsNullOrWhiteSpace(message))
                return;

            int liveCount = 0;
            ToastItem oldest = null;
            for (int i = 0; i < activeToasts.Count; i++)
            {
                if (!activeToasts[i].Dismissing)
                {
                    liveCount++;
                    if (oldest == null) oldest = activeToasts[i];
                }
            }
            if (liveCount >= MaxVisibleToasts && oldest != null)
                oldest.Dismissing = true;

            UIThemePalette palette = GetPalette();
            Color accent = GetSeverityColor(severity, palette);

            Image bg = RuntimeUIStyle.CreateRoundedPanel("ToastItem", stackRoot, palette.SurfaceElevated, 14, true, palette.Border);
            bg.raycastTarget = true;
            RectTransform rt = bg.rectTransform;
            RuntimeUIStyle.SetPivotAndAnchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            rt.sizeDelta = new Vector2(ToastWidth, ToastHeight);

            CanvasGroup cg = bg.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            Image accentBar = RuntimeUIStyle.CreateRoundedPanel("AccentBar", rt, accent, 3, false);
            accentBar.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(accentBar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            accentBar.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            accentBar.rectTransform.sizeDelta = new Vector2(5f, 34f);

            TextMeshProUGUI msg = RuntimeUIStyle.CreateText("Message", rt, message, 20f, palette.OnSurface, TextAlignmentOptions.MidlineLeft);
            RuntimeUIStyle.StretchFill(msg.rectTransform, 30f, 8f, 44f, 6f);
            msg.textWrappingMode = TextWrappingModes.Normal;
            msg.maxVisibleLines = 2;

            TextMeshProUGUI dismissText = RuntimeUIStyle.CreateText("Close", rt, "×", 24f, palette.TextMuted, TextAlignmentOptions.Center);
            RuntimeUIStyle.SetPivotAndAnchor(dismissText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            dismissText.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            dismissText.rectTransform.sizeDelta = new Vector2(28f, 28f);

            RectTransform progBg = RuntimeUIStyle.CreateRect("ProgressTrack", rt);
            RuntimeUIStyle.SetPivotAndAnchor(progBg, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            progBg.offsetMin = new Vector2(16f, 6f);
            progBg.offsetMax = new Vector2(-16f, 9f);

            Image progFill = RuntimeUIStyle.CreateRoundedPanel("ProgressFill", progBg, new Color(accent.r, accent.g, accent.b, 0.78f), 2, false);
            progFill.raycastTarget = false;
            RuntimeUIStyle.SetPivotAndAnchor(progFill.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f));
            progFill.rectTransform.offsetMin = Vector2.zero;
            progFill.rectTransform.offsetMax = Vector2.zero;

            ToastItem item = new ToastItem
            {
                Rect = rt,
                Group = cg,
                Background = bg,
                Border = RuntimeUIStyle.GetBorderImage(bg),
                AccentBar = accentBar,
                ProgressFill = progFill,
                MessageText = msg,
                DismissText = dismissText,
                Severity = severity,
                Duration = Mathf.Max(1.2f, duration)
            };

            Button dismissBtn = bg.gameObject.AddComponent<Button>();
            dismissBtn.transition = Selectable.Transition.None;
            dismissBtn.onClick.AddListener(() => item.Dismissing = true);

            activeToasts.Add(item);
            ReflowTargets(true);
        }

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                RuntimeUIStyle.ApplySafeArea(safeRoot);
            }

            if (activeToasts.Count == 0)
                return;

            float dt = Time.unscaledDeltaTime;
            bool removedAny = false;

            for (int i = activeToasts.Count - 1; i >= 0; i--)
            {
                ToastItem item = activeToasts[i];
                if (item.Rect == null)
                {
                    activeToasts.RemoveAt(i);
                    removedAny = true;
                    continue;
                }

                if (!item.Dismissing)
                {
                    item.Elapsed += dt;
                    float remaining = Mathf.Clamp01(1f - item.Elapsed / item.Duration);
                    item.ProgressFill.rectTransform.anchorMax = new Vector2(remaining, 1f);
                    item.Group.alpha = Mathf.Lerp(item.Group.alpha, 1f, dt * 14f);

                    if (item.Elapsed >= item.Duration)
                    {
                        item.Dismissing = true;
                        removedAny = true;
                    }
                }
                else
                {
                    item.DismissTimer += dt;
                    item.Group.alpha = Mathf.Lerp(item.Group.alpha, 0f, dt * 15f);
                    if (item.DismissTimer >= 0.22f || item.Group.alpha <= 0.02f)
                    {
                        Destroy(item.Rect.gameObject);
                        activeToasts.RemoveAt(i);
                        removedAny = true;
                        continue;
                    }
                }

                item.CurrentY = Mathf.Lerp(item.CurrentY, item.TargetY, dt * 13f);
                item.Rect.anchoredPosition = new Vector2(0f, item.CurrentY);
            }

            if (removedAny)
                ReflowTargets(false);
        }

        private void ReflowTargets(bool snapNew)
        {
            int visualIndex = 0;
            for (int i = activeToasts.Count - 1; i >= 0; i--)
            {
                ToastItem item = activeToasts[i];
                if (item.Dismissing) continue;
                float y = -visualIndex * (ToastHeight + ToastGap);
                item.TargetY = y;
                if (snapNew && i == activeToasts.Count - 1)
                {
                    item.CurrentY = y + 20f;
                    item.Rect.anchoredPosition = new Vector2(0f, item.CurrentY);
                }
                visualIndex++;
            }
        }

        private void HandleThemeChanged(UIThemePalette palette, UIThemePreset preset)
        {
            for (int i = 0; i < activeToasts.Count; i++)
            {
                ToastItem item = activeToasts[i];
                Color accent = GetSeverityColor(item.Severity, palette);
                item.Background.color = palette.SurfaceElevated;
                if (item.Border != null) item.Border.color = palette.Border;
                item.AccentBar.color = accent;
                item.ProgressFill.color = new Color(accent.r, accent.g, accent.b, 0.78f);
                item.MessageText.color = palette.OnSurface;
                item.DismissText.color = palette.TextMuted;
            }
        }

        private static Color GetSeverityColor(ToastSeverity severity, UIThemePalette palette)
        {
            switch (severity)
            {
                case ToastSeverity.Success: return palette.Success;
                case ToastSeverity.Warning: return palette.Warning;
                case ToastSeverity.Error: return palette.Danger;
                default: return palette.Accent;
            }
        }

        private static UIThemePalette GetPalette()
        {
            return UIThemeManager.Instance != null
                ? UIThemeManager.Instance.CurrentPalette
                : RuntimeUIStyle.GetPalette(UIThemePreset.ClinicalSlate);
        }
    }
}
