using System.Collections.Generic;
using UnityEngine;

namespace TrackSystem
{
    // Строит дорогу перед бегуном и убирает её позади:
    // - куски дороги;
    // - препятствия и монеты по плану TrackPlanner;
    // - окружение по сторонам: дома без повторов подряд, фонари, деревья, иногда арка над дорогой.
    public sealed class TrackGenerator : MonoBehaviour
    {
        [Header("Дорога")]
        [SerializeField] TrackSegment segmentPrefab;
        [SerializeField] Obstacle hurdlePrefab;
        [SerializeField] Obstacle gatePrefab;
        [SerializeField] Obstacle wallPrefab;
        [SerializeField] Obstacle trainPrefab;
        [SerializeField] Coin coinPrefab;

        [Header("Окружение")]
        [SerializeField] Scenery[] buildingPrefabs;
        [SerializeField] Scenery lampPrefab;
        [SerializeField] Scenery treePrefab;
        [SerializeField] Scenery archPrefab;
        [Tooltip("Расстояние от середины дороги до фасадов домов, м")]
        [SerializeField] float buildingSetback = 9.4f;
        [SerializeField] float lampOffset = 5.0f;
        [SerializeField] float treeOffset = 6.9f;

        // Позади старта дорога тоже нужна: на заставке камера смотрит на бегуна спереди.
        const float BackdropLength = 90f;

        struct Spawned
        {
            public GameObject Prefab;
            public GameObject Item;
            public float EndZ;
        }

        readonly List<Spawned> active = new List<Spawned>();
        readonly List<ObstaclePlacement> plannedObstacles = new List<ObstaclePlacement>();
        readonly List<CoinPlacement> plannedCoins = new List<CoinPlacement>();
        readonly float[] buildingCursor = new float[2];
        readonly float[] lampCursor = new float[2];
        readonly int[] lastBuilding = new int[2];
        LaneLayout lanes;
        TrackSettings track;
        TrackPlanner planner;
        ObjectPool pool;
        System.Random scenery = new System.Random(1);
        float nextSegmentZ;
        float archCursor;

        public int ActiveCount => active.Count;
        public TrackPlanner Planner => planner;

        public void Init(LaneLayout laneLayout, TrackSettings trackSettings, float jumpHeight, float jumpDuration)
        {
            lanes = laneLayout;
            track = trackSettings;
            planner = new TrackPlanner(lanes, track, kind => PrefabFor(kind).Length, jumpHeight, jumpDuration);
            pool = new ObjectPool(transform);
        }

        // Убирает всё в пул и строит дорогу заново от начала.
        public void ResetTrack(int seed, float speed)
        {
            foreach (Spawned spawned in active) pool.Release(spawned.Prefab, spawned.Item);
            active.Clear();
            planner.Reset(seed);
            scenery = new System.Random(seed ^ 0x5bd1e995);
            nextSegmentZ = -BackdropLength;
            for (int side = 0; side < 2; side++)
            {
                buildingCursor[side] = -BackdropLength;
                lampCursor[side] = -BackdropLength + side * 7f;
                lastBuilding[side] = -1;
            }
            archCursor = 60f + (float)scenery.NextDouble() * 80f;
            Build(0f, speed, 0f);
        }

        public void Tick(float playerZ, float speed, float difficulty)
        {
            Build(playerZ, speed, difficulty);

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

        void Build(float playerZ, float speed, float difficulty)
        {
            float horizon = playerZ + track.spawnAhead;
            while (nextSegmentZ < horizon)
            {
                Spawn(segmentPrefab.gameObject, new Vector3(0f, 0f, nextSegmentZ), Quaternion.identity, nextSegmentZ + segmentPrefab.Length);
                nextSegmentZ += segmentPrefab.Length;
            }

            while (planner.NextZ < horizon)
            {
                plannedObstacles.Clear();
                plannedCoins.Clear();
                planner.PlanNext(speed, difficulty, plannedObstacles, plannedCoins);
                foreach (ObstaclePlacement placement in plannedObstacles)
                {
                    Obstacle prefab = PrefabFor(placement.Kind);
                    Spawn(prefab.gameObject, new Vector3(lanes.X(placement.Lane), 0f, placement.Z), Quaternion.identity,
                        placement.Z + prefab.Length);
                }
                foreach (CoinPlacement coin in plannedCoins)
                {
                    Spawn(coinPrefab.gameObject, new Vector3(coin.X, coin.Height, coin.Z), Quaternion.identity, coin.Z + 0.5f);
                }
            }

            BuildScenery(horizon + 20f);
        }

        void BuildScenery(float horizon)
        {
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                // Фасад смотрит на +Z модели: слева его разворачивает к дороге поворот на +90, справа на -90.
                Quaternion facing = Quaternion.Euler(0f, sign < 0f ? 90f : -90f, 0f);

                if (buildingPrefabs != null && buildingPrefabs.Length > 0)
                {
                    while (buildingCursor[side] < horizon)
                    {
                        int pick = PickBuilding(lastBuilding[side]);
                        lastBuilding[side] = pick;
                        Scenery building = buildingPrefabs[pick];
                        float center = buildingCursor[side] + building.Length * 0.5f;
                        float setback = buildingSetback + (float)scenery.NextDouble() * 1.2f;
                        Spawn(building.gameObject, new Vector3(sign * setback, 0f, center), facing, center + building.Length * 0.5f);
                        // Обычно дома стоят почти вплотную, иногда между ними переулок.
                        float gap = scenery.NextDouble() < 0.22 ? 3f + (float)scenery.NextDouble() * 4f : 0.4f + (float)scenery.NextDouble();
                        buildingCursor[side] += building.Length + gap;
                    }
                }

                while (lampCursor[side] < horizon)
                {
                    float z = lampCursor[side];
                    if (lampPrefab != null) Spawn(lampPrefab.gameObject, new Vector3(sign * lampOffset, 0f, z), facing, z + 1f);
                    float treeZ = z + 5f + (float)scenery.NextDouble() * 4f;
                    // Возле старта деревьев нет: на заставке они вставали бы прямо за бегуном.
                    bool nearStart = Mathf.Abs(treeZ) < 16f;
                    if (treePrefab != null && !nearStart && scenery.NextDouble() < 0.55)
                    {
                        Quaternion turn = Quaternion.Euler(0f, (float)scenery.NextDouble() * 360f, 0f);
                        Spawn(treePrefab.gameObject, new Vector3(sign * treeOffset, 0f, treeZ), turn, treeZ + 1.5f);
                    }
                    lampCursor[side] += 13f + (float)scenery.NextDouble() * 3f;
                }
            }

            while (archPrefab != null && archCursor < horizon)
            {
                Spawn(archPrefab.gameObject, new Vector3(0f, 0f, archCursor), Quaternion.identity, archCursor + archPrefab.Length);
                archCursor += 170f + (float)scenery.NextDouble() * 130f;
            }
        }

        int PickBuilding(int last)
        {
            int count = buildingPrefabs.Length;
            int pick = scenery.Next(count);
            if (pick == last && count > 1) pick = (pick + 1 + scenery.Next(count - 1)) % count;
            return pick;
        }

        void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float endZ)
        {
            active.Add(new Spawned { Prefab = prefab, Item = pool.Get(prefab, position, rotation), EndZ = endZ });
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
