using TMPro;
using UISystem;
using UnityEngine;
using UnityEngine.UI;
using static BuildSystem.Parts;
using static BuildSystem.UiKit;

namespace BuildSystem
{
    // Интерфейс квеста в ночной палитре: тёмно-фиолетовые карточки, золотые акценты, Rubik.
    // Слои снизу вверх: цель, подсказка, диалог, сообщения, кнопка меню, заставка, концовка, меню, затемнение.
    static class QuestHudBuilder
    {
        static readonly Color Night = Hex("15122B");
        static readonly Color NightSoft = Hex("231F42");
        static readonly Color NightEdge = Hex("0B0918");
        static readonly Color Gold = Hex("FFC83D");
        static readonly Color GoldDeep = Hex("FF8A3D");
        static readonly Color GoldLight = Hex("FFE7A1");
        static readonly Color Violet = Hex("A597FF");
        static readonly Color VioletDeep = Hex("5B4BC4");
        static readonly Color Soft = Hex("BDB8DE");
        static readonly Color Ink = Hex("1B1730");

        public static QuestHud Build()
        {
            Prepare();
            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = canvasObject.AddComponent<QuestHud>();
            Transform root = canvasObject.transform;

            BuildGoal(hud, root);
            BuildHint(hud, root);
            BuildDialogue(hud, root);
            BuildFeedback(hud, root);
            Set(hud, "menuButton", MakeButton(root, "Menu Button", "Меню", TopRight, new Vector2(-84f, -44f), new Vector2(120f, 48f), 19f,
                NightSoft, NightEdge, Color.white, Color.clear, Bold));
            BuildTitle(hud, root);
            BuildEnding(hud, root);
            BuildMenu(hud, root);
            Image fade = Paint(Fill(root, "Fade"), null, new Color(0.02f, 0.02f, 0.05f, 1f));
            fade.raycastTarget = true;
            Set(hud, "fade", fade);
            return hud;
        }

        // ---------- Цель ----------

        static void BuildGoal(QuestHud hud, Transform root)
        {
            CanvasGroup panel = Layer(root, "Goal");
            RectTransform card = Card(panel.transform, "Card", TopLeft, TopLeft, new Vector2(24f, -20f), new Vector2(480f, 86f), Alpha(Night, 0.88f), 1.6f);
            RectTransform gem = Node(card, "Gem", TopLeft, Center, new Vector2(28f, -56f), new Vector2(12f, 12f));
            gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Paint(gem, Rounded, Gold, 6f);
            TextMeshProUGUI chapter = Label(card, "Chapter", "Сцена 1 из 4 · Зал посвящения", Bold, null, 14f, Violet, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(22f, -15f), new Vector2(440f, 22f));
            chapter.fontStyle = FontStyles.UpperCase;
            chapter.characterSpacing = 4f;
            TextMeshProUGUI goal = Label(card, "Goal", "Цель", Medium, null, 21f, Color.white, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(44f, -42f), new Vector2(420f, 30f));
            Set(hud, "goalPanel", panel);
            Set(hud, "goalCard", card);
            Set(hud, "goalChapter", chapter);
            Set(hud, "goalText", goal);
        }

        // ---------- Подсказка ----------

        static void BuildHint(QuestHud hud, Transform root)
        {
            CanvasGroup group = Layer(root, "Hint");
            RectTransform card = Card(group.transform, "Card", TopRight, TopRight, new Vector2(-24f, -84f), new Vector2(390f, 124f), Alpha(Night, 0.9f), 1.6f);
            RectTransform iconRoot = Node(card, "Icon", Left, Center, new Vector2(66f, 0f), new Vector2(84f, 84f));
            Paint(iconRoot, UiSprites.Circle, Alpha(VioletDeep, 0.55f));
            RectTransform halo = Node(iconRoot, "Glow", Center, Center, Vector2.zero, new Vector2(150f, 150f));
            Paint(halo, Glow, Alpha(Violet, 0.35f));
            Image icon = Paint(Node(iconRoot, "Glyph", Center, Center, Vector2.zero, new Vector2(66f, 66f)), UiSprites.GlyphCircle, GoldLight);
            TextMeshProUGUI title = Label(card, "Title", "«Свет»", Bold, null, 23f, Gold, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(116f, -20f), new Vector2(250f, 30f));
            TextMeshProUGUI text = Label(card, "Text", "Нарисуй круг", Medium, null, 18f, Soft, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(116f, -56f), new Vector2(250f, 50f), true);
            text.lineSpacing = 6f;

            Set(hud, "hint", group);
            Set(hud, "hintCard", card);
            Set(hud, "hintIconRoot", iconRoot.gameObject);
            Set(hud, "hintIcon", icon);
            Set(hud, "hintTitle", title);
            Set(hud, "hintText", text);
            Set(hud, "lightGlyph", icon.sprite);
            Set(hud, "pushGlyph", UiSprites.GlyphLine);
            Set(hud, "shieldGlyph", UiSprites.GlyphZigzag);
        }

        // ---------- Диалог ----------

        static void BuildDialogue(QuestHud hud, Transform root)
        {
            CanvasGroup group = Layer(root, "Dialogue");
            RectTransform card = Card(group.transform, "Card", Bottom, Bottom, new Vector2(0f, 22f), new Vector2(1000f, 172f), Alpha(Night, 0.94f), 1.4f);

            RectTransform plate = Node(card, "Speaker", TopLeft, BottomLeft, new Vector2(30f, -18f), new Vector2(170f, 40f));
            Image plateBack = Paint(Fill(plate, "Back"), Rounded, Gold, 2.2f);
            TextMeshProUGUI speaker = Label(plate, "Name", "Фитиль", Bold, null, 20f, Ink, TextAlignmentOptions.Center,
                Center, Center, new Vector2(0f, 1f), new Vector2(420f, 40f));

            TextMeshProUGUI line = Label(card, "Line", "", Medium, null, 25f, Color.white, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(36f, -40f), new Vector2(900f, 116f), true);
            line.lineSpacing = 4f;

            RectTransform mark = Node(card, "Continue", new Vector2(1f, 0f), Center, new Vector2(-38f, 30f), new Vector2(22f, 22f));
            mark.localRotation = Quaternion.Euler(0f, 0f, 180f);
            Paint(mark, UiSprites.Arrow, Gold);

            RectTransform choices = Node(group.transform, "Choices", Bottom, Bottom, new Vector2(0f, 214f), new Vector2(800f, 200f));
            var buttons = new Button[3];
            var labels = new TextMeshProUGUI[3];
            for (int i = 0; i < buttons.Length; i++) buttons[i] = ChoiceButton(choices, i, out labels[i]);

            Set(hud, "dialogue", group);
            Set(hud, "dialogueCard", card);
            Set(hud, "speakerPlate", plate);
            Set(hud, "speakerBack", plateBack);
            Set(hud, "speakerName", speaker);
            Set(hud, "lineText", line);
            Set(hud, "continueMark", mark);
            Set(hud, "choicesRoot", choices);
            Set(hud, "choiceButtons", buttons);
            Set(hud, "choiceLabels", labels);
        }

        static Button ChoiceButton(RectTransform parent, int index, out TextMeshProUGUI label)
        {
            RectTransform rect = Node(parent, $"Choice {index + 1}", Bottom, Bottom, new Vector2(0f, index * 66f), new Vector2(800f, 56f));
            rect.gameObject.AddComponent<CanvasGroup>();
            RectTransform shade = Fill(rect, "Shadow");
            shade.offsetMin = new Vector2(-30f, -36f);
            shade.offsetMax = new Vector2(30f, 22f);
            Paint(shade, SoftShadow, new Color(0f, 0f, 0f, 0.4f));
            RectTransform lip = Fill(rect, "Edge");
            lip.offsetMin = new Vector2(0f, -4f);
            lip.offsetMax = new Vector2(0f, -4f);
            Paint(lip, Rounded, VioletDeep, 1.8f);
            Image face = Paint(Fill(rect, "Face"), Rounded, Color.white, 1.8f);
            face.raycastTarget = true;
            label = Label(rect, "Label", "", Medium, null, 22f, Color.white, TextAlignmentOptions.Left, Left, Left,
                new Vector2(26f, 1f), new Vector2(750f, 50f));
            label.richText = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            ColorBlock colors = button.colors;
            colors.normalColor = NightSoft;
            colors.highlightedColor = Hex("332C63");
            colors.pressedColor = Hex("1A1733");
            colors.selectedColor = NightSoft;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        // ---------- Сообщения, таймер, подпись ----------

        static void BuildFeedback(QuestHud hud, Transform root)
        {
            CanvasGroup toast = Layer(root, "Toast");
            RectTransform toastCard = Card(toast.transform, "Card", Top, Top, new Vector2(0f, -24f), new Vector2(420f, 56f), Alpha(Night, 0.93f), 1.8f);
            TextMeshProUGUI toastText = Label(toastCard, "Text", "", Bold, null, 20f, Color.white, TextAlignmentOptions.Center,
                Center, Center, new Vector2(0f, 1f), new Vector2(960f, 50f));

            CanvasGroup timer = Layer(root, "Timer");
            RectTransform bar = Node(timer.transform, "Bar", Top, Top, new Vector2(0f, -94f), new Vector2(460f, 14f));
            Paint(Fill(bar, "Back"), Rounded, Alpha(NightSoft, 0.92f), 4f);
            RectTransform fill = Fill(bar, "Fill");
            Image fillImage = Paint(fill, Rounded, Gold, 4f);

            RectTransform tip = Node(root, "Tooltip", Center, BottomLeft, Vector2.zero, new Vector2(200f, 38f));
            Paint(Fill(tip, "Back"), Rounded, Alpha(Night, 0.95f), 2.4f);
            TextMeshProUGUI tipText = Label(tip, "Text", "", Medium, null, 17f, Color.white, TextAlignmentOptions.Left,
                Left, Left, new Vector2(17f, 0f), new Vector2(420f, 36f));

            Set(hud, "toast", toast);
            Set(hud, "toastCard", toastCard);
            Set(hud, "toastText", toastText);
            Set(hud, "timer", timer);
            Set(hud, "timerFill", fill);
            Set(hud, "timerFillImage", fillImage);
            Set(hud, "tooltip", tip);
            Set(hud, "tooltipText", tipText);
        }

        // ---------- Заставка ----------

        static void BuildTitle(QuestHud hud, Transform root)
        {
            CanvasGroup screen = Layer(root, "Title");
            Paint(Fill(screen.transform, "Vignette"), UiSprites.Vignette, Color.black);
            RectTransform side = Node(screen.transform, "Side Fade", Vector2.zero, Left, Vector2.zero, new Vector2(900f, 0f));
            side.anchorMax = new Vector2(0f, 1f);
            Paint(side, UiSprites.SideFade, Hex("07061A"));

            RectTransform content = Node(screen.transform, "Content", Left, Left, new Vector2(84f, 0f), new Vector2(640f, 620f));
            TextMeshProUGUI kicker = Label(content, "Kicker", "Академия Вельмор", Bold, null, 17f, Violet, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(2f, 0f), new Vector2(500f, 24f));
            kicker.fontStyle = FontStyles.UpperCase;
            kicker.characterSpacing = 6f;
            TextMeshProUGUI heading = Label(content, "Title", "Лунный ключ", Black, BlackShadow, 96f, Color.white, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(-4f, -22f), new Vector2(760f, 116f));
            heading.enableVertexGradient = true;
            heading.colorGradient = new VertexGradient(GoldLight, GoldLight, GoldDeep, GoldDeep);
            Label(content, "Tagline", "Найди украденный ключ до рассвета", Medium, MediumShadow, 27f, new Color(1f, 1f, 1f, 0.94f),
                TextAlignmentOptions.TopLeft, TopLeft, TopLeft, new Vector2(2f, -140f), new Vector2(620f, 38f));
            Label(content, "About", "Без Лунного ключа магия замка гаснет. Четыре сцены, дуэль заклинаниями и решения, от которых зависит финал.",
                Medium, null, 19f, Soft, TextAlignmentOptions.TopLeft, TopLeft, TopLeft, new Vector2(2f, -190f), new Vector2(560f, 60f), true);

            RectTransform spells = Card(content, "Spells", TopLeft, TopLeft, new Vector2(0f, -276f), new Vector2(560f, 150f), Alpha(Night, 0.86f), 1.4f);
            Label(spells, "Caption", "Заклинания рисуются мышью или пальцем", Medium, null, 17f, Soft, TextAlignmentOptions.TopLeft,
                TopLeft, TopLeft, new Vector2(24f, -16f), new Vector2(520f, 24f));
            SpellCell(spells, 0, UiSprites.GlyphCircle, "Свет", "круг");
            SpellCell(spells, 1, UiSprites.GlyphLine, "Толчок", "черта");
            SpellCell(spells, 2, UiSprites.GlyphZigzag, "Щит", "зигзаг");

            Button start = MakeButton(content, "Start Button", "НАЧАТЬ", TopLeft, new Vector2(150f, -500f), new Vector2(300f, 74f), 34f,
                Gold, GoldDeep, Ink, new Color(1f, 0.7f, 0.2f, 0.35f));
            TextMeshProUGUI endings = Label(content, "Endings", "", Medium, MediumShadow, 18f, Soft, TextAlignmentOptions.Left,
                TopLeft, Left, new Vector2(326f, -500f), new Vector2(300f, 50f), true);

            Set(hud, "titleScreen", screen);
            Set(hud, "titleContent", content);
            Set(hud, "startButton", start);
            Set(hud, "titleEndings", endings);
        }

        static void SpellCell(RectTransform card, int index, Sprite glyph, string name, string shape)
        {
            float x = 24f + index * 178f;
            RectTransform back = Node(card, name + " Icon", TopLeft, TopLeft, new Vector2(x, -54f), new Vector2(70f, 70f));
            Paint(back, UiSprites.Circle, Alpha(VioletDeep, 0.5f));
            Paint(Node(back, "Glyph", Center, Center, Vector2.zero, new Vector2(54f, 54f)), glyph, GoldLight);
            Label(card, name, name, Bold, null, 21f, Color.white, TextAlignmentOptions.TopLeft, TopLeft, TopLeft,
                new Vector2(x + 82f, -62f), new Vector2(100f, 28f));
            Label(card, name + " Shape", shape, Medium, null, 16f, Soft, TextAlignmentOptions.TopLeft, TopLeft, TopLeft,
                new Vector2(x + 82f, -92f), new Vector2(100f, 24f));
        }

        // ---------- Концовка ----------

        static void BuildEnding(QuestHud hud, Transform root)
        {
            CanvasGroup screen = Layer(root, "Ending");
            Paint(Fill(screen.transform, "Dim"), null, new Color(0.03f, 0.02f, 0.08f, 0.55f));
            Paint(Fill(screen.transform, "Vignette"), UiSprites.Vignette, Color.black);
            RectTransform card = Card(screen.transform, "Card", Center, Center, new Vector2(0f, 6f), new Vector2(700f, 500f), Alpha(Night, 0.96f), 0.9f);

            TextMeshProUGUI kicker = Label(card, "Kicker", "Концовка", Bold, null, 15f, Violet, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -36f), new Vector2(600f, 24f));
            kicker.fontStyle = FontStyles.UpperCase;
            kicker.characterSpacing = 8f;
            TextMeshProUGUI title = Label(card, "Title", "Хранители", Black, null, 60f, Color.white, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -62f), new Vector2(640f, 74f));
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(GoldLight, GoldLight, GoldDeep, GoldDeep);
            TextMeshProUGUI text = Label(card, "Text", "", Medium, null, 21f, Soft, TextAlignmentOptions.Top,
                Top, Top, new Vector2(0f, -152f), new Vector2(600f, 120f), true);
            text.lineSpacing = 6f;

            var slots = new TextMeshProUGUI[3];
            for (int i = 0; i < slots.Length; i++)
            {
                RectTransform pill = Node(card, $"Slot {i + 1}", Top, Center, new Vector2(-206f + i * 206f, -318f), new Vector2(190f, 46f));
                Paint(Fill(pill, "Back"), Rounded, NightSoft, 1.8f);
                slots[i] = Label(pill, "Text", "???", Bold, null, 19f, Soft, TextAlignmentOptions.Center, Center, Center, Vector2.zero, new Vector2(190f, 40f));
            }
            TextMeshProUGUI count = Label(card, "Count", "", Medium, null, 17f, Soft, TextAlignmentOptions.Center,
                Top, Top, new Vector2(0f, -356f), new Vector2(600f, 26f));
            Button restart = MakeButton(card, "Restart Button", "НАЧАТЬ ЗАНОВО", Top, new Vector2(0f, -432f), new Vector2(360f, 70f), 28f,
                Gold, GoldDeep, Ink, new Color(1f, 0.7f, 0.2f, 0.3f));

            Set(hud, "endingScreen", screen);
            Set(hud, "endingCard", card);
            Set(hud, "endingTitle", title);
            Set(hud, "endingText", text);
            Set(hud, "endingCount", count);
            Set(hud, "endingSlots", slots);
            Set(hud, "endingRestartButton", restart);
        }

        // ---------- Меню ----------

        static void BuildMenu(QuestHud hud, Transform root)
        {
            CanvasGroup menu = Layer(root, "Menu");
            Image dim = Paint(Fill(menu.transform, "Dim"), null, new Color(0.02f, 0.02f, 0.06f, 0.62f));
            dim.raycastTarget = true;
            RectTransform card = Card(menu.transform, "Card", Center, Center, Vector2.zero, new Vector2(420f, 300f), Alpha(Night, 0.97f), 1.2f);
            Label(card, "Title", "Пауза", Black, null, 40f, Color.white, TextAlignmentOptions.Center, Top, Top, new Vector2(0f, -30f), new Vector2(380f, 50f));
            Button resume = MakeButton(card, "Resume Button", "ПРОДОЛЖИТЬ", Top, new Vector2(0f, -136f), new Vector2(300f, 64f), 26f,
                Gold, GoldDeep, Ink, Color.clear);
            Button restart = MakeButton(card, "Restart Button", "Начать заново", Top, new Vector2(0f, -222f), new Vector2(300f, 56f), 22f,
                NightSoft, NightEdge, Color.white, Color.clear, Bold);

            Set(hud, "menu", menu);
            Set(hud, "menuCard", card);
            Set(hud, "resumeButton", resume);
            Set(hud, "menuRestartButton", restart);
        }
    }
}
