using System;
using PlayerSystem;
using TrackSystem;
using UnityEngine;

namespace GameSystem
{
    // Весь баланс раннера в одном ассете: Assets/_Presentation/Settings/RunnerSettings.asset.
    // Пересборка сцены этот ассет не перезаписывает, значения можно менять прямо в инспекторе.
    [CreateAssetMenu(fileName = "RunnerSettings", menuName = "Runner/Settings")]
    public sealed class RunnerSettings : ScriptableObject
    {
        public LaneLayout lanes = new LaneLayout();
        public SpeedSettings speed = new SpeedSettings();
        public MoveSettings move = new MoveSettings();
        public TrackSettings track = new TrackSettings();
        public ScoreSettings score = new ScoreSettings();
    }

    [Serializable]
    public sealed class SpeedSettings
    {
        [Tooltip("Скорость в начале забега, м/с")]
        public float start = 11f;

        [Tooltip("Максимальная скорость, м/с")]
        public float max = 24f;

        [Tooltip("Прирост скорости за каждую секунду забега, м/с")]
        public float acceleration = 0.2f;
    }

    [Serializable]
    public sealed class ScoreSettings
    {
        [Tooltip("Очки за монету. Каждый пройденный метр даёт одно очко")]
        public int coinValue = 10;
    }
}
