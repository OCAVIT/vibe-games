using System;
using System.Collections.Generic;
using SpellSystem;
using UnityEngine;

namespace LocationSystem
{
    // Библиотека: стеллажи загородили проход. «Толчок» отодвигает стеллаж в сторону росчерка.
    public sealed class ShelvesTask : StoryTask
    {
        [SerializeField] Hotspot[] shelves = new Hotspot[0];
        [SerializeField] float slide = 2.8f;
        [SerializeField] float slideTime = 0.7f;

        readonly List<Hotspot> targets = new List<Hotspot>();
        Vector3[] home;
        Vector3[] from;
        Vector3[] to;
        float[] progress;
        bool[] moved;
        float finishDelay = -1f;

        public override IReadOnlyList<Hotspot> Targets
        {
            get
            {
                targets.Clear();
                if (!Running || moved == null) return targets;
                for (int i = 0; i < shelves.Length; i++) if (!moved[i]) targets.Add(shelves[i]);
                return targets;
            }
        }

        void Prepare()
        {
            if (home != null) return;
            home = new Vector3[shelves.Length];
            for (int i = 0; i < shelves.Length; i++) home[i] = shelves[i].transform.localPosition;
            from = new Vector3[shelves.Length];
            to = new Vector3[shelves.Length];
            progress = new float[shelves.Length];
            moved = new bool[shelves.Length];
        }

        protected override void OnBegin()
        {
            Prepare();
            finishDelay = -1f;
            Context.ShowHint(Spell.Push, "«Толчок»", "Проведи черту поперёк стеллажа: влево или вправо");
            Refresh();
        }

        public override void OnSpell(Glyph glyph, Hotspot target)
        {
            if (glyph.Spell != Spell.Push)
            {
                Context.Toast(WrongSpell(glyph, Spell.Push, "прямую черту"));
                return;
            }
            int index = Array.IndexOf(shelves, target);
            if (index < 0 || moved[index])
            {
                Context.Toast("Проведи черту прямо по стеллажу");
                return;
            }
            if (Mathf.Abs(glyph.Direction.x) < 0.35f)
            {
                Context.Toast("Толкай вбок: черта слева направо или справа налево");
                return;
            }

            Vector3 side = Vector3.ProjectOnPlane(Context.View.transform.right, Vector3.up).normalized * Mathf.Sign(glyph.Direction.x);
            Transform shelf = shelves[index].transform;
            Vector3 localSide = shelf.parent != null ? shelf.parent.InverseTransformDirection(side) : side;
            moved[index] = true;
            from[index] = shelf.localPosition;
            to[index] = home[index] + localSide * slide;
            progress[index] = 0f;
            Context.Shake(0.25f);
            Context.Burst(shelves[index].Center, new Color(0.6f, 0.75f, 1f));
            Context.Sound("shelf_slide");
            Refresh();

            int count = 0;
            foreach (bool done in moved) if (done) count++;
            if (count == shelves.Length) finishDelay = slideTime + 0.2f;
            else Context.Toast($"Стеллаж отъехал: {count} из {shelves.Length}");
        }

        void Update()
        {
            if (progress == null) return;
            for (int i = 0; i < shelves.Length; i++)
            {
                if (!moved[i] || progress[i] >= 1f) continue;
                progress[i] = Mathf.Min(1f, progress[i] + Time.deltaTime / slideTime);
                shelves[i].transform.localPosition = Vector3.Lerp(from[i], to[i], Mathf.SmoothStep(0f, 1f, progress[i]));
            }
            if (finishDelay < 0f || !Running) return;
            finishDelay -= Time.deltaTime;
            if (finishDelay <= 0f) Complete();
        }

        public override void ResetState()
        {
            base.ResetState();
            Prepare();
            finishDelay = -1f;
            for (int i = 0; i < shelves.Length; i++)
            {
                moved[i] = false;
                progress[i] = 1f;
                shelves[i].transform.localPosition = home[i];
            }
        }

        protected override void OnEnd()
        {
            foreach (Hotspot shelf in shelves) if (shelf != null) shelf.Active = false;
        }

        void Refresh()
        {
            for (int i = 0; i < shelves.Length; i++) shelves[i].Active = Running && !moved[i];
        }
    }
}
