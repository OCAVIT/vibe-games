using System.Collections.Generic;
using NUnit.Framework;
using PlayerSystem;
using TrackSystem;
using UnityEngine;

namespace RunnerTests.EditMode
{
    // Столкновения на настоящих коллайдерах: бегун и препятствия создаются кодом, время идёт фиксированными шагами.
    // Размеры хитбоксов те же, что у префабов из RunnerBuilder.
    public sealed class RunnerCollisionTests
    {
        const float Dt = 1f / 60f;
        const float Speed = 15f;

        static readonly Vector3 HurdleSize = new Vector3(2.2f, 0.9f, 0.4f);
        static readonly Vector3 GateSize = new Vector3(2.2f, 1.4f, 0.3f);
        static readonly Vector3 WallSize = new Vector3(2.2f, 2.4f, 1f);
        const float GateBottom = 1.05f;

        readonly List<GameObject> created = new List<GameObject>();
        LaneLayout lanes;
        RunnerMotor runner;
        Obstacle crashedInto;
        int coins;

        [SetUp]
        public void SetUp()
        {
            lanes = new LaneLayout();
            runner = Create("Runner").AddComponent<RunnerMotor>();
            runner.Init(lanes, new MoveSettings());
            crashedInto = null;
            coins = 0;
            runner.Crashed += obstacle => crashedInto = obstacle;
            runner.CoinCollected += _ => coins++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created) Object.DestroyImmediate(go);
            created.Clear();
        }

        [Test]
        public void WallAheadEndsTheRunAtItsFrontFace()
        {
            Obstacle wall = Place(1, 10f, WallSize, 0f);
            RunUntil(2f, null);
            Assert.IsFalse(runner.Alive);
            Assert.AreSame(wall, crashedInto);
            Assert.Less(runner.Z, 10f, "Бегун остановился у передней грани, а не внутри стены");
        }

        [Test]
        public void JumpClearsTheHurdle()
        {
            Place(1, 10f, HurdleSize, 0f);
            RunUntil(1.5f, z => z >= 6.5f ? Action.Jump : Action.None);
            Assert.IsTrue(runner.Alive);
            Assert.Greater(runner.Z, 15f);
        }

        [Test]
        public void StandingRunnerHitsTheGate()
        {
            Place(1, 10f, GateSize, GateBottom);
            RunUntil(1.5f, null);
            Assert.IsFalse(runner.Alive);
        }

        [Test]
        public void SlidePassesUnderTheGate()
        {
            Place(1, 10f, GateSize, GateBottom);
            RunUntil(1.5f, z => z >= 8f ? Action.Slide : Action.None);
            Assert.IsTrue(runner.Alive);
            Assert.Greater(runner.Z, 15f);
        }

        [Test]
        public void JumpingIntoTheGateEndsTheRun()
        {
            Place(1, 10f, GateSize, GateBottom);
            RunUntil(1.5f, z => z >= 7f ? Action.Jump : Action.None);
            Assert.IsFalse(runner.Alive, "Через перекладину не перепрыгнуть, под ней только подкат");
        }

        [Test]
        public void SideHitBouncesBackInsteadOfEndingTheRun()
        {
            Place(0, -5f, new Vector3(2.3f, 3f, 40f), 0f);
            RunUntil(0.2f, null);
            runner.Body.Steer(-1);
            RunUntil(0.6f, null);
            Assert.IsTrue(runner.Alive);
            Assert.AreEqual(lanes.Middle, runner.Body.Lane);
            Assert.AreEqual(lanes.X(lanes.Middle), runner.Body.X, 0.01f);
        }

        [Test]
        public void CoinIsCollectedOnce()
        {
            GameObject go = Create("Coin");
            go.transform.position = new Vector3(0f, 0.9f, 5f);
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.4f;
            var coin = go.AddComponent<Coin>();
            Physics.SyncTransforms();

            RunUntil(1f, null);
            Assert.AreEqual(1, coins);
            Assert.IsTrue(coin.Collected);
        }

        enum Action { None, Jump, Slide }

        // Бежит seconds секунд. Команда срабатывает один раз, когда decide впервые вернёт её для текущего Z бегуна.
        void RunUntil(float seconds, System.Func<float, Action> decide)
        {
            bool acted = false;
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps && runner.Alive; i++)
            {
                Action action = !acted && decide != null ? decide(runner.Z) : Action.None;
                if (action == Action.Jump) runner.Body.Jump();
                if (action == Action.Slide) runner.Body.Slide();
                acted |= action != Action.None;
                runner.Step(Dt, Speed);
            }
        }

        Obstacle Place(int lane, float z, Vector3 size, float bottom)
        {
            GameObject go = Create("Obstacle");
            go.transform.position = new Vector3(lanes.X(lane), 0f, z);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            box.center = new Vector3(0f, bottom + size.y / 2f, size.z / 2f);
            var obstacle = go.AddComponent<Obstacle>();
            Physics.SyncTransforms();
            return obstacle;
        }

        GameObject Create(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }
    }
}
