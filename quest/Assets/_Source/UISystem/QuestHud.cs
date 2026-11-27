using System;
using System.Collections;
using System.Collections.Generic;
using SpellSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    // Интерфейс квеста:
    // - заставка, панель цели, диалог с вариантами ответа;
    // - подсказка со знаком заклинания, короткие сообщения, таймер дуэли, подпись предмета под курсором;
    // - затемнение, меню паузы и экран концовки.
    // Анимации идут по реальному времени, поэтому меню работает и на паузе. Разметку собирает QuestHudBuilder.
    public sealed class QuestHud : MonoBehaviour
    {
        const float CharactersPerSecond = 50f;

        [Header("Заставка")]
        [SerializeField] CanvasGroup titleScreen;
        [SerializeField] RectTransform titleContent;
        [SerializeField] Button startButton;
        [SerializeField] TextMeshProUGUI titleEndings;

        [Header("Цель")]
        [SerializeField] CanvasGroup goalPanel;
        [SerializeField] RectTransform goalCard;
        [SerializeField] TextMeshProUGUI goalChapter;
        [SerializeField] TextMeshProUGUI goalText;

        [Header("Диалог")]
        [SerializeField] CanvasGroup dialogue;
        [SerializeField] RectTransform dialogueCard;
        [SerializeField] RectTransform speakerPlate;
        [SerializeField] Image speakerBack;
        [SerializeField] TextMeshProUGUI speakerName;
        [SerializeField] TextMeshProUGUI lineText;
        [SerializeField] RectTransform continueMark;
        [SerializeField] RectTransform choicesRoot;
        [SerializeField] Button[] choiceButtons = new Button[0];
        [SerializeField] TextMeshProUGUI[] choiceLabels = new TextMeshProUGUI[0];
        [SerializeField] float choiceSpacing = 66f;

        [Header("Подсказка")]
        [SerializeField] CanvasGroup hint;
        [SerializeField] RectTransform hintCard;
        [SerializeField] GameObject hintIconRoot;
        [SerializeField] Image hintIcon;
        [SerializeField] TextMeshProUGUI hintTitle;
        [SerializeField] TextMeshProUGUI hintText;
        [SerializeField] Sprite lightGlyph;
        [SerializeField] Sprite pushGlyph;
        [SerializeField] Sprite shieldGlyph;

        [Header("Обратная связь")]
        [SerializeField] CanvasGroup toast;
        [SerializeField] RectTransform toastCard;
        [SerializeField] TextMeshProUGUI toastText;
        [SerializeField] CanvasGroup timer;
        [SerializeField] RectTransform timerFill;
        [SerializeField] Image timerFillImage;
        [SerializeField] RectTransform tooltip;
        [SerializeField] TextMeshProUGUI tooltipText;
        [SerializeField] Image fade;

        [Header("Меню")]
        [SerializeField] Button menuButton;
        [SerializeField] CanvasGroup menu;
        [SerializeField] RectTransform menuCard;
        [SerializeField] Button resumeButton;
        [SerializeField] Button menuRestartButton;

        [Header("Концовка")]
        [SerializeField] CanvasGroup endingScreen;
        [SerializeField] RectTransform endingCard;
        [SerializeField] TextMeshProUGUI endingTitle;
        [SerializeField] TextMeshProUGUI endingText;
        [SerializeField] TextMeshProUGUI endingCount;
        [SerializeField] TextMeshProUGUI[] endingSlots = new TextMeshProUGUI[0];
        [SerializeField] Button endingRestartButton;

        [Header("Цвета")]
        [SerializeField] Color foundColor = new Color(1f, 0.78f, 0.24f);
        [SerializeField] Color lockedColor = new Color(0.55f, 0.53f, 0.7f);
        [SerializeField] Color timerFull = new Color(1f, 0.78f, 0.24f);
        [SerializeField] Color timerEmpty = new Color(1f, 0.36f, 0.3f);

        readonly UiMotion motion = new UiMotion();
        readonly Dictionary<RectTransform, Vector2> homes = new Dictionary<RectTransform, Vector2>();
        RectTransform canvasRect;
        Action<int> choicePicked;
        float visible;
        bool typing;
        bool continueWanted;
        float toastLeft;
        bool menuOpen;

        public event Action StartClicked;
        public event Action RestartClicked;
        public event Action<bool> MenuToggled;

        public bool LineFinished => !typing;
        public bool ChoicesShown => choicesRoot.gameObject.activeSelf;
        public bool MenuOpen => menuOpen;

        void Awake()
        {
            canvasRect = (RectTransform)transform;
            foreach (RectTransform card in new[] { titleContent, goalCard, dialogueCard, hintCard, toastCard, menuCard, endingCard, continueMark }) Home(card);

            startButton.onClick.AddListener(() => StartClicked?.Invoke());
            menuButton.onClick.AddListener(() => SetMenu(!menuOpen));
            resumeButton.onClick.AddListener(() => SetMenu(false));
            menuRestartButton.onClick.AddListener(() =>
            {
                SetMenu(false);
                RestartClicked?.Invoke();
            });
            endingRestartButton.onClick.AddListener(() => RestartClicked?.Invoke());
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int index = i;
                choiceButtons[i].onClick.AddListener(() => PickChoice(index));
            }
            HideAll();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            motion.Update(dt);

            if (typing)
            {
                visible += dt * CharactersPerSecond;
                int count = Mathf.FloorToInt(visible);
                lineText.maxVisibleCharacters = count;
                if (count >= lineText.textInfo.characterCount) FinishLine();
            }
            if (toastLeft > 0f)
            {
                toastLeft -= dt;
                if (toastLeft <= 0f) Vanish(toast, 0.35f);
            }
            if (continueMark.gameObject.activeSelf)
            {
                Vector2 home = Home(continueMark);
                continueMark.anchoredPosition = home + Vector2.up * (Mathf.Sin(Time.unscaledTime * 5f) * 3f);
            }
            if (menuButton.gameObject.activeSelf && Input.GetKeyDown(KeyCode.Escape)) SetMenu(!menuOpen);
        }

        public void HideAll()
        {
            foreach (CanvasGroup group in new[] { titleScreen, goalPanel, dialogue, hint, toast, timer, menu, endingScreen }) Hide(group);
            choicesRoot.gameObject.SetActive(false);
            tooltip.gameObject.SetActive(false);
            menuButton.gameObject.SetActive(false);
            typing = false;
            toastLeft = 0f;
            menuOpen = false;
        }

        // ---------- Заставка ----------

        public void ShowTitle(int found, int total)
        {
            HideAll();
            titleEndings.text = found > 0 ? $"Открыто концовок: {found} из {total}" : $"В истории {total} концовки, и решения меняют финал";
            Appear(titleScreen, titleContent, new Vector2(0f, -24f), 0.8f);
        }

        public void HideTitle() => Vanish(titleScreen, 0.45f);

        // ---------- Цель ----------

        public void ShowChapter(string chapterLine)
        {
            goalChapter.text = chapterLine;
            Appear(goalPanel, goalCard, new Vector2(0f, 16f), 0.45f);
            menuButton.gameObject.SetActive(true);
        }

        public void SetGoal(string goal)
        {
            goalText.text = goal;
            motion.Play(goalText, 0.5f, k => goalText.rectTransform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(k * Mathf.PI)), Ease.Linear);
        }

        // ---------- Диалог ----------

        // showContinue: после реплики показать стрелку «дальше». У задач и вопросов её нет.
        public void ShowLine(string speaker, Color color, string text, bool showContinue)
        {
            HideChoices();
            bool named = !string.IsNullOrEmpty(speaker);
            speakerPlate.gameObject.SetActive(named);
            if (named)
            {
                speakerName.text = speaker;
                speakerBack.color = color;
                float width = speakerName.GetPreferredValues(speaker).x + 40f;
                speakerPlate.sizeDelta = new Vector2(width, speakerPlate.sizeDelta.y);
            }
            lineText.fontStyle = named ? FontStyles.Normal : FontStyles.Italic;
            lineText.text = text;
            lineText.ForceMeshUpdate();
            lineText.maxVisibleCharacters = 0;
            visible = 0f;
            typing = true;
            continueWanted = showContinue;
            continueMark.gameObject.SetActive(false);
            Appear(dialogue, dialogueCard, new Vector2(0f, -22f), 0.3f);
        }

        public void RevealLine()
        {
            if (typing) FinishLine();
        }

        public void HideDialogue()
        {
            typing = false;
            HideChoices();
            Vanish(dialogue, 0.25f);
        }

        void FinishLine()
        {
            typing = false;
            lineText.maxVisibleCharacters = 99999;
            continueMark.gameObject.SetActive(continueWanted);
        }

        public void ShowChoices(IReadOnlyList<string> options, Action<int> picked)
        {
            choicePicked = picked;
            continueMark.gameObject.SetActive(false);
            choicesRoot.gameObject.SetActive(true);
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool on = i < options.Count;
                choiceButtons[i].gameObject.SetActive(on);
                if (!on) continue;
                choiceLabels[i].text = $"<color=#FFC83D>{i + 1}</color>   {options[i]}";
                var rect = (RectTransform)choiceButtons[i].transform;
                var group = choiceButtons[i].GetComponent<CanvasGroup>();
                // Варианты стоят над диалогом снизу вверх: последний ближе всего к тексту.
                var home = new Vector2(0f, (options.Count - 1 - i) * choiceSpacing);
                group.alpha = 0f;
                rect.anchoredPosition = home + Vector2.right * 36f;
                motion.Play(rect, 0.35f, k =>
                {
                    rect.anchoredPosition = home + Vector2.right * (36f * (1f - k));
                    group.alpha = k;
                }, Ease.OutCubic, 0.07f * i);
            }
        }

        public void PickChoice(int index)
        {
            if (!ChoicesShown || index < 0 || index >= choiceButtons.Length || !choiceButtons[index].gameObject.activeSelf) return;
            Action<int> picked = choicePicked;
            HideChoices();
            picked?.Invoke(index);
        }

        void HideChoices()
        {
            choicePicked = null;
            choicesRoot.gameObject.SetActive(false);
        }

        // ---------- Подсказка ----------

        public void ShowHint(Spell spell, string title, string text)
        {
            Sprite icon = Glyph(spell);
            bool hasIcon = icon != null;
            hintIconRoot.SetActive(hasIcon);
            hintIcon.sprite = icon;

            float left = hasIcon ? 116f : 26f;
            float width = hintCard.sizeDelta.x - left - 24f;
            Place(hintTitle.rectTransform, left, width);
            Place(hintText.rectTransform, left, width);
            hintTitle.text = title;
            hintText.text = text;
            float textHeight = hintText.GetPreferredValues(text, width, 0f).y;
            hintText.rectTransform.sizeDelta = new Vector2(width, textHeight);
            hintCard.sizeDelta = new Vector2(hintCard.sizeDelta.x, Mathf.Max(hasIcon ? 124f : 0f, 66f + textHeight + 22f));
            Appear(hint, hintCard, new Vector2(40f, 0f), 0.35f);
        }

        public void HideHint() => Vanish(hint, 0.25f);

        Sprite Glyph(Spell spell)
        {
            switch (spell)
            {
                case Spell.Light: return lightGlyph;
                case Spell.Push: return pushGlyph;
                case Spell.Shield: return shieldGlyph;
                default: return null;
            }
        }

        static void Place(RectTransform rect, float left, float width)
        {
            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        }

        // ---------- Сообщения, таймер, подпись ----------

        public void Toast(string text, float seconds = 2.4f)
        {
            toastText.text = text;
            float width = Mathf.Clamp(toastText.GetPreferredValues(text).x + 64f, 260f, 980f);
            toastCard.sizeDelta = new Vector2(width, toastCard.sizeDelta.y);
            toastLeft = seconds;
            Appear(toast, toastCard, new Vector2(0f, 14f), 0.25f);
            motion.Play(toastCard, 0.3f, k => toastCard.localScale = Vector3.one * (1f + 0.06f * (1f - k)), Ease.OutCubic);
        }

        // Доля оставшегося времени от 0 до 1. Меньше нуля: спрятать.
        public void SetTimer(float fraction)
        {
            if (fraction < 0f)
            {
                Vanish(timer, 0.2f);
                return;
            }
            if (!timer.gameObject.activeSelf || timer.alpha < 1f) Appear(timer, null, Vector2.zero, 0.2f);
            float k = Mathf.Clamp01(fraction);
            timerFill.anchorMax = new Vector2(k, 1f);
            timerFillImage.color = Color.Lerp(timerEmpty, timerFull, k);
        }

        public void ShowTooltip(string text, Vector2 screenPosition)
        {
            if (string.IsNullOrEmpty(text))
            {
                HideTooltip();
                return;
            }
            tooltip.gameObject.SetActive(true);
            tooltipText.text = text;
            float width = tooltipText.GetPreferredValues(text).x + 34f;
            tooltip.sizeDelta = new Vector2(width, tooltip.sizeDelta.y);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out Vector2 local);
            Rect bounds = canvasRect.rect;
            float x = Mathf.Min(local.x + 18f, bounds.xMax - width - 8f);
            float y = Mathf.Min(local.y + 22f, bounds.yMax - tooltip.sizeDelta.y - 8f);
            tooltip.anchoredPosition = new Vector2(x, y);
        }

        public void HideTooltip() => tooltip.gameObject.SetActive(false);

        // ---------- Затемнение ----------

        public IEnumerator FadeTo(float alpha, float duration)
        {
            fade.gameObject.SetActive(true);
            float from = fade.color.a;
            bool done = false;
            motion.Play(fade, duration, k => ApplyFade(Mathf.Lerp(from, alpha, k)), Ease.InOutSine, 0f, () => done = true);
            float until = Time.unscaledTime + duration + 0.5f;
            while (!done && Time.unscaledTime < until) yield return null;
            ApplyFade(alpha);
        }

        public void SetFade(float alpha)
        {
            motion.Stop(fade);
            ApplyFade(alpha);
        }

        void ApplyFade(float alpha)
        {
            Color color = fade.color;
            color.a = alpha;
            fade.color = color;
            fade.gameObject.SetActive(alpha > 0.001f);
        }

        // ---------- Меню ----------

        void SetMenu(bool open)
        {
            if (open == menuOpen) return;
            menuOpen = open;
            if (open) Appear(menu, menuCard, new Vector2(0f, -18f), 0.25f);
            else Vanish(menu, 0.2f);
            MenuToggled?.Invoke(open);
        }

        public void CloseMenu() => SetMenu(false);

        // ---------- Концовка ----------

        public void ShowEnding(string title, string text, IReadOnlyList<string> titles, IReadOnlyList<bool> found)
        {
            HideDialogue();
            Vanish(hint, 0.2f);
            Vanish(toast, 0.2f);
            Vanish(timer, 0.2f);
            Vanish(goalPanel, 0.3f);
            menuButton.gameObject.SetActive(false);
            tooltip.gameObject.SetActive(false);

            endingTitle.text = title;
            endingText.text = text;
            int count = 0;
            for (int i = 0; i < endingSlots.Length; i++)
            {
                bool on = i < titles.Count;
                endingSlots[i].transform.parent.gameObject.SetActive(on);
                if (!on) continue;
                if (found[i]) count++;
                endingSlots[i].text = found[i] ? titles[i] : "???";
                endingSlots[i].color = found[i] ? foundColor : lockedColor;
            }
            endingCount.text = $"Открыто концовок: {count} из {titles.Count}";
            Appear(endingScreen, endingCard, new Vector2(0f, -30f), 0.7f);
        }

        // ---------- Анимации ----------

        static void Hide(CanvasGroup group)
        {
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            group.gameObject.SetActive(false);
        }

        // Плавное появление. Если группа уже видна, она не дёргается, а просто остаётся на месте.
        void Appear(CanvasGroup group, RectTransform card, Vector2 offset, float duration)
        {
            bool fresh = !group.gameObject.activeSelf || group.alpha < 0.05f;
            group.gameObject.SetActive(true);
            group.interactable = true;
            group.blocksRaycasts = true;
            float from = group.alpha;
            Vector2 shift = fresh ? offset : Vector2.zero;
            Vector2 home = card != null ? Home(card) : Vector2.zero;
            motion.Play(group, duration, k =>
            {
                group.alpha = Mathf.Lerp(from, 1f, k);
                if (card != null) card.anchoredPosition = home + shift * (1f - k);
            });
        }

        void Vanish(CanvasGroup group, float duration)
        {
            if (!group.gameObject.activeSelf) return;
            group.interactable = false;
            group.blocksRaycasts = false;
            float from = group.alpha;
            motion.Play(group, duration, k => group.alpha = from * (1f - k), Ease.OutCubic, 0f, () => group.gameObject.SetActive(false));
        }

        Vector2 Home(RectTransform rect)
        {
            if (rect == null) return Vector2.zero;
            if (!homes.TryGetValue(rect, out Vector2 home))
            {
                home = rect.anchoredPosition;
                homes[rect] = home;
            }
            return home;
        }
    }
}
