using UnityEngine;

namespace CameraSystem
{
    // Камера за спиной бегуна. По Z держится жёстко, по X и Y плавно догоняет.
    // С ростом скорости немного расширяет угол обзора, при ударе трясётся.
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Vector3 offset = new Vector3(0f, 3.4f, -6.5f);
        [SerializeField] float lookAhead = 8f;
        [SerializeField] float lookHeight = 1.1f;
        [SerializeField, Range(0f, 1f)] float lateralFollow = 0.8f;
        [SerializeField] float lateralSharpness = 10f;
        [SerializeField] float heightSharpness = 5f;
        [SerializeField] float baseFov = 60f;
        [SerializeField] float fastFov = 68f;

        Camera view;
        float x;
        float y;
        float speed01;
        float shakeTime;
        float shakeDuration;
        float shakeStrength;

        public void SetSpeed01(float value) => speed01 = Mathf.Clamp01(value);

        public void Shake(float strength, float duration)
        {
            shakeStrength = strength;
            shakeDuration = Mathf.Max(duration, 0.01f);
            shakeTime = shakeDuration;
        }

        // Сразу ставит камеру на место, без плавного догоняния: нужно в начале забега.
        public void Snap()
        {
            if (target == null) return;
            x = target.position.x * lateralFollow;
            y = offset.y;
            shakeTime = 0f;
            Apply(0f);
        }

        void LateUpdate()
        {
            if (target != null) Apply(Time.deltaTime);
        }

        void Apply(float deltaTime)
        {
            Vector3 runner = target.position;
            x = Mathf.Lerp(x, runner.x * lateralFollow, 1f - Mathf.Exp(-lateralSharpness * deltaTime));
            y = Mathf.Lerp(y, offset.y + runner.y * 0.4f, 1f - Mathf.Exp(-heightSharpness * deltaTime));

            var position = new Vector3(x, y, runner.z + offset.z);
            var look = new Vector3(x, lookHeight + runner.y * 0.25f, runner.z + lookAhead);
            if (shakeTime > 0f)
            {
                shakeTime -= deltaTime;
                position += Random.insideUnitSphere * (shakeStrength * Mathf.Max(0f, shakeTime) / shakeDuration);
            }
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position));

            if (view == null) view = GetComponent<Camera>();
            view.fieldOfView = Mathf.Lerp(baseFov, fastFov, speed01);
        }
    }
}
