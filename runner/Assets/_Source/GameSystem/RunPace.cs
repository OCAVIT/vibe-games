using UnityEngine;

namespace GameSystem
{
    // Скорость забега растёт со временем от start до max.
    // Сложность от 0 до 1 показывает, насколько скорость близка к максимуму: от неё зависят плотность и состав рядов.
    public sealed class RunPace
    {
        readonly SpeedSettings settings;

        public RunPace(SpeedSettings settings)
        {
            this.settings = settings;
        }

        public float Elapsed { get; private set; }

        public float Speed => Mathf.Min(settings.max, settings.start + settings.acceleration * Elapsed);

        public float Difficulty => settings.max > settings.start
            ? Mathf.Clamp01((Speed - settings.start) / (settings.max - settings.start))
            : 1f;

        public void Tick(float deltaTime) => Elapsed += deltaTime;

        public void Reset() => Elapsed = 0f;
    }
}
