using UnityEngine;

namespace LocationSystem
{
    // Живой огонь: свеча, факел или лампа. Разгорается и гаснет плавно, а пока горит, слегка дрожит.
    public sealed class Flame : MonoBehaviour
    {
        [SerializeField] Light glow;
        [SerializeField] Transform fire;
        [SerializeField] bool startsLit = true;
        [SerializeField] float intensity = 1.5f;

        bool lit;
        float level;
        float seed;
        Vector3 fireScale = Vector3.one;
        bool ready;

        public bool Lit => lit;

        void Awake() => Prepare();

        void Prepare()
        {
            if (ready) return;
            ready = true;
            seed = Random.value * 100f;
            if (fire != null) fireScale = fire.localScale;
            ResetState();
        }

        public void Ignite()
        {
            Prepare();
            lit = true;
        }

        public void Extinguish()
        {
            Prepare();
            lit = false;
        }

        public void ResetState()
        {
            if (!ready)
            {
                Prepare();
                return;
            }
            lit = startsLit;
            level = lit ? 1f : 0f;
            Apply(1f);
        }

        void Update()
        {
            level = Mathf.MoveTowards(level, lit ? 1f : 0f, Time.deltaTime * (lit ? 2.2f : 3.5f));
            Apply(0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 7f, seed));
        }

        void Apply(float flicker)
        {
            if (glow != null)
            {
                glow.intensity = intensity * level * flicker;
                glow.enabled = level > 0.001f;
            }
            if (fire != null)
            {
                fire.gameObject.SetActive(level > 0.01f);
                fire.localScale = fireScale * (level * (0.92f + 0.08f * flicker));
            }
        }
    }
}
