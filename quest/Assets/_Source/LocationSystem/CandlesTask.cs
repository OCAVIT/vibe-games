using System;
using System.Collections.Generic;
using SpellSystem;
using UnityEngine;

namespace LocationSystem
{
    // Зал посвящения: зажечь три свечи «Светом». Круг рисуется прямо над свечой.
    public sealed class CandlesTask : StoryTask
    {
        [SerializeField] Hotspot[] candles = new Hotspot[0];
        [SerializeField] Flame[] flames = new Flame[0];

        readonly List<Hotspot> targets = new List<Hotspot>();

        public override IReadOnlyList<Hotspot> Targets
        {
            get
            {
                targets.Clear();
                for (int i = 0; i < candles.Length; i++)
                {
                    if (Running && !flames[i].Lit) targets.Add(candles[i]);
                }
                return targets;
            }
        }

        protected override void OnBegin()
        {
            Context.ShowHint(Spell.Light, "«Свет»", "Нарисуй круг прямо над свечой");
            Refresh();
        }

        public override void OnSpell(Glyph glyph, Hotspot target)
        {
            if (glyph.Spell != Spell.Light)
            {
                Context.Toast(WrongSpell(glyph, Spell.Light, "круг"));
                return;
            }
            int index = Array.IndexOf(candles, target);
            if (index < 0 || flames[index].Lit)
            {
                Context.Toast("Рисуй круг прямо над свечой");
                return;
            }

            flames[index].Ignite();
            Context.Sound("candle_ignite");
            Context.Burst(flames[index].transform.position, new Color(1f, 0.72f, 0.3f));
            int lit = 0;
            foreach (Flame flame in flames) if (flame.Lit) lit++;
            Refresh();
            if (lit == flames.Length) Complete();
            else Context.Toast($"Свеча горит: {lit} из {flames.Length}");
        }

        protected override void OnEnd()
        {
            foreach (Hotspot candle in candles) if (candle != null) candle.Active = false;
        }

        void Refresh()
        {
            for (int i = 0; i < candles.Length; i++) candles[i].Active = Running && !flames[i].Lit;
        }
    }
}
