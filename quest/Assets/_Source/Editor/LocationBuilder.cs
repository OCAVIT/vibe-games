using System;
using System.Collections.Generic;
using LocationSystem;
using UnityEngine;
using static BuildSystem.Parts;
using Object = UnityEngine.Object;

namespace BuildSystem
{
    // Четыре локации квеста: зал посвящения, класс зелий, библиотека, вершина башни.
    // В каждой комната, мебель, персонажи, предметы для задач, огни, ракурсы камеры и события сюжета.
    // Всё видимое собрано через Parts.AddModel: модель из Blockbench с тем же именем стоит вместо заглушки из примитивов.
    // Локации стоят далеко друг от друга, а включена всегда только одна.
    static class LocationBuilder
    {
        static readonly string[] BookColors = { "8E3B3B", "3B5E8E", "3B7E5E", "8E7A3B", "5B3B8E" };
        static readonly string[] WindowGlass = { "6F86D6", "8FA4EE", "DFE6FF" };

        sealed class Place
        {
            public Transform Root;
            public Location Location;
            public readonly List<CameraShot> Shots = new List<CameraShot>();
            public readonly List<Character> Characters = new List<Character>();
            public readonly List<StoryTask> Tasks = new List<StoryTask>();
            public readonly List<Cue> Cues = new List<Cue>();
            public readonly List<Flame> Flames = new List<Flame>();
        }

        // fitilGlow гаснет в концовке «Тень».
        public static Location[] BuildAll(GameObject fitilGlow)
        {
            return new[] { Hall(), Potions(), Library(), Tower(fitilGlow) };
        }

        // ---------- Зал посвящения ----------

        static Location Hall()
        {
            Place place = Begin("hall", "Hall", new Vector3(0f, 0f, 0f), 0.03f);
            Transform r = place.Root;
            Material wall = Mat("Hall Wall", "48445F");
            Material trim = Mat("Hall Trim", "5A5577");
            Material gold = Mat("Gold", "C9A24A", 0.55f);
            Material wood = Mat("Wood", "6B4A33");
            Material darkWood = Mat("Dark Wood", "4A3324");
            Model(r, "HallRoom", Vector3.zero, 0f, m => Room(m, new Vector3(16f, 9f, 24f), Mat("Hall Floor", "35324A"), wall), chunk: 6f);

            for (int i = 0; i < 4; i++)
            {
                float z = 4f + i * 5f;
                foreach (float x in new[] { -7.3f, 7.3f })
                {
                    Model(r, "HallColumn", new Vector3(x, 0f, z), 0f,
                        m => Part(m, PrimitiveType.Cube, "Column", new Vector3(0f, 4.5f, 0f), new Vector3(0.9f, 9f, 0.9f), trim), $"Column {(x < 0f ? "L" : "R")}{i + 1}");
                }
            }
            Material moonGlass = Mat("Moon Window", "6F86D6", 0.5f, "6F86D6", 1.1f);
            for (int i = 0; i < 3; i++)
            {
                float z = 6.5f + i * 5f;
                foreach (float x in new[] { -7.79f, 7.79f })
                {
                    Model(r, "HallWindow", new Vector3(x, 2.6f, z), x < 0f ? 90f : -90f,
                        m => Part(m, PrimitiveType.Cube, "Glass", new Vector3(0f, 2.4f, 0.03f), new Vector3(1.6f, 4.2f, 0.05f), moonGlass, null, false),
                        $"Window {(x < 0f ? "L" : "R")}{i + 1}", WindowGlass, 1.2f);
                }
            }
            foreach (float x in new[] { -4f, 4f })
            {
                Model(r, "HallTable", new Vector3(x, 0f, 9.5f), 0f, m =>
                {
                    Part(m, PrimitiveType.Cube, "Table Top", new Vector3(0f, 0.8f, 0f), new Vector3(1.6f, 0.12f, 9f), wood);
                    Part(m, PrimitiveType.Cube, "Table Base", new Vector3(0f, 0.38f, 0f), new Vector3(1.2f, 0.74f, 8.6f), darkWood);
                }, x < 0f ? "Table L" : "Table R");
            }
            Model(r, "Dais", new Vector3(0f, 0f, 19f), 0f, m => Part(m, PrimitiveType.Cube, "Dais", new Vector3(0f, 0.15f, 0f), new Vector3(9f, 0.3f, 4.6f), trim));
            Model(r, "Lectern", new Vector3(0f, 0.325f, 17.6f), 180f, m => Part(m, PrimitiveType.Cube, "Lectern", new Vector3(0f, 0.55f, 0f), new Vector3(1.4f, 1.1f, 0.7f), darkWood));
            Material banner = Mat("Banner", "4C3DA8");
            foreach (float x in new[] { -3.8f, 3.8f })
            {
                Model(r, "Banner", new Vector3(x, 5.4f, 23.78f), 180f,
                    m => Part(m, PrimitiveType.Cube, "Cloth", new Vector3(0f, 0f, 0.03f), new Vector3(1.7f, 4.2f, 0.06f), banner), x < 0f ? "Banner L" : "Banner R");
            }

            Model(r, "PortalArch", new Vector3(0f, -0.004f, 23.54f), 180f, m =>
            {
                Part(m, PrimitiveType.Cube, "Arch L", new Vector3(-1.45f, 1.9f, 0f), new Vector3(0.4f, 3.8f, 0.5f), gold);
                Part(m, PrimitiveType.Cube, "Arch R", new Vector3(1.45f, 1.9f, 0f), new Vector3(0.4f, 3.8f, 0.5f), gold);
                Part(m, PrimitiveType.Cube, "Arch Top", new Vector3(0f, 3.95f, 0f), new Vector3(3.3f, 0.4f, 0.5f), gold);
            }, glow: new[] { "9B8CFF" });
            GameObject portal = Part(r, PrimitiveType.Cube, "Portal", new Vector3(0f, 1.85f, 23.65f), new Vector3(2.5f, 3.7f, 0.04f),
                Mat("Portal", "8B7BFF", 0.2f, "8B7BFF", 2.2f), null, false);
            Light portalLight = PointLight(r, "Portal Light", new Vector3(0f, 2f, 22.6f), "9B8CFF", 8f, 10f);
            portal.SetActive(false);
            portalLight.gameObject.SetActive(false);

            Actor(place, "olvera", "Olvera", new Vector3(0f, 0.325f, 18.7f), new Vector3(0f, 0f, 6f), "43358F", "C9A24A", false, 1.85f);

            var stands = new List<Hotspot>();
            var standFlames = new List<Flame>();
            Material standGold = HotMat("Candle Stand", "C9A24A", 0.5f);
            // Средний подсвечник стоит на ковровой дорожке, его основание чуть выше пола.
            Vector3[] standSpots = { new Vector3(-2.6f, 0f, 13.6f), new Vector3(0f, 0.02f, 13f), new Vector3(2.6f, 0f, 13.6f) };
            for (int i = 0; i < standSpots.Length; i++)
            {
                Hotspot stand = Spot(r, $"Candle Stand {i + 1}", "Свеча", standSpots[i], new Vector3(0.9f, 1.9f, 0.9f), new Vector3(0f, 0.95f, 0f), m =>
                {
                    Part(m, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.05f, 0f), new Vector3(0.5f, 0.05f, 0.5f), standGold);
                    Part(m, PrimitiveType.Cylinder, "Stem", new Vector3(0f, 0.55f, 0f), new Vector3(0.12f, 0.5f, 0.12f), standGold);
                    Part(m, PrimitiveType.Cylinder, "Dish", new Vector3(0f, 1.08f, 0f), new Vector3(0.38f, 0.03f, 0.38f), standGold);
                }, Hex("FFC870"), "CandleStand");
                stands.Add(stand);
                standFlames.Add(Candle(place, stand.transform, "Candle", new Vector3(0f, 1.1f, 0f), 0.4f, true, 3f, 4.5f));
            }

            var floating = new List<Flame>();
            for (int i = 0; i < 14; i++)
            {
                float x = (i % 2 == 0 ? -4f : 4f) + ((i * 7) % 5 - 2) * 0.22f;
                float z = 5.6f + (i / 2) * 1.35f;
                float y = 3.3f + ((i * 37) % 5) * 0.2f;
                Flame candle = Candle(place, r, $"Floating Candle {i + 1}", new Vector3(x, y, z), 0.3f, false, 0f, 0f);
                candle.gameObject.AddComponent<Floater>();
                floating.Add(candle);
            }
            Flame tableGlowL = GlowFlame(place, r, "Table Glow L", new Vector3(-4f, 4.3f, 9.5f), "FFB565", 7f, 10f);
            Flame tableGlowR = GlowFlame(place, r, "Table Glow R", new Vector3(4f, 4.3f, 9.5f), "FFB565", 7f, 10f);
            Flame hallLight = GlowFlame(place, r, "Hall Light", new Vector3(0f, 7f, 14f), "FFD2A0", 14f, 26f);
            PointLight(r, "Moon Fill", new Vector3(0f, 6f, 4f), "7F93E6", 5f, 22f);
            PointLight(r, "Olvera Light", new Vector3(0f, 3.2f, 16.2f), "B8C4FF", 5f, 6f);

            var everything = new List<Flame>(standFlames);
            everything.AddRange(floating);
            everything.Add(tableGlowL);
            everything.Add(tableGlowR);
            everything.Add(hallLight);
            MakeCue(place, "candles_out", extinguish: everything.ToArray());
            var relight = new List<Flame>(floating) { tableGlowL, tableGlowR, hallLight };
            MakeCue(place, "passage", enable: new[] { portal, portalLight.gameObject }, ignite: relight.ToArray());

            var task = AddTask<CandlesTask>(place, "candles");
            Set(task, "candles", stands.ToArray());
            Set(task, "flames", standFlames.ToArray());

            Shot(place, "wide", new Vector3(0f, 3f, 2.2f), new Vector3(0f, 1.9f, 16f), 50f);
            Shot(place, "title", new Vector3(-4.6f, 4.1f, 3.2f), new Vector3(1.2f, 2.2f, 16f), 52f);
            Shot(place, "olvera", new Vector3(0.9f, 1.8f, 13.6f), new Vector3(0f, 1.4f, 18.7f), 34f);
            Shot(place, "candles", new Vector3(0f, 3f, 6.6f), new Vector3(0f, 0.55f, 13.3f), 44f);
            Shot(place, "passage", new Vector3(0f, 2.1f, 12.4f), new Vector3(0f, 1.4f, 23.5f), 46f);
            return Finish(place);
        }

        // ---------- Класс зелий ----------

        static Location Potions()
        {
            Place place = Begin("potions", "Potions", new Vector3(40f, 0f, 0f), 0.035f);
            Transform r = place.Root;
            Material darkWood = Mat("Dark Wood", "4A3324");
            Material wood = Mat("Wood", "6B4A33");
            Material iron = Mat("Iron", "2B2B33", 0.45f);
            Model(r, "PotionsRoom", Vector3.zero, 0f, m =>
            {
                Room(m, new Vector3(12f, 6f, 14f), Mat("Potion Floor", "2F3A3A"), Mat("Potion Wall", "3E4A47"));
                Part(m, PrimitiveType.Cube, "Door", new Vector3(5.78f, 1.3f, 5f), new Vector3(0.12f, 2.6f, 1.4f), wood);
            }, glow: WindowGlass, chunk: 6f);

            Model(r, "Cauldron", new Vector3(0f, 0f, 7.6f), 0f, m =>
            {
                Part(m, PrimitiveType.Cylinder, "Cauldron", new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.45f, 1.5f), iron);
                Part(m, PrimitiveType.Cylinder, "Cauldron Rim", new Vector3(0f, 0.92f, 0f), new Vector3(1.62f, 0.04f, 1.62f), iron);
                Part(m, PrimitiveType.Cube, "Embers", new Vector3(0f, 0.06f, 0f), new Vector3(1.1f, 0.08f, 1.1f), Mat("Embers", "FF6A2A", 0.2f, "FF6A2A", 1.6f), null, false);
            }, glow: new[] { "FF6A2A", "FFB347" }, emission: 2.2f);
            // Варево лежит внутри обода котла, чуть ниже его кромки.
            bool cauldronModel = HasModel("Cauldron");
            GameObject brew = Part(r, PrimitiveType.Cylinder, "Brew", new Vector3(0f, cauldronModel ? 0.91f : 0.95f, 7.6f),
                cauldronModel ? new Vector3(1.24f, 0.02f, 1.24f) : new Vector3(1.34f, 0.02f, 1.34f), Mat("Brew", "5FA36B", 0.7f, "000000", 1f), null, false);
            Light brewLight = PointLight(r, "Brew Light", new Vector3(0f, 1.7f, 7.6f), "7CFFB2", 3f, 6f);
            PointLight(r, "Ember Light", new Vector3(0f, 0.35f, 7.6f), "FF7A3D", 2.5f, 3f);

            Model(r, "WorkTable", new Vector3(-2.6f, 0f, 7.6f), 0f,
                m => Part(m, PrimitiveType.Cube, "Ingredient Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 4.6f), darkWood));
            string[] names = { "Драконий перец", "Светлячковая пыльца", "Болотная соль", "Лунный папоротник", "Шепчущий корень" };
            string[] models = { "JarPepper", "JarPollen", "JarSalt", "JarFern", "JarRoot" };
            string[] colors = { "C0392B", "FFE066", "7F8C6A", "9FB8E0", "7A5A8C" };
            Material cork = HotMat("Cork", "8A6A45");
            var jars = new Hotspot[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Material glass = HotMat($"Jar {i + 1}", colors[i], 0.6f);
                jars[i] = Spot(r, $"Jar {i + 1}", names[i], new Vector3(-2.6f, 0.9f, 5.8f + i * 0.9f), new Vector3(0.55f, 0.75f, 0.55f), new Vector3(0f, 0.32f, 0f), m =>
                {
                    Part(m, PrimitiveType.Cylinder, "Glass", new Vector3(0f, 0.22f, 0f), new Vector3(0.34f, 0.22f, 0.34f), glass);
                    Part(m, PrimitiveType.Cylinder, "Cork", new Vector3(0f, 0.5f, 0f), new Vector3(0.18f, 0.06f, 0.18f), cork);
                }, Hex("FFE3A0"), models[i]);
            }
            PointLight(jars[1].transform, "Pollen Glow", new Vector3(0f, 0.3f, 0f), "FFE066", 1.2f, 1.6f);

            Model(r, "RecipeBoard", new Vector3(1.8f, 2.4f, 13.78f), 180f, m =>
            {
                Part(m, PrimitiveType.Cube, "Recipe Board", new Vector3(0f, 0f, 0.05f), new Vector3(2.6f, 1.7f, 0.08f), Mat("Slate", "1F2A2A"));
                Part(m, PrimitiveType.Cube, "Board Frame", new Vector3(0f, 0f, 0.02f), new Vector3(2.8f, 1.9f, 0.04f), wood);
            });
            Model(r, "PotionShelf", new Vector3(5.79f, 0f, 9.5f), -90f, m =>
            {
                for (int i = 0; i < 3; i++) Part(m, PrimitiveType.Cube, $"Wall Shelf {i + 1}", new Vector3(0f, 1.4f + i * 0.9f, 0.3f), new Vector3(4f, 0.08f, 0.6f), wood);
            });
            Model(r, "DisplayCase", new Vector3(-3.9f, 0f, 12.4f), 180f,
                m => Part(m, PrimitiveType.Cube, "Display Case", new Vector3(0f, 0.8f, 0f), new Vector3(1.2f, 1.6f, 0.7f), Mat("Display Glass", "8FB8C8", 0.85f)));

            Actor(place, "arden", "Arden", new Vector3(2.4f, 0f, 10.2f), new Vector3(0f, 0f, 3f), "2C6650", "C8D96F", false, 1.8f);
            Actor(place, "mira", "Mira", new Vector3(-2.2f, 0f, 11.4f), new Vector3(0f, 0f, 3f), "8E3B6B", "FFD2E4", false, 1.6f);

            var trail = new GameObject("Trail");
            trail.transform.SetParent(r, false);
            Material step = Mat("Trail", "DDE6FF", 0.3f, "C9D6FF", 2.4f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = Vector3.Lerp(new Vector3(0.9f, 0.015f, 8.6f), new Vector3(5.3f, 0.015f, 5.2f), i / 8f);
                p.x += i % 2 == 0 ? 0.13f : -0.13f;
                Part(trail.transform, PrimitiveType.Cube, $"Step {i + 1}", p, new Vector3(0.18f, 0.02f, 0.32f), step, new Vector3(0f, -52f, 0f), false);
            }
            PointLight(trail.transform, "Trail Glow", new Vector3(3f, 0.6f, 6.8f), "C9D6FF", 4.5f, 5f);
            trail.SetActive(false);

            PointLight(r, "Lamp", new Vector3(0f, 5f, 6.5f), "FFD9A8", 9f, 16f);
            PointLight(r, "Front Fill", new Vector3(0f, 2.5f, 6f), "FFE2C0", 4f, 8f);
            PointLight(r, "Window Fill", new Vector3(-4f, 4f, 2f), "7F93E6", 3.5f, 12f);
            MakeCue(place, "trail", enable: new[] { trail });

            var task = AddTask<PotionTask>(place, "potion");
            Set(task, "ingredients", jars);
            Set(task, "recipe", new Object[] { jars[1], jars[3], jars[4] });
            Set(task, "brew", brew.GetComponent<Renderer>());
            Set(task, "brewLight", brewLight);
            Set(task, "stages", new[] { Hex("5FA36B"), Hex("E8D060"), Hex("7FA8E8"), Hex("E8EEFF") });

            Shot(place, "wide", new Vector3(0f, 2.6f, 1.2f), new Vector3(0f, 1.2f, 9f), 52f);
            Shot(place, "arden", new Vector3(0.9f, 1.8f, 7f), new Vector3(2.4f, 1.05f, 10.2f), 34f);
            Shot(place, "mira", new Vector3(-0.1f, 1.65f, 8.2f), new Vector3(-2.2f, 0.95f, 11.4f), 34f);
            Shot(place, "cauldron", new Vector3(-0.2f, 2.8f, 4.3f), new Vector3(-1.5f, 0.45f, 7.6f), 50f);
            Shot(place, "trail", new Vector3(1f, 3.2f, 3f), new Vector3(3.4f, -0.6f, 6.8f), 52f);
            return Finish(place);
        }

        // ---------- Библиотека ----------

        static Location Library()
        {
            Place place = Begin("library", "Library", new Vector3(80f, 0f, 0f), 0.035f);
            Transform r = place.Root;
            Model(r, "LibraryRoom", Vector3.zero, 0f, m => Room(m, new Vector3(14f, 8f, 18f), Mat("Library Floor", "3A2E2A"), Mat("Library Wall", "4A3B34")),
                glow: new[] { "6F86D6", "8FA4EE", "FFD28A" }, chunk: 6f);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    Model(r, "Bookshelf", new Vector3(side * 6.35f, 0f, 3.6f + i * 3.4f), side < 0 ? 90f : -90f, m => ShelfModel(m, false), $"Shelf {(side < 0 ? "L" : "R")}{i + 1}");
                }
            }

            var moving = new Hotspot[2];
            float[] shelfZ = { 7.2f, 10.6f };
            for (int i = 0; i < moving.Length; i++)
            {
                moving[i] = Spot(r, $"Moving Shelf {i + 1}", "Стеллаж", new Vector3(0f, 0f, shelfZ[i]), new Vector3(2.8f, 3.4f, 0.9f), new Vector3(0f, 1.7f, 0f),
                    m => ShelfModel(m, true), Hex("9FC0FF"), "Bookshelf");
                moving[i].transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            Hotspot runes = Spot(r, "Runes", "Руны", new Vector3(0f, 0f, 14.4f), new Vector3(2.9f, 0.4f, 2.9f), new Vector3(0f, 0.1f, 0f),
                m => Part(m, PrimitiveType.Cylinder, "Disc", new Vector3(0f, 0.02f, 0f), new Vector3(2.7f, 0.02f, 2.7f), HotMat("Rune Stone", "2A2440")),
                Hex("B9A6FF"), "RuneCircle");
            // Светящиеся руны висят чуть выше камня, чтобы их грани не совпали с его поверхностью.
            var revealed = new GameObject("Runes Revealed");
            revealed.transform.SetParent(r, false);
            revealed.transform.localPosition = new Vector3(0f, 0.03f, 14.4f);
            Material runeGlow = Mat("Rune Glow", "B9A6FF", 0.2f, "9B8CFF", 3f);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * 360f / 16f;
                float a = angle * Mathf.Deg2Rad;
                Part(revealed.transform, PrimitiveType.Cube, $"Rune {i + 1}", new Vector3(Mathf.Cos(a) * 1.05f, 0.05f, Mathf.Sin(a) * 1.05f),
                    new Vector3(0.12f, 0.02f, 0.3f), runeGlow, new Vector3(0f, -angle, 0f), false);
            }
            Part(revealed.transform, PrimitiveType.Cube, "Letter Stem", new Vector3(-0.12f, 0.05f, 0f), new Vector3(0.1f, 0.02f, 0.9f), runeGlow, null, false);
            Part(revealed.transform, PrimitiveType.Cube, "Letter Arm", new Vector3(0.12f, 0.055f, 0.2f), new Vector3(0.09f, 0.02f, 0.55f), runeGlow, new Vector3(0f, 40f, 0f), false);
            Part(revealed.transform, PrimitiveType.Cube, "Letter Leg", new Vector3(0.12f, 0.06f, -0.2f), new Vector3(0.09f, 0.02f, 0.55f), runeGlow, new Vector3(0f, -40f, 0f), false);
            PointLight(revealed.transform, "Rune Light", new Vector3(0f, 0.8f, 0f), "9B8CFF", 6f, 6f);
            revealed.SetActive(false);

            Material darkWood = Mat("Dark Wood", "4A3324");
            Model(r, "BookStand", new Vector3(3.3f, 0f, 13.4f), 180f, m =>
            {
                Part(m, PrimitiveType.Cube, "Book Stand", new Vector3(0f, 0.55f, 0f), new Vector3(0.5f, 1.1f, 0.5f), darkWood);
                Part(m, PrimitiveType.Cube, "Forbidden Book", new Vector3(0f, 1.16f, 0f), new Vector3(0.56f, 0.1f, 0.42f),
                    Mat("Forbidden Book", "3A1F4F", 0.3f, "7B3FB0", 0.9f), new Vector3(-15f, 0f, 0f));
            }, glow: new[] { "B070FF" }, emission: 2.4f);
            PointLight(r, "Book Glow", new Vector3(3.3f, 1.7f, 13.2f), "9B5BFF", 3f, 3.5f);

            PointLight(r, "Lamp L", new Vector3(-3f, 4.5f, 6f), "FFCF96", 7f, 12f);
            PointLight(r, "Lamp R", new Vector3(3f, 4.5f, 10f), "FFCF96", 7f, 12f);
            PointLight(r, "Moon Shaft", new Vector3(0f, 7f, 15f), "8FA4FF", 5f, 14f);

            var shelves = AddTask<ShelvesTask>(place, "shelves");
            Set(shelves, "shelves", moving);
            var runesTask = AddTask<RunesTask>(place, "runes");
            Set(runesTask, "runes", runes);
            Set(runesTask, "revealed", revealed);

            Shot(place, "wide", new Vector3(0f, 3.4f, 0.9f), new Vector3(0f, 1.6f, 10f), 50f);
            Shot(place, "shelves", new Vector3(0f, 2.3f, 2.6f), new Vector3(0f, 1f, 8.6f), 50f);
            Shot(place, "runes", new Vector3(0f, 3.9f, 10.4f), new Vector3(0f, 0f, 13.5f), 46f);
            Shot(place, "book", new Vector3(1.8f, 1.75f, 11f), new Vector3(3.3f, 0.6f, 13.4f), 36f);
            return Finish(place);
        }

        static void ShelfModel(Transform m, bool hot)
        {
            Material frame = hot ? HotMat("Moving Shelf", "4A3324") : Mat("Dark Wood", "4A3324");
            Part(m, PrimitiveType.Cube, "Frame", new Vector3(0f, 1.6f, 0f), new Vector3(2.6f, 3.2f, 0.8f), frame);
            for (int k = 0; k < 4; k++)
            {
                string hex = BookColors[k % BookColors.Length];
                Material books = hot ? HotMat($"Moving Books {k + 1}", hex) : Mat($"Books {k + 1}", hex);
                Part(m, PrimitiveType.Cube, $"Books {k + 1}", new Vector3(0f, 0.45f + k * 0.75f, 0.07f), new Vector3(2.3f, 0.52f, 0.7f), books);
            }
        }

        // ---------- Вершина Северной башни ----------

        static Location Tower(GameObject fitilGlow)
        {
            Place place = Begin("tower", "Tower", new Vector3(120f, 0f, 0f), 0.0025f);
            Transform r = place.Root;
            Material stone = Mat("Tower Stone", "4A4660");
            Model(r, "TowerTop", new Vector3(0f, 0f, 8f), 0f, m =>
            {
                Part(m, PrimitiveType.Cylinder, "Platform", new Vector3(0f, -0.2f, 0f), new Vector3(15f, 0.2f, 15f), stone);
                for (int i = 0; i < 20; i++)
                {
                    float a = i * Mathf.PI * 2f / 20f;
                    Part(m, PrimitiveType.Cube, $"Merlon {i + 1}", new Vector3(Mathf.Cos(a) * 7.3f, 0.55f, Mathf.Sin(a) * 7.3f), new Vector3(0.9f, 1.1f, 0.6f), stone,
                        new Vector3(0f, 90f - a * Mathf.Rad2Deg, 0f));
                }
            }, glow: new[] { "8EA4E8" }, chunk: 6f);
            float plinth = HasModel("TowerTop") ? 0.012f : 0f;
            Model(r, "Altar", new Vector3(0f, plinth, 10.9f), 0f,
                m => Part(m, PrimitiveType.Cylinder, "Altar", new Vector3(0f, 0.5f, 0f), new Vector3(1.3f, 0.5f, 1.3f), Mat("Altar Stone", "5E5A7A")), glow: new[] { "C9D6FF" });
            GameObject altarGlow = Part(r, PrimitiveType.Cylinder, "Altar Glow", new Vector3(0f, 1.025f + plinth, 10.9f), new Vector3(1.1f, 0.02f, 1.1f),
                Mat("Altar Glow", "9DB4FF", 0.2f, "9DB4FF", 1.6f), null, false);

            // Пол из колец камня чуть выше нуля: персонажи стоят на нём, а не в нём.
            float floor = HasModel("TowerTop") ? 0.02f : 0f;
            Character kael = Actor(place, "kael", "Kael", new Vector3(0f, floor, 9.9f), new Vector3(0f, 0f, 3f), "33333F", "C0392B", false, 1.85f);
            Actor(place, "mira", "Mira", new Vector3(-3f, floor, 5.8f), new Vector3(0f, 0f, 9.9f), "8E3B6B", "FFD2E4", true, 1.6f);
            Actor(place, "olvera", "Olvera", new Vector3(3f, floor, 5.6f), new Vector3(0f, 0f, 9f), "43358F", "C9A24A", true, 1.85f);

            var key = new GameObject("Moon Key").transform;
            key.SetParent(r, false);
            key.localPosition = new Vector3(0.42f, 1.25f, 9.4f);
            Material keyMat = Mat("Moon Key", "D8E4FF", 0.6f, "9DB4FF", 1.8f);
            AddModel(key, "MoonKey", m =>
            {
                Part(m, PrimitiveType.Cube, "Bow", new Vector3(0f, 0.12f, 0f), new Vector3(0.16f, 0.16f, 0.04f), keyMat, new Vector3(0f, 0f, 45f), false);
                Part(m, PrimitiveType.Cube, "Shaft", new Vector3(0f, -0.06f, 0f), new Vector3(0.04f, 0.28f, 0.04f), keyMat, null, false);
                Part(m, PrimitiveType.Cube, "Bit", new Vector3(0.04f, -0.17f, 0f), new Vector3(0.08f, 0.05f, 0.04f), keyMat, null, false);
            }, emission: 1.6f);
            PointLight(key, "Key Glow", Vector3.zero, "BFD0FF", 2.5f, 2.5f);
            Transform keyFloor = Marker(r, "Key Floor", new Vector3(0f, 0.12f, 7.2f), new Vector3(0f, 30f, 90f));
            Transform keyAltar = Marker(r, "Key Altar", new Vector3(0f, 1.3f + plinth, 10.9f), Vector3.zero);
            Transform keyHand = Marker(r, "Key Hand", new Vector3(0.3f, 1.5f, 5.3f), new Vector3(0f, 200f, 0f));

            GameObject orb = Part(r, PrimitiveType.Sphere, "Duel Orb", new Vector3(0.45f, 1.4f, 9.3f), Vector3.one * 0.2f,
                Mat("Duel Orb", "FFFFFF", 0.2f, "000000", 1f), null, false);
            Light orbLight = PointLight(orb.transform, "Orb Light", Vector3.zero, "FF7A3D", 0f, 4f);
            orb.SetActive(false);

            var torches = new List<Flame>();
            Material darkWood = Mat("Dark Wood", "4A3324");
            bool torchModel = HasModel("Torch");
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a) * 6.5f, 0f, 8f + Mathf.Sin(a) * 6.5f);
                Model(r, "Torch", p + Vector3.up * floor, 0f,
                    m => Part(m, PrimitiveType.Cylinder, "Torch Pole", Vector3.up * 0.7f, new Vector3(0.12f, 0.7f, 0.12f), darkWood), $"Torch Stand {i + 1}", new[] { "FF8A3D" }, 2f);
                // У модели факела огонь горит прямо над углями, у заглушки над восковой свечой.
                torches.Add(torchModel
                    ? Candle(place, r, $"Torch {i + 1}", p + Vector3.up * (floor + 1.36f), 0f, true, 5f, 7f)
                    : Candle(place, r, $"Torch {i + 1}", p + Vector3.up * 1.4f, 0.12f, true, 5f, 7f));
            }

            Part(r, PrimitiveType.Sphere, "Moon", new Vector3(14f, 26f, 70f), Vector3.one * 9f, Mat("Moon", "FFF6D8", 0.1f, "FFF6D8", 5f), null, false);
            var random = new System.Random(11);
            Material star = Mat("Star", "FFFFFF", 0f, "DDE6FF", 2.2f);
            for (int i = 0; i < 70; i++)
            {
                float yaw = (float)(random.NextDouble() * 150.0 - 75.0) * Mathf.Deg2Rad;
                float pitch = (float)(random.NextDouble() * 55.0 + 8.0) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * 85f + new Vector3(0f, 0f, 8f);
                float size = 0.18f + (float)random.NextDouble() * 0.3f;
                Part(r, PrimitiveType.Cube, $"Star {i + 1}", p, Vector3.one * size, star, new Vector3(0f, 0f, 45f), false);
            }

            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(r, false);
            moon.type = LightType.Directional;
            moon.color = Hex("9DB4FF");
            moon.intensity = 1.1f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.6f;
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(-14f, -26f, -62f));
            Light castleGlow = PointLight(r, "Castle Glow", new Vector3(0f, 3f, 8f), "FFC98A", 12f, 18f);
            castleGlow.gameObject.SetActive(false);
            Light shadowGlow = PointLight(r, "Shadow Glow", new Vector3(0f, 2.5f, 7f), "8A3DFF", 12f, 18f);
            shadowGlow.gameObject.SetActive(false);

            MakeCue(place, "key_drop", mover: key, moveTarget: keyFloor);
            MakeCue(place, "castle_light", enable: new[] { castleGlow.gameObject }, ignite: torches.ToArray(), mover: key, moveTarget: keyAltar);
            var dark = new List<GameObject> { altarGlow };
            if (fitilGlow != null) dark.Add(fitilGlow);
            MakeCue(place, "shadow", enable: new[] { shadowGlow.gameObject }, disable: dark.ToArray(), extinguish: torches.ToArray(), mover: key, moveTarget: keyHand);

            var duel = AddTask<DuelTask>(place, "duel");
            Set(duel, "kael", kael);
            Set(duel, "orb", orb.transform);
            Set(duel, "orbRenderer", orb.GetComponent<Renderer>());
            Set(duel, "orbLight", orbLight);

            Shot(place, "wide", new Vector3(0f, 2.5f, 1.4f), new Vector3(0f, 2.4f, 10f), 52f);
            Shot(place, "kael", new Vector3(0.7f, 1.85f, 6.5f), new Vector3(0f, 1.1f, 9.9f), 34f);
            Shot(place, "mira", new Vector3(-1.2f, 1.7f, 3.4f), new Vector3(-3f, 0.95f, 5.8f), 38f);
            Shot(place, "olvera", new Vector3(1.4f, 1.75f, 3.2f), new Vector3(3f, 1.1f, 5.6f), 38f);
            Shot(place, "duel", new Vector3(0f, 2f, 5f), new Vector3(0f, 1.15f, 9.9f), 42f);
            Shot(place, "key", new Vector3(0.5f, 1.6f, 5f), new Vector3(0f, -0.4f, 7f), 42f);
            return Finish(place);
        }

        // ---------- Детали ----------

        static Place Begin(string id, string name, Vector3 origin, float fog)
        {
            var root = new GameObject(name).transform;
            root.position = origin;
            var location = root.gameObject.AddComponent<Location>();
            Set(location, "id", id);
            Set(location, "fogDensity", fog);
            return new Place { Root = root, Location = location };
        }

        static Location Finish(Place place)
        {
            Set(place.Location, "shots", place.Shots.ToArray());
            Set(place.Location, "characters", place.Characters.ToArray());
            Set(place.Location, "tasks", place.Tasks.ToArray());
            Set(place.Location, "cues", place.Cues.ToArray());
            Set(place.Location, "flames", place.Flames.ToArray());
            return place.Location;
        }

        // Неподвижная модель в локации: своя точка, поворот вокруг вертикали и заглушка на случай, если модели нет.
        static Transform Model(Transform parent, string model, Vector3 position, float yaw, Action<Transform> placeholder, string name = null,
            string[] glow = null, float emission = 0f, float chunk = 0f)
        {
            var root = new GameObject(name ?? model).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            AddModel(root, model, placeholder, false, emission, glow, chunk);
            return root;
        }

        // Комната-заглушка без передней стены: камера смотрит из неё.
        static void Room(Transform parent, Vector3 size, Material floor, Material wall)
        {
            float cz = size.z / 2f;
            Part(parent, PrimitiveType.Cube, "Floor", new Vector3(0f, -0.1f, cz), new Vector3(size.x, 0.2f, size.z + 2f), floor);
            Part(parent, PrimitiveType.Cube, "Back Wall", new Vector3(0f, size.y / 2f, size.z), new Vector3(size.x, size.y, 0.4f), wall);
            Part(parent, PrimitiveType.Cube, "Left Wall", new Vector3(-size.x / 2f, size.y / 2f, cz), new Vector3(0.4f, size.y, size.z + 2f), wall);
            Part(parent, PrimitiveType.Cube, "Right Wall", new Vector3(size.x / 2f, size.y / 2f, cz), new Vector3(0.4f, size.y, size.z + 2f), wall);
            Part(parent, PrimitiveType.Cube, "Ceiling", new Vector3(0f, size.y, cz), new Vector3(size.x, 0.3f, size.z + 2f), wall);
        }

        static void Shot(Place place, string name, Vector3 position, Vector3 lookAt, float fov)
        {
            var shot = new GameObject(name).AddComponent<CameraShot>();
            shot.transform.SetParent(place.Root, false);
            shot.transform.localPosition = position;
            shot.transform.localRotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            Set(shot, "fov", fov);
            place.Shots.Add(shot);
        }

        static Transform Marker(Transform parent, string name, Vector3 position, Vector3 euler)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = position;
            marker.localRotation = Quaternion.Euler(euler);
            return marker;
        }

        static Character Actor(Place place, string id, string modelName, Vector3 position, Vector3 faceToward, string robeHex, string accentHex,
            bool hidden, float height)
        {
            var root = new GameObject(modelName).transform;
            root.SetParent(place.Root, false);
            root.localPosition = position;
            Vector3 facing = faceToward - position;
            facing.y = 0f;
            root.localRotation = Quaternion.LookRotation(facing.sqrMagnitude > 0f ? facing : Vector3.back);
            Material robe = Mat(modelName + " Robe", robeHex);
            Material accent = Mat(modelName + " Accent", accentHex, 0.35f);
            Material skin = Mat("Skin", "E9C3A0", 0.3f);
            Transform model = AddModel(root, modelName, m =>
            {
                float body = height * 0.78f;
                Part(m, PrimitiveType.Capsule, "Body", new Vector3(0f, body / 2f, 0f), new Vector3(0.62f, body / 2f, 0.5f), robe);
                Part(m, PrimitiveType.Sphere, "Head", new Vector3(0f, body + 0.2f, 0f), new Vector3(0.38f, 0.42f, 0.38f), skin);
                Part(m, PrimitiveType.Cube, "Nose", new Vector3(0f, body + 0.2f, 0.19f), new Vector3(0.06f, 0.08f, 0.06f), skin);
                Part(m, PrimitiveType.Cube, "Sash", new Vector3(0f, body * 0.62f, 0.02f), new Vector3(0.66f, 0.1f, 0.54f), accent);
            });
            var character = root.gameObject.AddComponent<Character>();
            Set(character, "id", id);
            Set(character, "body", model);
            Set(character, "startsHidden", hidden);
            if (hidden) root.gameObject.SetActive(false);
            place.Characters.Add(character);
            return character;
        }

        // Предмет для задачи. model: имя модели, если оно не совпадает с именем объекта (у трёх подсвечников одна модель).
        static Hotspot Spot(Transform parent, string name, string label, Vector3 position, Vector3 colliderSize, Vector3 colliderCenter,
            Action<Transform> placeholder, Color glow, string model = null)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            Transform view = AddModel(root, model ?? name, placeholder, hot: true);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.size = colliderSize;
            box.center = colliderCenter;
            var spot = root.gameObject.AddComponent<Hotspot>();
            Set(spot, "label", label);
            Set(spot, "renderers", view.GetComponentsInChildren<Renderer>());
            Set(spot, "glow", glow);
            Set(spot, "area", box);
            return spot;
        }

        // Свеча или факел: воск, язычок пламени и, если intensity больше нуля, точечный свет.
        // height 0: без воска, огонь сразу над точкой, как у факела на углях.
        static Flame Candle(Place place, Transform parent, string name, Vector3 position, float height, bool withLight, float intensity, float range)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            if (height > 0f)
            {
                Part(root, PrimitiveType.Cylinder, "Wax", new Vector3(0f, height / 2f, 0f), new Vector3(0.1f, height / 2f, 0.1f), Mat("Wax", "EFE6D0", 0.3f));
            }
            GameObject fire = Part(root, PrimitiveType.Sphere, "Fire", new Vector3(0f, height + 0.07f, 0f), new Vector3(0.07f, 0.13f, 0.07f),
                Mat("Flame", "FFD27A", 0f, "FF9A3D", 3.2f), null, false);
            if (height <= 0f) fire.transform.localScale = new Vector3(0.16f, 0.26f, 0.16f);
            var flame = root.gameObject.AddComponent<Flame>();
            Set(flame, "fire", fire.transform);
            if (withLight)
            {
                Light light = PointLight(root, "Glow", new Vector3(0f, height + 0.2f, 0f), "FFB565", intensity, range);
                Set(flame, "glow", light);
                Set(flame, "intensity", intensity);
            }
            place.Flames.Add(flame);
            return flame;
        }

        // Огонь без пламени: тёплый свет над столами или под потолком, гаснет и разгорается вместе со свечами.
        static Flame GlowFlame(Place place, Transform parent, string name, Vector3 position, string hex, float intensity, float range)
        {
            Light light = PointLight(parent, name, position, hex, intensity, range);
            var flame = light.gameObject.AddComponent<Flame>();
            Set(flame, "glow", light);
            Set(flame, "intensity", intensity);
            place.Flames.Add(flame);
            return flame;
        }

        static Light PointLight(Transform parent, string name, Vector3 position, string hex, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = Hex(hex);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        static void MakeCue(Place place, string id, GameObject[] enable = null, GameObject[] disable = null, Flame[] ignite = null, Flame[] extinguish = null,
            Transform mover = null, Transform moveTarget = null)
        {
            var cue = new GameObject("Cue " + id).AddComponent<Cue>();
            cue.transform.SetParent(place.Root, false);
            Set(cue, "id", id);
            if (enable != null) Set(cue, "enable", enable);
            if (disable != null) Set(cue, "disable", disable);
            if (ignite != null) Set(cue, "ignite", ignite);
            if (extinguish != null) Set(cue, "extinguish", extinguish);
            if (mover != null) Set(cue, "mover", mover);
            if (moveTarget != null) Set(cue, "moveTarget", moveTarget);
            place.Cues.Add(cue);
        }

        static T AddTask<T>(Place place, string id) where T : StoryTask
        {
            var go = new GameObject("Task " + id);
            go.transform.SetParent(place.Root, false);
            var task = go.AddComponent<T>();
            Set(task, "id", id);
            place.Tasks.Add(task);
            return task;
        }

        // Матовый материал. Если задан emissionHex, светится этим цветом с силой emission.
        static Material Mat(string name, string hex, float smoothness = 0.15f, string emissionHex = null, float emission = 0f)
        {
            Color? glow = emissionHex != null ? Hex(emissionHex) * emission : (Color?)null;
            return Lit(name, Hex(hex), smoothness, glow);
        }

        // Материал предмета для задачи: эмиссия включена и пока чёрная, подсветку даёт Hotspot.
        static Material HotMat(string name, string hex, float smoothness = 0.2f) => Lit(name + " Hot", Hex(hex), smoothness, Color.black);
    }
}
