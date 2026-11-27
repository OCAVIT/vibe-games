using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    // Музыка и фоновый звук локации. Новый трек плавно сменяет старый, тот же трек просто продолжает играть.
    // Пока звучит голос, музыка и фон отходят на второй план.
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] AudioClip[] tracks = new AudioClip[0];
        [SerializeField] AudioClip[] beds = new AudioClip[0];
        [SerializeField] VoicePlayer voice;
        [SerializeField] float musicVolume = 0.3f;
        [SerializeField] float ambienceVolume = 0.5f;
        [SerializeField] float musicUnderVoice = 0.45f;
        [SerializeField] float ambienceUnderVoice = 0.75f;

        sealed class Layer
        {
            public AudioSource Current;
            public AudioSource Previous;
            public float Fade = 1f;
            public float Duration = 1f;
            public float Duck = 1f;
        }

        readonly Dictionary<string, AudioClip> byId = new Dictionary<string, AudioClip>();
        Layer music;
        Layer ambience;

        void Awake()
        {
            foreach (AudioClip clip in tracks) if (clip != null) byId[clip.name] = clip;
            foreach (AudioClip clip in beds) if (clip != null) byId[clip.name] = clip;
            music = new Layer { Current = MakeSource(), Previous = MakeSource() };
            ambience = new Layer { Current = MakeSource(), Previous = MakeSource() };
        }

        public bool Has(string id) => !string.IsNullOrEmpty(id) && byId.ContainsKey(id);

        // Пустой id: тишина.
        public void PlayMusic(string id, float fade = 2f) => Switch(music, id, fade);

        public void PlayAmbience(string id, float fade = 2f) => Switch(ambience, id, fade);

        void Switch(Layer layer, string id, float fade)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(id)) byId.TryGetValue(id, out clip);
            if (layer.Current.clip == clip && (clip == null || layer.Current.isPlaying)) return;
            (layer.Previous, layer.Current) = (layer.Current, layer.Previous);
            layer.Current.Stop();
            layer.Current.clip = clip;
            layer.Current.volume = 0f;
            if (clip != null) layer.Current.Play();
            layer.Fade = 0f;
            layer.Duration = Mathf.Max(0.05f, fade);
        }

        void Update()
        {
            bool speaking = voice != null && voice.Speaking;
            Blend(music, musicVolume, speaking ? musicUnderVoice : 1f);
            Blend(ambience, ambienceVolume, speaking ? ambienceUnderVoice : 1f);
        }

        void Blend(Layer layer, float volume, float duckTarget)
        {
            float dt = Time.unscaledDeltaTime;
            layer.Fade = Mathf.MoveTowards(layer.Fade, 1f, dt / layer.Duration);
            layer.Duck = Mathf.MoveTowards(layer.Duck, duckTarget, dt * (duckTarget < layer.Duck ? 3f : 0.8f));
            float level = volume * layer.Duck;
            layer.Current.volume = level * Mathf.SmoothStep(0f, 1f, layer.Fade);
            layer.Previous.volume = level * (1f - Mathf.SmoothStep(0f, 1f, layer.Fade));
            if (layer.Fade >= 1f && layer.Previous.isPlaying) layer.Previous.Stop();
        }

        AudioSource MakeSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }
    }
}
