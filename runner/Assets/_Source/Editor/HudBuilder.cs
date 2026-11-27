using TMPro;
using UISystem;
using UnityEngine;
using UnityEngine.UI;

namespace BuildSystem
{
    // Интерфейс раннера: заставка, экран забега и итог.
    // Шрифт Rubik через TextMesh Pro, формы из спрайтов UiSprites, разметка под экран 1280×720 с подстройкой под другие пропорции.
    static class HudBuilder
    {
        static readonly Color Panel = Parts.Hex("121826");
        static readonly Color PanelSoft = Parts.Hex("1F2738");
        static readonly Color KeyFace = Parts.Hex("2D374C");
        static readonly Color KeyEdge = Parts.Hex("161C28");
        static readonly Color Accent = Parts.Hex("FFC83D");
        static readonly Color AccentDeep = Parts.Hex("FF8A3D");
        static readonly Color AccentLight = Parts.Hex("FFE7A1");
        static readonly Color Ink = Parts.Hex("1B2233");
        static readonly Color Soft = Parts.Hex("AEB8CC");

        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 Top = new Vector2(0.5f, 1f);
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        static readonly Vector2 Left = new Vector2(0f, 0.5f);

        static TMP_FontAsset black;
        static TMP_FontAsset bold;
        static TMP_FontAsset medium;
        static Material blackShadow;
        static Material mediumShadow;
        static Sprite rounded;
        static Sprite shadow;
        static Sprite coin;
        static Sprite arrow;

        public static HudView Build(string title)
        {
            black = FontKit.Get("Black");
            bold = FontKit.Get("Bold");
            medium = FontKit.Get("Medium");
            blackShadow = FontKit.Shadowed(black);
            mediumShadow = FontKit.Shadowed(medium);
            rounded = UiSprites.Rounded;
            shadow = UiSprites.Shadow;
            coin = UiSprites.Coin;
            arrow = UiSprites.Arrow;

            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = canvasObject.AddComponent<HudView>();
            Transform root = canvasObject.transform;

            BuildRun(hud, root);
            BuildResult(hud, root);
            BuildStart(hud, root, title);
            return hud;
        }

        // ---------- Заставка ----------

        static void BuildStart(HudView hud, Transform root, string title)
        {
            CanvasGroup screen = Screen(root, "Start Screen");
            Paint(Fill(screen.transform, "Vignette"), UiSprites.Vignette, Color.black);
            RectTransform fade = Node(screen.transform, "Side Fade", Vector2.zero, Left, Vector2.zero, new Vector2(860f, 0f));
            fade.anchorMax = new Vector2(0f, 1f);
            Paint(fade, UiSprites.SideFade, Color.black);

            RectTransform content = Node(screen.transform, "Content", Left, Left, new Vector2(84f, 0f), new Vector2(560f, 640f));
            TextMeshProUGUI heading = Label(content, "Title", title, black, blackShadow, 112f, Color.white, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(-4f, 6f), new Vector2(720f, 130f));
            heading.enableVertexGradient = true;
            heading.colorGradient = new VertexGradient(AccentLight, AccentLight, AccentDeep, AccentDeep);
            heading.characterSpacing = 2f;
            Label(content, "Tagline", "Беги, уворачивайся, собирай монеты", medium, mediumShadow, 26f, new Color(1f, 1f, 1f, 0.92f),
                TextAlignmentOptions.TopLeft, TopLeft, TopLeft, new Vector2(2f, -118f), new Vector2(560f, 36f));

            RectTransform controls = Card(content, "Controls", TopLeft, TopLeft, new Vector2(0f, -170f), new Vector2(540f, 252f), Panel, 0.86f);
            ControlRow(controls, -24f, new[] { 90f, -90f }, "Сменить полосу", "A, D");
            ControlRow(controls, -88f, new[] { 0f }, "Прыжок", "W, пробел");
            ControlRow(controls, -152f, new[] { 180f }, "Подкат", "S");
            Label(controls, "Touch", "На телефоне: свайпы в те же стороны", medium, null, 19f, Soft, TextAlignmentOptions.Left,
                TopLeft, TopLeft, new Vector2(26f, -212f), new Vector2(500f, 26f));

            RectTransform legend = Card(content, "Legend", TopLeft, TopLeft, new Vector2(0f, -440f), new Vector2(540f, 92f), Panel, 0.86f);
            Chip(legend, new Vector2(24f, -24f), Parts.Hex("FFC83D"), "Барьер: прыжок");
            Chip(legend, new Vector2(282f, -24f), Parts.Hex("E5484D"), "Перекладина: подкат");
            Chip(legend, new Vector2(24f, -58f), Parts.Hex("6E7FA3"), "Стена: в сторону");
            Chip(legend, new Vector2(282f, -58f), Parts.Hex("2EA39A"), "Трамвай: в сторону");

            Button start = MakeButton(content, "Start Button", "СТАРТ", TopLeft, new Vector2(150f, -592f), new Vector2(300f, 74f), 34f);
            Label(content, "Start Hint", "пробел или касание", medium, mediumShadow, 21f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Left,
                TopLeft, Left, new Vector2(324f, -592f), new Vector2(240f, 40f));

            RectTransform best = Card(screen.transform, "Best", TopRight, TopRight, new Vector2(-30f, -26f), new Vector2(250f, 62f), Panel, 1f, 0.8f);
            Label(best, "Label", "Рекорд", medium, null, 21f, Soft, TextAlignmentOptions.Left, Left, Left, new Vector2(24f, 0f), new Vector2(120f, 40f));
            TextMeshProUGUI bestValue = Label(best, "Value", "0", black, null, 32f, Accent, TextAlignmentOptions.Right,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 1f), new Vector2(140f, 44f));

            Parts.Set(hud, "startScreen", screen);
            Parts.Set(hud, "startContent", content);
            Parts.Set(hud, "startButton", start);
            Parts.Set(hud, "startBest", best.gameObject);
            Parts.Set(hud, "startBestValue", bestValue);
        }

        static void ControlRow(RectTransform card, float y, float[] arrows, string action, string keys)
        {
            float x = 24f;
            foreach (float angle in arrows)
            {
                Keycap(card, new Vector2(x, y), new Vector2(50f, 46f), angle, 24f);
                x += 58f;
            }
            Label(card, action, action, bold, null, 26f, Color.white, TextAlignmentOptions.Left, TopLeft, Left,
                new Vector2(150f, y - 23f), new Vector2(240f, 40f));
            Label(card, action + " Keys", keys, medium, null, 20f, Soft, TextAlignmentOptions.Right, TopLeft, new Vector2(1f, 0.5f),
                new Vector2(516f, y - 23f), new Vector2(150f, 36f));
        }

        static void Chip(RectTransform card, Vector2 topLeft, Color color, string text)
        {
            RectTransform square = Node(card, text + " Chip", TopLeft, TopLeft, topLeft + new Vector2(0f, -2f), new Vector2(18f, 18f));
            Paint(square, rounded, color, 5f);
            Label(card, text, text, medium, null, 19f, Color.white, TextAlignmentOptions.Left, TopLeft, Left,
                topLeft + new Vector2(28f, -11f), new Vector2(230f, 28f));
        }

        // ---------- Забег ----------

        static void BuildRun(HudView hud, Transform root)
        {
            CanvasGroup screen = Screen(root, "Run Screen");
            RectTransform lines = Node(screen.transform, "Speed Lines", Center, Center, Vector2.zero, new Vector2(2200f, 2200f));
            Image speedLines = Paint(lines, UiSprites.SpeedLines, new Color(1f, 1f, 1f, 0f));

            RectTransform scoreCard = Card(screen.transform, "Score Card", TopLeft, TopLeft, new Vector2(24f, -22f), new Vector2(240f, 98f), Panel, 1.2f, 0.66f);
            TextMeshProUGUI score = Label(scoreCard, "Score", "0", black, null, 50f, Color.white, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(22f, -8f), new Vector2(210f, 58f));
            TextMeshProUGUI distance = Label(scoreCard, "Distance", "0 м", medium, null, 22f, Soft, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(24f, -62f), new Vector2(210f, 28f));

            RectTransform coinCard = Card(screen.transform, "Coin Card", TopRight, TopRight, new Vector2(-24f, -22f), new Vector2(196f, 72f), Panel, 1f, 0.66f);
            RectTransform coinIcon = Node(coinCard, "Coin Icon", Left, Center, new Vector2(40f, 0f), new Vector2(46f, 46f));
            Paint(coinIcon, coin, Accent);
            TextMeshProUGUI coins = Label(coinCard, "Coins", "0", black, null, 38f, Color.white, TextAlignmentOptions.Left,
                Left, Left, new Vector2(74f, 1f), new Vector2(112f, 50f));

            RectTransform hint = Node(screen.transform, "Controls Hint", Bottom, Bottom, new Vector2(0f, 24f), new Vector2(660f, 60f));
            CanvasGroup hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            Paint(Fill(hint, "Back"), rounded, new Color(Panel.r, Panel.g, Panel.b, 0.72f), 1.1f);
            float x = 22f;
            x = HintItem(hint, x, new[] { 90f, -90f }, "полоса");
            x = HintItem(hint, x, new[] { 0f }, "прыжок");
            x = HintItem(hint, x, new[] { 180f }, "подкат");
            Label(hint, "Swipes", "или свайпы", medium, null, 20f, Soft, TextAlignmentOptions.Left, TopLeft, Left,
                new Vector2(x + 6f, -30f), new Vector2(160f, 30f));

            RectTransform toast = Node(screen.transform, "Record Toast", Top, Top, new Vector2(0f, -26f), new Vector2(320f, 62f));
            Paint(Fill(toast, "Glow"), UiSprites.Glow, new Color(1f, 0.78f, 0.24f, 0.5f)).rectTransform.sizeDelta = new Vector2(120f, 90f);
            Paint(Fill(toast, "Edge"), rounded, AccentDeep, 1f).rectTransform.offsetMin = new Vector2(0f, -5f);
            Paint(Fill(toast, "Face"), rounded, Accent, 1f);
            Label(toast, "Text", "Новый рекорд!", black, null, 28f, Ink, TextAlignmentOptions.Center, Center, Center, Vector2.zero, new Vector2(320f, 62f));
            toast.gameObject.SetActive(false);

            Image flash = Paint(Fill(screen.transform, "Flash"), null, new Color(1f, 1f, 1f, 0f));

            Parts.Set(hud, "runScreen", screen);
            Parts.Set(hud, "score", score);
            Parts.Set(hud, "distance", distance);
            Parts.Set(hud, "coins", coins);
            Parts.Set(hud, "coinIcon", coinIcon);
            Parts.Set(hud, "scoreCard", scoreCard);
            Parts.Set(hud, "coinCard", coinCard);
            Parts.Set(hud, "controlsHint", hintGroup);
            Parts.Set(hud, "recordToast", toast);
            Parts.Set(hud, "speedLines", speedLines);
            Parts.Set(hud, "flash", flash);
            screen.gameObject.SetActive(false);
        }

        static float HintItem(RectTransform hint, float x, float[] arrows, string text)
        {
            foreach (float angle in arrows)
            {
                Keycap(hint, new Vector2(x, -11f), new Vector2(38f, 36f), angle, 18f);
                x += 44f;
            }
            Label(hint, text, text, medium, null, 21f, Color.white, TextAlignmentOptions.Left, TopLeft, Left,
                new Vector2(x + 2f, -29f), new Vector2(100f, 30f));
            return x + 96f;
        }

        // ---------- Итог ----------

        static void BuildResult(HudView hud, Transform root)
        {
            CanvasGroup screen = Screen(root, "Result Screen");
            Paint(Fill(screen.transform, "Dim"), null, new Color(0.04f, 0.06f, 0.1f, 0.45f));
            Paint(Fill(screen.transform, "Vignette"), UiSprites.Vignette, Color.black);

            RectTransform card = Card(screen.transform, "Card", Center, Center, new Vector2(0f, 8f), new Vector2(560f, 528f), Panel, 0.8f, 0.94f);
            Label(card, "Title", "Забег окончен", bold, null, 30f, Soft, TextAlignmentOptions.Center, Top, Top, new Vector2(0f, -30f), new Vector2(500f, 40f));
            TextMeshProUGUI resultScore = Label(card, "Score", "0", black, null, 118f, Color.white, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -70f), new Vector2(520f, 132f));
            Label(card, "Score Label", "очков", medium, null, 22f, Soft, TextAlignmentOptions.Center, Top, Top, new Vector2(0f, -198f), new Vector2(300f, 30f));

            RectTransform distanceBox = Card(card, "Distance Box", Top, Top, new Vector2(-126f, -244f), new Vector2(236f, 88f), PanelSoft, 1.4f, 1f, false);
            Label(distanceBox, "Label", "Дистанция", medium, null, 18f, Soft, TextAlignmentOptions.Center, Top, Top, new Vector2(0f, -12f), new Vector2(220f, 24f));
            TextMeshProUGUI resultDistance = Label(distanceBox, "Value", "0 м", black, null, 34f, Color.white, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -38f), new Vector2(220f, 42f));

            RectTransform coinBox = Card(card, "Coin Box", Top, Top, new Vector2(126f, -244f), new Vector2(236f, 88f), PanelSoft, 1.4f, 1f, false);
            Label(coinBox, "Label", "Монеты", medium, null, 18f, Soft, TextAlignmentOptions.Center, Top, Top, new Vector2(0f, -12f), new Vector2(220f, 24f));
            RectTransform smallCoin = Node(coinBox, "Coin Icon", Top, Center, new Vector2(-34f, -59f), new Vector2(30f, 30f));
            Paint(smallCoin, coin, Accent);
            TextMeshProUGUI resultCoins = Label(coinBox, "Value", "0", black, null, 34f, Color.white, TextAlignmentOptions.Left,
                Top, Left, new Vector2(-12f, -59f), new Vector2(120f, 42f));

            TextMeshProUGUI resultBest = Label(card, "Best", "Рекорд 0", medium, null, 24f, Soft, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -352f), new Vector2(500f, 34f));
            RectTransform badge = Node(card, "New Record", Top, Center, new Vector2(0f, -369f), new Vector2(250f, 46f));
            Paint(Fill(badge, "Glow"), UiSprites.Glow, new Color(1f, 0.78f, 0.24f, 0.45f)).rectTransform.sizeDelta = new Vector2(110f, 80f);
            Paint(Fill(badge, "Face"), rounded, Accent, 1.4f);
            Label(badge, "Text", "Новый рекорд!", black, null, 24f, Ink, TextAlignmentOptions.Center, Center, Center, Vector2.zero, new Vector2(250f, 46f));

            Button restart = MakeButton(card, "Restart Button", "ЕЩЁ РАЗ", Top, new Vector2(0f, -446f), new Vector2(300f, 76f), 32f);
            Label(card, "Hint", "пробел, Enter или R", medium, null, 18f, Soft, TextAlignmentOptions.Center, Top, Top,
                new Vector2(0f, -492f), new Vector2(400f, 26f));

            Parts.Set(hud, "resultScreen", screen);
            Parts.Set(hud, "resultCard", card);
            Parts.Set(hud, "resultScore", resultScore);
            Parts.Set(hud, "resultDistance", resultDistance);
            Parts.Set(hud, "resultCoins", resultCoins);
            Parts.Set(hud, "resultBest", resultBest);
            Parts.Set(hud, "newRecordBadge", badge.gameObject);
            Parts.Set(hud, "restartButton", restart);
            screen.gameObject.SetActive(false);
        }

        // ---------- Детали ----------

        static CanvasGroup Screen(Transform root, string name)
        {
            RectTransform rect = Fill(root, name);
            return rect.gameObject.AddComponent<CanvasGroup>();
        }

        static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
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

        static RectTransform Fill(Transform parent, string name)
        {
            RectTransform rect = Node(parent, name, Center, Center, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        // cornerScale уменьшает скругление: при 1 радиус около 30 единиц, при 2 около 15.
        static Image Paint(RectTransform rect, Sprite sprite, Color color, float cornerScale = 1f)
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

        // Карточка со скруглёнными углами и мягкой тенью. Тень и фон лежат внутри, поэтому карточка анимируется целиком.
        static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
            Color color, float cornerScale, float alpha = 1f, bool dropShadow = true)
        {
            RectTransform card = Node(parent, name, anchor, pivot, position, size);
            if (dropShadow)
            {
                RectTransform shade = Fill(card, "Shadow");
                shade.offsetMin = new Vector2(-34f, -42f);
                shade.offsetMax = new Vector2(34f, 26f);
                Paint(shade, shadow, new Color(0f, 0f, 0f, 0.42f));
            }
            Paint(Fill(card, "Back"), rounded, new Color(color.r, color.g, color.b, alpha), cornerScale);
            return card;
        }

        static void Keycap(RectTransform parent, Vector2 topLeft, Vector2 size, float arrowAngle, float arrowSize)
        {
            RectTransform cap = Node(parent, "Key", TopLeft, TopLeft, topLeft, size);
            RectTransform edge = Fill(cap, "Edge");
            edge.offsetMin = new Vector2(0f, -4f);
            edge.offsetMax = new Vector2(0f, -4f);
            Paint(edge, rounded, KeyEdge, 3f);
            Paint(Fill(cap, "Face"), rounded, KeyFace, 3f);
            RectTransform icon = Node(cap, "Arrow", Center, Center, new Vector2(0f, 1f), new Vector2(arrowSize, arrowSize));
            icon.localRotation = Quaternion.Euler(0f, 0f, arrowAngle);
            Paint(icon, arrow, Color.white);
        }

        static Button MakeButton(Transform parent, string name, string caption, Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            RectTransform rect = Node(parent, name, anchor, Center, position, size);
            RectTransform glow = Node(rect, "Glow", Center, Center, new Vector2(0f, -4f), size + new Vector2(90f, 70f));
            Paint(glow, UiSprites.Glow, new Color(1f, 0.7f, 0.2f, 0.35f));
            RectTransform edge = Fill(rect, "Edge");
            edge.offsetMin = new Vector2(0f, -6f);
            edge.offsetMax = new Vector2(0f, -6f);
            Paint(edge, rounded, AccentDeep, 1f);
            Image face = Paint(Fill(rect, "Face"), rounded, Accent, 1f);
            face.raycastTarget = true;
            Label(rect, "Caption", caption, black, null, fontSize, Ink, TextAlignmentOptions.Center, Center, Center, new Vector2(0f, 1f), size);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.94f, 0.94f, 0.94f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.selectedColor = colors.normalColor;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, TMP_FontAsset font, Material material, float size,
            Color color, TextAlignmentOptions alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 box)
        {
            RectTransform rect = Node(parent, name, anchor, pivot, position, box);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            if (material != null) label.fontSharedMaterial = material;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }
    }
}
