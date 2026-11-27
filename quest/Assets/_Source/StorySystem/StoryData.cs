using System;

namespace StorySystem
{
    // Сюжет как данные. JSON лежит в Assets/_Presentation/Story/story.json и читается через JsonUtility.
    // Узел показывает реплику, а дальше ведёт по next, по выбору игрока (choices), по условию (branches) или к концовке (ending).
    // Флаги из sets запоминают решения игрока, условия when их проверяют.
    [Serializable]
    public sealed class StoryFile
    {
        public string start;
        public StoryChapter[] chapters = Array.Empty<StoryChapter>();
        public StoryCharacter[] characters = Array.Empty<StoryCharacter>();
        public StoryEnding[] endings = Array.Empty<StoryEnding>();
        public StoryNode[] nodes = Array.Empty<StoryNode>();
    }

    // Глава: одна сцена игры в своей локации.
    [Serializable]
    public sealed class StoryChapter
    {
        public string id;
        public int number;
        public string title;
        // Музыка и фоновый звук главы: имена клипов из Audio/Music и Audio/Ambience.
        public string music;
        public string ambience;
    }

    [Serializable]
    public sealed class StoryCharacter
    {
        public string id;
        public string name;
        public string color;
    }

    [Serializable]
    public sealed class StoryEnding
    {
        public string id;
        public string title;
        public string text;
        // Короткий звук на экране концовки и музыка под ним. Пустая музыка: тишина.
        public string sound;
        public string music;
    }

    [Serializable]
    public sealed class StoryNode
    {
        public string id;
        public string chapter;
        // Кто говорит: id персонажа. Пусто: рассказчик.
        public string speaker;
        public string text;
        // Ракурс камеры в локации главы.
        public string shot;
        // Новая цель в панели сверху.
        public string goal;
        // Игровое действие, после которого история идёт дальше: candles, potion, shelves, runes, duel.
        public string task;
        // Событие в локации: погасить свечи, показать следы и так далее.
        public string cue;
        // Персонажи, которые появляются в локации, через запятую.
        public string show;
        // Звук из Audio/Sfx в начале узла и смена музыки с этого места.
        public string sound;
        public string music;
        // Флаги через запятую.
        public string sets;
        public string next;
        public string ending;
        public StoryChoice[] choices = Array.Empty<StoryChoice>();
        public StoryBranch[] branches = Array.Empty<StoryBranch>();
    }

    [Serializable]
    public sealed class StoryChoice
    {
        public string text;
        public string next;
        public string sets;
        // Вариант виден, только если условие выполняется.
        public string when;
    }

    // Развилка без участия игрока: первая ветка с выполненным условием. У последней ветки условия нет.
    [Serializable]
    public sealed class StoryBranch
    {
        public string when;
        public string next;
    }
}
