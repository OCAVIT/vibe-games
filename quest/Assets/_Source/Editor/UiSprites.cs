using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildSystem
{
    // Спрайты интерфейса, нарисованные кодом: скруглённые плашки, мягкая тень, монета, стрелка, виньетка, линии скорости.
    // Белые с прозрачностью, цвет задаёт Image. Края сглажены, у плашек 9-slice, поэтому они тянутся без искажения углов.
    static class UiSprites
    {
        const string Folder = Parts.Root + "/UI";

        public static Sprite Rounded => Make("Rounded", 96, 96, new Vector4(32f, 32f, 32f, 32f),
            (x, y) => Coverage(RoundedBox(x - 48f, y - 48f, 48f, 48f, 30f)));

        public static Sprite Shadow => Make("Shadow", 128, 128, new Vector4(58f, 58f, 58f, 58f),
            (x, y) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(RoundedBox(x - 64f, y - 64f, 30f, 30f, 18f) / 30f)));

        public static Sprite Circle => Make("Circle", 128, 128, Vector4.zero,
            (x, y) => Coverage(Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) - 61f));

        // Монета в оттенках серого: после тона Image даёт тёмный ободок, светлую середину и выбитое кольцо.
        public static Sprite Coin => Make("Coin", 128, 128, Vector4.zero, (x, y) =>
        {
            float r = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f));
            float alpha = Coverage(r - 61f);
            float shade = r > 50f ? 0.72f : r > 36f && r < 41f ? 0.8f : 1f;
            float shine = Mathf.Clamp01(1f - Mathf.Abs((x - y) / 128f + 0.25f) * 6f) * (r < 50f ? 0.12f : 0f);
            return new Color(Mathf.Min(1f, shade + shine), Mathf.Min(1f, shade + shine), Mathf.Min(1f, shade + shine), alpha);
        });

        // Стрелка вверх. Для других направлений Image поворачивается.
        public static Sprite Arrow => Make("Arrow", 64, 64, Vector4.zero, (x, y) => Supersample(x, y, (sx, sy) =>
        {
            float u = sx / 32f - 1f;
            float v = sy / 32f - 1f;
            bool head = v >= 0.05f && v <= 0.85f && Mathf.Abs(u) <= (0.85f - v) * 0.95f;
            bool stem = Mathf.Abs(u) <= 0.17f && v >= -0.8f && v < 0.1f;
            return head || stem;
        }));

        public static Sprite Vignette => Make("Vignette", 256, 256, Vector4.zero, (x, y) =>
        {
            float u = x / 128f - 1f;
            float v = y / 128f - 1f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.35f, Mathf.Sqrt(u * u + v * v))) * 0.85f;
        });

        // Затемнение слева направо: под текстом заставки.
        public static Sprite SideFade => Make("Side Fade", 256, 8, Vector4.zero, (x, y) => Mathf.Pow(1f - x / 256f, 1.6f) * 0.88f);

        // Линии скорости: тонкие лучи от краёв к центру, середина прозрачная.
        public static Sprite SpeedLines
        {
            get
            {
                const int Rays = 140;
                var random = new System.Random(7);
                var width = new float[Rays];
                var start = new float[Rays];
                for (int i = 0; i < Rays; i++)
                {
                    bool present = random.NextDouble() < 0.55;
                    width[i] = present ? 0.12f + (float)random.NextDouble() * 0.3f : 0f;
                    start[i] = 0.5f + (float)random.NextDouble() * 0.35f;
                }
                return Make("Speed Lines", 512, 512, Vector4.zero, (x, y) =>
                {
                    float u = x / 256f - 1f;
                    float v = y / 256f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float angle = (Mathf.Atan2(v, u) / (Mathf.PI * 2f) + 1f) % 1f * Rays;
                    int ray = Mathf.Min(Rays - 1, (int)angle);
                    float across = Mathf.Abs(angle - ray - 0.5f) * 2f;
                    if (width[ray] <= 0f || across > width[ray]) return 0f;
                    float edge = 1f - across / width[ray];
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start[ray], start[ray] + 0.25f, r)) * edge;
                });
            }
        }

        // Мягкое свечение для значков.
        public static Sprite Glow => Make("Glow", 128, 128, Vector4.zero, (x, y) =>
        {
            float u = x / 64f - 1f;
            float v = y / 64f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r);
        });

        // Знаки заклинаний для подсказок: круг для «Света», черта со стрелкой для «Толчка», зигзаг для «Щита».
        public static Sprite GlyphCircle => Make("Glyph Circle", 128, 128, Vector4.zero,
            (x, y) => Stroke(Mathf.Abs(Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) - 42f)));

        public static Sprite GlyphLine => Make("Glyph Line", 128, 128, Vector4.zero, (x, y) => Stroke(Mathf.Min(
            Segment(x, y, 18f, 64f, 106f, 64f), Mathf.Min(Segment(x, y, 106f, 64f, 86f, 84f), Segment(x, y, 106f, 64f, 86f, 44f)))));

        public static Sprite GlyphZigzag => Make("Glyph Zigzag", 128, 128, Vector4.zero, (x, y) => Stroke(Mathf.Min(
            Segment(x, y, 24f, 96f, 104f, 96f), Mathf.Min(Segment(x, y, 104f, 96f, 24f, 32f), Segment(x, y, 24f, 32f, 104f, 32f)))));

        // Линия толщиной 7 пикселей со сглаженным краем.
        static float Stroke(float distance) => Mathf.Clamp01(4f - distance);

        static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            float cx = ax + t * dx - px;
            float cy = ay + t * dy - py;
            return Mathf.Sqrt(cx * cx + cy * cy);
        }

        static Sprite Make(string name, int width, int height, Vector4 border, Func<float, float, float> alpha)
        {
            return Make(name, width, height, border, (x, y) => new Color(1f, 1f, 1f, alpha(x, y)));
        }

        static Sprite Make(string name, int width, int height, Vector4 border, Func<float, float, Color> pixel)
        {
            // Файл перерисовывается при каждой сборке, .meta и ссылки на спрайт остаются прежними.
            string path = $"{Folder}/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++) texture.SetPixel(px, py, pixel(px + 0.5f, py + 0.5f));
            }
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Расстояние со знаком до скруглённого прямоугольника с центром в 0: меньше нуля внутри.
        static float RoundedBox(float x, float y, float halfWidth, float halfHeight, float radius)
        {
            float qx = Mathf.Abs(x) - (halfWidth - radius);
            float qy = Mathf.Abs(y) - (halfHeight - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        // Сглаженный край шириной в пиксель.
        static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);

        static float Supersample(float x, float y, Func<float, float, bool> inside)
        {
            const int Samples = 4;
            int hits = 0;
            for (int i = 0; i < Samples; i++)
            {
                for (int j = 0; j < Samples; j++)
                {
                    if (inside(x - 0.5f + (i + 0.5f) / Samples, y - 0.5f + (j + 0.5f) / Samples)) hits++;
                }
            }
            return hits / (float)(Samples * Samples);
        }
    }
}
