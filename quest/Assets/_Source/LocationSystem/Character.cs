using UnityEngine;

namespace LocationSystem
{
    // Персонаж сцены. Пока говорит, покачивается и кивает, в остальное время дышит.
    // Анимация процедурная и двигает только дочерний Model, поэтому модель из Blockbench встаёт на место заглушки без настройки.
    public sealed class Character : MonoBehaviour
    {
        [SerializeField] string id;
        [SerializeField] Transform body;
        [SerializeField] Light glow;
        [SerializeField] bool startsHidden;

        Vector3 basePosition;
        Quaternion baseRotation;
        float baseGlow;
        float talkUntil;
        float talk;
        float recoil;
        float seed;
        bool ready;

        public string Id => id;

        void Awake() => Prepare();

        void Prepare()
        {
            if (ready || body == null) return;
            ready = true;
            basePosition = body.localPosition;
            baseRotation = body.localRotation;
            if (glow != null) baseGlow = glow.intensity;
            seed = Random.value * 10f;
        }

        public void ResetPresence()
        {
            talkUntil = 0f;
            recoil = 0f;
            gameObject.SetActive(!startsHidden);
        }

        public void Show() => gameObject.SetActive(true);

        public void Talk(float seconds) => talkUntil = Time.time + seconds;

        // Отшатнуться от удара заклинанием.
        public void Recoil() => recoil = 1f;

        void Update()
        {
            Prepare();
            if (body == null) return;
            float time = Time.time + seed;
            talk = Mathf.MoveTowards(talk, Time.time < talkUntil ? 1f : 0f, Time.deltaTime * 4f);
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 1.6f);

            float breathe = Mathf.Sin(time * 1.7f) * 0.012f;
            float bounce = Mathf.Abs(Mathf.Sin(Time.time * 8.5f)) * 0.025f * talk;
            float nod = Mathf.Sin(Time.time * 5.2f) * 3f * talk;
            float sway = Mathf.Sin(time * 0.6f) * 2.5f;
            float lean = -recoil * recoil * 18f;
            body.localPosition = basePosition + new Vector3(0f, breathe + bounce, -recoil * 0.35f);
            body.localRotation = baseRotation * Quaternion.Euler(nod + lean, sway, Mathf.Sin(Time.time * 3.1f) * 1.5f * talk);
            if (glow != null) glow.intensity = baseGlow * (1f + 0.6f * talk * (0.7f + 0.3f * Mathf.Sin(Time.time * 11f)));
        }
    }
}
