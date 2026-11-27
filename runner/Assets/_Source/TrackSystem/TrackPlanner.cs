using System.Collections.Generic;
using UnityEngine;

namespace TrackSystem
{
    public enum ObstacleKind
    {
        Hurdle, // низкий барьер: перепрыгнуть
        Gate,   // перекладина над дорогой: проехать подкатом
        Wall,   // стена во всю высоту: уйти на другую полосу
        Train   // длинный состав: уйти на другую полосу, стоит только на крайних полосах
    }

    public readonly struct ObstaclePlacement
    {
        public readonly ObstacleKind Kind;
        public readonly int Lane;
        public readonly float Z;

        public ObstaclePlacement(ObstacleKind kind, int lane, float z)
        {
            Kind = kind;
            Lane = lane;
            Z = z;
        }
    }

    public readonly struct CoinPlacement
    {
        public readonly int Lane;
        public readonly float Z;
        public readonly float Height;

        public CoinPlacement(int lane, float z, float height)
        {
            Lane = lane;
            Z = z;
            Height = height;
        }
    }

    // Правила генерации: какие препятствия встанут в следующем ряду и где лягут монеты.
    // Сам ничего не создаёт на сцене, поэтому проверяется обычными тестами.
    // Честность дороги:
    // - в каждом ряду хотя бы одна полоса проходима: пустая, с барьером или с перекладиной;
    // - составы стоят только на крайних полосах, поэтому средняя полоса между рядами всегда свободна
    //   и через неё можно перейти с левой полосы на правую.
    public sealed class TrackPlanner
    {
        enum Cell { Free, Hurdle, Gate, Wall, Train, Covered }

        readonly LaneLayout lanes;
        readonly TrackSettings track;
        readonly float trainLength;
        readonly float arcHeight;
        readonly Cell[] cells;
        readonly float[] trainEnds;
        readonly List<int> candidates = new List<int>();
        System.Random random = new System.Random(1);
        float previousRowZ;

        public TrackPlanner(LaneLayout lanes, TrackSettings track, float trainLength, float jumpHeight)
        {
            this.lanes = lanes;
            this.track = track;
            this.trainLength = trainLength;
            arcHeight = jumpHeight * 0.8f;
            cells = new Cell[lanes.count];
            trainEnds = new float[lanes.count];
            Reset(1);
        }

        public float NextRowZ { get; private set; }

        public void Reset(int seed)
        {
            random = new System.Random(seed);
            for (int lane = 0; lane < trainEnds.Length; lane++) trainEnds[lane] = float.NegativeInfinity;
            NextRowZ = track.safeStart;
            previousRowZ = 0f;
        }

        // Расстояние до следующего ряда: время на реакцию сокращается с ростом сложности, а метры растут вместе со скоростью.
        public float Gap(float speed, float difficulty)
        {
            float time = Mathf.Lerp(track.startGapTime, track.minGapTime, Mathf.Clamp01(difficulty));
            return Mathf.Max(track.minGap, speed * time);
        }

        // Планирует ряд на NextRowZ и монеты перед ним, затем сдвигает NextRowZ на следующий ряд.
        public void PlanRow(float speed, float difficulty, List<ObstaclePlacement> obstacles, List<CoinPlacement> coins)
        {
            float z = NextRowZ;
            difficulty = Mathf.Clamp01(difficulty);
            FillRow(z, difficulty);
            EnsurePassable();

            for (int lane = 0; lane < cells.Length; lane++)
            {
                switch (cells[lane])
                {
                    case Cell.Hurdle:
                        obstacles.Add(new ObstaclePlacement(ObstacleKind.Hurdle, lane, z));
                        break;
                    case Cell.Gate:
                        obstacles.Add(new ObstaclePlacement(ObstacleKind.Gate, lane, z));
                        break;
                    case Cell.Wall:
                        obstacles.Add(new ObstaclePlacement(ObstacleKind.Wall, lane, z));
                        break;
                    case Cell.Train:
                        obstacles.Add(new ObstaclePlacement(ObstacleKind.Train, lane, z));
                        trainEnds[lane] = z + trainLength;
                        break;
                }
            }

            PlanCoins(z, coins);
            previousRowZ = z;
            NextRowZ = z + Gap(speed, difficulty);
        }

        void FillRow(float z, float difficulty)
        {
            candidates.Clear();
            for (int lane = 0; lane < cells.Length; lane++)
            {
                bool covered = trainEnds[lane] > z;
                cells[lane] = covered ? Cell.Covered : Cell.Free;
                if (!covered) candidates.Add(lane);
            }

            int count = Mathf.Min(ObstacleCount(difficulty), candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int pick = random.Next(candidates.Count);
                int lane = candidates[pick];
                candidates.RemoveAt(pick);
                cells[lane] = PickKind(lane, difficulty);
            }
        }

        // В начале по одному препятствию в ряд, потом всё чаще по два, ближе к максимуму бывают и три.
        int ObstacleCount(float difficulty)
        {
            double roll = random.NextDouble();
            if (difficulty < 0.12f) return 1;
            if (difficulty < 0.45f) return roll < 0.25 + difficulty ? 2 : 1;
            return roll < 0.15 + difficulty * 0.35 ? 3 : 2;
        }

        Cell PickKind(int lane, float difficulty)
        {
            const float Wall = 1f;
            const float Hurdle = 1f;
            float gate = Mathf.Lerp(0.45f, 1f, difficulty);
            float train = lane != lanes.Middle && difficulty >= 0.15f ? Mathf.Lerp(0.35f, 0.9f, difficulty) : 0f;

            double roll = random.NextDouble() * (Wall + Hurdle + gate + train);
            if ((roll -= Wall) < 0) return Cell.Wall;
            if ((roll -= Hurdle) < 0) return Cell.Hurdle;
            if ((roll -= gate) < 0) return Cell.Gate;
            return Cell.Train;
        }

        // Если закрыты все полосы, одна стена или состав становится барьером или перекладиной.
        // Средняя полоса никогда не занята составом, поэтому заменить всегда есть что.
        void EnsurePassable()
        {
            candidates.Clear();
            for (int lane = 0; lane < cells.Length; lane++)
            {
                if (IsPassable(cells[lane])) return;
                if (cells[lane] == Cell.Wall || cells[lane] == Cell.Train) candidates.Add(lane);
            }

            int pick = candidates[random.Next(candidates.Count)];
            cells[pick] = random.NextDouble() < 0.5 ? Cell.Hurdle : Cell.Gate;
        }

        // Монеты идут цепочкой по одной проходимой полосе от прошлого ряда к этому.
        // Над барьером цепочка поднимается дугой прыжка, под перекладиной монеты лежат низко, на пустой полосе цепочка проходит ряд насквозь.
        void PlanCoins(float z, List<CoinPlacement> coins)
        {
            if (random.NextDouble() >= track.coinChance) return;
            float start = previousRowZ + 3f;

            candidates.Clear();
            for (int lane = 0; lane < cells.Length; lane++)
            {
                if (IsPassable(cells[lane]) && trainEnds[lane] <= start) candidates.Add(lane);
            }
            if (candidates.Count == 0) return;

            int coinLane = candidates[random.Next(candidates.Count)];
            Cell cell = cells[coinLane];
            float end = cell == Cell.Free ? z + 3f : z - 4.5f;
            for (float coinZ = start; coinZ <= end; coinZ += track.coinSpacing)
            {
                coins.Add(new CoinPlacement(coinLane, coinZ, track.coinHeight));
            }

            if (cell == Cell.Hurdle)
            {
                for (int i = -2; i <= 2; i++)
                {
                    float lift = 1f - Mathf.Abs(i) / 3f;
                    coins.Add(new CoinPlacement(coinLane, z + 0.2f + i * 1.4f, track.coinHeight + arcHeight * lift));
                }
            }
            else if (cell == Cell.Gate)
            {
                for (int i = -1; i <= 1; i++)
                {
                    coins.Add(new CoinPlacement(coinLane, z + 0.15f + i * 1.2f, 0.45f));
                }
            }
        }

        static bool IsPassable(Cell cell) => cell == Cell.Free || cell == Cell.Hurdle || cell == Cell.Gate;
    }
}
