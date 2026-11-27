using System.Collections.Generic;

namespace StorySystem
{
    // Флаги решений игрока.
    // Условие: флаги через запятую, все должны быть выставлены. «!» перед флагом требует, чтобы его не было.
    public sealed class StoryState
    {
        readonly HashSet<string> flags = new HashSet<string>();

        public IEnumerable<string> Flags => flags;

        public bool Has(string flag) => flags.Contains(flag);

        public void Apply(string list)
        {
            foreach (string flag in Split(list)) flags.Add(flag);
        }

        public bool Check(string condition)
        {
            foreach (string term in Split(condition))
            {
                bool negate = term.StartsWith("!");
                string flag = negate ? term.Substring(1) : term;
                if (flags.Contains(flag) == negate) return false;
            }
            return true;
        }

        public static IEnumerable<string> Split(string list)
        {
            if (string.IsNullOrEmpty(list)) yield break;
            foreach (string part in list.Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0) yield return trimmed;
            }
        }
    }
}
