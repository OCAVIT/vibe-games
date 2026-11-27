using PlayerSystem;
using UnityEngine;

namespace CameraSystem
{
    // Камера раннера, три плана:
    // - заставка: спереди и сбоку от бегуна, медленно покачивается;
    // - погоня: за спиной. Догоняет бегуна по полосам с плавным разгоном и торможением, слегка кренится в сторону перехода,
    //   немного поднимается за прыжком и мягко проседает при приземлении, опускается в подкате,
    //   с ростом скорости расширяет угол обзора;
    // - удар: плавная тряска и медленный наезд на бегуна.
    // Всё сглаживается через SmoothDamp: у движения камеры нет рывков ни в начале, ни в конце.
    // Переход между планами идёт дугой вокруг бегуна, и бегун всё время остаётся в кадре.
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        enum Shot { Intro, Chase, Crash }

        [SerializeField] Transform target;

        [Header("Погоня")]
        [SerializeField] Vector3 chaseOffset = new Vector3(0f, 3.1f, -6.4f);
        [SerializeField] float lookAhead = 9f;
        [SerializeField] float lookHeight = 1.3f;
        [Tooltip("Какую долю сдвига бегуна по полосам повторяет камера")]
        [SerializeField, Range(0f, 1f)] float lateralFollow = 0.7f;
        [Tooltip("За сколько секунд камера примерно догоняет бегуна по полосам")]
        [SerializeField] float lateralSmoothTime = 0.3f;
        [Tooltip("Какую долю высоты прыжка повторяет камера")]
        [SerializeField, Range(0f, 1f)] float jumpFollow = 0.3f;
        [SerializeField] float heightSmoothTime = 0.35f;
        [Tooltip("Наибольший крен при смене полосы, градусы")]
        [SerializeField] float rollAngle = 2.5f;
        [SerializeField] float rollSmoothTime = 0.25f;
        [SerializeField] float slideDrop = 0.35f;
        [SerializeField] float slideSmoothTime = 0.2f;
        [Tooltip("Насколько камера проседает при приземлении, м")]
        [SerializeField] float landingDip = 0.12f;
        [SerializeField] float baseFov = 58f;
        [SerializeField] float fastFov = 70f;
        [SerializeField] float fovSmoothTime = 0.8f;

        [Header("Заставка")]
        [SerializeField] Vector3 introOffset = new Vector3(2.3f, 1.55f, 5.2f);
        [Tooltip("Куда смотрит камера относительно бегуна: сдвиг вбок оставляет бегуна справа от центра кадра")]
        [SerializeField] Vector3 introLook = new Vector3(1.35f, 1.05f, 0f);
        [SerializeField] float introFov = 44f;

        [Header("Удар")]
        [SerializeField] Vector3 crashOffset = new Vector3(2.4f, 2.7f, -4.8f);
        [SerializeField] float crashFov = 48f;

        Camera view;
        RunnerBody body;
        float laneWidth = 2.5f;
        Shot shot = Shot.Intro;
        float shotTime;
        float blend = 1f;
        float blendDuration = 1f;
        Vector3 fromOffset;
        Vector3 fromLook;
        float fromFov = 58f;
        Vector3 lastLook;
        float speed01;

        float x, xVelocity;
        float lookX, lookXVelocity;
        float y, yVelocity;
        float roll, rollVelocity;
        float slide, slideVelocity;
        float bump, bumpVelocity;
        float fov = 58f, fovVelocity;

        float shakeTime;
        float shakeDuration = 1f;
        float shakeStrength;
        float shakeSeed;

        Camera View => view != null ? view : view = GetComponent<Camera>();

        public void Bind(RunnerMotor runner)
        {
            body = runner.Body;
            laneWidth = Mathf.Max(0.1f, runner.LaneWidth);
            body.Landed += () => bumpVelocity -= landingDip * 18f;
        }

        public void SetSpeed01(float value) => speed01 = Mathf.Clamp01(value);

        public void ShowIntro() => Cut(Shot.Intro, 0f);

        public void Chase(float blendTime)
        {
            ResetChase();
            Cut(Shot.Chase, blendTime);
        }

        public void ShowCrash()
        {
            Cut(Shot.Crash, 1f);
            shakeStrength = 0.28f;
            shakeDuration = 0.6f;
            shakeTime = shakeDuration;
            shakeSeed = Random.value * 100f;
        }

        void Cut(Shot next, float duration)
        {
            if (target != null)
            {
                fromOffset = transform.position - target.position;
                fromLook = lastLook - target.position;
                fromFov = View.fieldOfView;
            }
            shot = next;
            shotTime = 0f;
            blendDuration = Mathf.Max(duration, 0.0001f);
            blend = duration > 0f ? 0f : 1f;
            if (target != null && duration <= 0f) Apply(0f);
        }

        void ResetChase()
        {
            if (target == null) return;
            x = lookX = target.position.x * lateralFollow;
            y = chaseOffset.y;
            fov = baseFov;
            xVelocity = lookXVelocity = yVelocity = 0f;
            roll = rollVelocity = slide = slideVelocity = bump = bumpVelocity = fovVelocity = 0f;
        }

        void LateUpdate()
        {
            if (target != null) Apply(Time.deltaTime);
        }

        void Apply(float deltaTime)
        {
            shotTime += deltaTime;
            Vector3 anchor = target.position;
            Compose(anchor, deltaTime, out Vector3 position, out Vector3 look, out float tilt, out float zoom);

            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + deltaTime / Mathf.Max(blendDuration, 0.0001f));
                float k = Smoother(blend);
                // Дуга вокруг бегуна: направление и расстояние до него меняются плавно, взгляд не отрывается от него.
                position = anchor + Vector3.Slerp(fromOffset, position - anchor, k);
                look = anchor + Vector3.Lerp(fromLook, look - anchor, k);
                tilt *= k;
                zoom = Mathf.Lerp(fromFov, zoom, k);
            }

            if (shakeTime > 0f)
            {
                shakeTime = Mathf.Max(0f, shakeTime - deltaTime);
                float fade = shakeTime / shakeDuration;
                float strength = shakeStrength * fade * fade;
                float t = Time.time * 22f + shakeSeed;
                var noise = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f;
                position += noise * strength;
                tilt += (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 6f * fade;
            }

            lastLook = look;
            Vector3 direction = look - position;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, tilt));
            View.fieldOfView = zoom;
        }

        void Compose(Vector3 anchor, float deltaTime, out Vector3 position, out Vector3 look, out float tilt, out float zoom)
        {
            switch (shot)
            {
                case Shot.Intro:
                {
                    float sway = Mathf.Sin(shotTime * 0.35f) * 7f;
                    position = anchor + Quaternion.Euler(0f, sway, 0f) * introOffset;
                    look = anchor + introLook;
                    tilt = 0f;
                    zoom = introFov;
                    return;
                }
                case Shot.Crash:
                {
                    float push = Smoother(Mathf.Clamp01(shotTime / 2f));
                    position = anchor + Vector3.Lerp(crashOffset, crashOffset * 0.72f, push);
                    look = anchor + Vector3.up * 0.7f;
                    tilt = 0f;
                    zoom = crashFov;
                    return;
                }
                default:
                    ChasePose(anchor, deltaTime, out position, out look, out tilt, out zoom);
                    return;
            }
        }

        void ChasePose(Vector3 anchor, float deltaTime, out Vector3 position, out Vector3 look, out float tilt, out float zoom)
        {
            bool sliding = body != null && body.Sliding;
            float dt = Mathf.Max(deltaTime, 0.0001f);

            x = Mathf.SmoothDamp(x, anchor.x * lateralFollow, ref xVelocity, lateralSmoothTime, Mathf.Infinity, dt);
            lookX = Mathf.SmoothDamp(lookX, anchor.x * 0.85f, ref lookXVelocity, lateralSmoothTime * 0.8f, Mathf.Infinity, dt);
            y = Mathf.SmoothDamp(y, chaseOffset.y + anchor.y * jumpFollow, ref yVelocity, heightSmoothTime, Mathf.Infinity, dt);
            slide = Mathf.SmoothDamp(slide, sliding ? 1f : 0f, ref slideVelocity, slideSmoothTime, Mathf.Infinity, dt);

            // Крен от скорости самой камеры, а не от рывка бегуна: нарастает и уходит так же плавно, как камера движется.
            float typicalSpeed = laneWidth * lateralFollow / Mathf.Max(lateralSmoothTime, 0.01f);
            float rollTarget = Mathf.Clamp(xVelocity / typicalSpeed, -1f, 1f) * rollAngle;
            roll = Mathf.SmoothDamp(roll, rollTarget, ref rollVelocity, rollSmoothTime, Mathf.Infinity, dt);

            // Пружина приземления с критическим затуханием: просела и вернулась без колебаний.
            const float Stiffness = 45f;
            bumpVelocity += (-Stiffness * bump - 2f * Mathf.Sqrt(Stiffness) * bumpVelocity) * dt;
            bump += bumpVelocity * dt;

            fov = Mathf.SmoothDamp(fov, Mathf.Lerp(baseFov, fastFov, speed01), ref fovVelocity, fovSmoothTime, Mathf.Infinity, dt);

            position = new Vector3(x, y - slide * slideDrop + bump, anchor.z + chaseOffset.z);
            look = new Vector3(lookX, lookHeight + anchor.y * jumpFollow * 0.6f - slide * slideDrop * 0.6f + bump * 0.5f, anchor.z + lookAhead);
            tilt = roll;
            zoom = fov;
        }

        // Плавнее smoothstep: нулевые скорость и ускорение на обоих концах перехода.
        static float Smoother(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
