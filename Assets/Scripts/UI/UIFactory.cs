using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StubbornGull
{
    /// <summary>
    /// Design tokens. Bold adventure-comic look: chunky type with ink outlines, solid navy panels
    /// with a thick ink border and a hard drop shadow, warm yellow / red accents.
    /// Layout is built on an 8px grid at a 1440x810 reference resolution.
    /// </summary>
    public static class Theme
    {
        public static readonly Vector2 Reference = new Vector2(1440, 810);

        // Surfaces.
        public static readonly Color Panel = new Color(0.106f, 0.157f, 0.271f, 0.97f);      // #1B2845
        public static readonly Color PanelRaised = new Color(0.157f, 0.224f, 0.369f, 1f);   // #28395E
        public static readonly Color Ink = new Color(0.047f, 0.063f, 0.11f, 1f);            // outlines & shadows
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color Scrim = new Color(0.03f, 0.05f, 0.1f, 0.72f);

        // Text.
        public static readonly Color Text = new Color(1f, 0.973f, 0.91f);                   // cream
        public static readonly Color TextMuted = new Color(0.74f, 0.79f, 0.88f);

        // Accents.
        public static readonly Color Yellow = new Color(1f, 0.8f, 0.24f);                   // #FFCC3D
        public static readonly Color YellowDeep = new Color(0.92f, 0.62f, 0.12f);
        public static readonly Color Red = new Color(0.94f, 0.3f, 0.25f);
        public static readonly Color Green = new Color(0.42f, 0.86f, 0.45f);
        public static readonly Color Sea = new Color(0.37f, 0.78f, 0.96f);

        // Kept names used elsewhere.
        public static Color Brass => Yellow;
        public static Color Good => Green;
        public static Color Bad => Red;

        static Font logo, head, body;
        /// <summary>Big chunky display lettering (titles, logo, damage numbers).</summary>
        public static Font Logo => logo ? logo : (logo = Load("LuckiestGuy-Regular"));
        /// <summary>Headings, numbers, labels, buttons.</summary>
        public static Font Head => head ? head : (head = Load("LilitaOne-Regular"));
        /// <summary>Paragraphs and dialogue.</summary>
        public static Font Body => body ? body : (body = Load("VarelaRound-Regular"));

        static Font Load(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Color ColorOf(ShipColor c)
        {
            switch (c)
            {
                case ShipColor.Red: return new Color(0.94f, 0.34f, 0.28f);
                case ShipColor.Green: return new Color(0.4f, 0.82f, 0.42f);
                case ShipColor.Blue: return new Color(0.38f, 0.6f, 0.98f);
                case ShipColor.Yellow: return new Color(1f, 0.82f, 0.26f);
                case ShipColor.Black: return new Color(0.16f, 0.18f, 0.2f);
                default: return Text;
            }
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }

    /// <summary>Builds uGUI widgets from code in the Theme's style.</summary>
    public static class UIFactory
    {
        public static readonly Vector2 TL = new Vector2(0, 1), TC = new Vector2(0.5f, 1), TR = new Vector2(1, 1);
        public static readonly Vector2 ML = new Vector2(0, 0.5f), MC = new Vector2(0.5f, 0.5f), MR = new Vector2(1, 0.5f);
        public static readonly Vector2 BL = new Vector2(0, 0), BC = new Vector2(0.5f, 0), BR = new Vector2(1, 0);

        public static Color ColorOf(ShipColor c) => Theme.ColorOf(c);

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Anchored and pivoted at the same point.</summary>
        public static RectTransform At(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
            => Rect(parent, name, anchor, anchor, anchor, pos, size);

        public static RectTransform At(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
            => Rect(parent, name, anchor, anchor, pivot, pos, size);

        public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, MC, Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Img(RectTransform rt, Color color, Sprite sprite = null, bool sliced = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            if (sliced) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Chunky panel: hard ink shadow, solid fill, thick ink border. Returns the panel; add content to it.</summary>
        public static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
            Color? fill = null, int radius = 14, float shadow = 5f)
        {
            var rt = At(parent, name, anchor, pivot, pos, size);
            if (shadow > 0f)
            {
                var sh = Stretch(rt, "Shadow");
                sh.offsetMin = new Vector2(0, -shadow);
                sh.offsetMax = new Vector2(0, -shadow);
                Img(sh, Theme.WithAlpha(Theme.Ink, 0.55f), SpriteLibrary.RoundedRect(radius), true);
            }
            Img(Stretch(rt, "Fill"), fill ?? Theme.Panel, SpriteLibrary.RoundedRect(radius), true);
            Img(Stretch(rt, "Border"), Theme.Ink, SpriteLibrary.RoundedOutline(radius, 3f), true);
            return rt;
        }

        public static Text Label(Transform parent, string name, string text, Font font, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, float stroke = 0f, float lineSpacing = 1f)
        {
            var rt = At(parent, name, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.lineSpacing = lineSpacing;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            if (stroke > 0f) Stroke(t, stroke);
            return t;
        }

        /// <summary>Comic-style ink outline. Thick strokes stack two outlines so the corners fill in.</summary>
        public static void Stroke(Text t, float width)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Theme.Ink;
            o.effectDistance = new Vector2(width, -width);
            if (width >= 3f)
            {
                var o2 = t.gameObject.AddComponent<Outline>();
                o2.effectColor = Theme.Ink;
                o2.effectDistance = new Vector2(width * 0.5f, -width * 0.5f);
                var s = t.gameObject.AddComponent<Shadow>();
                s.effectColor = Theme.Ink;
                s.effectDistance = new Vector2(0, -width * 1.6f);
            }
        }

        public enum ButtonStyle { Primary, Secondary, Ghost }

        public static Button Button(Transform parent, string label, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
            UnityAction onClick, ButtonStyle style = ButtonStyle.Primary, int fontSize = 22)
        {
            var rt = At(parent, "Button_" + label, anchor, pivot, pos, size);
            Image fill;
            Color textColor;
            if (style == ButtonStyle.Ghost)
            {
                fill = Img(rt, Color.white, SpriteLibrary.RoundedRect(12), true);
                fill.raycastTarget = true;
                textColor = Theme.TextMuted;
            }
            else
            {
                // Hit area on the root so the whole button is clickable.
                Img(rt, new Color(0, 0, 0, 0)).raycastTarget = true;
                var sh = Stretch(rt, "Shadow");
                sh.offsetMin = sh.offsetMax = new Vector2(0, -4);
                Img(sh, Theme.Ink, SpriteLibrary.RoundedRect(12), true);
                fill = Img(Stretch(rt, "Fill"), Color.white, SpriteLibrary.RoundedRect(12), true);
                Img(Stretch(rt, "Border"), Theme.Ink, SpriteLibrary.RoundedOutline(12, 3f), true);
                textColor = style == ButtonStyle.Primary ? Theme.Ink : Theme.Text;
            }

            var btn = rt.gameObject.AddComponent<Button>();
            var c = btn.colors;
            switch (style)
            {
                case ButtonStyle.Primary:
                    c.normalColor = Theme.Yellow;
                    c.highlightedColor = new Color(1f, 0.87f, 0.45f);
                    c.selectedColor = Theme.Yellow;
                    c.pressedColor = Theme.YellowDeep;
                    break;
                case ButtonStyle.Secondary:
                    c.normalColor = Theme.PanelRaised;
                    c.highlightedColor = new Color(0.22f, 0.3f, 0.47f);
                    c.selectedColor = Theme.PanelRaised;
                    c.pressedColor = new Color(0.12f, 0.17f, 0.28f);
                    break;
                default:
                    c.normalColor = new Color(1, 1, 1, 0f);
                    c.highlightedColor = new Color(1, 1, 1, 0.08f);
                    c.selectedColor = new Color(1, 1, 1, 0f);
                    c.pressedColor = new Color(1, 1, 1, 0.14f);
                    break;
            }
            c.disabledColor = style == ButtonStyle.Ghost ? new Color(1, 1, 1, 0f) : new Color(0.3f, 0.34f, 0.42f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.08f;
            btn.colors = c;
            btn.targetGraphic = fill;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            var text = Label(rt, "Text", label.ToUpperInvariant(), Theme.Head, fontSize, textColor, TextAnchor.MiddleCenter, MC, MC,
                new Vector2(0, 1), size);
            rt.gameObject.AddComponent<ButtonFx>().Init(btn, text, textColor);

            btn.onClick.AddListener(() => AudioManager.Play(Sfx.Click));
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static void SetButtonText(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text.ToUpperInvariant();
        }

        /// <summary>A cream key cap with an ink border, e.g. "F" or "SPACE".</summary>
        public static RectTransform Keycap(Transform parent, string key, Vector2 anchor, Vector2 pivot, Vector2 pos, int fontSize = 17)
        {
            float w = Mathf.Max(32f, 18f + key.Length * fontSize * 0.55f);
            var rt = At(parent, "Key_" + key, anchor, pivot, pos, new Vector2(w, 32));
            var sh = Stretch(rt, "Shadow");
            sh.offsetMin = sh.offsetMax = new Vector2(0, -3);
            Img(sh, Theme.Ink, SpriteLibrary.RoundedRect(7), true);
            Img(Stretch(rt, "Fill"), Theme.Text, SpriteLibrary.RoundedRect(7), true);
            Img(Stretch(rt, "Border"), Theme.Ink, SpriteLibrary.RoundedOutline(7, 2.5f), true);
            Label(rt, "Text", key.ToUpperInvariant(), Theme.Head, fontSize, Theme.Ink, TextAnchor.MiddleCenter, MC, MC,
                new Vector2(0, 1), new Vector2(w, 32));
            return rt;
        }

        /// <summary>Chunky progress bar (ink track, coloured fill). Returns the fill image; drive it with fillAmount.</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var track = At(parent, name, anchor, pivot, pos, size);
            Img(track, Theme.Ink, SpriteLibrary.RoundedRect(6), true);
            return Img(Stretch(track, "Fill", 2.5f), fill, SpriteLibrary.RoundedRect(4), true);
        }

        /// <summary>Set a Bar fill (0..1) by resizing it, so the rounded ends stay round.</summary>
        public static void SetFill(Image fill, float f)
        {
            f = Mathf.Clamp01(f);
            var rt = fill.rectTransform;
            rt.anchorMax = new Vector2(f, 1f);
            fill.enabled = f > 0.02f;
        }

        public static Image Dot(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float size, Color c)
            => Img(At(parent, name, anchor, pivot, pos, new Vector2(size, size)), c, SpriteLibrary.Circle(64, false));

        public static Image Divider(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float width)
            => Img(At(parent, "Divider", anchor, pivot, pos, new Vector2(width, 2f)), Theme.Line, SpriteLibrary.White());

        /// <summary>Full-screen modal: dark scrim + centred panel. Content goes in the returned panel.</summary>
        public static GameObject Modal(Transform root, string name, Vector2 size, out RectTransform card)
        {
            var dim = Stretch(root, name);
            Img(dim, Theme.Scrim, SpriteLibrary.White()).raycastTarget = true;
            card = Card(dim, "Card", MC, MC, Vector2.zero, size, Theme.Panel, 18, 7f);
            dim.gameObject.AddComponent<CanvasGroup>();
            dim.gameObject.AddComponent<Fader>();
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }
    }

    /// <summary>Hover pop on buttons (works while the game is paused).</summary>
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        Button button;
        Text label;
        Color baseText;
        float target = 1f, scale = 1f;

        public void Init(Button b, Text t, Color textColor) { button = b; label = t; baseText = textColor; }
        public void OnPointerEnter(PointerEventData e) { if (button.interactable) target = 1.05f; }
        public void OnPointerExit(PointerEventData e) { target = 1f; }
        public void OnPointerDown(PointerEventData e) { if (button.interactable) target = 0.96f; }
        public void OnPointerUp(PointerEventData e) { target = 1.05f; }
        void OnDisable() { target = scale = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 20f));
            transform.localScale = new Vector3(scale, scale, 1f);
            if (label != null) label.color = button.interactable ? baseText : Theme.WithAlpha(baseText, 0.45f);
        }
    }

    /// <summary>Pop-in (fade + overshoot scale) when a panel opens; fade out before it closes.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class Fader : MonoBehaviour
    {
        CanvasGroup group;
        RectTransform content;
        float t, dir;
        const float Duration = 0.18f;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            content = transform.childCount > 0 ? (RectTransform)transform.GetChild(0) : null;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            if (group == null) Awake();
            t = 0f;
            dir = 1f;
            Apply();
        }

        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            dir = -1f;
        }

        void Update()
        {
            if (dir == 0f) return;
            t = Mathf.Clamp01(t + dir * Time.unscaledDeltaTime / Duration);
            Apply();
            if (dir < 0f && t <= 0f) { dir = 0f; gameObject.SetActive(false); }
            else if (dir > 0f && t >= 1f) dir = 0f;
        }

        void Apply()
        {
            group.alpha = Mathf.Clamp01(t * 1.6f);
            group.interactable = dir >= 0f;
            group.blocksRaycasts = dir >= 0f;
            if (content == null) return;
            // Back-out ease: overshoots slightly, then settles.
            float s = dir >= 0f ? BackOut(t) : t;
            content.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, s);
        }

        static float BackOut(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        public static void Show(GameObject go) { var f = go.GetComponent<Fader>(); if (f != null) f.Show(); else go.SetActive(true); }
        public static void Hide(GameObject go) { var f = go.GetComponent<Fader>(); if (f != null) f.Hide(); else go.SetActive(false); }
        public static bool IsOpen(GameObject go) { var f = go.GetComponent<Fader>(); return go.activeSelf && (f == null || f.dir >= 0f); }
    }
}
