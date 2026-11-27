using System;
using UnityEngine;

namespace TrackSystem
{
    [Serializable]
    public sealed class TrackSettings
    {
        [Tooltip("Пустой участок в начале забега, м")]
        public float safeStart = 45f;

        [Tooltip("Насколько далеко перед бегуном дорога уже построена, м")]
        public float spawnAhead = 150f;

        [Tooltip("Через сколько метров позади бегуна объекты возвращаются в пул")]
        public float despawnBehind = 25f;

        [Tooltip("Время между рядами препятствий в начале забега, с")]
        public float startGapTime = 1.45f;

        [Tooltip("Время между рядами на максимальной сложности, с")]
        public float minGapTime = 0.75f;

        [Tooltip("Ближе этого ряды не ставятся даже на малой скорости, м")]
        public float minGap = 12f;

        [Range(0f, 1f), Tooltip("Вероятность, что у шаблона будет фигура из монет. Больше: монет чаще")]
        public float coinChance = 0.5f;

        [Tooltip("Шаг между монетами в цепочке, м")]
        public float coinSpacing = 1.6f;

        [Tooltip("Высота монеты над дорогой, м")]
        public float coinHeight = 0.9f;
    }
}
