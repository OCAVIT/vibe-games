using System.Collections.Generic;
using UnityEngine;

namespace PlayerSystem
{
    // Внешний вид бегуна.
    // Если на модели есть Animator с контроллером, сюда приходят параметры для анимаций из Blockbench:
    // Speed, RunRate (float), Grounded, Sliding, Dead (bool), Jump, DodgeLeft, DodgeRight, Stumble (trigger).
    // Контроллеру нужны только те параметры, которые он использует, остальные пропускаются.
    // Пока модели нет, заглушка показывает состояния движением: качается на бегу, наклоняется при смене полосы,
    // сплющивается в подкате, падает вперёд при ударе.
    public sealed class RunnerView : MonoBehaviour
    {
        [SerializeField] Transform model;
        [SerializeField] Animator animator;

        [Header("Заглушка без Animator")]
        [SerializeField] float bobHeight = 0.08f;
        [SerializeField] float stepsPerMeter = 0.4f;
        [SerializeField] float tiltAngle = 11f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int RunRateId = Animator.StringToHash("RunRate");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int SlidingId = Animator.StringToHash("Sliding");
        static readonly int DeadId = Animator.StringToHash("Dead");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int DodgeLeftId = Animator.StringToHash("DodgeLeft");
        static readonly int DodgeRightId = Animator.StringToHash("DodgeRight");
        static readonly int StumbleId = Animator.StringToHash("Stumble");

        readonly HashSet<int> parameters = new HashSet<int>();
        RunnerMotor motor;
        RunnerBody body;
        float forwardSpeed;
        float squash = 1f;
        float squashVelocity;
        float tilt;
        float tiltVelocity;
        float pitch;
        float pitchVelocity;
        float stride;
        float stumbleTime;
        bool dead;

        bool Animated => animator != null && animator.runtimeAnimatorController != null;

        public void Bind(RunnerMotor runner)
        {
            motor = runner;
            body = runner.Body;
            body.Jumped += () => Trigger(JumpId);
            body.Steered += direction => Trigger(direction < 0 ? DodgeLeftId : DodgeRightId);
            body.Stumbled += OnStumbled;
            runner.Crashed += _ => dead = true;

            parameters.Clear();
            if (!Animated) return;
            foreach (AnimatorControllerParameter parameter in animator.parameters) parameters.Add(parameter.nameHash);
        }

        public void ResetView()
        {
            dead = false;
            squash = 1f;
            squashVelocity = tilt = tiltVelocity = pitch = pitchVelocity = 0f;
            stride = 0f;
            stumbleTime = 0f;
            forwardSpeed = 0f;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;
            if (!Animated) return;
            animator.Rebind();
            animator.Update(0f);
        }

        public void SetForwardSpeed(float speed) => forwardSpeed = speed;

        void LateUpdate()
        {
            if (body == null) return;
            if (Animated) DriveAnimator();
            else AnimatePlaceholder(Time.deltaTime);
        }

        void DriveAnimator()
        {
            SetFloat(SpeedId, dead ? 0f : forwardSpeed);
            // Темп шагов: клип бега рассчитан на стартовую скорость около 11 м/с.
            SetFloat(RunRateId, Mathf.Clamp(forwardSpeed / 11f, 0.8f, 2.2f));
            SetBool(GroundedId, !body.Airborne);
            SetBool(SlidingId, body.Sliding);
            SetBool(DeadId, dead);
        }

        void AnimatePlaceholder(float deltaTime)
        {
            if (dead)
            {
                model.localRotation = Quaternion.RotateTowards(model.localRotation, Quaternion.Euler(80f, 0f, 0f), 400f * deltaTime);
                model.localScale = Vector3.MoveTowards(model.localScale, Vector3.one, 4f * deltaTime);
                return;
            }

            float dt = Mathf.Max(deltaTime, 0.0001f);
            squash = Mathf.SmoothDamp(squash, body.Sliding ? 0.45f : 1f, ref squashVelocity, 0.06f, Mathf.Infinity, dt);
            float widen = 1f + (1f - squash) * 0.35f;
            // На старте бегун стоит и дышит.
            float breath = forwardSpeed < 0.1f ? Mathf.Sin(Time.time * 2.4f) * 0.015f : 0f;
            model.localScale = new Vector3(widen, squash + breath, widen);

            // Наклон в сторону смены полосы, сглаженный: короткий рывок между полосами не дёргает модель.
            float tiltTarget = motor.LaneSpeed > 0f ? body.LateralVelocity / motor.LaneSpeed * tiltAngle : 0f;
            tilt = Mathf.SmoothDamp(tilt, tiltTarget, ref tiltVelocity, 0.07f, Mathf.Infinity, dt);
            pitch = Mathf.SmoothDamp(pitch, body.Airborne ? -10f : 0f, ref pitchVelocity, 0.1f, Mathf.Infinity, dt);
            float wobble = 0f;
            if (stumbleTime > 0f)
            {
                stumbleTime -= deltaTime;
                wobble = Mathf.Sin(stumbleTime * 40f) * 12f * (stumbleTime / 0.35f);
            }
            model.localRotation = Quaternion.Euler(pitch, 0f, tilt + wobble);

            bool running = forwardSpeed > 0.1f && !body.Airborne && !body.Sliding;
            stride += forwardSpeed * stepsPerMeter * deltaTime;
            float bob = running ? Mathf.Abs(Mathf.Sin(stride * Mathf.PI)) * bobHeight : 0f;
            model.localPosition = new Vector3(0f, bob, 0f);
        }

        void OnStumbled()
        {
            stumbleTime = 0.35f;
            Trigger(StumbleId);
        }

        void Trigger(int id)
        {
            if (parameters.Contains(id)) animator.SetTrigger(id);
        }

        void SetBool(int id, bool value)
        {
            if (parameters.Contains(id)) animator.SetBool(id, value);
        }

        void SetFloat(int id, float value)
        {
            if (parameters.Contains(id)) animator.SetFloat(id, value);
        }
    }
}
