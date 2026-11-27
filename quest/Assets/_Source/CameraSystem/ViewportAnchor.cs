using UnityEngine;

namespace CameraSystem
{
    // Держит дочерний объект камеры в одной точке экрана и одного экранного размера, как бы ни менялся угол обзора.
    // Так фонарь Фитиль висит у края кадра и не раздувается на крупных планах. Работает после ShotCamera.
    [DefaultExecutionOrder(100)]
    public sealed class ViewportAnchor : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] Vector2 viewport = new Vector2(0.075f, 0.57f);
        [SerializeField] float distance = 1f;
        // Доля высоты экрана, которую занимает объект.
        [SerializeField] float screenHeight = 0.14f;
        // Высота модели в метрах при масштабе 1.
        [SerializeField] float modelHeight = 0.26f;
        [SerializeField] float bob = 0.025f;

        void LateUpdate()
        {
            if (view == null) return;
            float halfHeight = distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * view.aspect;
            float x = (viewport.x * 2f - 1f) * halfWidth;
            float y = (viewport.y * 2f - 1f + Mathf.Sin(Time.time * 1.3f) * bob) * halfHeight;
            transform.localPosition = new Vector3(x, y, distance);
            transform.localScale = Vector3.one * (screenHeight * 2f * halfHeight / modelHeight);
        }
    }
}
