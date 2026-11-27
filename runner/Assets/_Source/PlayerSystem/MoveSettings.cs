using System;
using UnityEngine;

namespace PlayerSystem
{
    [Serializable]
    public sealed class MoveSettings
    {
        [Tooltip("Время перехода на соседнюю полосу, с")]
        public float laneChangeTime = 0.13f;

        [Tooltip("Высота прыжка по ногам, м")]
        public float jumpHeight = 1.5f;

        [Tooltip("Время в воздухе, с")]
        public float jumpDuration = 0.6f;

        [Tooltip("Скорость падения, если в воздухе нажать подкат, м/с")]
        public float fastDropSpeed = 20f;

        [Tooltip("Длительность подката, с")]
        public float slideDuration = 0.7f;

        [Tooltip("Прыжок, нажатый за это время до приземления, сработает сразу после него, с")]
        public float inputBuffer = 0.15f;

        [Tooltip("Повторный удар сбоку в этот промежуток не считается, с")]
        public float stumbleCooldown = 0.4f;

        [Header("Хитбокс бегуна, м")]
        public float width = 0.8f;
        public float depth = 0.6f;
        public float standHeight = 1.7f;
        public float slideHeight = 0.75f;
    }
}
