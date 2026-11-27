using System.Collections;
using ControlSystem;
using GameSystem;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RunnerTests.PlayMode
{
    // Собранная сцена целиком: забег стартует, бегун без управления врезается в препятствие на средней полосе,
    // после итога новый забег начинается с нуля.
    public sealed class RunnerSceneTests
    {
        sealed class NoInput : IRunnerInput
        {
            public RunnerCommands Read() => default;
        }

        [UnityTest]
        public IEnumerator RunStartsCrashesAndRestarts()
        {
            yield return SceneManager.LoadSceneAsync("Runner");
            var flow = Object.FindFirstObjectByType<GameFlow>();
            Assert.IsNotNull(flow, "В сцене нет GameFlow");
            flow.Controls = new NoInput();
            Assert.AreEqual(RunState.Ready, flow.State);
            Assert.Greater(flow.Track.ActiveCount, 10, "Дорога построена ещё до старта");

            flow.StartRun();
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(RunState.Running, flow.State);
            Assert.Greater(flow.Score.Distance, 15f);

            float limit = Time.time + 40f;
            while (flow.State != RunState.Result && Time.time < limit) yield return null;
            Assert.AreEqual(RunState.Result, flow.State, "Без управления бегун должен врезаться в препятствие");
            Assert.IsFalse(flow.Runner.Alive);

            flow.Restart();
            Assert.AreEqual(RunState.Running, flow.State);
            Assert.AreEqual(0f, flow.Score.Distance);
            Assert.IsTrue(flow.Runner.Alive);
            yield return null;
        }
    }
}
