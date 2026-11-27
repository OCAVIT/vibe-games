using UnityEngine;

namespace LocationSystem
{
    // Событие локации по сигналу из сюжета (поле cue узла): включить и выключить объекты, зажечь или погасить огни,
    // перенести предмет по дуге, например уронить ключ. При перезапуске истории всё возвращается как было.
    public sealed class Cue : MonoBehaviour
    {
        [SerializeField] string id;
        [SerializeField] GameObject[] enable = new GameObject[0];
        [SerializeField] GameObject[] disable = new GameObject[0];
        [SerializeField] Flame[] ignite = new Flame[0];
        [SerializeField] Flame[] extinguish = new Flame[0];
        [SerializeField] Transform mover;
        [SerializeField] Transform moveTarget;
        [SerializeField] float moveTime = 0.8f;

        bool[] enableStart;
        bool[] disableStart;
        Vector3 moverHome;
        Quaternion moverHomeRotation;
        Vector3 moveFrom;
        Quaternion moveFromRotation;
        float move = -1f;
        bool captured;

        public string Id => id;

        void Capture()
        {
            if (captured) return;
            captured = true;
            enableStart = new bool[enable.Length];
            for (int i = 0; i < enable.Length; i++) enableStart[i] = enable[i] != null && enable[i].activeSelf;
            disableStart = new bool[disable.Length];
            for (int i = 0; i < disable.Length; i++) disableStart[i] = disable[i] != null && disable[i].activeSelf;
            if (mover != null)
            {
                moverHome = mover.localPosition;
                moverHomeRotation = mover.localRotation;
            }
        }

        public void Play()
        {
            Capture();
            foreach (GameObject target in enable) if (target != null) target.SetActive(true);
            foreach (GameObject target in disable) if (target != null) target.SetActive(false);
            foreach (Flame flame in ignite) if (flame != null) flame.Ignite();
            foreach (Flame flame in extinguish) if (flame != null) flame.Extinguish();
            if (mover != null && moveTarget != null)
            {
                moveFrom = mover.position;
                moveFromRotation = mover.rotation;
                move = 0f;
            }
        }

        public void ResetState()
        {
            Capture();
            for (int i = 0; i < enable.Length; i++) if (enable[i] != null) enable[i].SetActive(enableStart[i]);
            for (int i = 0; i < disable.Length; i++) if (disable[i] != null) disable[i].SetActive(disableStart[i]);
            if (mover != null)
            {
                mover.localPosition = moverHome;
                mover.localRotation = moverHomeRotation;
            }
            move = -1f;
        }

        void Update()
        {
            if (move < 0f || mover == null || moveTarget == null) return;
            move = Mathf.Min(1f, move + Time.deltaTime / moveTime);
            float k = Mathf.SmoothStep(0f, 1f, move);
            mover.position = Vector3.Lerp(moveFrom, moveTarget.position, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.5f);
            mover.rotation = Quaternion.Slerp(moveFromRotation, moveTarget.rotation, k);
            if (move >= 1f) move = -1f;
        }
    }
}
