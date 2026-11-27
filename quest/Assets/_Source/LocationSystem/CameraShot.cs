using UnityEngine;

namespace LocationSystem
{
    // Ракурс камеры в локации: положение и поворот объекта плюс угол обзора.
    public sealed class CameraShot : MonoBehaviour
    {
        [SerializeField] float fov = 45f;

        public float Fov => fov;
    }
}
