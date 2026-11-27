using UnityEngine;

namespace TrackSystem
{
    // Препятствие на дороге. Хитбокс задаёт BoxCollider на этом же объекте, внешний вид лежит в дочернем Model.
    // Опорная точка у переднего края: препятствие занимает дорогу от своего Z до Z + Length.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Obstacle : MonoBehaviour
    {
        [SerializeField] ObstacleKind kind;
        [SerializeField, Min(0.1f)] float length = 1f;

        public ObstacleKind Kind => kind;
        public float Length => length;
    }
}
