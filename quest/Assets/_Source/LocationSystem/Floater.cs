using UnityEngine;

namespace LocationSystem
{
    // Парящий предмет, например летающая свеча в зале: плавно поднимается и опускается, чуть дрейфует и покачивается.
    // Фаза своя у каждого предмета и зависит от его места, поэтому свечи плывут вразнобой, но одинаково при каждом запуске.
    public sealed class Floater : MonoBehaviour
    {
        [SerializeField] float height = 0.09f;
        [SerializeField] float drift = 0.03f;
        [SerializeField] float speed = 0.7f;
        [SerializeField] float tilt = 4f;

        Vector3 basePosition;
        Quaternion baseRotation;
        float phase;
        bool ready;

        void Awake() => Prepare();

        void Prepare()
        {
            if (ready) return;
            ready = true;
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            phase = Mathf.Repeat(basePosition.x * 1.7f + basePosition.z * 2.3f + basePosition.y * 3.1f, Mathf.PI * 2f);
        }

        void Update()
        {
            Prepare();
            float t = Time.time * speed + phase;
            transform.localPosition = basePosition + new Vector3(Mathf.Sin(t * 0.63f) * drift, Mathf.Sin(t) * height, Mathf.Cos(t * 0.71f) * drift);
            transform.localRotation = baseRotation * Quaternion.Euler(Mathf.Sin(t * 0.83f) * tilt, 0f, Mathf.Cos(t * 0.92f) * tilt);
        }
    }
}
