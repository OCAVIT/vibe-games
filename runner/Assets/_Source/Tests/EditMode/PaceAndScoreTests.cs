using GameSystem;
using NUnit.Framework;

namespace RunnerTests.EditMode
{
    public sealed class PaceAndScoreTests
    {
        [Test]
        public void SpeedGrowsAndStopsAtMax()
        {
            var pace = new RunPace(new SpeedSettings { start = 10f, max = 20f, acceleration = 1f });
            Assert.AreEqual(10f, pace.Speed);
            Assert.AreEqual(0f, pace.Difficulty);

            pace.Tick(5f);
            Assert.AreEqual(15f, pace.Speed, 1e-4f);
            Assert.AreEqual(0.5f, pace.Difficulty, 1e-4f);

            pace.Tick(100f);
            Assert.AreEqual(20f, pace.Speed);
            Assert.AreEqual(1f, pace.Difficulty);

            pace.Reset();
            Assert.AreEqual(10f, pace.Speed);
        }

        [Test]
        public void ScoreCountsWholeMetersAndCoins()
        {
            var score = new RunScore(new ScoreSettings { coinValue = 10 });
            score.SetDistance(123.9f);
            score.AddCoin();
            score.AddCoin();
            Assert.AreEqual(143, score.Points);

            score.SetDistance(50f);
            Assert.AreEqual(123.9f, score.Distance, "Дистанция за забег только растёт");

            score.Reset();
            Assert.AreEqual(0, score.Points);
        }
    }
}
