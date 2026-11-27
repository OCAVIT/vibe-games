using System;
using System.Collections.Generic;
using UnityEngine;

namespace UISystem
{
    // Короткие анимации интерфейса без сторонних библиотек: значение от 0 до 1 за duration.
    // Новая анимация с тем же ключом заменяет прежнюю, поэтому повторный запуск не копит наложения.
    public sealed class UiMotion
    {
        struct Tween
        {
            public object Key;
            public float Delay;
            public float Duration;
            public float Elapsed;
            public Func<float, float> Ease;
            public Action<float> Apply;
            public Action Done;
        }

        readonly List<Tween> tweens = new List<Tween>();

        public void Play(object key, float duration, Action<float> apply, Func<float, float> ease = null, float delay = 0f, Action done = null)
        {
            Stop(key);
            var tween = new Tween
            {
                Key = key,
                Delay = delay,
                Duration = Mathf.Max(0.0001f, duration),
                Ease = ease ?? Ease.OutCubic,
                Apply = apply,
                Done = done
            };
            tweens.Add(tween);
            if (delay <= 0f) apply(tween.Ease(0f));
        }

        public void Stop(object key)
        {
            for (int i = tweens.Count - 1; i >= 0; i--)
            {
                if (Equals(tweens[i].Key, key)) tweens.RemoveAt(i);
            }
        }

        public void Update(float deltaTime)
        {
            for (int i = 0; i < tweens.Count; i++)
            {
                Tween tween = tweens[i];
                tween.Elapsed += deltaTime;
                tweens[i] = tween;
                if (tween.Elapsed < tween.Delay) continue;

                float k = Mathf.Clamp01((tween.Elapsed - tween.Delay) / tween.Duration);
                tween.Apply(tween.Ease(k));
                if (k < 1f) continue;

                tweens.RemoveAt(i);
                i--;
                tween.Done?.Invoke();
            }
        }
    }

    public static class Ease
    {
        public static float Linear(float t) => t;

        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        public static float InCubic(float t) => t * t * t;

        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

        // С перелётом в конце: появление с лёгкой пружиной.
        public static float OutBack(float t)
        {
            const float C1 = 1.70158f;
            const float C3 = C1 + 1f;
            float p = t - 1f;
            return 1f + C3 * p * p * p + C1 * p * p;
        }
    }
}
