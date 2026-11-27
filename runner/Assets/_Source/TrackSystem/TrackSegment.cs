using UnityEngine;

namespace TrackSystem
{
    // Кусок дороги с обочинами и домами по сторонам. Опорная точка в начале куска, он тянется на Length вперёд.
    public sealed class TrackSegment : MonoBehaviour
    {
        [SerializeField, Min(1f)] float length = 30f;

        public float Length => length;
    }
}
