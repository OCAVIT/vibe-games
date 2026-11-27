using UnityEngine;

namespace TrackSystem
{
    // Монета: крутится и чуть покачивается в воздухе. При сборе подскакивает, раздувается и исчезает.
    [RequireComponent(typeof(SphereCollider))]
    public sealed class Coin : MonoBehaviour
    {
        const float PopDuration = 0.22f;

        [SerializeField] Transform model;
        [SerializeField] float spinSpeed = 200f;
        [SerializeField] float bobHeight = 0.08f;

        Collider trigger;
        float popTime = -1f;
        float phase;

        public bool Collected { get; private set; }

        Collider Trigger => trigger != null ? trigger : trigger = GetComponent<Collider>();

        void OnEnable()
        {
            Restore();
            // Соседние монеты качаются не в такт: волна бежит вдоль цепочки.
            phase = transform.position.z * 0.9f;
        }

        void Update()
        {
            if (model == null) return;
            float deltaTime = Time.deltaTime;

            if (popTime >= 0f)
            {
                popTime += deltaTime;
                float k = popTime / PopDuration;
                if (k >= 1f)
                {
                    popTime = -1f;
                    model.gameObject.SetActive(false);
                    return;
                }
                float scale = k < 0.35f ? Mathf.Lerp(1f, 1.6f, k / 0.35f) : Mathf.Lerp(1.6f, 0f, (k - 0.35f) / 0.65f);
                model.localScale = Vector3.one * scale;
                model.localPosition = Vector3.up * (k * 0.9f);
                model.Rotate(0f, spinSpeed * 4f * deltaTime, 0f, Space.World);
                return;
            }

            model.Rotate(0f, spinSpeed * deltaTime, 0f, Space.World);
            model.localPosition = Vector3.up * (Mathf.Sin(Time.time * 3f + phase) * bobHeight);
        }

        public void Collect()
        {
            if (Collected) return;
            Collected = true;
            Trigger.enabled = false;
            popTime = 0f;
        }

        public void Restore()
        {
            Collected = false;
            popTime = -1f;
            Trigger.enabled = true;
            if (model == null) return;
            model.gameObject.SetActive(true);
            model.localScale = Vector3.one;
            model.localPosition = Vector3.zero;
        }
    }
}
