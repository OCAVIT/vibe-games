using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BuildSystem
{
    // При первом открытии проекта в редакторе сразу открывает сцену раннера вместо пустой Untitled.
    [InitializeOnLoad]
    static class OpenRunnerScene
    {
        const string Key = "Runner.SceneOpened";

        static OpenRunnerScene()
        {
            if (Application.isBatchMode || SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, true);
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var active = EditorSceneManager.GetActiveScene();
                if (!string.IsNullOrEmpty(active.path) || active.isDirty || !File.Exists(RunnerBuilder.ScenePath)) return;
                EditorSceneManager.OpenScene(RunnerBuilder.ScenePath);
            };
        }
    }
}
