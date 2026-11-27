using System;
using System.Collections.Generic;
using UnityEngine;

namespace StorySystem
{
    // Сюжет с поиском узлов, глав, персонажей и концовок по id и с проверкой целостности.
    public sealed class StoryGraph
    {
        readonly Dictionary<string, StoryNode> nodes = new Dictionary<string, StoryNode>();
        readonly Dictionary<string, StoryChapter> chapters = new Dictionary<string, StoryChapter>();
        readonly Dictionary<string, StoryCharacter> characters = new Dictionary<string, StoryCharacter>();
        readonly Dictionary<string, StoryEnding> endings = new Dictionary<string, StoryEnding>();

        public StoryGraph(StoryFile file)
        {
            Data = file ?? throw new ArgumentNullException(nameof(file));
            file.chapters ??= Array.Empty<StoryChapter>();
            file.characters ??= Array.Empty<StoryCharacter>();
            file.endings ??= Array.Empty<StoryEnding>();
            file.nodes ??= Array.Empty<StoryNode>();

            foreach (StoryChapter chapter in file.chapters) Add(chapters, chapter.id, chapter);
            foreach (StoryCharacter character in file.characters) Add(characters, character.id, character);
            foreach (StoryEnding ending in file.endings) Add(endings, ending.id, ending);
            foreach (StoryNode node in file.nodes)
            {
                node.choices ??= Array.Empty<StoryChoice>();
                node.branches ??= Array.Empty<StoryBranch>();
                Add(nodes, node.id, node);
            }
        }

        public StoryFile Data { get; }
        public string Start => Data.start;
        public IReadOnlyList<StoryChapter> Chapters => Data.chapters;
        public IReadOnlyList<StoryCharacter> Characters => Data.characters;
        public IReadOnlyList<StoryEnding> Endings => Data.endings;
        public IReadOnlyList<StoryNode> Nodes => Data.nodes;

        public static StoryGraph Parse(string json) => new StoryGraph(JsonUtility.FromJson<StoryFile>(json));

        public StoryNode Node(string id) => Find(nodes, id);
        public StoryChapter Chapter(string id) => Find(chapters, id);
        public StoryCharacter Character(string id) => Find(characters, id);
        public StoryEnding Ending(string id) => Find(endings, id);

        // Все ссылки на месте, у каждого узла ровно одно продолжение. Пустой список: сюжет цел.
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (Node(Start) == null) problems.Add($"нет стартового узла «{Start}»");

            var seen = new HashSet<string>();
            foreach (StoryNode node in Data.nodes)
            {
                if (string.IsNullOrEmpty(node.id))
                {
                    problems.Add("узел без id");
                    continue;
                }
                string at = node.id;
                if (!seen.Add(at)) problems.Add($"{at}: id повторяется");
                if (Chapter(node.chapter) == null) problems.Add($"{at}: нет главы «{node.chapter}»");
                if (Has(node.speaker) && Character(node.speaker) == null) problems.Add($"{at}: нет персонажа «{node.speaker}»");

                int exits = (Has(node.next) ? 1 : 0) + (node.choices.Length > 0 ? 1 : 0) + (node.branches.Length > 0 ? 1 : 0) + (Has(node.ending) ? 1 : 0);
                if (exits != 1) problems.Add($"{at}: продолжение должно быть одно (next, choices, branches или ending), а их {exits}");
                if (Has(node.next) && Node(node.next) == null) problems.Add($"{at}: next ведёт в несуществующий узел «{node.next}»");
                if (Has(node.ending) && Ending(node.ending) == null) problems.Add($"{at}: нет концовки «{node.ending}»");
                if (Has(node.task) && !Has(node.next)) problems.Add($"{at}: после задачи нужен next");

                bool silent = node.branches.Length > 0 || Has(node.ending);
                if (!silent && !Has(node.text)) problems.Add($"{at}: нет текста");
                if (silent && Has(node.text)) problems.Add($"{at}: у развилки и концовки текст не показывается");

                foreach (StoryChoice choice in node.choices)
                {
                    if (!Has(choice.text)) problems.Add($"{at}: вариант без текста");
                    if (Node(choice.next) == null) problems.Add($"{at}: вариант ведёт в несуществующий узел «{choice.next}»");
                }
                if (node.choices.Length > 0 && Array.TrueForAll(node.choices, choice => Has(choice.when)))
                    problems.Add($"{at}: хотя бы один вариант должен быть доступен всегда");

                foreach (StoryBranch branch in node.branches)
                {
                    if (Node(branch.next) == null) problems.Add($"{at}: ветка ведёт в несуществующий узел «{branch.next}»");
                }
                if (node.branches.Length > 0 && Has(node.branches[node.branches.Length - 1].when))
                    problems.Add($"{at}: у последней ветки не должно быть условия");
            }
            return problems;
        }

        static bool Has(string value) => !string.IsNullOrEmpty(value);

        static void Add<T>(Dictionary<string, T> map, string id, T value)
        {
            if (!string.IsNullOrEmpty(id)) map[id] = value;
        }

        static T Find<T>(Dictionary<string, T> map, string id) where T : class =>
            !string.IsNullOrEmpty(id) && map.TryGetValue(id, out T value) ? value : null;
    }
}
