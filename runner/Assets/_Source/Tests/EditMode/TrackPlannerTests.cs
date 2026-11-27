using System.Collections.Generic;
using NUnit.Framework;
using TrackSystem;

namespace RunnerTests.EditMode
{
    // Правила генерации дороги: тысячи рядов на разной сложности, и ни один не должен быть непроходимым.
    public sealed class TrackPlannerTests
    {
        const float TrainLength = 24f;
        const float WallDepth = 1f;

        LaneLayout lanes;
        TrackSettings track;
        TrackPlanner planner;

        [SetUp]
        public void SetUp()
        {
            lanes = new LaneLayout();
            track = new TrackSettings();
            planner = new TrackPlanner(lanes, track, TrainLength, 1.5f);
        }

        [Test]
        public void FirstRowStandsAfterTheSafeRunway()
        {
            planner.Reset(42);
            Assert.AreEqual(track.safeStart, planner.NextRowZ);
        }

        [Test]
        public void EveryRowLeavesAPassableLane([Values(1, 2, 3, 4, 5)] int seed)
        {
            planner.Reset(seed);
            var random = new System.Random(seed);
            var trains = new List<ObstaclePlacement>();
            var obstacles = new List<ObstaclePlacement>();
            var coins = new List<CoinPlacement>();

            for (int row = 0; row < 3000; row++)
            {
                obstacles.Clear();
                coins.Clear();
                float z = planner.NextRowZ;
                float difficulty = (float)random.NextDouble();
                planner.PlanRow(11f + 13f * difficulty, difficulty, obstacles, coins);

                var blocked = new bool[lanes.count];
                foreach (ObstaclePlacement train in trains)
                {
                    if (train.Z < z && train.Z + TrainLength > z) blocked[train.Lane] = true;
                }

                foreach (ObstaclePlacement obstacle in obstacles)
                {
                    Assert.AreEqual(z, obstacle.Z, "Все препятствия ряда стоят на одной линии");
                    Assert.IsFalse(blocked[obstacle.Lane], $"Ряд {row}: препятствие на полосе, которую ещё занимает состав");
                    if (obstacle.Kind == ObstacleKind.Wall || obstacle.Kind == ObstacleKind.Train) blocked[obstacle.Lane] = true;
                    if (obstacle.Kind != ObstacleKind.Train) continue;
                    Assert.AreNotEqual(lanes.Middle, obstacle.Lane, "Составы стоят только на крайних полосах");
                    trains.Add(obstacle);
                }

                Assert.Contains(false, blocked, $"Ряд {row} на {z:0} м закрыт полностью");
            }
        }

        [Test]
        public void CoinsNeverLieInsideWallsOrTrains([Values(7, 8, 9)] int seed)
        {
            planner.Reset(seed);
            var random = new System.Random(seed);
            var allObstacles = new List<ObstaclePlacement>();
            var allCoins = new List<CoinPlacement>();
            var obstacles = new List<ObstaclePlacement>();
            var coins = new List<CoinPlacement>();
            for (int row = 0; row < 1500; row++)
            {
                obstacles.Clear();
                coins.Clear();
                float difficulty = (float)random.NextDouble();
                planner.PlanRow(11f + 13f * difficulty, difficulty, obstacles, coins);
                allObstacles.AddRange(obstacles);
                allCoins.AddRange(coins);
            }

            Assert.Greater(allCoins.Count, 1000, "Монеты должны появляться регулярно");
            foreach (CoinPlacement coin in allCoins)
            {
                foreach (ObstaclePlacement obstacle in allObstacles)
                {
                    if (obstacle.Lane != coin.Lane) continue;
                    if (obstacle.Kind == ObstacleKind.Wall || obstacle.Kind == ObstacleKind.Train)
                    {
                        float depth = obstacle.Kind == ObstacleKind.Train ? TrainLength : WallDepth;
                        bool inside = coin.Z > obstacle.Z - 0.5f && coin.Z < obstacle.Z + depth + 0.5f;
                        Assert.IsFalse(inside, $"Монета на {coin.Z:0.0} м внутри препятствия {obstacle.Kind} на {obstacle.Z:0.0} м");
                    }
                    else if (obstacle.Kind == ObstacleKind.Hurdle && coin.Z > obstacle.Z - 0.6f && coin.Z < obstacle.Z + 1f)
                    {
                        Assert.Greater(coin.Height, 1.3f, "Над барьером монеты висят выше него");
                    }
                }
            }
        }

        [Test]
        public void RowsComeFasterAsDifficultyGrows()
        {
            const float Speed = 20f;
            float easy = planner.Gap(Speed, 0f) / Speed;
            float hard = planner.Gap(Speed, 1f) / Speed;
            Assert.Greater(easy, hard);
            Assert.AreEqual(track.minGapTime, hard, 1e-4f);
            Assert.AreEqual(track.minGap, planner.Gap(1f, 1f), 1e-4f, "На малой скорости ряды не ближе minGap");
        }

        [Test]
        public void SameSeedBuildsTheSameTrack()
        {
            List<ObstaclePlacement> first = Plan(5, 200);
            List<ObstaclePlacement> second = Plan(5, 200);
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Kind, second[i].Kind);
                Assert.AreEqual(first[i].Lane, second[i].Lane);
                Assert.AreEqual(first[i].Z, second[i].Z);
            }
        }

        List<ObstaclePlacement> Plan(int seed, int rows)
        {
            planner.Reset(seed);
            var obstacles = new List<ObstaclePlacement>();
            var coins = new List<CoinPlacement>();
            for (int row = 0; row < rows; row++) planner.PlanRow(15f, row / (float)rows, obstacles, coins);
            return obstacles;
        }
    }
}
