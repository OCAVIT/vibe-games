using System.Collections.Generic;
using UnityEngine;

namespace TrackSystem
{
    // Строит дорогу перед бегуном и убирает её позади: куски дороги, препятствия по плану TrackPlanner и монеты.
    public sealed class TrackGenerator : MonoBehaviour
    {
        [SerializeField] TrackSegment segmentPrefab;
        [SerializeField] Obstacle hurdlePrefab;
        [SerializeField] Obstacle gatePrefab;
        [SerializeField] Obstacle wallPrefab;
        [SerializeField] Obstacle trainPrefab;
        [SerializeField] Coin coinPrefab;

        struct Spawned
        {
            public GameObject Prefab;
            public GameObject Item;
            public float EndZ;
        }

        readonly List<Spawned> active = new List<Spawned>();
        readonly List<ObstaclePlacement> plannedObstacles = new List<ObstaclePlacement>();
        readonly List<CoinPlacement> plannedCoins = new List<CoinPlacement>();
        LaneLayout lanes;
        TrackSettings track;
        TrackPlanner planner;
        ObjectPool pool;
        float nextSegmentZ;

        public int ActiveCount => active.Count;

        public void Init(LaneLayout laneLayout, TrackSettings trackSettings, float jumpHeight)
        {
            lanes = laneLayout;
            track = trackSettings;
            planner = new TrackPlanner(lanes, track, trainPrefab.Length, jumpHeight);
            pool = new ObjectPool(transform);
        }

        // Убирает всё в пул и строит дорогу заново от начала.
        public void ResetTrack(int seed, float speed)
        {
            foreach (Spawned spawned in active) pool.Release(spawned.Prefab, spawned.Item);
            active.Clear();
            planner.Reset(seed);
            nextSegmentZ = -segmentPrefab.Length;
            Tick(0f, speed, 0f);
        }

        public void Tick(float playerZ, float speed, float difficulty)
        {
            float horizon = playerZ + track.spawnAhead;
            while (nextSegmentZ < horizon)
            {
                Spawn(segmentPrefab.gameObject, new Vector3(0f, 0f, nextSegmentZ), nextSegmentZ + segmentPrefab.Length);
                nextSegmentZ += segmentPrefab.Length;
            }

            while (planner.NextRowZ < horizon)
            {
                plannedObstacles.Clear();
                plannedCoins.Clear();
                planner.PlanRow(speed, difficulty, plannedObstacles, plannedCoins);
                foreach (ObstaclePlacement placement in plannedObstacles)
                {
                    Obstacle prefab = PrefabFor(placement.Kind);
                    Spawn(prefab.gameObject, new Vector3(lanes.X(placement.Lane), 0f, placement.Z), placement.Z + prefab.Length);
                }
                foreach (CoinPlacement coin in plannedCoins)
                {
                    Spawn(coinPrefab.gameObject, new Vector3(lanes.X(coin.Lane), coin.Height, coin.Z), coin.Z + 0.5f);
                }
            }

            float behind = playerZ - track.despawnBehind;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].EndZ >= behind) continue;
                pool.Release(active[i].Prefab, active[i].Item);
                int last = active.Count - 1;
                active[i] = active[last];
                active.RemoveAt(last);
            }
        }

        void Spawn(GameObject prefab, Vector3 position, float endZ)
        {
            active.Add(new Spawned { Prefab = prefab, Item = pool.Get(prefab, position), EndZ = endZ });
        }

        Obstacle PrefabFor(ObstacleKind kind)
        {
            return kind switch
            {
                ObstacleKind.Hurdle => hurdlePrefab,
                ObstacleKind.Gate => gatePrefab,
                ObstacleKind.Wall => wallPrefab,
                _ => trainPrefab
            };
        }
    }
}
