using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BuildSystem
{
    // Детали интерфейса, собранного кодом: слои, узлы, заливки, карточки с мягкой тенью, надписи и кнопки.
    // Шрифт Rubik через TextMesh Pro, формы из спрайтов UiSprites. Разметка под экран 1280×720.
    static class UiKit
    {
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1f);
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        public static readonly Vector2 Left = new Vector2(0f, 0.5f);
        public static readonly Vector2 Right = new Vector2(1f, 0.5f);

        public static TMP_FontAsset Black;
        public static TMP_FontAsset Bold;
        public static TMP_FontAsset Medium;
        public static Material BlackShadow;
        public static Material MediumShadow;
        public static Sprite Rounded;
        public static Sprite SoftShadow;
        public static Sprite Glow;

        // Шрифты и спрайты один раз на сборку: UiSprites перерисовывает файл при каждом обращении.
        public static void Prepare()
        {
            Black = FontKit.Get("Black");
            Bold = FontKit.Get("Bold");
            Medium = FontKit.Get("Medium");
            BlackShadow = FontKit.Shadowed(Black);
            MediumShadow = FontKit.Shadowed(Medium);
            Rounded = UiSprites.Rounded;
            SoftShadow = UiSprites.Shadow;
            Glow = UiSprites.Glow;
        }

        public static Color Alpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        // Полноэкранный слой с CanvasGroup: его целиком показывает и прячет QuestHud.
        public static CanvasGroup Layer(Transform root, string name) => Fill(root, name).gameObject.AddComponent<CanvasGroup>();

        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            RectTransform rect = Node(parent, name, Center, Center, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        // cornerScale уменьшает скругление: при 1 радиус около 30 единиц, при 2 около 15.
        public static Image Paint(RectTransform rect, Sprite sprite, Color color, float cornerScale = 1f)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = cornerScale;
            }
            return image;
        }

        // Карточка со скруглёнными углами и мягкой тенью. Тень и фон растягиваются вместе с карточкой.
        public static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
            Color color, float cornerScale, bool dropShadow = true)
        {
            RectTransform card = Node(parent, name, anchor, pivot, position, size);
            if (dropShadow)
            {
                RectTransform shade = Fill(card, "Shadow");
                shade.offsetMin = new Vector2(-34f, -42f);
                shade.offsetMax = new Vector2(34f, 26f);
                Paint(shade, SoftShadow, new Color(0f, 0f, 0f, 0.45f));
            }
            Paint(Fill(card, "Back"), Rounded, color, cornerScale);
            return card;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, TMP_FontAsset font, Material material, float size,
            Color color, TextAlignmentOptions alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 box, bool wrap = false)
        {
            RectTransform rect = Node(parent, name, anchor, pivot, position, box);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            if (material != null) label.fontSharedMaterial = material;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        // Кнопка с лицевой стороной, нижней кромкой и необязательным свечением. Цвет лица задаёт подсветка кнопки, сам Image белый.
        public static Button MakeButton(Transform parent, string name, string caption, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, Color face, Color edge, Color text, Color glow, TMP_FontAsset font = null)
        {
            RectTransform rect = Node(parent, name, anchor, Center, position, size);
            if (glow.a > 0f)
            {
                RectTransform halo = Node(rect, "Glow", Center, Center, new Vector2(0f, -4f), size + new Vector2(90f, 70f));
                Paint(halo, Glow, glow);
            }
            RectTransform lip = Fill(rect, "Edge");
            lip.offsetMin = new Vector2(0f, -6f);
            lip.offsetMax = new Vector2(0f, -6f);
            Paint(lip, Rounded, edge, size.y < 60f ? 1.6f : 1f);
            Image faceImage = Paint(Fill(rect, "Face"), Rounded, Color.white, size.y < 60f ? 1.6f : 1f);
            faceImage.raycastTarget = true;
            Label(rect, "Caption", caption, font != null ? font : Black, null, fontSize, text, TextAlignmentOptions.Center, Center, Center,
                new Vector2(0f, 1f), size);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = faceImage;
            ColorBlock colors = button.colors;
            colors.normalColor = face * 0.94f + new Color(0f, 0f, 0f, 0.06f);
            colors.highlightedColor = Lighter(face, 0.12f);
            colors.pressedColor = face * 0.8f + new Color(0f, 0f, 0f, 0.2f);
            colors.selectedColor = colors.normalColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        static Color Lighter(Color color, float amount) =>
            new Color(Mathf.Lerp(color.r, 1f, amount), Mathf.Lerp(color.g, 1f, amount), Mathf.Lerp(color.b, 1f, amount), 1f);
    }
}
