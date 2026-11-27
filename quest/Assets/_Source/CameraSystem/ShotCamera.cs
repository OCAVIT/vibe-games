using UnityEngine;

namespace CameraSystem
{
    // Камера квеста плавно переезжает между ракурсами локаций.
    // Положение, поворот и угол обзора сглаживаются по отдельности, крен появляется от бокового движения,
    // лёгкое покачивание оживляет кадр. Резкая смена кадра бывает только при переходе между локациями, под затемнением.
    [RequireComponent(typeof(Camera))]
    public sealed class ShotCamera : MonoBehaviour
    {
        [SerializeField] float moveTime = 1.1f;
        [SerializeField] float turnSharpness = 2.6f;
        [SerializeField] float fovTime = 0.9f;
        [SerializeField] float swayDegrees = 0.45f;
        [SerializeField] float rollPerSpeed = 1.4f;
        [SerializeField] float maxRoll = 2.5f;

        Camera view;
        Transform target;
        float targetFov = 45f;
        Vector3 position;
        Quaternion rotation = Quaternion.identity;
        Vector3 velocity;
        float fovVelocity;
        float roll;
        float rollVelocity;
        float shake;
        bool placed;

        public Camera View
        {
            get
            {
                if (view == null) view = GetComponent<Camera>();
                return view;
            }
        }

        void Awake()
        {
            position = transform.position;
            rotation = transform.rotation;
        }

        public void MoveTo(Transform shot, float fov)
        {
            if (shot == null) return;
            if (!placed)
            {
                CutTo(shot, fov);
                return;
            }
            target = shot;
            targetFov = fov;
        }

        public void CutTo(Transform shot, float fov)
        {
            if (shot == null) return;
            target = shot;
            targetFov = fov;
            position = shot.position;
            rotation = shot.rotation;
            velocity = Vector3.zero;
            fovVelocity = 0f;
            roll = 0f;
            rollVelocity = 0f;
            View.fieldOfView = fov;
            placed = true;
            Apply();
        }

        public void Shake(float strength) => shake = Mathf.Max(shake, strength);

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (target != null)
            {
                position = Vector3.SmoothDamp(position, target.position, ref velocity, moveTime, Mathf.Infinity, dt);
                rotation = Quaternion.Slerp(rotation, target.rotation, 1f - Mathf.Exp(-turnSharpness * dt));
                View.fieldOfView = Mathf.SmoothDamp(View.fieldOfView, targetFov, ref fovVelocity, fovTime, Mathf.Infinity, dt);
            }
            float sideways = Vector3.Dot(velocity, rotation * Vector3.right);
            float wantedRoll = Mathf.Clamp(-sideways * rollPerSpeed, -maxRoll, maxRoll);
            roll = Mathf.SmoothDamp(roll, wantedRoll, ref rollVelocity, 0.35f, Mathf.Infinity, dt);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            Apply();
        }

        void Apply()
        {
            float t = Time.time * 0.23f;
            float jitter = shake * shake * 3f;
            float pitch = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f * swayDegrees + (Mathf.PerlinNoise(Time.time * 18f, 1.7f) - 0.5f) * jitter;
            float yaw = (Mathf.PerlinNoise(0.71f, t) - 0.5f) * 2.6f * swayDegrees + (Mathf.PerlinNoise(2.9f, Time.time * 18f) - 0.5f) * jitter;
            transform.SetPositionAndRotation(position, rotation * Quaternion.Euler(pitch, yaw, roll));
        }
    }
}
