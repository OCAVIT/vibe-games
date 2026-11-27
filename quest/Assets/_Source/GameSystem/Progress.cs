using System.Collections.Generic;
using StorySystem;
using UnityEngine;

namespace GameSystem
{
    // Какие концовки игрок уже видел. Хранится в браузере (PlayerPrefs), серверное сохранение задание не требует.
    public static class Progress
    {
        const string Key = "MoonKey.Endings";

        public static bool Has(string endingId) => Read().Contains(endingId);

        public static void Unlock(string endingId)
        {
            HashSet<string> found = Read();
            if (!found.Add(endingId)) return;
            PlayerPrefs.SetString(Key, string.Join(",", found));
            PlayerPrefs.Save();
        }

        static HashSet<string> Read() => new HashSet<string>(StoryState.Split(PlayerPrefs.GetString(Key, "")));
    }
}
