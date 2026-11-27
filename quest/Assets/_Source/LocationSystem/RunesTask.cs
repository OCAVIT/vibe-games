using System;
using System.Collections.Generic;
using SpellSystem;
using UnityEngine;

namespace LocationSystem
{
    // Библиотека: руны на полу проявляются от «Света».
    public sealed class RunesTask : StoryTask
    {
        [SerializeField] Hotspot runes;
        [SerializeField] GameObject revealed;

        Hotspot[] targets;

        public override IReadOnlyList<Hotspot> Targets
        {
            get
            {
                targets ??= new[] { runes };
                return Running ? targets : Array.Empty<Hotspot>();
            }
        }

        protected override void OnBegin()
        {
            Context.ShowHint(Spell.Light, "«Свет»", "Нарисуй круг над рунами на полу");
            runes.Active = true;
        }

        public override void OnSpell(Glyph glyph, Hotspot target)
        {
            if (glyph.Spell != Spell.Light)
            {
                Context.Toast(WrongSpell(glyph, Spell.Light, "круг"));
                return;
            }
            if (target != runes)
            {
                Context.Toast("Рисуй круг прямо над рунами");
                return;
            }
            if (revealed != null) revealed.SetActive(true);
            Context.Burst(runes.Center, new Color(0.75f, 0.7f, 1f));
            Context.Sound("runes");
            Complete();
        }

        public override void ResetState()
        {
            base.ResetState();
            if (revealed != null) revealed.SetActive(false);
        }

        protected override void OnEnd()
        {
            if (runes != null) runes.Active = false;
        }
    }
}
