using System;
using UnityEngine;

namespace TrackSystem
{
    // Полосы дороги: сколько их, какой они ширины и где центр каждой. Полоса 0 крайняя левая.
    [Serializable]
    public sealed class LaneLayout
    {
        [Min(1)] public int count = 3;
        [Min(0.5f)] public float width = 2.5f;

        public int Middle => count / 2;

        public float X(int lane) => (lane - (count - 1) * 0.5f) * width;

        public int Clamp(int lane) => Mathf.Clamp(lane, 0, count - 1);
    }
}
