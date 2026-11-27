using System.Collections.Generic;
using UnityEngine;

namespace SpellSystem
{
    public enum Spell
    {
        None,
        Light,
        Push,
        Shield
    }

    // Итог росчерка: заклинание, центр знака на экране, направление от начала к концу (для «Толчка») и размер в пикселях.
    public struct Glyph
    {
        public Spell Spell;
        public Vector2 Center;
        public Vector2 Direction;
        public float Size;
    }

    // Узнаёт знак по форме росчерка: круг для «Света», черта для «Толчка», зигзаг для «Щита».
    // Вместо шаблонов простые признаки формы: насколько линия прямая, замкнута ли она,
    // сколько в ней острых углов и на сколько градусов она поворачивает в сумме.
    public static class GlyphRecognizer
    {
        const int Samples = 48;
        const int CornerSpan = 3;
        const float CornerAngle = 80f;

        public static Glyph Recognize(IReadOnlyList<Vector2> stroke, float minSize)
        {
            var glyph = new Glyph { Spell = Spell.None };
            if (stroke == null || stroke.Count < 3) return glyph;

            List<Vector2> points = Resample(stroke, Samples);
            Vector2 min = points[0];
            Vector2 max = points[0];
            foreach (Vector2 point in points)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            Vector2 first = points[0];
            Vector2 last = points[points.Count - 1];
            float size = Mathf.Max(max.x - min.x, max.y - min.y);
            glyph.Center = (min + max) * 0.5f;
            glyph.Size = size;
            glyph.Direction = (last - first).sqrMagnitude > 0f ? (last - first).normalized : Vector2.zero;
            if (size < minSize) return glyph;

            float span = Vector2.Distance(first, last);
            float straightness = span / Mathf.Max(PathLength(points), 0.0001f);
            float closure = span / size;
            int corners = Corners(points);
            float turning = Turning(points);

            if (straightness > 0.85f) glyph.Spell = Spell.Push;
            else if (corners >= 2 && closure > 0.3f) glyph.Spell = Spell.Shield;
            else if (corners <= 1 && turning > 250f && (closure < 0.5f || turning > 320f)) glyph.Spell = Spell.Light;
            return glyph;
        }

        // Точки на равном расстоянии друг от друга вдоль росчерка: признаки не зависят от скорости руки.
        public static List<Vector2> Resample(IReadOnlyList<Vector2> stroke, int count)
        {
            var source = new List<Vector2>(stroke);
            float total = PathLength(source);
            var result = new List<Vector2>(count) { source[0] };
            if (total <= 0f)
            {
                while (result.Count < count) result.Add(source[0]);
                return result;
            }

            float interval = total / (count - 1);
            float carried = 0f;
            for (int i = 1; i < source.Count && result.Count < count; i++)
            {
                float segment = Vector2.Distance(source[i - 1], source[i]);
                if (segment > 0f && carried + segment >= interval)
                {
                    Vector2 point = Vector2.Lerp(source[i - 1], source[i], (interval - carried) / segment);
                    result.Add(point);
                    source.Insert(i, point);
                    carried = 0f;
                }
                else
                {
                    carried += segment;
                }
            }
            while (result.Count < count) result.Add(source[source.Count - 1]);
            return result;
        }

        static float PathLength(IReadOnlyList<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += Vector2.Distance(points[i - 1], points[i]);
            return length;
        }

        // Острые углы: направление до точки и после неё расходится сильнее CornerAngle. Соседние точки одного угла считаются вместе.
        static int Corners(List<Vector2> points)
        {
            int corners = 0;
            bool inCorner = false;
            for (int i = CornerSpan; i < points.Count - CornerSpan; i++)
            {
                Vector2 before = points[i] - points[i - CornerSpan];
                Vector2 after = points[i + CornerSpan] - points[i];
                if (before.sqrMagnitude < 1e-6f || after.sqrMagnitude < 1e-6f) continue;
                if (Vector2.Angle(before, after) > CornerAngle)
                {
                    if (!inCorner) corners++;
                    inCorner = true;
                }
                else
                {
                    inCorner = false;
                }
            }
            return corners;
        }

        // Сумма поворотов линии в градусах: у круга около 360.
        static float Turning(List<Vector2> points)
        {
            float sum = 0f;
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector2 before = points[i] - points[i - 1];
                Vector2 after = points[i + 1] - points[i];
                if (before.sqrMagnitude < 1e-8f || after.sqrMagnitude < 1e-8f) continue;
                sum += Mathf.Abs(Vector2.SignedAngle(before, after));
            }
            return sum;
        }
    }
}
