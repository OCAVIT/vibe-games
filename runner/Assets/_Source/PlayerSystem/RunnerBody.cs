using System;
using TrackSystem;
using UnityEngine;

namespace PlayerSystem
{
    // Движение бегуна без сцены: полоса, прыжок, подкат, отскок после удара сбоку.
    // Хранит только числа, поэтому проверяется обычными тестами.
    // Прыжок задан высотой и временем в воздухе, из них считаются начальная скорость и гравитация.
    public sealed class RunnerBody
    {
        readonly LaneLayout lanes;
        readonly MoveSettings move;
        float verticalSpeed;
        float slideTimer;
        float jumpQueue;
        float stumbleTimer;
        bool slideOnLanding;
        int previousLane;

        public RunnerBody(LaneLayout lanes, MoveSettings move)
        {
            this.lanes = lanes;
            this.move = move;
            Reset();
        }

        public int Lane { get; private set; }
        public float X { get; private set; }
        public float Y { get; private set; }
        public bool Airborne { get; private set; }
        public bool Sliding => slideTimer > 0f;
        public float LateralVelocity { get; private set; }
        public float Height => Sliding ? move.slideHeight : move.standHeight;

        public event Action<int> Steered;
        public event Action Jumped;
        public event Action Landed;
        public event Action SlideStarted;
        public event Action Stumbled;

        float Gravity => 8f * move.jumpHeight / (move.jumpDuration * move.jumpDuration);
        float JumpSpeed => 4f * move.jumpHeight / move.jumpDuration;

        public void Reset()
        {
            Lane = lanes.Middle;
            previousLane = Lane;
            X = lanes.X(Lane);
            Y = 0f;
            verticalSpeed = 0f;
            slideTimer = 0f;
            jumpQueue = 0f;
            stumbleTimer = 0f;
            slideOnLanding = false;
            Airborne = false;
            LateralVelocity = 0f;
        }

        public void Steer(int direction)
        {
            int step = Math.Sign(direction);
            int target = lanes.Clamp(Lane + step);
            if (target == Lane) return;
            previousLane = Lane;
            Lane = target;
            Steered?.Invoke(step);
        }

        // Прыжок запоминается на inputBuffer: нажатый чуть раньше приземления не пропадает.
        public void Jump() => jumpQueue = Mathf.Max(move.inputBuffer, 0.0001f);

        // На земле подкат начинается сразу. В воздухе бегун резко падает и начинает подкат при касании земли.
        public void Slide()
        {
            jumpQueue = 0f;
            if (Airborne)
            {
                verticalSpeed = Mathf.Min(verticalSpeed, -move.fastDropSpeed);
                slideOnLanding = true;
                return;
            }
            StartSlide();
        }

        // Удар сбоку: бегун возвращается на полосу, с которой уходил.
        // Stumbled срабатывает не чаще раза за stumbleCooldown, чтобы один удар не засчитывался несколько кадров подряд.
        public bool BounceBack()
        {
            Lane = previousLane;
            if (stumbleTimer > 0f) return false;
            stumbleTimer = move.stumbleCooldown;
            Stumbled?.Invoke();
            return true;
        }

        // Мотор возвращает бегуна на X, где тот ещё не задевал препятствие сбоку.
        public void HoldX(float x) => X = x;

        public void Tick(float deltaTime)
        {
            float before = X;
            X = Mathf.MoveTowards(X, lanes.X(Lane), lanes.width / move.laneChangeTime * deltaTime);
            LateralVelocity = deltaTime > 0f ? (X - before) / deltaTime : 0f;
            if (stumbleTimer > 0f) stumbleTimer -= deltaTime;

            if (jumpQueue > 0f && !Airborne) StartJump();
            if (Airborne)
            {
                verticalSpeed -= Gravity * deltaTime;
                Y += verticalSpeed * deltaTime;
                if (Y <= 0f) Land();
            }
            if (jumpQueue > 0f)
            {
                if (!Airborne) StartJump();
                else jumpQueue -= deltaTime;
            }

            if (slideTimer > 0f) slideTimer = Mathf.Max(0f, slideTimer - deltaTime);
        }

        void Land()
        {
            Y = 0f;
            verticalSpeed = 0f;
            Airborne = false;
            Landed?.Invoke();
            if (!slideOnLanding) return;
            slideOnLanding = false;
            StartSlide();
        }

        void StartJump()
        {
            jumpQueue = 0f;
            slideTimer = 0f;
            slideOnLanding = false;
            Airborne = true;
            verticalSpeed = JumpSpeed;
            Jumped?.Invoke();
        }

        void StartSlide()
        {
            slideTimer = move.slideDuration;
            SlideStarted?.Invoke();
        }
    }
}
