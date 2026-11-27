using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackSystem;
using UnityEngine;

namespace RunnerTests.EditMode
{
    // Правила генерации дороги: тысячи шаблонов на разной сложности, и ни один ряд не должен быть непроходимым.
    public sealed class TrackPlannerTests
    {
        const float TrainLength = 24f;

        LaneLayout lanes;
        TrackSettings track;
        TrackPlanner planner;

        static float LengthOf(ObstacleKind kind)
        {
            return kind switch
            {
                ObstacleKind.Hurdle => 0.4f,
                ObstacleKind.Gate => 0.3f,
                ObstacleKind.Wall => 1f,
                _ => TrainLength
            };
        }

        [SetUp]
        public void SetUp()
        {
            lanes = new LaneLayout();
            track = new TrackSettings();
            planner = new TrackPlanner(lanes, track, LengthOf, 1.5f, 0.6f);
        }

        [Test]
        public void FirstPatternStartsAfterTheSafeRunway()
        {
            planner.Reset(42);
            Assert.AreEqual(track.safeStart, planner.NextZ);
        }

        [Test]
        public void EveryRowLeavesAPassableLane([Values(1, 2, 3, 4, 5)] int seed)
        {
            Plan(seed, 1500, out List<ObstaclePlacement> obstacles, out _, out _);
            var trains = new List<ObstaclePlacement>();

            foreach (IGrouping<float, ObstaclePlacement> row in obstacles.GroupBy(o => o.Z).OrderBy(g => g.Key))
            {
                float z = row.Key;
                var blocked = new bool[lanes.count];
                foreach (ObstaclePlacement train in trains)
                {
                    if (train.Z < z && train.Z + TrainLength > z) blocked[train.Lane] = true;
                }

                foreach (ObstaclePlacement obstacle in row)
                {
                    Assert.IsFalse(blocked[obstacle.Lane], $"На {z:0.0} м препятствие на полосе, которую ещё занимает состав");
                    if (obstacle.Kind == ObstacleKind.Wall || obstacle.Kind == ObstacleKind.Train) blocked[obstacle.Lane] = true;
                    if (obstacle.Kind != ObstacleKind.Train) continue;
                    Assert.AreNotEqual(lanes.Middle, obstacle.Lane, "Составы стоят только на крайних полосах");
                    trains.Add(obstacle);
                }

                Assert.Contains(false, blocked, $"Ряд на {z:0.0} м закрыт полностью");
            }
        }

        [Test]
        public void ObstaclesInOneLaneLeaveTimeToReact([Values(11, 12)] int seed)
        {
            Plan(seed, 1500, out List<ObstaclePlacement> obstacles, out _, out _);
            foreach (IGrouping<int, ObstaclePlacement> lane in obstacles.Where(o => o.Kind != ObstacleKind.Train).GroupBy(o => o.Lane))
            {
                float previous = float.NegativeInfinity;
                foreach (float z in lane.Select(o => o.Z).OrderBy(z => z))
                {
                    Assert.GreaterOrEqual(z - previous, 5f, $"Полоса {lane.Key}: препятствия на {previous:0.0} и {z:0.0} м слишком близко");
                    previous = z;
                }
            }
        }

        [Test]
        public void CoinsNeverTouchObstacles([Values(7, 8, 9)] int seed)
        {
            Plan(seed, 1200, out List<ObstaclePlacement> obstacles, out List<CoinPlacement> coins, out _);
            Assert.Greater(coins.Count, 1000, "Монеты должны появляться регулярно");

            foreach (CoinPlacement coin in coins)
            {
                foreach (ObstaclePlacement obstacle in obstacles)
                {
                    if (Mathf.Abs(coin.X - lanes.X(obstacle.Lane)) > 1.5f) continue;
                    if (coin.Z < obstacle.Z - 0.6f || coin.Z > obstacle.Z + LengthOf(obstacle.Kind) + 0.6f) continue;
                    if (obstacle.Kind == ObstacleKind.Hurdle)
                    {
                        Assert.Greater(coin.Height, 1.35f, $"Монета на {coin.Z:0.0} м внутри барьера");
                    }
                    else if (obstacle.Kind == ObstacleKind.Gate)
                    {
                        Assert.Less(coin.Height, 0.7f, $"Монета на {coin.Z:0.0} м внутри перекладины");
                    }
                    else
                    {
                        Assert.Fail($"Монета на {coin.Z:0.0} м внутри {obstacle.Kind} на {obstacle.Z:0.0} м");
                    }
                }
            }
        }

        [Test]
        public void CoinsFormCurvesArcsAndLowLinesNotOnlyStraightLines()
        {
            Plan(21, 800, out _, out List<CoinPlacement> coins, out _);
            float between = coins.Count(c => Mathf.Abs(c.X - lanes.X(Nearest(c.X))) > 0.3f) / (float)coins.Count;
            float high = coins.Count(c => c.Height > 1.4f) / (float)coins.Count;
            float low = coins.Count(c => c.Height < 0.6f) / (float)coins.Count;

            Assert.Greater(between, 0.1f, "Часть монет лежит между полосами: переходы и волны");
            Assert.Greater(high, 0.05f, "Часть монет висит в воздухе: дуги прыжков");
            Assert.Greater(low, 0.01f, "Часть монет лежит низко под перекладинами");
        }

        // Монета, которая висит в воздухе не над барьером, должна требовать прыжка:
        // стоящий бегун (хитбокс 1,7 м, радиус сбора 0,4 м) до неё не дотягивается, а в прыжке достаёт.
        [Test]
        public void AirCoinsNeedAJump([Values(41, 42, 43)] int seed)
        {
            const float StandingReach = 1.7f + 0.4f;
            const float JumpingReach = 1.5f + 1.7f + 0.4f;
            Plan(seed, 1200, out List<ObstaclePlacement> obstacles, out List<CoinPlacement> coins, out _);
            var hurdles = obstacles.Where(o => o.Kind == ObstacleKind.Hurdle).ToList();
            int air = 0;
            foreach (CoinPlacement coin in coins.Where(c => c.Height > 1.4f))
            {
                bool overHurdle = hurdles.Any(h => Mathf.Abs(lanes.X(h.Lane) - coin.X) < 0.1f && Mathf.Abs(h.Z + 0.2f - coin.Z) < 8f);
                if (overHurdle) continue;
                air++;
                Assert.Greater(coin.Height, StandingReach + 0.1f, $"Монета на {coin.Z:0.0} м висит в воздухе, но собирается без прыжка");
                Assert.Less(coin.Height, JumpingReach - 0.3f, $"Монета на {coin.Z:0.0} м слишком высоко даже для прыжка");
            }
            Assert.Greater(air, 0, "Дуги в воздухе на передышках встречаются");
        }

        [Test]
        public void CoinChainsStayShort()
        {
            Plan(31, 800, out _, out List<CoinPlacement> coins, out _);
            int longest = 0;
            int chain = 0;
            for (int i = 0; i < coins.Count; i++)
            {
                bool continues = i > 0 && Mathf.Abs(coins[i].Z - coins[i - 1].Z) < 2.2f && Mathf.Abs(coins[i].X - coins[i - 1].X) < 2.6f;
                chain = continues ? chain + 1 : 1;
                longest = Mathf.Max(longest, chain);
            }
            Assert.LessOrEqual(longest, 12, "Цепочка монет длиннее 12 монет");
        }

        [Test]
        public void CoinsAreNotEverywhere()
        {
            Plan(32, 800, out _, out List<CoinPlacement> coins, out _);
            float perHundredMeters = coins.Count / (planner.NextZ - track.safeStart) * 100f;
            Assert.Less(perHundredMeters, 30f, "Монет слишком много");
            Assert.Greater(perHundredMeters, 6f, "Монеты должны встречаться регулярно");
        }

        [Test]
        public void EveryPatternAppears()
        {
            Plan(3, 600, out _, out _, out List<PatternKind> patterns);
            foreach (PatternKind kind in System.Enum.GetValues(typeof(PatternKind)))
            {
                Assert.Contains(kind, patterns, $"Шаблон {kind} не появился ни разу");
            }
        }

        [Test]
        public void PatternsComeFasterAsDifficultyGrows()
        {
            const float Speed = 20f;
            float easy = planner.Gap(Speed, 0f) / Speed;
            float hard = planner.Gap(Speed, 1f) / Speed;
            Assert.Greater(easy, hard);
            Assert.AreEqual(track.minGapTime, hard, 1e-4f);
            Assert.AreEqual(track.minGap, planner.Gap(1f, 1f), 1e-4f, "На малой скорости шаблоны не ближе minGap");
        }

        [Test]
        public void SameSeedBuildsTheSameTrack()
        {
            Plan(5, 200, out List<ObstaclePlacement> first, out List<CoinPlacement> firstCoins, out _);
            Plan(5, 200, out List<ObstaclePlacement> second, out List<CoinPlacement> secondCoins, out _);
            Assert.AreEqual(first.Count, second.Count);
            Assert.AreEqual(firstCoins.Count, secondCoins.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Kind, second[i].Kind);
                Assert.AreEqual(first[i].Lane, second[i].Lane);
                Assert.AreEqual(first[i].Z, second[i].Z);
            }
        }

        // Шаблоны подряд на сложности, которая растёт от нуля до максимума и держится там, как в настоящем забеге.
        void Plan(int seed, int count, out List<ObstaclePlacement> obstacles, out List<CoinPlacement> coins, out List<PatternKind> patterns)
        {
            planner.Reset(seed);
            obstacles = new List<ObstaclePlacement>();
            coins = new List<CoinPlacement>();
            patterns = new List<PatternKind>();
            for (int i = 0; i < count; i++)
            {
                float difficulty = Mathf.Clamp01(i / (count * 0.4f));
                planner.PlanNext(11f + 13f * difficulty, difficulty, obstacles, coins);
                patterns.Add(planner.LastPattern);
            }
        }

        int Nearest(float x)
        {
            int best = 0;
            for (int lane = 1; lane < lanes.count; lane++)
            {
                if (Mathf.Abs(lanes.X(lane) - x) < Mathf.Abs(lanes.X(best) - x)) best = lane;
            }
            return best;
        }
    }
}
