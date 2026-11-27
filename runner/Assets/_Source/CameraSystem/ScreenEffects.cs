using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CameraSystem
{
    // Пост-обработка, которая отзывается на игру:
    // - с ростом скорости чуть сильнее хроматическая аберрация, бочка линзы и виньетка, мир будто несётся на камеру;
    // - при ударе короткий всплеск аберрации, искажения и виньетки;
    // - на экране итога мир немного выцветает, и карточка итога читается лучше.
    // Меняет копию профиля (volume.profile), сам ассет профиля остаётся прежним.
    public sealed class ScreenEffects : MonoBehaviour
    {
        [SerializeField] Volume volume;
        [SerializeField] float maxAberration = 0.3f;
        [SerializeField] float maxDistortion = -0.14f;
        [SerializeField] float maxExtraVignette = 0.08f;
        [SerializeField] float resultSaturation = -40f;

        ChromaticAberration aberration;
        LensDistortion distortion;
        Vignette vignette;
        ColorAdjustments colors;
        float baseAberration;
        float baseDistortion;
        float baseVignette;
        float baseSaturation;
        float speedTarget;
        float speed;
        float pulse;
        float dim;
        float dimTarget;

        void Awake()
        {
            if (volume == null) return;
            VolumeProfile profile = volume.profile;
            if (profile.TryGet(out aberration)) baseAberration = aberration.intensity.value;
            if (profile.TryGet(out distortion)) baseDistortion = distortion.intensity.value;
            if (profile.TryGet(out vignette)) baseVignette = vignette.intensity.value;
            if (profile.TryGet(out colors)) baseSaturation = colors.saturation.value;
        }

        public void SetSpeed01(float value) => speedTarget = Mathf.Clamp01(value);

        public void Hit() => pulse = 1f;

        public void Dim(bool on) => dimTarget = on ? 1f : 0f;

        public void ResetRun()
        {
            speedTarget = speed = pulse = 0f;
            dimTarget = 0f;
        }

        void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            speed = Mathf.MoveTowards(speed, speedTarget, deltaTime * 0.6f);
            pulse = Mathf.MoveTowards(pulse, 0f, deltaTime * 2.2f);
            dim = Mathf.MoveTowards(dim, dimTarget, deltaTime * 1.2f);

            // Квадрат скорости: эффекты почти не видны в начале и проявляются к максимуму.
            float fast = speed * speed;
            float hit = pulse * pulse;
            if (aberration != null) aberration.intensity.value = Mathf.Clamp01(baseAberration + maxAberration * fast + 0.6f * hit);
            if (distortion != null) distortion.intensity.value = Mathf.Clamp(baseDistortion + maxDistortion * fast - 0.25f * hit, -1f, 1f);
            if (vignette != null) vignette.intensity.value = Mathf.Clamp01(baseVignette + maxExtraVignette * fast + 0.15f * hit);
            if (colors != null) colors.saturation.value = baseSaturation + resultSaturation * dim;
        }
    }
}
