using System;
using System.Collections.Generic;
using SpellSystem;
using UnityEngine;

namespace LocationSystem
{
    // Класс зелий: зелье следа. Ингредиенты бросаются в котёл кликом по баночкам, порядок задан загадкой рецепта.
    // Ошибка сбрасывает варево, и рецепт начинается заново.
    public sealed class PotionTask : StoryTask
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Hotspot[] ingredients = new Hotspot[0];
        [SerializeField] Hotspot[] recipe = new Hotspot[0];
        [SerializeField] Renderer brew;
        [SerializeField] Light brewLight;
        [SerializeField] Color[] stages = new Color[0];

        MaterialPropertyBlock block;
        int step;

        public override bool UsesSpells => false;
        public override bool UsesClicks => true;
        public override IReadOnlyList<Hotspot> Targets => Running ? ingredients : Array.Empty<Hotspot>();

        protected override void OnBegin()
        {
            step = 0;
            ShowBrew();
            Context.ShowHint(Spell.None, "Рецепт зелья следа",
                "1. То, что светится в темноте\n2. То, что растёт только под луной\n3. То, что шепчет, если его встряхнуть\n\nНажимай на баночки по порядку");
            foreach (Hotspot ingredient in ingredients) ingredient.Active = true;
        }

        public override void OnClick(Hotspot target)
        {
            if (Array.IndexOf(ingredients, target) < 0 || step >= recipe.Length) return;
            Vector3 surface = brew != null ? brew.transform.position : target.transform.position;
            if (target == recipe[step])
            {
                step++;
                ShowBrew();
                Context.Burst(surface, StageColor(step));
                Context.Sound("potion_drop");
                if (step == recipe.Length) Context.Sound("potion_done");
                if (step == recipe.Length) Complete();
                else Context.Toast($"{target.Label} в котле: {step} из {recipe.Length}");
                return;
            }

            step = 0;
            ShowBrew();
            Context.Shake(0.5f);
            Context.Burst(surface, new Color(0.45f, 0.5f, 0.4f));
            Context.Sound("potion_wrong");
            Context.Toast($"{target.Label}? Котёл фыркает дымом. Начни рецепт сначала");
        }

        public override void ResetState()
        {
            base.ResetState();
            step = 0;
            ShowBrew();
        }

        protected override void OnEnd()
        {
            foreach (Hotspot ingredient in ingredients) if (ingredient != null) ingredient.Active = false;
        }

        Color StageColor(int index) => stages.Length == 0 ? Color.white : stages[Mathf.Clamp(index, 0, stages.Length - 1)];

        void ShowBrew()
        {
            Color color = StageColor(step);
            if (brew != null)
            {
                block ??= new MaterialPropertyBlock();
                brew.GetPropertyBlock(block);
                block.SetColor(BaseColor, color);
                block.SetColor(EmissionColor, color * (0.6f + step * 0.35f));
                brew.SetPropertyBlock(block);
            }
            if (brewLight != null)
            {
                brewLight.color = color;
                brewLight.intensity = 3f + step * 1.5f;
            }
        }
    }
}
