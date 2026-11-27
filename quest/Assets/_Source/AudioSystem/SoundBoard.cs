using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    // Звуковые эффекты по имени: «candle_ignite», «duel_hit» и так далее. Сборщик сцены кладёт сюда папку Audio/Sfx.
    // Варианты одного звука лежат как candle_ignite_1, candle_ignite_2: играет случайный, но не тот же, что в прошлый раз.
    // Звуки интерфейса слышны и на паузе, остальные на паузе замолкают вместе со всей игрой.
    public sealed class SoundBoard : MonoBehaviour
    {
        [SerializeField] AudioClip[] clips = new AudioClip[0];
        [SerializeField] float volume = 0.85f;
        [SerializeField] int channels = 10;

        readonly Dictionary<string, List<AudioClip>> bank = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
        AudioSource[] pool;
        AudioSource ui;
        AudioSource loop;
        float loopTarget;
        int next;

        void Awake()
        {
            foreach (AudioClip clip in clips)
            {
                if (clip == null) continue;
                string id = BaseName(clip.name);
                if (!bank.TryGetValue(id, out List<AudioClip> variants)) bank[id] = variants = new List<AudioClip>();
                variants.Add(clip);
            }
            pool = new AudioSource[channels];
            for (int i = 0; i < channels; i++) pool[i] = MakeSource();
            ui = MakeSource();
            ui.ignoreListenerPause = true;
            loop = MakeSource();
            loop.loop = true;
        }

        public bool Has(string id) => !string.IsNullOrEmpty(id) && bank.ContainsKey(id);

        public void Play(string id, float gain = 1f, float pitchSpread = 0.04f)
        {
            AudioClip clip = Pick(id);
            if (clip == null) return;
            AudioSource source = pool[next];
            next = (next + 1) % pool.Length;
            source.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            source.PlayOneShot(clip, volume * gain);
        }

        // Звук интерфейса: кнопки, выбор, меню паузы.
        public void PlayUi(string id, float gain = 1f)
        {
            AudioClip clip = Pick(id);
            if (clip != null) ui.PlayOneShot(clip, volume * gain);
        }

        // Зацикленный звук, например мерцание, пока игрок рисует знак. Включается и гаснет плавно.
        public void SetLoop(string id, bool on, float gain = 1f)
        {
            if (on && loop.clip == null)
            {
                AudioClip clip = Pick(id);
                if (clip == null) return;
                loop.clip = clip;
                loop.volume = 0f;
                loop.Play();
            }
            loopTarget = on ? volume * gain : 0f;
        }

        void Update()
        {
            if (loop == null || loop.clip == null) return;
            loop.volume = Mathf.MoveTowards(loop.volume, loopTarget, Time.unscaledDeltaTime * 4f);
            if (loopTarget <= 0f && loop.volume <= 0f)
            {
                loop.Stop();
                loop.clip = null;
            }
        }

        AudioClip Pick(string id)
        {
            if (string.IsNullOrEmpty(id) || !bank.TryGetValue(id, out List<AudioClip> variants) || variants.Count == 0) return null;
            int index = 0;
            if (variants.Count > 1)
            {
                lastPick.TryGetValue(id, out int last);
                index = Random.Range(0, variants.Count - 1);
                if (index >= last) index++;
            }
            lastPick[id] = index;
            return variants[index];
        }

        AudioSource MakeSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        // candle_ignite_2 → candle_ignite, cast_light → cast_light.
        static string BaseName(string name)
        {
            int cut = name.LastIndexOf('_');
            if (cut <= 0 || cut == name.Length - 1) return name;
            for (int i = cut + 1; i < name.Length; i++)
            {
                if (!char.IsDigit(name[i])) return name;
            }
            return name.Substring(0, cut);
        }
    }
}
