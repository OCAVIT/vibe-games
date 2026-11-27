using UnityEngine;

namespace LocationSystem
{
    // Предмет, с которым можно что-то сделать: свеча, баночка, стеллаж, руны.
    // Цель задачи мягко пульсирует светом, под курсором светится ярче и чуть подрастает.
    // Свечение идёт через _EmissionColor, поэтому у материалов предмета должна быть включена эмиссия.
    public sealed class Hotspot : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] string label;
        [SerializeField] Renderer[] renderers = new Renderer[0];
        [SerializeField] Color glow = new Color(1f, 0.78f, 0.38f);
        [SerializeField] Collider area;

        MaterialPropertyBlock block;
        float level;
        float grow;
        Vector3 baseScale;
        bool ready;

        public string Label => label;
        public bool Active { get; set; }
        public bool Hovered { get; set; }
        public Vector3 Center => area != null ? area.bounds.center : transform.position;

        void Awake()
        {
            ready = true;
            block = new MaterialPropertyBlock();
            baseScale = transform.localScale;
        }

        void OnDisable()
        {
            Hovered = false;
            level = 0f;
            grow = 0f;
            if (ready) Apply();
        }

        void Update()
        {
            float wanted = Hovered ? 1f : Active ? 0.35f + 0.25f * Mathf.Sin(Time.time * 3.2f) : 0f;
            level = Mathf.MoveTowards(level, wanted, Time.deltaTime * 3f);
            grow = Mathf.MoveTowards(grow, Hovered ? 1f : 0f, Time.deltaTime * 6f);
            Apply();
        }

        void Apply()
        {
            Color color = glow * (level * 1.6f);
            foreach (Renderer target in renderers)
            {
                if (target == null) continue;
                target.GetPropertyBlock(block);
                block.SetColor(EmissionColor, color);
                target.SetPropertyBlock(block);
            }
            transform.localScale = baseScale * (1f + 0.04f * grow);
        }
    }
}
