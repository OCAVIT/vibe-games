using System.Collections.Generic;
using UnityEngine;

namespace LocationSystem
{
    // Локация одной главы: ракурсы камеры, персонажи, задачи, события и огни.
    // Активна только локация текущей главы, остальные выключены и не тратят кадр.
    public sealed class Location : MonoBehaviour
    {
        [SerializeField] string id;
        [SerializeField] CameraShot[] shots = new CameraShot[0];
        [SerializeField] Character[] characters = new Character[0];
        [SerializeField] StoryTask[] tasks = new StoryTask[0];
        [SerializeField] Cue[] cues = new Cue[0];
        [SerializeField] Flame[] flames = new Flame[0];
        [SerializeField] float fogDensity = 0.025f;

        public string Id => id;
        public float FogDensity => fogDensity;
        public IReadOnlyList<StoryTask> Tasks => tasks;

        // Ракурс по имени. Если такого нет, первый ракурс локации (общий план).
        public CameraShot Shot(string name)
        {
            foreach (CameraShot shot in shots)
            {
                if (shot != null && shot.name == name) return shot;
            }
            return shots.Length > 0 ? shots[0] : null;
        }

        public Character Character(string characterId)
        {
            foreach (Character character in characters)
            {
                if (character != null && character.Id == characterId) return character;
            }
            return null;
        }

        public StoryTask Task(string taskId)
        {
            foreach (StoryTask task in tasks)
            {
                if (task != null && task.Id == taskId) return task;
            }
            return null;
        }

        public void Play(string cueId)
        {
            foreach (Cue cue in cues)
            {
                if (cue != null && cue.Id == cueId) cue.Play();
            }
        }

        public void ResetState()
        {
            foreach (Cue cue in cues) if (cue != null) cue.ResetState();
            foreach (Flame flame in flames) if (flame != null) flame.ResetState();
            foreach (Character character in characters) if (character != null) character.ResetPresence();
            foreach (StoryTask task in tasks) if (task != null) task.ResetState();
        }
    }
}
