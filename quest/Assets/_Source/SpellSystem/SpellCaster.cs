using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpellSystem
{
    // Ловит росчерки мышью или пальцем. Короткое нажатие считается кликом по предмету, длинный росчерк распознаётся как знак.
    // След рисуется линией прямо перед камерой. Линия дочерняя для камеры и хранит точки в своих координатах,
    // поэтому след не уплывает, когда камера движется.
    public sealed class SpellCaster : MonoBehaviour
    {
        // Доли высоты экрана: смещение, которое ещё считается кликом, и самый маленький знак, который распознаётся.
        const float ClickSlop = 0.025f;
        const float MinGlyphSize = 0.07f;
        const float FadeTime = 0.5f;

        [SerializeField] Camera view;
        [SerializeField] LineRenderer trail;
        [SerializeField] float trailDepth = 0.5f;
        [SerializeField] Color drawColor = new Color(1f, 0.86f, 0.5f);
        [SerializeField] Color castColor = new Color(1f, 0.95f, 0.75f);
        [SerializeField] Color missColor = new Color(0.55f, 0.55f, 0.7f);

        readonly List<Vector2> stroke = new List<Vector2>();
        readonly List<Vector3> positions = new List<Vector3>();
        bool drawing;
        float fade = -1f;
        Color fadeColor;

        // Ловить знаки заклинаний.
        public bool Accepting { get; set; }
        // Ловить клики по предметам.
        public bool Clicking { get; set; }
        public bool Drawing => drawing;

        public event Action<Glyph> Cast;
        public event Action<Vector2> Clicked;

        void Update()
        {
            UpdateFade();
            if ((!Accepting && !Clicking) || Time.timeScale == 0f)
            {
                if (drawing) Cancel();
                return;
            }

            Vector2 pointer = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                if (!PointerOverUi()) Begin(pointer);
            }
            else if (drawing && Input.GetMouseButton(0))
            {
                Extend(pointer);
            }
            if (drawing && Input.GetMouseButtonUp(0)) Finish();
        }

        void Begin(Vector2 pointer)
        {
            drawing = true;
            fade = -1f;
            stroke.Clear();
            ClearTrail();
            stroke.Add(pointer);
            SetTrailColor(drawColor, 1f);
            if (Accepting) AddTrailPoint(pointer);
        }

        void Extend(Vector2 pointer)
        {
            if ((pointer - stroke[stroke.Count - 1]).sqrMagnitude < 16f) return;
            stroke.Add(pointer);
            if (Accepting) AddTrailPoint(pointer);
        }

        void Finish()
        {
            drawing = false;
            if (Extent() < Screen.height * ClickSlop)
            {
                ClearTrail();
                if (Clicking) Clicked?.Invoke(stroke[0]);
                return;
            }
            if (!Accepting)
            {
                ClearTrail();
                return;
            }

            Glyph glyph = GlyphRecognizer.Recognize(stroke, Screen.height * MinGlyphSize);
            fadeColor = glyph.Spell == Spell.None ? missColor : castColor;
            fade = FadeTime;
            Cast?.Invoke(glyph);
        }

        void Cancel()
        {
            drawing = false;
            ClearTrail();
        }

        void AddTrailPoint(Vector2 pointer)
        {
            Vector3 world = view.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, trailDepth));
            positions.Add(trail.transform.InverseTransformPoint(world));
            trail.positionCount = positions.Count;
            trail.SetPosition(positions.Count - 1, positions[positions.Count - 1]);
        }

        void ClearTrail()
        {
            positions.Clear();
            trail.positionCount = 0;
        }

        void UpdateFade()
        {
            if (fade < 0f) return;
            fade -= Time.unscaledDeltaTime;
            SetTrailColor(fadeColor, Mathf.Clamp01(fade / FadeTime));
            if (fade > 0f) return;
            fade = -1f;
            ClearTrail();
        }

        void SetTrailColor(Color color, float alpha)
        {
            trail.startColor = new Color(color.r, color.g, color.b, alpha * 0.35f);
            trail.endColor = new Color(color.r, color.g, color.b, alpha);
        }

        float Extent()
        {
            Vector2 min = stroke[0];
            Vector2 max = stroke[0];
            foreach (Vector2 point in stroke)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Mathf.Max(max.x - min.x, max.y - min.y);
        }

        static bool PointerOverUi()
        {
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            if (Input.touchCount > 0) return events.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return events.IsPointerOverGameObject();
        }
    }
}
