using System;
using System.Collections.Generic;
using SpellSystem;
using StorySystem;
using UnityEngine;

namespace LocationSystem
{
    // То, что задачам нужно от игры: флаги сюжета, камера, подсказки, короткие сообщения, таймер, тряска, вспышки и звуки.
    public interface IQuestContext
    {
        StoryState State { get; }
        Camera View { get; }
        void ShowHint(Spell spell, string title, string text);
        void HideHint();
        void Toast(string text);
        // Доля оставшегося времени от 0 до 1. Меньше нуля: спрятать таймер.
        void SetTimer(float fraction);
        void Shake(float strength);
        void Burst(Vector3 position, Color color);
        // Звуковой эффект по имени клипа из Audio/Sfx.
        void Sound(string id);
    }

    // Игровое действие внутри сцены: сюжет ждёт, пока игрок его выполнит.
    // Задача получает знаки заклинаний и клики по своим целям, а в конце сообщает о завершении.
    public abstract class StoryTask : MonoBehaviour
    {
        [SerializeField] string id;

        public string Id => id;
        public bool Running { get; private set; }
        public virtual bool UsesSpells => true;
        public virtual bool UsesClicks => false;
        // Предметы, на которые сейчас можно навести курсор или заклинание.
        public abstract IReadOnlyList<Hotspot> Targets { get; }

        protected IQuestContext Context { get; private set; }

        public event Action Completed;

        public void Begin(IQuestContext context)
        {
            Context = context;
            Running = true;
            OnBegin();
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            OnEnd();
        }

        public virtual void ResetState()
        {
            Running = false;
            OnEnd();
        }

        public virtual void OnSpell(Glyph glyph, Hotspot target) { }

        public virtual void OnClick(Hotspot target) { }

        protected abstract void OnBegin();

        protected virtual void OnEnd() { }

        protected void Complete()
        {
            if (!Running) return;
            Running = false;
            OnEnd();
            Completed?.Invoke();
        }

        protected static string SpellName(Spell spell)
        {
            switch (spell)
            {
                case Spell.Light: return "«Свет»";
                case Spell.Push: return "«Толчок»";
                case Spell.Shield: return "«Щит»";
                default: return "";
            }
        }

        // Что сказать, если нарисовано не то заклинание. shape в винительном падеже: «круг», «прямую черту», «зигзаг».
        protected static string WrongSpell(Glyph glyph, Spell wanted, string shape)
        {
            if (glyph.Spell == Spell.None) return $"Знак не получился. Нарисуй {shape}";
            return $"Это {SpellName(glyph.Spell)}, а нужен {SpellName(wanted)}. Нарисуй {shape}";
        }
    }
}
