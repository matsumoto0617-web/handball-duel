using System;
using UnityEngine;
using UnityEngine.UI;

namespace Handball
{
    /// <summary>画面部品をコードで作るための道具。</summary>
    public static class Ui
    {
        public static readonly Color Gold = Mats.Hex("#ffd84a");
        public static readonly Color Ink = Mats.Hex("#0b1626");
        public static readonly Color Card = Mats.Hex("#0d1a2c");
        public static readonly Color Line = new Color(1, 1, 1, 0.12f);
        public static readonly Color Sub = new Color(0.75f, 0.82f, 0.92f);
        public static readonly Color Red = Mats.Hex("#e23b3b");
        public static readonly Color Blue = Mats.Hex("#2f7de1");

        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("Fonts/HandballJP");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color c)
        {
            var rt = Rect(parent, name, aMin, aMax, pos, size);
            rt.gameObject.AddComponent<Image>().color = c;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name, Color c, float margin = 0)
        {
            var rt = Box(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, c);
            rt.offsetMin = new Vector2(margin, margin); rt.offsetMax = new Vector2(-margin, -margin);
            return rt;
        }

        public static Text Label(Transform parent, string s, int size, TextAnchor a, Color c, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = Rect(parent, "Text", anchor, anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = s; t.fontSize = size; t.alignment = a; t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static Text Stretch(Text t, float l = 0, float b = 0, float r = 0, float top = 0)
        {
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -top);
            return t;
        }

        public static Button Btn(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, int fs, Action onClick, Color? bg = null, Color? fg = null)
        {
            var rt = Box(parent, label, anchor, anchor, pos, size, bg ?? new Color(1, 1, 1, 0.12f));
            var b = rt.gameObject.AddComponent<Button>();
            var cb = b.colors; cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            b.onClick.AddListener(() => onClick?.Invoke());
            var t = Label(rt, label, fs, TextAnchor.MiddleCenter, fg ?? Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Stretch(t, 6, 0, 6, 0);
            return b;
        }

        public static void SetLabel(Button b, string s) => b.GetComponentInChildren<Text>().text = s;

        public static void Mark(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? Gold : new Color(1, 1, 1, 0.12f);
            b.GetComponentInChildren<Text>().color = on ? Ink : Color.white;
        }

        /// <summary>縦にスクロールする一覧。返した Content に行を足していく。</summary>
        public static RectTransform Scroll(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var sv = Box(parent, "Scroll", aMin, aMax, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.18f));
            sv.offsetMin = offMin; sv.offsetMax = offMax;
            var sr = sv.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 30f;
            sr.movementType = ScrollRect.MovementType.Elastic;
            var vp = Rect(sv, "Viewport", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var content = Rect(vp, "Content", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 0));
            content.pivot = new Vector2(0.5f, 1);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8; vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlHeight = true; vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp;
            sr.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// <summary>一覧の1行（ボタン）。</summary>
        public static Button Row(Transform content, string text, float height, Action onClick, Color? bg = null)
        {
            var rt = Rect(content, "Row", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            rt.gameObject.AddComponent<Image>().color = bg ?? new Color(1, 1, 1, 0.08f);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var b = rt.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick?.Invoke());
            var t = Label(rt, text, 26, TextAnchor.MiddleLeft, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(t, 18, 0, 18, 0);
            return b;
        }

        public static InputField Input(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string value, string placeholder, bool numeric)
        {
            var rt = Box(parent, "Input", anchor, anchor, pos, size, Color.white);
            var f = rt.gameObject.AddComponent<InputField>();
            var t = Stretch(Label(rt, "", 30, TextAnchor.MiddleLeft, Ink, Vector2.zero, Vector2.zero, Vector2.zero), 16, 4, 16, 4);
            t.supportRichText = false;
            var ph = Stretch(Label(rt, placeholder, 28, TextAnchor.MiddleLeft, new Color(0, 0, 0, 0.35f), Vector2.zero, Vector2.zero, Vector2.zero), 16, 4, 16, 4);
            f.textComponent = t;
            f.placeholder = ph;
            f.contentType = numeric ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
            f.characterLimit = numeric ? 2 : 12;
            f.text = value;
            return f;
        }

        /// <summary>能力の棒グラフ1本（左右で比べる）。</summary>
        public static void StatBar(Transform parent, Vector2 anchor, Vector2 pos, float width, string label, int value, Color c, bool rightAlign)
        {
            var box = Rect(parent, label, anchor, anchor, pos, new Vector2(width, 46));
            Label(box, label, 24, rightAlign ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, Sub, new Vector2(rightAlign ? 1 : 0, 0.5f),
                  new Vector2(rightAlign ? -70 : 70, 0), new Vector2(140, 40));
            var bg = Box(box, "Bg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(rightAlign ? -50 : 50, 0), new Vector2(width - 180, 18), new Color(1, 1, 1, 0.1f));
            var fill = Box(bg, "Fill", new Vector2(rightAlign ? 1 : 0, 0), new Vector2(rightAlign ? 1 : 0, 1), Vector2.zero, Vector2.zero, c);
            fill.pivot = new Vector2(rightAlign ? 1 : 0, 0.5f);
            fill.sizeDelta = new Vector2((width - 180) * Mathf.Clamp01(value / 100f), 0);
            Label(box, value.ToString(), 26, TextAnchor.MiddleCenter, Color.white, new Vector2(rightAlign ? 0 : 1, 0.5f), new Vector2(rightAlign ? 26 : -26, 0), new Vector2(52, 40));
        }

        public static string Stars(Rarity r) => r switch { Rarity.SSR => "SSR", Rarity.SR => "SR", Rarity.R => "R", _ => "N" };

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>画面が狭いときにパネルを縮めて収める。</summary>
    public class FitInParent : MonoBehaviour
    {
        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            Vector2 area = parent.rect.size, sz = rt.sizeDelta;
            float k = Mathf.Min(1f, (area.x - 30f) / sz.x, (area.y - 30f) / sz.y);
            rt.localScale = Vector3.one * Mathf.Max(0.3f, k);
        }
    }
}
