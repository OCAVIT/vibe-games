using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    // Озвучка реплик. Клип называется по id узла сюжета (h02, p08...), сборщик сцены кладёт сюда всю папку Audio/Voice.
    // Если клипа нет, реплика просто идёт текстом: озвучку можно добавлять постепенно.
    public sealed class VoicePlayer : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip[] lines = new AudioClip[0];

        Dictionary<string, AudioClip> byId;

        // Голос звучит прямо сейчас: музыка в это время тише.
        public bool Speaking => source != null && source.isPlaying;

        // Длина клипа в секундах, 0 если озвучки нет.
        public float Play(string lineId)
        {
            Stop();
            if (source == null || string.IsNullOrEmpty(lineId)) return 0f;
            if (byId == null)
            {
                byId = new Dictionary<string, AudioClip>();
                foreach (AudioClip clip in lines) if (clip != null) byId[clip.name] = clip;
            }
            if (!byId.TryGetValue(lineId, out AudioClip line)) return 0f;
            source.clip = line;
            source.Play();
            return line.length;
        }

        public void Stop()
        {
            if (source != null && source.isPlaying) source.Stop();
        }
    }
}
