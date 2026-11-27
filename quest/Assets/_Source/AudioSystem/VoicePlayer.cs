using UnityEngine;

namespace AudioSystem
{
    // Озвучка реплик. Файл ищется по id узла сюжета в Resources/Voice, например Resources/Voice/h02.
    // Если файла нет, реплика просто идёт текстом: озвучку можно добавлять постепенно.
    public sealed class VoicePlayer : MonoBehaviour
    {
        [SerializeField] AudioSource source;

        // Длина клипа в секундах, 0 если озвучки нет.
        public float Play(string lineId)
        {
            Stop();
            if (source == null || string.IsNullOrEmpty(lineId)) return 0f;
            var clip = Resources.Load<AudioClip>("Voice/" + lineId);
            if (clip == null) return 0f;
            source.clip = clip;
            source.Play();
            return clip.length;
        }

        public void Stop()
        {
            if (source != null && source.isPlaying) source.Stop();
        }
    }
}
