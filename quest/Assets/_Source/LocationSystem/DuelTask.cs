using System;
using System.Collections.Generic;
using SpellSystem;
using UnityEngine;

namespace LocationSystem
{
    // Северная башня: дуэль с Каэлом. Он по очереди готовит заклинания, игрок успевает ответить нужным знаком.
    // Против огня «Щит», против тьмы «Свет», против каменного щита «Толчок».
    // Если игрок заступился за Миру, она рядом: подсказывает нужный знак, времени больше, а каменный щит она пробивает сама.
    public sealed class DuelTask : StoryTask
    {
        const string AllyFlag = "mira_trust";

        struct Round
        {
            public Spell Counter;
            public string Attack;
            public string Shape;
            public Color Color;
            public string Sound;
        }

        static readonly Round[] Rounds =
        {
            new Round { Counter = Spell.Shield, Attack = "Каэл бросает огненную искру!", Shape = "зигзаг", Color = new Color(1f, 0.45f, 0.18f), Sound = "duel_fire" },
            new Round { Counter = Spell.Light, Attack = "Каэл призывает тьму!", Shape = "круг", Color = new Color(0.5f, 0.3f, 1f), Sound = "duel_dark" },
            new Round { Counter = Spell.Push, Attack = "Каэл прячется за каменным щитом!", Shape = "черту", Color = new Color(0.75f, 0.72f, 0.68f), Sound = "duel_stone" },
        };

        [SerializeField] Character kael;
        [SerializeField] Transform orb;
        [SerializeField] Renderer orbRenderer;
        [SerializeField] Light orbLight;
        [SerializeField] float roundTime = 7f;
        [SerializeField] float allyRoundTime = 9f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        MaterialPropertyBlock block;
        bool ally;
        int round;
        float timeLeft;
        float pause = -1f;
        bool roundOpen;
        int lastSecond;

        public override IReadOnlyList<Hotspot> Targets => Array.Empty<Hotspot>();

        int RoundCount => ally ? Rounds.Length - 1 : Rounds.Length;
        float RoundTime => ally ? allyRoundTime : roundTime;

        protected override void OnBegin()
        {
            ally = Context.State.Has(AllyFlag);
            round = 0;
            if (!ally)
            {
                Context.Toast("Против огня «Щит», против тьмы «Свет», против камня «Толчок»");
                pause = 2.2f;
                roundOpen = false;
                Context.ShowHint(Spell.None, "Дуэль",
                    "Огонь: «Щит», зигзаг\nТьма: «Свет», круг\nКамень: «Толчок», черта");
            }
            else
            {
                pause = 0.4f;
                roundOpen = false;
            }
            SetOrb(0f, Color.white);
        }

        void OpenRound()
        {
            Round current = Rounds[round];
            roundOpen = true;
            timeLeft = RoundTime;
            lastSecond = Mathf.CeilToInt(timeLeft);
            Context.Toast(current.Attack);
            Context.Sound(current.Sound);
            if (ally) Context.ShowHint(current.Counter, "Подсказка Миры", $"{SpellName(current.Counter)}: нарисуй {current.Shape}");
            if (kael != null) kael.Talk(0.8f);
        }

        void Update()
        {
            if (!Running) return;
            if (pause >= 0f)
            {
                pause -= Time.deltaTime;
                SetOrb(0f, Color.white);
                if (pause < 0f) OpenRound();
                return;
            }
            if (!roundOpen) return;

            timeLeft -= Time.deltaTime;
            // Последние три секунды тикают часы.
            int second = Mathf.CeilToInt(timeLeft);
            if (second < lastSecond)
            {
                lastSecond = second;
                if (second <= 3 && second > 0) Context.Sound("timer_tick");
            }
            float fraction = Mathf.Clamp01(timeLeft / RoundTime);
            Context.SetTimer(fraction);
            SetOrb(1f - fraction, Rounds[round].Color);
            if (timeLeft <= 0f) Fail("Время вышло! Каэл попадает. Ещё раз");
        }

        public override void OnSpell(Glyph glyph, Hotspot target)
        {
            if (!roundOpen) return;
            Round current = Rounds[round];
            if (glyph.Spell != current.Counter)
            {
                Fail(glyph.Spell == Spell.None ? "Знак не получился, Каэл попадает. Ещё раз" : $"{SpellName(glyph.Spell)} не спасает, Каэл попадает. Ещё раз");
                return;
            }

            roundOpen = false;
            Context.SetTimer(-1f);
            Vector3 burstAt = orb != null ? orb.position : transform.position;
            Context.Burst(burstAt, current.Color);
            if (kael != null) kael.Recoil();
            Context.Shake(0.35f);
            round++;

            if (round >= RoundCount)
            {
                if (ally) Context.Toast("Мира бьёт «Толчком» по щиту Каэла!");
                Context.Sound("duel_win");
                SetOrb(0f, Color.white);
                Complete();
                return;
            }
            Context.Toast("Отбито!");
            Context.Sound("duel_block");
            pause = 1.3f;
        }

        void Fail(string message)
        {
            roundOpen = false;
            Context.SetTimer(-1f);
            Context.Shake(0.8f);
            Context.Toast(message);
            Context.Sound("duel_hit");
            pause = 1.6f;
        }

        public override void ResetState()
        {
            base.ResetState();
            round = 0;
            pause = -1f;
            roundOpen = false;
            SetOrb(0f, Color.white);
        }

        protected override void OnEnd()
        {
            roundOpen = false;
            SetOrb(0f, Color.white);
        }

        void SetOrb(float charge, Color color)
        {
            if (orb != null)
            {
                orb.gameObject.SetActive(charge > 0.01f);
                orb.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.4f, charge);
            }
            if (orbRenderer != null)
            {
                block ??= new MaterialPropertyBlock();
                orbRenderer.GetPropertyBlock(block);
                block.SetColor(BaseColor, color);
                block.SetColor(EmissionColor, color * (1.5f + 2.5f * charge));
                orbRenderer.SetPropertyBlock(block);
            }
            if (orbLight != null)
            {
                orbLight.color = color;
                orbLight.intensity = 6f * charge;
            }
        }

    }
}
