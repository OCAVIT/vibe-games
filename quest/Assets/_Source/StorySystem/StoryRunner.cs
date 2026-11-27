using System;
using System.Collections.Generic;

namespace StorySystem
{
    // Ведёт игрока по сюжету: входит в узлы, разбирает развилки по флагам, применяет выборы.
    // Обычный класс без MonoBehaviour, поэтому тесты прогоняют его по всем веткам без сцены.
    public sealed class StoryRunner
    {
        const int MaxJumps = 64;

        readonly StoryGraph graph;
        readonly List<StoryChoice> available = new List<StoryChoice>();

        public StoryRunner(StoryGraph graph)
        {
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        }

        public StoryState State { get; private set; } = new StoryState();
        public StoryNode Current { get; private set; }
        public StoryEnding Ending { get; private set; }
        public bool Finished => Ending != null;
        public bool WaitsForChoice => Current != null && !Finished && Current.choices.Length > 0;

        public event Action<StoryNode> NodeEntered;
        public event Action<StoryNode, StoryEnding> Ended;

        public void Begin()
        {
            State = new StoryState();
            Ending = null;
            Current = null;
            Go(graph.Start);
        }

        // Реплика прочитана или задача выполнена: дальше по next.
        public void Continue()
        {
            if (Current == null || Finished || WaitsForChoice) return;
            Go(Current.next);
        }

        // Варианты, доступные при текущих флагах.
        public IReadOnlyList<StoryChoice> Choices()
        {
            available.Clear();
            if (!WaitsForChoice) return available;
            foreach (StoryChoice choice in Current.choices)
            {
                if (State.Check(choice.when)) available.Add(choice);
            }
            return available;
        }

        public void Choose(StoryChoice choice)
        {
            if (!WaitsForChoice || Array.IndexOf(Current.choices, choice) < 0 || !State.Check(choice.when)) return;
            State.Apply(choice.sets);
            Go(choice.next);
        }

        void Go(string id)
        {
            for (int jump = 0; jump < MaxJumps; jump++)
            {
                StoryNode node = graph.Node(id) ?? throw new InvalidOperationException($"В сюжете нет узла «{id}»");
                State.Apply(node.sets);
                if (!string.IsNullOrEmpty(node.ending))
                {
                    Current = node;
                    Ending = graph.Ending(node.ending);
                    Ended?.Invoke(node, Ending);
                    return;
                }
                if (node.branches.Length == 0)
                {
                    Current = node;
                    NodeEntered?.Invoke(node);
                    return;
                }
                id = Pick(node);
            }
            throw new InvalidOperationException("Развилки сюжета зациклились");
        }

        string Pick(StoryNode node)
        {
            foreach (StoryBranch branch in node.branches)
            {
                if (State.Check(branch.when)) return branch.next;
            }
            return node.branches[node.branches.Length - 1].next;
        }
    }
}
