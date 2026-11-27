using System.Collections.Generic;
using NUnit.Framework;
using StorySystem;

namespace QuestTests
{
    // Проверки настоящего сюжета из story.json: целостность, все пути заканчиваются концовкой, каждая концовка достижима,
    // и конкретные решения ведут к ожидаемому финалу.
    public sealed class StoryTests
    {
        const string StoryPath = "Assets/_Presentation/Story/story.json";

        static StoryGraph Load() => StoryGraph.Parse(System.IO.File.ReadAllText(StoryPath));

        [Test]
        public void StoryHasNoBrokenLinks()
        {
            List<string> problems = Load().Validate();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void StoryHasThreeToFiveChapters()
        {
            StoryGraph graph = Load();
            Assert.That(graph.Chapters.Count, Is.InRange(3, 5));
            var used = new HashSet<string>();
            foreach (StoryNode node in graph.Nodes) used.Add(node.chapter);
            foreach (StoryChapter chapter in graph.Chapters) Assert.IsTrue(used.Contains(chapter.id), $"В главе {chapter.id} нет узлов");
        }

        [Test]
        public void EveryPathEndsAndEveryEndingIsReachable()
        {
            StoryGraph graph = Load();
            var endings = new HashSet<string>();
            int paths = 0;
            Explore(graph, new List<int>(), endings, ref paths);
            foreach (StoryEnding ending in graph.Endings) Assert.IsTrue(endings.Contains(ending.id), $"Концовка {ending.id} недостижима");
            Assert.GreaterOrEqual(paths, graph.Endings.Count);
        }

        [Test]
        public void TrustingMiraLeadsToKeepers() => Assert.AreEqual("keepers", Play("Заступиться", "Оставить книгу"));

        [Test]
        public void SilenceLeadsToAlone() => Assert.AreEqual("alone", Play("Промолчать", "Оставить книгу"));

        [Test]
        public void TakingThePowerLeadsToShadow() => Assert.AreEqual("shadow", Play("Промолчать", "Прочитать книгу", "забрать силу"));

        [Test]
        public void ReturningTheKeyAfterTheBookStillCountsTrust() => Assert.AreEqual("keepers", Play("Заступиться", "Прочитать книгу", "Вернуть ключ"));

        [Test]
        public void PowerChoiceAppearsOnlyAfterTheBook()
        {
            var runner = new StoryRunner(Load());
            runner.Begin();
            var seen = new List<string>();
            string[] picks = { "Промолчать", "Оставить книгу" };
            int pick = 0;
            while (!runner.Finished)
            {
                if (runner.WaitsForChoice)
                {
                    foreach (StoryChoice choice in runner.Choices()) seen.Add(choice.text);
                    runner.Choose(Find(runner, picks[pick++]));
                }
                else
                {
                    runner.Continue();
                }
            }
            Assert.IsFalse(seen.Exists(text => text.Contains("забрать силу")), "Без книги нельзя забрать силу ключа");
        }

        [Test]
        public void MiraAppearsInTheTowerOnlyIfTrusted()
        {
            Assert.IsTrue(Visits("t04", "Заступиться", "Оставить книгу"));
            Assert.IsFalse(Visits("t04", "Промолчать", "Оставить книгу"));
        }

        // ---------- Детали ----------

        // Проходит историю, выбирая варианты по подстроке текста. Задачи считаются выполненными сразу.
        static string Play(params string[] picks)
        {
            var runner = new StoryRunner(Load());
            runner.Begin();
            int pick = 0;
            int steps = 0;
            while (!runner.Finished)
            {
                Assert.Less(++steps, 500, "Сюжет зациклился");
                if (runner.WaitsForChoice)
                {
                    Assert.Less(pick, picks.Length, $"Нет решения для узла {runner.Current.id}");
                    runner.Choose(Find(runner, picks[pick++]));
                }
                else
                {
                    runner.Continue();
                }
            }
            return runner.Ending.id;
        }

        static bool Visits(string nodeId, params string[] picks)
        {
            var runner = new StoryRunner(Load());
            bool visited = false;
            runner.NodeEntered += node => visited |= node.id == nodeId;
            runner.Begin();
            int pick = 0;
            while (!runner.Finished)
            {
                if (runner.WaitsForChoice) runner.Choose(Find(runner, picks[pick++]));
                else runner.Continue();
            }
            return visited;
        }

        static StoryChoice Find(StoryRunner runner, string part)
        {
            foreach (StoryChoice choice in runner.Choices())
            {
                if (choice.text.Contains(part)) return choice;
            }
            Assert.Fail($"В узле {runner.Current.id} нет варианта «{part}»");
            return null;
        }

        // Перебор всех решений: история каждый раз проигрывается заново по списку выбранных номеров.
        static void Explore(StoryGraph graph, List<int> policy, HashSet<string> endings, ref int paths)
        {
            var runner = new StoryRunner(graph);
            runner.Begin();
            int step = 0;
            int guard = 0;
            while (!runner.Finished)
            {
                Assert.Less(++guard, 500, "Сюжет зациклился");
                if (!runner.WaitsForChoice)
                {
                    runner.Continue();
                    continue;
                }
                IReadOnlyList<StoryChoice> choices = runner.Choices();
                Assert.IsNotEmpty(choices, $"{runner.Current.id}: нет доступных вариантов");
                if (step == policy.Count)
                {
                    for (int i = 0; i < choices.Count; i++)
                    {
                        var next = new List<int>(policy) { i };
                        Explore(graph, next, endings, ref paths);
                    }
                    return;
                }
                runner.Choose(choices[policy[step++]]);
            }
            endings.Add(runner.Ending.id);
            paths++;
        }
    }
}
