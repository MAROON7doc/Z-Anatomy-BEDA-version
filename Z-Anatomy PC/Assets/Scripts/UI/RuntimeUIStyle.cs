using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZAnatomy.UI
{
    public enum UIThemePreset
    {
        ClinicalSlate = 0,
        Dark = 1,
        Light = 2
    }

    public struct UIThemePalette
    {
        public string DisplayName;
        public Color Background;
        public Color Surface;
        public Color SurfaceElevated;
        public Color SurfaceHover;
        public Color Border;
        public Color OnSurface;
        public Color TextMuted;
        public Color Accent;
        public Color AccentSoft;
        public Color AccentText;
        public Color Secondary;
        public Color TaskBar;
        public Color Icon;
        public Color DisabledIcon;
        public Color Success;
        public Color Warning;
        public Color Danger;
        public Color NeumorphismLight;
        public Color NeumorphismShadow;
        public bool IsLight;
    }

    /// <summary>
    /// Shared design tokens, procedural SDF 9-sliced rounded sprites, and lightweight uGUI builders
    /// used by runtime-constructed Z-Anatomy UI overlays.
    /// </summary>
    public static class RuntimeUIStyle
    {
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        private static TMP_FontAsset cachedFont;

        public static UIThemePalette GetPalette(UIThemePreset preset)
        {
            switch (preset)
            {
                case UIThemePreset.Dark:
                    return new UIThemePalette
                    {
                        DisplayName = "Dark Obsidian",
                        Background = Hex("#0E1116", 1f),
                        Surface = Hex("#161B22", 0.93f),
                        SurfaceElevated = Hex("#1F2631", 0.97f),
                        SurfaceHover = Hex("#2A3342", 0.98f),
                        Border = Hex("#3A4556", 0.58f),
                        OnSurface = Hex("#EDF2F7", 1f),
                        TextMuted = Hex("#8C99AA", 1f),
                        Accent = Hex("#4FD1E0", 1f),
                        AccentSoft = Hex("#4FD1E0", 0.16f),
                        AccentText = Hex("#091318", 1f),
                        Secondary = Hex("#7A8C9F", 0.70f),
                        TaskBar = Hex("#0B0E12", 1f),
                        Icon = Hex("#EDF2F7", 0.92f),
                        DisabledIcon = Hex("#6B7785", 0.72f),
                        Success = Hex("#34D399", 1f),
                        Warning = Hex("#FBBF24", 1f),
                        Danger = Hex("#F87171", 1f),
                        NeumorphismLight = new Color(0.84f, 0.90f, 0.96f, 0.10f),
                        NeumorphismShadow = new Color(0.01f, 0.02f, 0.03f, 0.78f),
                        IsLight = false
                    };

                case UIThemePreset.Light:
                    return new UIThemePalette
                    {
                        DisplayName = "Clinical Light",
                        Background = Hex("#E7EEF4", 1f),
                        Surface = Hex("#FFFFFF", 0.93f),
                        SurfaceElevated = Hex("#F4F7FA", 0.98f),
                        SurfaceHover = Hex("#E6EEF6", 1f),
                        Border = Hex("#BFCEDB", 0.85f),
                        OnSurface = Hex("#13202E", 1f),
                        TextMuted = Hex("#52667A", 1f),
                        Accent = Hex("#0284C7", 1f),
                        AccentSoft = Hex("#0284C7", 0.13f),
                        AccentText = Hex("#FFFFFF", 1f),
                        Secondary = Hex("#647B91", 0.65f),
                        TaskBar = Hex("#DCE5EE", 1f),
                        Icon = Hex("#1E2F40", 0.92f),
                        DisabledIcon = Hex("#8A9BAE", 0.78f),
                        Success = Hex("#059669", 1f),
                        Warning = Hex("#D97706", 1f),
                        Danger = Hex("#DC2626", 1f),
                        NeumorphismLight = new Color(1f, 1f, 1f, 0.95f),
                        NeumorphismShadow = new Color(0.66f, 0.75f, 0.84f, 0.52f),
                        IsLight = true
                    };

                default:
                    return new UIThemePalette
                    {
                        DisplayName = "Clinical Slate",
                        Background = Hex("#141921", 1f),
                        Surface = Hex("#1C232F", 0.91f),
                        SurfaceElevated = Hex("#242D3C", 0.96f),
                        SurfaceHover = Hex("#2E3A4D", 0.98f),
                        Border = Hex("#3F5168", 0.55f),
                        OnSurface = Hex("#ECF2F8", 1f),
                        TextMuted = Hex("#8EA0B5", 1f),
                        Accent = Hex("#38C6D9", 1f),
                        AccentSoft = Hex("#38C6D9", 0.16f),
                        AccentText = Hex("#08131A", 1f),
                        Secondary = Hex("#7C93AA", 0.68f),
                        TaskBar = Hex("#10151C", 1f),
                        Icon = Hex("#ECF2F8", 0.92f),
                        DisabledIcon = Hex("#6D7F94", 0.72f),
                        Success = Hex("#34D399", 1f),
                        Warning = Hex("#FBBF24", 1f),
                        Danger = Hex("#F87171", 1f),
                        NeumorphismLight = new Color(0.76f, 0.86f, 0.94f, 0.13f),
                        NeumorphismShadow = new Color(0.02f, 0.04f, 0.07f, 0.72f),
                        IsLight = false
                    };
            }
        }

        public static Color GetSystemColor(string tag, bool isLight = false)
        {
            switch (tag)
            {
                case "Skeleton":
                    return isLight ? Hex("#B45309") : Hex("#E6C88C");
                case "Muscles":
                    return isLight ? Hex("#BE123C") : Hex("#E57373");
                case "Joints":
                    return isLight ? Hex("#0E7490") : Hex("#5CCFE6");
                case "Arteries":
                    return isLight ? Hex("#B91C1C") : Hex("#EF5350");
                case "Veins":
                    return isLight ? Hex("#1D4ED8") : Hex("#60A5FA");
                case "Nervous":
                    return isLight ? Hex("#A16207") : Hex("#FBBF24");
                case "Lymph":
                    return isLight ? Hex("#047857") : Hex("#34D399");
                case "Visceral":
                    return isLight ? Hex("#C2410C") : Hex("#FB923C");
                case "Fascia":
                    return isLight ? Hex("#475569") : Hex("#94A3B8");
                case "BodyParts":
                    return isLight ? Hex("#7E6551") : Hex("#D4B499");
                case "References":
                    return isLight ? Hex("#0369A1") : Hex("#7DD3FC");
                default:
                    return isLight ? Hex("#475569") : Hex("#94A3B8");
            }
        }

        public static string GetSystemShortLabel(string tag)
        {
            switch (tag)
            {
                case "Skeleton": return "Bone";
                case "Muscles": return "Muscle";
                case "Joints": return "Joint";
                case "Arteries": return "Artery";
                case "Veins": return "Vein";
                case "Nervous": return "Nerve";
                case "Lymph": return "Lymph";
                case "Visceral": return "Viscera";
                case "Fascia": return "Fascia";
                case "BodyParts": return "Skin";
                case "References": return "Ref";
                case "Insertions": return "Insert";
                default: return string.IsNullOrEmpty(tag) ? "Part" : tag;
            }
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            Color color;
            if (ColorUtility.TryParseHtmlString(hex, out color))
            {
                color.a = alpha;
                return color;
            }
            return new Color(1f, 1f, 1f, alpha);
        }

        public static TMP_FontAsset GetSceneFont()
        {
            if (cachedFont != null)
                return cachedFont;

            if (SearchEngine.Instance != null && SearchEngine.Instance.mainInputField != null &&
                SearchEngine.Instance.mainInputField.textComponent != null &&
                SearchEngine.Instance.mainInputField.textComponent.font != null)
            {
                cachedFont = SearchEngine.Instance.mainInputField.textComponent.font;
                return cachedFont;
            }

            if (Settings.Instance != null && Settings.Instance.versionText != null &&
                Settings.Instance.versionText.font != null)
            {
                cachedFont = Settings.Instance.versionText.font;
                return cachedFont;
            }

            var anyTmp = Object.FindObjectOfType<TextMeshProUGUI>();
            if (anyTmp != null && anyTmp.font != null)
            {
                cachedFont = anyTmp.font;
                return cachedFont;
            }

            return TMP_Settings.defaultFontAsset;
        }

        /// <summary>
        /// Generates (and caches) a crisp SDF-antialiased white 9-sliced rounded rectangle sprite.
        /// Coloring it via Image.color lets themes update instantly without rebuilding textures.
        /// </summary>
        public static Sprite GetRoundedSprite(int radius = 10)
        {
            int r = Mathf.Clamp(radius, 2, 24);
            string key = "fill_" + r;
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            int size = r * 2 + 8;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Vector2 halfSize = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 innerHalf = halfSize - new Vector2(r, r);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - halfSize;
                    Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - innerHalf;
                    float dist = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude
                                 + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            int border = r + 1;
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            SpriteCache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// Generates (and caches) a crisp white 9-sliced hairline rounded border sprite.
        /// </summary>
        public static Sprite GetRoundedBorderSprite(int radius = 10, float thickness = 1.2f)
        {
            int r = Mathf.Clamp(radius, 2, 24);
            float t = Mathf.Clamp(thickness, 0.8f, 3f);
            string key = "border_" + r + "_" + Mathf.RoundToInt(t * 10f);
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            int size = r * 2 + 8;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Vector2 halfSize = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 innerHalf = halfSize - new Vector2(r, r);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - halfSize;
                    Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - innerHalf;
                    float dist = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude
                                 + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - r;
                    float outer = Mathf.Clamp01(0.5f - dist);
                    float inner = Mathf.Clamp01(0.5f - (dist + t));
                    float alpha = Mathf.Clamp01(outer - inner);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            int border = r + 1;
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            SpriteCache[key] = sprite;
            return sprite;
        }

        public static Canvas CreateOverlayCanvas(string name, int sortOrder, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static Image CreateRoundedPanel(string name, Transform parent, Color fillColor, int radius = 10, bool withBorder = true, Color borderColor = default(Color))
        {
            RectTransform rt = CreateRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetRoundedSprite(radius);
            img.type = Image.Type.Sliced;
            img.color = fillColor;

            if (withBorder)
            {
                RectTransform borderRt = CreateRect("Border", rt);
                StretchFill(borderRt);
                Image borderImg = borderRt.gameObject.AddComponent<Image>();
                borderImg.sprite = GetRoundedBorderSprite(radius, 1.2f);
                borderImg.type = Image.Type.Sliced;
                borderImg.color = borderColor;
                borderImg.raycastTarget = false;
            }

            return img;
        }

        public static Image GetBorderImage(Component panel)
        {
            if (panel == null) return null;
            Transform t = panel.transform.Find("Border");
            return t != null ? t.GetComponent<Image>() : null;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
        {
            RectTransform rt = CreateRect(name, parent);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = GetSceneFont();
            if (font != null)
                tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreatePillButton(string name, Transform parent, string label, float fontSize,
            Color fillColor, Color textColor, Color hoverColor, out TextMeshProUGUI labelText, int radius = 8, bool withBorder = false, Color borderColor = default(Color))
        {
            Image bg = CreateRoundedPanel(name, parent, fillColor, radius, withBorder, borderColor);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            labelText = CreateText("Label", bg.transform, label, fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Normal);
            StretchFill(labelText.rectTransform, 6f, 0f, 6f, 0f);
            return btn;
        }

        public static void StretchFill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void SetPivotAndAnchor(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
        }
    }
}
