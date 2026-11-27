using System.Collections.Generic;
using NUnit.Framework;
using SpellSystem;
using UnityEngine;

namespace QuestTests
{
    // Распознавание знаков на синтетических росчерках: круги в обе стороны и с разной точки, черты, зигзаги,
    // неровная рука и формы, которые не должны срабатывать.
    public sealed class GlyphTests
    {
        const float MinSize = 40f;
        static readonly Vector2 Middle = new Vector2(400f, 300f);

        [Test]
        public void CirclesAreLight()
        {
            foreach (float radius in new[] { 60f, 150f })
            {
                foreach (float start in new[] { 0f, 90f, 200f })
                {
                    foreach (bool clockwise in new[] { true, false })
                    {
                        Glyph glyph = Recognize(Circle(radius, start, clockwise, 1f));
                        Assert.AreEqual(Spell.Light, glyph.Spell, $"r={radius} start={start} cw={clockwise}");
                    }
                }
            }
        }

        [Test]
        public void SlightlyOpenOrOverlappingCirclesAreLight()
        {
            Assert.AreEqual(Spell.Light, Recognize(Circle(100f, 30f, false, 0.9f)).Spell);
            Assert.AreEqual(Spell.Light, Recognize(Circle(100f, 30f, true, 1.25f)).Spell);
        }

        [Test]
        public void WobblyCircleIsLight()
        {
            var points = new List<Vector2>();
            for (int i = 0; i <= 80; i++)
            {
                float a = i / 80f * Mathf.PI * 2f;
                float r = 110f * (1f + 0.07f * Mathf.Sin(a * 7f)) * (1f + 0.15f * Mathf.Cos(a));
                points.Add(Middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f) * r);
            }
            Assert.AreEqual(Spell.Light, Recognize(points).Spell);
        }

        [Test]
        public void LinesArePushWithDirection()
        {
            Glyph right = Recognize(Line(new Vector2(200f, 300f), new Vector2(600f, 320f)));
            Assert.AreEqual(Spell.Push, right.Spell);
            Assert.Greater(right.Direction.x, 0.9f);

            Glyph left = Recognize(Line(new Vector2(600f, 300f), new Vector2(250f, 280f)));
            Assert.AreEqual(Spell.Push, left.Spell);
            Assert.Less(left.Direction.x, -0.9f);

            Assert.AreEqual(Spell.Push, Recognize(Line(new Vector2(200f, 200f), new Vector2(450f, 420f))).Spell);
        }

        [Test]
        public void ShakyLineIsStillPush()
        {
            var points = new List<Vector2>();
            for (int i = 0; i <= 40; i++) points.Add(new Vector2(200f + i * 10f, 300f + Mathf.Sin(i * 0.6f) * 5f + i * 0.4f));
            Assert.AreEqual(Spell.Push, Recognize(points).Spell);
        }

        [Test]
        public void ZigzagsAreShield()
        {
            Assert.AreEqual(Spell.Shield, Recognize(Poly(new Vector2(200f, 400f), new Vector2(450f, 400f), new Vector2(200f, 200f), new Vector2(450f, 200f))).Spell, "Z");
            Assert.AreEqual(Spell.Shield, Recognize(Poly(new Vector2(200f, 400f), new Vector2(260f, 200f), new Vector2(320f, 400f), new Vector2(380f, 200f), new Vector2(440f, 400f))).Spell, "W");
            Assert.AreEqual(Spell.Shield, Recognize(Poly(new Vector2(320f, 460f), new Vector2(250f, 320f), new Vector2(380f, 300f), new Vector2(310f, 140f))).Spell, "молния");
        }

        [Test]
        public void TinyHalfOrAngleShapesAreNothing()
        {
            Assert.AreEqual(Spell.None, Recognize(Circle(12f, 0f, false, 1f)).Spell, "слишком маленький круг");
            Assert.AreEqual(Spell.None, Recognize(Circle(100f, 0f, false, 0.5f)).Spell, "полукруг");
            Assert.AreEqual(Spell.None, Recognize(Poly(new Vector2(200f, 400f), new Vector2(300f, 200f), new Vector2(400f, 400f))).Spell, "галочка");
        }

        [Test]
        public void GlyphCenterIsTheMiddleOfTheShape()
        {
            Glyph glyph = Recognize(Circle(100f, 0f, false, 1f));
            Assert.Less(Vector2.Distance(glyph.Center, Middle), 6f);
        }

        // ---------- Росчерки ----------

        static Glyph Recognize(List<Vector2> points) => GlyphRecognizer.Recognize(points, MinSize);

        static List<Vector2> Circle(float radius, float startDegrees, bool clockwise, float turns)
        {
            var points = new List<Vector2>();
            int steps = Mathf.CeilToInt(64 * turns);
            for (int i = 0; i <= steps; i++)
            {
                float a = (startDegrees + (clockwise ? -1f : 1f) * 360f * turns * i / steps) * Mathf.Deg2Rad;
                points.Add(Middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return points;
        }

        static List<Vector2> Line(Vector2 from, Vector2 to) => Poly(from, to);

        static List<Vector2> Poly(params Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            for (int c = 1; c < corners.Length; c++)
            {
                for (int i = 1; i <= 16; i++) points.Add(Vector2.Lerp(corners[c - 1], corners[c], i / 16f));
            }
            return points;
        }
    }
}
