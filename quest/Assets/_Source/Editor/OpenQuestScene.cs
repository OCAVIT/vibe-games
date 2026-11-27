using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BuildSystem
{
    // При первом открытии проекта в редакторе сразу открывает сцену квеста вместо пустой Untitled.
    [InitializeOnLoad]
    static class OpenQuestScene
    {
        const string Key = "Quest.SceneOpened";

        static OpenQuestScene()
        {
            if (Application.isBatchMode || SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, true);
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var active = EditorSceneManager.GetActiveScene();
                if (!string.IsNullOrEmpty(active.path) || active.isDirty || !File.Exists(QuestBuilder.ScenePath)) return;
                EditorSceneManager.OpenScene(QuestBuilder.ScenePath);
            };
        }
    }
}
