using System;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    // Экран поверх игры: стартовая подсказка, счёт во время забега и итог после столкновения.
    // Что и когда показывать, решает GameFlow.
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] GameObject startPanel;
        [SerializeField] GameObject runPanel;
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text score;
        [SerializeField] Text distance;
        [SerializeField] Text coins;
        [SerializeField] GameObject runHint;
        [SerializeField] Text resultScore;
        [SerializeField] Text resultDetails;
        [SerializeField] Text resultBest;
        [SerializeField] Button restartButton;

        int shownScore = -1;
        int shownMeters = -1;
        int shownCoins = -1;

        public event Action RestartClicked;

        void Awake()
        {
            if (restartButton != null) restartButton.onClick.AddListener(() => RestartClicked?.Invoke());
        }

        public void ShowStart() => ShowOnly(startPanel);

        public void ShowRun()
        {
            ShowOnly(runPanel);
            shownScore = shownMeters = shownCoins = -1;
        }

        // Тексты меняются, только когда меняется число: без новой строки каждый кадр.
        public void UpdateRun(int points, float meters, int coinCount, bool hintVisible)
        {
            if (points != shownScore)
            {
                shownScore = points;
                score.text = points.ToString();
            }

            int wholeMeters = Mathf.FloorToInt(meters);
            if (wholeMeters != shownMeters)
            {
                shownMeters = wholeMeters;
                distance.text = wholeMeters + " м";
            }

            if (coinCount != shownCoins)
            {
                shownCoins = coinCount;
                coins.text = coinCount.ToString();
            }

            if (runHint.activeSelf != hintVisible) runHint.SetActive(hintVisible);
        }

        public void ShowResult(int points, float meters, int coinCount, int best, bool newBest)
        {
            ShowOnly(resultPanel);
            resultScore.text = points.ToString();
            resultDetails.text = $"Дистанция {Mathf.FloorToInt(meters)} м    Монеты {coinCount}";
            resultBest.text = newBest ? "Новый рекорд!" : $"Рекорд {best}";
        }

        void ShowOnly(GameObject panel)
        {
            startPanel.SetActive(panel == startPanel);
            runPanel.SetActive(panel == runPanel);
            resultPanel.SetActive(panel == resultPanel);
        }
    }
}
