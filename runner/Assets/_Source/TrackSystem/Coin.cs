using UnityEngine;

namespace TrackSystem
{
    // Монета: крутится на месте, после сбора прячется до возвращения в пул.
    [RequireComponent(typeof(SphereCollider))]
    public sealed class Coin : MonoBehaviour
    {
        [SerializeField] Transform model;
        [SerializeField] float spinSpeed = 200f;

        Collider trigger;

        public bool Collected { get; private set; }

        Collider Trigger => trigger != null ? trigger : trigger = GetComponent<Collider>();

        void OnEnable() => Restore();

        void Update()
        {
            if (model != null) model.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        }

        public void Collect()
        {
            if (Collected) return;
            Collected = true;
            Trigger.enabled = false;
            if (model != null) model.gameObject.SetActive(false);
        }

        public void Restore()
        {
            Collected = false;
            Trigger.enabled = true;
            if (model != null) model.gameObject.SetActive(true);
        }
    }
}
