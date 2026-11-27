using NUnit.Framework;
using PlayerSystem;
using TrackSystem;
using UnityEngine;

namespace RunnerTests.EditMode
{
    // Движение бегуна без сцены: полосы, прыжок, подкат, буфер нажатий, отскок.
    public sealed class RunnerBodyTests
    {
        const float Dt = 0.005f;

        LaneLayout lanes;
        MoveSettings move;
        RunnerBody body;

        [SetUp]
        public void SetUp()
        {
            lanes = new LaneLayout();
            move = new MoveSettings();
            body = new RunnerBody(lanes, move);
        }

        void Run(float seconds)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++) body.Tick(Dt);
        }

        [Test]
        public void StartsOnTheMiddleLane()
        {
            Assert.AreEqual(lanes.Middle, body.Lane);
            Assert.AreEqual(0f, body.X);
            Assert.IsFalse(body.Airborne);
        }

        [Test]
        public void SteerReachesTheNextLaneInLaneChangeTime()
        {
            body.Steer(-1);
            Run(move.laneChangeTime * 0.5f);
            Assert.Greater(body.X, lanes.X(0), "На полпути бегун ещё между полосами");
            Run(move.laneChangeTime * 0.5f + 0.01f);
            Assert.AreEqual(lanes.X(0), body.X, 1e-4f);
        }

        [Test]
        public void CannotLeaveTheRoad()
        {
            body.Steer(-1);
            body.Steer(-1);
            Assert.AreEqual(0, body.Lane);
            body.Steer(1);
            body.Steer(1);
            body.Steer(1);
            Assert.AreEqual(lanes.count - 1, body.Lane);
        }

        [Test]
        public void JumpReachesItsHeightAndLandsAfterJumpDuration()
        {
            body.Jump();
            float peak = 0f;
            float time = 0f;
            do
            {
                body.Tick(Dt);
                time += Dt;
                peak = Mathf.Max(peak, body.Y);
            } while (body.Airborne && time < 3f);

            Assert.AreEqual(move.jumpHeight, peak, 0.05f);
            Assert.AreEqual(move.jumpDuration, time, 0.02f);
        }

        [Test]
        public void SlideInTheAirDropsFastAndSlidesOnLanding()
        {
            body.Jump();
            Run(0.15f);
            Assert.IsTrue(body.Airborne);

            body.Slide();
            float time = 0f;
            while (body.Airborne && time < 1f)
            {
                body.Tick(Dt);
                time += Dt;
            }

            Assert.Less(time, move.jumpDuration * 0.5f, "Подкат в воздухе прижимает бегуна к земле быстрее обычного падения");
            Assert.IsTrue(body.Sliding);
            Assert.AreEqual(move.slideHeight, body.Height);
        }

        [Test]
        public void JumpPressedJustBeforeLandingIsKept()
        {
            body.Jump();
            Run(move.jumpDuration - move.inputBuffer * 0.5f);
            Assert.IsTrue(body.Airborne);

            body.Jump();
            Run(move.inputBuffer);
            Assert.IsTrue(body.Airborne, "Прыжок, нажатый перед приземлением, срабатывает сразу после него");
        }

        [Test]
        public void JumpCancelsSlide()
        {
            body.Slide();
            Run(0.1f);
            body.Jump();
            body.Tick(Dt);
            Assert.IsFalse(body.Sliding);
            Assert.IsTrue(body.Airborne);
        }

        [Test]
        public void SlideEndsAfterSlideDuration()
        {
            body.Slide();
            Run(move.slideDuration * 0.5f);
            Assert.IsTrue(body.Sliding);
            Run(move.slideDuration * 0.5f + 0.02f);
            Assert.IsFalse(body.Sliding);
            Assert.AreEqual(move.standHeight, body.Height);
        }

        [Test]
        public void BounceBackReturnsToThePreviousLaneOncePerCooldown()
        {
            body.Steer(1);
            Run(0.05f);
            Assert.IsTrue(body.BounceBack());
            Assert.AreEqual(lanes.Middle, body.Lane);
            Assert.IsFalse(body.BounceBack(), "Сразу после отскока повторный удар не считается");
            Run(move.stumbleCooldown + 0.01f);
            Assert.IsTrue(body.BounceBack());
        }
    }
}
