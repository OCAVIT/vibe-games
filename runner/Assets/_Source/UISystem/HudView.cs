using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    // Экран поверх игры: заставка с подсказкой, счёт во время забега и итог после удара.
    // Что и когда показывать, решает GameFlow. Анимации идут в реальном времени и не зависят от Time.timeScale.
    public sealed class HudView : MonoBehaviour
    {
        [Header("Экраны")]
        [SerializeField] CanvasGroup startScreen;
        [SerializeField] CanvasGroup runScreen;
        [SerializeField] CanvasGroup resultScreen;

        [Header("Заставка")]
        [SerializeField] RectTransform startContent;
        [SerializeField] Button startButton;
        [SerializeField] GameObject startBest;
        [SerializeField] TMP_Text startBestValue;

        [Header("Забег")]
        [SerializeField] TMP_Text score;
        [SerializeField] TMP_Text distance;
        [SerializeField] TMP_Text coins;
        [SerializeField] RectTransform coinIcon;
        [SerializeField] RectTransform scoreCard;
        [SerializeField] RectTransform coinCard;
        [SerializeField] CanvasGroup controlsHint;
        [SerializeField] RectTransform recordToast;
        [SerializeField] Image speedLines;
        [SerializeField] Image flash;
        [Tooltip("Сколько секунд в начале забега видна подсказка по управлению")]
        [SerializeField] float hintTime = 6f;

        [Header("Итог")]
        [SerializeField] RectTransform resultCard;
        [SerializeField] TMP_Text resultScore;
        [SerializeField] TMP_Text resultDistance;
        [SerializeField] TMP_Text resultCoins;
        [SerializeField] TMP_Text resultBest;
        [SerializeField] GameObject newRecordBadge;
        [SerializeField] Button restartButton;

        readonly UiMotion motion = new UiMotion();
        int shownScore = -1;
        int shownMeters = -1;
        int shownCoins = -1;
        float speed01;
        float linesAlpha;
        bool hintVisible;
        bool ready;
        Vector2 contentHome;
        Vector2 scoreHome;
        Vector2 coinHome;
        Vector2 toastHome;

        public event Action StartClicked;
        public event Action RestartClicked;

        void Awake() => Prepare();

        // Запоминает исходные места элементов. Вызывается и из Awake, и перед первым показом, что бы ни случилось раньше.
        void Prepare()
        {
            if (ready) return;
            ready = true;
            startButton.onClick.AddListener(() => StartClicked?.Invoke());
            restartButton.onClick.AddListener(() => RestartClicked?.Invoke());
            contentHome = startContent.anchoredPosition;
            scoreHome = scoreCard.anchoredPosition;
            coinHome = coinCard.anchoredPosition;
            toastHome = recordToast.anchoredPosition;
        }

        void Update()
        {
            float time = Time.unscaledTime;
            motion.Update(Time.unscaledDeltaTime);

            if (startScreen.gameObject.activeSelf)
            {
                startButton.transform.localScale = Vector3.one * (1f + Mathf.Sin(time * 3.6f) * 0.03f);
            }
            if (newRecordBadge.activeInHierarchy)
            {
                newRecordBadge.transform.localScale = Vector3.one * (1f + Mathf.Sin(time * 5f) * 0.05f);
            }
            if (runScreen.gameObject.activeSelf) AnimateSpeedLines(time);
        }

        // Линии скорости проступают ближе к максимальной скорости: медленно вращаются и мерцают по плавному шуму, без скачков.
        void AnimateSpeedLines(float time)
        {
            linesAlpha = Mathf.MoveTowards(linesAlpha, Mathf.InverseLerp(0.3f, 1f, speed01), Time.unscaledDeltaTime * 0.8f);
            float shimmer = 0.75f + 0.25f * Mathf.PerlinNoise(time * 1.7f, 0.4f);
            speedLines.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 0.26f, linesAlpha) * shimmer);
            if (linesAlpha <= 0f) return;
            speedLines.rectTransform.localRotation = Quaternion.Euler(0f, 0f, time * 6f);
            speedLines.rectTransform.localScale = Vector3.one * (1f + 0.03f * Mathf.PerlinNoise(0.9f, time * 1.3f));
        }

        public void ShowStart(int best)
        {
            Prepare();
            Show(startScreen);
            startBest.SetActive(best > 0);
            startBestValue.text = best.ToString();
            motion.Play(startContent, 0.7f, k => startContent.anchoredPosition = contentHome + new Vector2(-70f * (1f - k), 0f));
        }

        public void ShowRun()
        {
            Prepare();
            Show(runScreen);
            shownScore = shownMeters = shownCoins = -1;
            speed01 = 0f;
            linesAlpha = 0f;
            hintVisible = true;
            controlsHint.alpha = 1f;
            flash.color = new Color(1f, 1f, 1f, 0f);
            recordToast.gameObject.SetActive(false);
            motion.Play(scoreCard, 0.5f, k => scoreCard.anchoredPosition = scoreHome + new Vector2(0f, 120f * (1f - k)), Ease.OutBack);
            motion.Play(coinCard, 0.5f, k => coinCard.anchoredPosition = coinHome + new Vector2(0f, 120f * (1f - k)), Ease.OutBack, 0.08f);
        }

        // Тексты меняются, только когда меняется число: без новой строки каждый кадр.
        public void UpdateRun(int points, float meters, int coinCount, float speed, float runTime)
        {
            speed01 = speed;
            if (points != shownScore)
            {
                shownScore = points;
                score.SetText("{0}", points);
            }

            int wholeMeters = Mathf.FloorToInt(meters);
            if (wholeMeters != shownMeters)
            {
                shownMeters = wholeMeters;
                distance.SetText("{0} м", wholeMeters);
            }

            if (coinCount != shownCoins)
            {
                shownCoins = coinCount;
                coins.SetText("{0}", coinCount);
            }

            if (!hintVisible || runTime < hintTime) return;
            hintVisible = false;
            motion.Play(controlsHint, 0.6f, k => controlsHint.alpha = 1f - k);
        }

        public void PopCoin()
        {
            motion.Play(coinIcon, 0.3f, k => coinIcon.localScale = Vector3.one * (1f + 0.45f * (1f - k)));
            motion.Play(coins, 0.25f, k => coins.rectTransform.localScale = Vector3.one * (1f + 0.22f * (1f - k)));
        }

        public void AnnounceRecord()
        {
            recordToast.gameObject.SetActive(true);
            Vector2 hidden = toastHome + new Vector2(0f, 140f);
            motion.Play(recordToast, 0.5f, k => recordToast.anchoredPosition = Vector2.LerpUnclamped(hidden, toastHome, k), Ease.OutBack,
                done: () => motion.Play(recordToast, 0.4f, k => recordToast.anchoredPosition = Vector2.Lerp(toastHome, hidden, k), Ease.InCubic, 1.8f,
                    () => recordToast.gameObject.SetActive(false)));
        }

        public void Crash()
        {
            motion.Play(flash, 0.45f, k => flash.color = new Color(1f, 1f, 1f, 0.55f * (1f - k)));
            speed01 = 0f;
        }

        public void ShowResult(int points, float meters, int coinCount, int best, bool newBest)
        {
            Prepare();
            Show(resultScreen);
            resultDistance.SetText("{0} м", Mathf.FloorToInt(meters));
            resultCoins.SetText("{0}", coinCount);
            resultBest.gameObject.SetActive(!newBest);
            resultBest.SetText("Рекорд {0}", best);
            newRecordBadge.SetActive(newBest);
            resultScore.SetText("0");
            motion.Play(resultCard, 0.5f, k => resultCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, k), Ease.OutBack);
            motion.Play(resultScore, 0.9f, k => resultScore.SetText("{0}", Mathf.RoundToInt(points * k)), Ease.OutCubic, 0.15f);
        }

        void Show(CanvasGroup screen)
        {
            Toggle(startScreen, screen);
            Toggle(runScreen, screen);
            Toggle(resultScreen, screen);
            motion.Play(screen, 0.3f, k => screen.alpha = k);
        }

        static void Toggle(CanvasGroup group, CanvasGroup shown)
        {
            bool visible = group == shown;
            group.gameObject.SetActive(visible);
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
