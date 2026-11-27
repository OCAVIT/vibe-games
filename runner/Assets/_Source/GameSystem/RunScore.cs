using UnityEngine;

namespace GameSystem
{
    // Счёт забега: метр дистанции даёт очко, монета даёт coinValue очков.
    public sealed class RunScore
    {
        readonly ScoreSettings settings;

        public RunScore(ScoreSettings settings)
        {
            this.settings = settings;
        }

        public float Distance { get; private set; }
        public int Coins { get; private set; }
        public int Points => Mathf.FloorToInt(Distance) + Coins * settings.coinValue;

        public void SetDistance(float meters) => Distance = Mathf.Max(Distance, meters);

        public void AddCoin() => Coins++;

        public void Reset()
        {
            Distance = 0f;
            Coins = 0;
        }
    }

    public interface IBestScoreStore
    {
        int Load();
        void Save(int points);
    }

    // Рекорд в PlayerPrefs. В WebGL-сборке PlayerPrefs лежат в IndexedDB браузера, так что рекорд у каждого браузера свой.
    public sealed class PlayerPrefsBestScore : IBestScoreStore
    {
        const string Key = "runner.best";

        public int Load() => PlayerPrefs.GetInt(Key, 0);

        public void Save(int points)
        {
            PlayerPrefs.SetInt(Key, points);
            PlayerPrefs.Save();
        }
    }
}
