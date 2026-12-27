using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CityRise.Game
{
    /// <summary>
    /// Arayüzü koddan kurmak için küçük yardımcılar (prefab gerektirmez).
    /// Yuvarlak köşeli kutular ve daireler çalışma anında üretilen sprite'larla çizilir.
    /// </summary>
    public static class UIKit
    {
        /// <summary>Koyu, hafif saydam panel (üstündeki yazılar beyaz).</summary>
        public static readonly Color Panel = new Color(0.09f, 0.12f, 0.17f, 0.88f);
        public static readonly Color PanelLight = new Color(0.96f, 0.95f, 0.93f, 1f);
        public static readonly Color Accent = new Color(0.95f, 0.72f, 0.24f);
        public static readonly Color Green = new Color(0.22f, 0.58f, 0.36f);
        public static readonly Color Grey = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color TextDark = new Color(0.13f, 0.15f, 0.18f);

        static Font font;
        static Sprite rounded, circle;

        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeSprite(128, 32, false));
        static Sprite plain;
        /// <summary>Düz dikdörtgen (köşesiz): ince çizgiler ve ızgara için.</summary>
        public static Sprite Plain => plain != null ? plain : (plain = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f));
        public static Sprite Circle => circle != null ? circle : (circle = MakeSprite(128, 64, true));

        static Sprite star;
        /// <summary>Beş köşeli yıldız (yazı tipine bağlı olmasın diye çizilir).</summary>
        public static Sprite Star => star != null ? star : (star = MakeStar(96));

        static Sprite MakeStar(int size)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, r = size * (i % 2 == 0 ? 0.49f : 0.225f);
                pts[i] = new Vector2(size * 0.5f + Mathf.Cos(a) * r, size * 0.475f + Mathf.Sin(a) * r);
            }
            bool Inside(float x, float y)
            {
                bool c = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                    if (pts[i].y > y != pts[j].y > y && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c;
                return c;
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hit = 0;
                for (int s = 0; s < 16; s++) if (Inside(x + (s % 4 + 0.5f) / 4f, y + (s / 4 + 0.5f) / 4f)) hit++;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Yan yana beş yıldız; dolu kısım puana göre (yarım yıldız da olur). Dönen dizi SetStars'a verilir.</summary>
        public static Image[] Stars(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float size, Color empty)
        {
            var row = Rect("Yildizlar", parent).Place(anchor, pivot, pos, new Vector2(size * 5.4f, size));
            var fills = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var at = new Vector2(i * size * 1.1f, 0);
                var back = Box("Bos", row, empty, Star);
                back.raycastTarget = false;
                back.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), at, new Vector2(size, size));
                var fill = Box("Dolu", row, new Color(1f, 0.76f, 0.16f), Star);
                fill.raycastTarget = false;
                fill.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), at, new Vector2(size, size));
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fills[i] = fill;
            }
            return fills;
        }

        public static void SetStars(Image[] fills, double rating)
        {
            for (int i = 0; i < fills.Length; i++) fills[i].fillAmount = Mathf.Clamp01((float)rating - i);
        }

        static Sprite glossy;
        /// <summary>Düğme zemini: altta ince koyu kenar.</summary>
        public static Sprite Glossy => glossy != null ? glossy : (glossy = MakeSprite(128, 32, false, 5));
        static Sprite coin;
        /// <summary>Madeni para ve rozet: kenarı koyu halkalı daire.</summary>
        public static Sprite Coin => coin != null ? coin : (coin = MakeSprite(128, 64, true, 0, 11));

        /// <summary>lip: alttaki koyu kenarın kalınlığı (piksel); ring: çevredeki koyu halka.</summary>
        static Sprite MakeSprite(int size, int radius, bool isCircle, int lip = 0, int ring = 0)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                float shade = 1f;
                if (lip > 0)
                {
                    // Yüz, aynı şeklin lip kadar yukarı kaymış hali; dışında kalan alt kısım koyu kenardır.
                    float fy = Mathf.Clamp(y + 0.5f, radius + lip, size - radius + lip);
                    float face = Mathf.Clamp01(radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, fy)) + 0.5f);
                    shade = Mathf.Lerp(0.72f, Mathf.Lerp(0.92f, 1f, y / (size - 1f)), face);
                }
                if (ring > 0) shade = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(radius - ring - d + 0.5f));
                byte v = (byte)(shade * 255);
                px[y * size + x] = new Color32(v, v, v, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var border = isCircle ? Vector4.zero : new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect, border);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(this RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Stretch(this RectTransform r, float inset = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
            return r;
        }

        public static Image Box(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite ?? Rounded;
            img.type = img.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            // Açık renkli kalın yazılar koyu kenarlı: her zeminde okunur.
            if (style == FontStyle.Bold && color.grayscale > 0.75f)
            {
                var outline = r.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.35f);
                float w = 1f;
                outline.effectDistance = new Vector2(w, -w);
            }
            return t;
        }

        public static Button Button(string name, Transform parent, string text, Color color, UnityAction onClick, int fontSize = 30)
        {
            var img = Box(name, parent, color, Glossy);
            if (color.a > 0.5f)
            {
                var shadow = img.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
                shadow.effectDistance = new Vector2(0f, -4f);
            }
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.85f);
            b.colors = colors;
            b.onClick.AddListener(() => Sfx.Play(Sfx.Sound.Click));
            if (onClick != null) b.onClick.AddListener(onClick);
            var label = Label("Yazi", img.transform, text, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.rectTransform.Stretch(6);
            return b;
        }

        /// <summary>Düğme yazısının rengi; koyu yazıda koyu kenar çizgisi kapanır (yazı bulanık görünmesin).</summary>
        public static void SetTextColor(this Button b, Color color)
        {
            var t = b.GetComponentInChildren<Text>();
            t.color = color;
            var outline = t.GetComponent<Outline>();
            if (outline != null) outline.enabled = color.grayscale > 0.6f;
        }

        public static void SetText(this Button b, string text) => b.GetComponentInChildren<Text>().text = text;
    }
}
