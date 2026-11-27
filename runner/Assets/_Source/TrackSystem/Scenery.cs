using UnityEngine;

namespace TrackSystem
{
    // Объект окружения: дом, фонарь, дерево, арка над дорогой. Столкновений с ним нет.
    // Модель смотрит фасадом на +Z, опорная точка внизу по центру фасада.
    // Генератор разворачивает объект фасадом к дороге, и тогда Length становится его длиной вдоль дороги.
    public sealed class Scenery : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] float length = 8f;

        public float Length => length;
    }
}
