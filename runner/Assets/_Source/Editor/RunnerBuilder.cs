using System;
using System.IO;
using CameraSystem;
using GameSystem;
using PlayerSystem;
using TrackSystem;
using UISystem;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BuildSystem
{
    // Собирает раннер из кода: URP, материалы, префабы, сцену и настройки проекта.
    // Вместо моделей пока заглушки из примитивов. У каждого префаба внешний вид лежит в дочернем объекте Model,
    // а логика и хитбокс на корне. Если в Assets/_Presentation/Models лежит модель с именем префаба
    // (Runner, Hurdle, Gate, Wall, Train, Coin, TrackSegment), пересборка поставит её вместо заглушки.
    public static class RunnerBuilder
    {
        public const string ScenePath = Root + "/Scenes/Runner.unity";

        const string Root = "Assets/_Presentation";
        const string MaterialsFolder = Root + "/Materials";
        const string PrefabsFolder = Root + "/Prefabs";
        const string ModelsFolder = Root + "/Models";
        const string RenderingFolder = Root + "/Rendering";
        const string SettingsPath = Root + "/Settings/RunnerSettings.asset";
        const string GameTitle = "Runner";

        const float TrainLength = 24f;
        const float SegmentLength = 30f;

        static readonly Color SkyColor = Hex("A9C4DE");
        static readonly Color AccentColor = Hex("FFC83D");
        static readonly Color SoftTextColor = Hex("D8DEE9");

        [MenuItem("Runner/Rebuild Scene and Prefabs", priority = 1)]
        public static void Rebuild()
        {
            ApplyProjectSettings();
            EnsureRenderPipeline();

            // Сцена создаётся первой: новая сцена выгружает уже загруженные ассеты, и ссылки на префабы обнулились бы.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RunnerSettings settings = LoadOrCreateSettings();

            RunnerMotor runnerPrefab = MakeRunner();
            Obstacle hurdle = MakeHurdle();
            Obstacle gate = MakeGate();
            Obstacle wall = MakeWall();
            Obstacle train = MakeTrain();
            Coin coin = MakeCoin();
            TrackSegment segment = MakeSegment(settings.lanes);

            MakeLighting();

            var runnerObject = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab.gameObject);
            var runner = runnerObject.GetComponent<RunnerMotor>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(FollowCamera))
            {
                tag = "MainCamera"
            };
            var view = cameraObject.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = SkyColor;
            view.nearClipPlane = 0.3f;
            view.farClipPlane = 220f;
            view.fieldOfView = 60f;
            var followCamera = cameraObject.GetComponent<FollowCamera>();
            Set(followCamera, "target", runner.transform);
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 3.4f, -6.5f), Quaternion.Euler(15f, 0f, 0f));

            var track = new GameObject("Track").AddComponent<TrackGenerator>();
            Set(track, "segmentPrefab", segment);
            Set(track, "hurdlePrefab", hurdle);
            Set(track, "gatePrefab", gate);
            Set(track, "wallPrefab", wall);
            Set(track, "trainPrefab", train);
            Set(track, "coinPrefab", coin);

            HudView hud = MakeHud();
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var flow = new GameObject("Game").AddComponent<GameFlow>();
            Set(flow, "settings", settings);
            Set(flow, "runner", runner);
            Set(flow, "runnerView", runner.GetComponent<RunnerView>());
            Set(flow, "track", track);
            Set(flow, "followCamera", followCamera);
            Set(flow, "hud", hud);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[RunnerBuilder] Scene saved: {ScenePath}");
        }

        // ---------- Настройки проекта ----------

        static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "OCAVIT";
            PlayerSettings.productName = GameTitle;
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            // Хостинг может не отдавать заголовок Content-Encoding для готовых .br, тогда файлы распаковывает сам загрузчик.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        // Forward, а не Forward+: так URP одинаково работает в редакторе и в браузере.
        static void EnsureRenderPipeline()
        {
            string pipelinePath = RenderingFolder + "/RunnerPipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                Directory.CreateDirectory(RenderingFolder);
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.renderingMode = RenderingMode.Forward;
                AssetDatabase.CreateAsset(renderer, RenderingFolder + "/RunnerRenderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 70f;
            pipeline.shadowCascadeCount = 1;
            pipeline.mainLightShadowmapResolution = 2048;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        // Баланс переживает пересборку сцены: существующий ассет не перезаписывается.
        static RunnerSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RunnerSettings>(SettingsPath);
            if (settings != null)
            {
                EditorUtility.SetDirty(settings);
                return settings;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<RunnerSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        static void MakeLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("FFF4E0");
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("B9C9DD");
            RenderSettings.ambientEquatorColor = Hex("8C9AAE");
            RenderSettings.ambientGroundColor = Hex("4C566A");
            // Туман того же цвета, что и небо: новые куски дороги появляются вдали незаметно.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyColor;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 150f;
        }

        // ---------- Префабы с заглушками ----------

        static RunnerMotor MakeRunner()
        {
            var root = new GameObject("Runner");
            Transform model = AddModel(root.transform, "Runner", parent =>
            {
                Material suit = MakeMaterial("Runner", Hex("FF8A3D"), 0.35f);
                Material dark = MakeMaterial("RunnerDark", Hex("2E3440"), 0.6f);
                Part(parent, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.8f, 0.85f, 0.8f), suit);
                Part(parent, PrimitiveType.Cube, "Visor", new Vector3(0f, 1.38f, 0.33f), new Vector3(0.52f, 0.16f, 0.12f), dark);
                Part(parent, PrimitiveType.Cube, "Backpack", new Vector3(0f, 1.0f, -0.4f), new Vector3(0.5f, 0.55f, 0.22f), dark);
            });

            root.AddComponent<RunnerMotor>();
            var view = root.AddComponent<RunnerView>();
            Set(view, "model", model);
            Set(view, "animator", model.GetComponentInChildren<Animator>());
            return SavePrefab(root).GetComponent<RunnerMotor>();
        }

        // Низкий барьер: перепрыгнуть. Жёлтый.
        static Obstacle MakeHurdle()
        {
            var size = new Vector3(2.2f, 0.9f, 0.4f);
            var root = new GameObject("Hurdle");
            AddModel(root.transform, "Hurdle", parent =>
            {
                Material yellow = MakeMaterial("Hurdle", Hex("FFC83D"));
                Material post = MakeMaterial("Post", Hex("4C566A"));
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(parent, PrimitiveType.Cube, side < 0 ? "Post L" : "Post R",
                        new Vector3(side * (size.x / 2f - 0.08f), size.y / 2f, size.z / 2f), new Vector3(0.14f, size.y, 0.14f), post);
                }
                Part(parent, PrimitiveType.Cube, "Board Top", new Vector3(0f, size.y - 0.18f, size.z / 2f), new Vector3(size.x, 0.32f, 0.1f), yellow);
                Part(parent, PrimitiveType.Cube, "Board Low", new Vector3(0f, 0.3f, size.z / 2f), new Vector3(size.x, 0.2f, 0.1f), yellow);
            });
            return MakeObstacle(root, ObstacleKind.Hurdle, size, 0f);
        }

        // Перекладина над дорогой: проехать подкатом. Хитбокс только у перекладины, от 1,05 м до 2,45 м. Красная.
        static Obstacle MakeGate()
        {
            var bar = new Vector3(2.2f, 1.4f, 0.3f);
            const float Bottom = 1.05f;
            var root = new GameObject("Gate");
            AddModel(root.transform, "Gate", parent =>
            {
                Material red = MakeMaterial("Gate", Hex("E5484D"));
                Material white = MakeMaterial("GateStripe", Hex("ECEFF4"));
                Material post = MakeMaterial("Post", Hex("4C566A"));
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(parent, PrimitiveType.Cube, side < 0 ? "Post L" : "Post R",
                        new Vector3(side * 1.03f, (Bottom + bar.y) / 2f, bar.z / 2f), new Vector3(0.14f, Bottom + bar.y, 0.14f), post);
                }
                Part(parent, PrimitiveType.Cube, "Panel", new Vector3(0f, Bottom + bar.y / 2f, bar.z / 2f), new Vector3(bar.x - 0.1f, bar.y, 0.2f), red);
                Part(parent, PrimitiveType.Cube, "Stripe", new Vector3(0f, Bottom + bar.y / 2f, bar.z / 2f), new Vector3(bar.x - 0.3f, 0.2f, 0.22f), white);
            });
            return MakeObstacle(root, ObstacleKind.Gate, bar, Bottom);
        }

        // Стена во всю высоту: уйти на другую полосу. Сине-серая.
        static Obstacle MakeWall()
        {
            var size = new Vector3(2.2f, 2.4f, 1f);
            var root = new GameObject("Wall");
            AddModel(root.transform, "Wall", parent =>
            {
                Material body = MakeMaterial("Wall", Hex("6E7FA3"));
                Material cap = MakeMaterial("WallCap", Hex("4C566A"));
                Part(parent, PrimitiveType.Cube, "Block", new Vector3(0f, size.y / 2f, size.z / 2f), size, body);
                Part(parent, PrimitiveType.Cube, "Cap", new Vector3(0f, size.y + 0.06f, size.z / 2f), new Vector3(size.x + 0.1f, 0.12f, size.z + 0.1f), cap);
            });
            return MakeObstacle(root, ObstacleKind.Wall, size, 0f);
        }

        // Длинный состав из двух вагонов: уйти на другую полосу. Бирюзовый, спереди жёлтые фары.
        static Obstacle MakeTrain()
        {
            var size = new Vector3(2.3f, 3f, TrainLength);
            var root = new GameObject("Train");
            AddModel(root.transform, "Train", parent =>
            {
                Material body = MakeMaterial("Train", Hex("2EA39A"));
                Material windows = MakeMaterial("TrainWindows", Hex("2E3440"), 0.8f);
                Material lights = MakeMaterial("TrainLights", Hex("FFE08A"), 0.5f, Hex("FFD24A"));
                const float Car = TrainLength / 2f;
                for (int i = 0; i < 2; i++)
                {
                    float center = Car * i + Car / 2f;
                    Part(parent, PrimitiveType.Cube, $"Car {i + 1}", new Vector3(0f, 1.6f, center), new Vector3(size.x, 2.8f, Car - 0.3f), body);
                    Part(parent, PrimitiveType.Cube, $"Windows {i + 1}", new Vector3(0f, 2.1f, center), new Vector3(size.x + 0.04f, 0.55f, Car - 1.2f), windows);
                    Part(parent, PrimitiveType.Cube, $"Base {i + 1}", new Vector3(0f, 0.12f, center), new Vector3(size.x - 0.3f, 0.24f, Car - 0.6f), windows);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(parent, PrimitiveType.Cube, side < 0 ? "Light L" : "Light R",
                        new Vector3(side * 0.7f, 1.0f, 0.13f), new Vector3(0.4f, 0.25f, 0.06f), lights);
                }
            });
            return MakeObstacle(root, ObstacleKind.Train, size, 0f);
        }

        // Хитбокс от переднего края: по Z от 0 до size.z, по Y от bottom.
        static Obstacle MakeObstacle(GameObject root, ObstacleKind kind, Vector3 size, float bottom)
        {
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            box.center = new Vector3(0f, bottom + size.y / 2f, size.z / 2f);

            var obstacle = root.AddComponent<Obstacle>();
            var serialized = new SerializedObject(obstacle);
            serialized.FindProperty("kind").enumValueIndex = (int)kind;
            serialized.FindProperty("length").floatValue = size.z;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root).GetComponent<Obstacle>();
        }

        static Coin MakeCoin()
        {
            var root = new GameObject("Coin");
            Transform model = AddModel(root.transform, "Coin", parent =>
            {
                Material gold = MakeMaterial("Coin", Hex("FFD23F"), 0.7f, Hex("FFB800") * 0.6f);
                Part(parent, PrimitiveType.Cylinder, "Disc", Vector3.zero, new Vector3(0.7f, 0.05f, 0.7f), gold, new Vector3(90f, 0f, 0f));
            });
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var sphere = root.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.5f;
            var coin = root.AddComponent<Coin>();
            Set(coin, "model", model);
            return SavePrefab(root).GetComponent<Coin>();
        }

        // Кусок дороги на 30 м: асфальт, пунктир между полосами, бордюры, тротуары и дома по сторонам.
        static TrackSegment MakeSegment(LaneLayout lanes)
        {
            float roadWidth = lanes.count * lanes.width + 1f;
            var root = new GameObject("TrackSegment");
            AddModel(root.transform, "TrackSegment", parent =>
            {
                Material road = MakeMaterial("Road", Hex("3B4252"), 0.1f);
                Material stripe = MakeMaterial("Stripe", Hex("E5E9F0"), 0.1f);
                Material curb = MakeMaterial("Curb", Hex("7B8496"), 0.1f);
                Material ground = MakeMaterial("Sidewalk", Hex("566074"), 0.05f);
                Material[] buildings =
                {
                    MakeMaterial("Building A", Hex("8FA1B3")),
                    MakeMaterial("Building B", Hex("B48EAD")),
                    MakeMaterial("Building C", Hex("88A9A2")),
                    MakeMaterial("Building D", Hex("D0B48C"))
                };

                Part(parent, PrimitiveType.Cube, "Road", new Vector3(0f, -0.1f, SegmentLength / 2f), new Vector3(roadWidth, 0.2f, SegmentLength), road);
                for (int lane = 1; lane < lanes.count; lane++)
                {
                    float x = (lanes.X(lane - 1) + lanes.X(lane)) / 2f;
                    for (int dash = 0; dash < 10; dash++)
                    {
                        Part(parent, PrimitiveType.Cube, $"Dash {lane}.{dash}", new Vector3(x, 0.006f, dash * 3f + 1.5f),
                            new Vector3(0.1f, 0.01f, 1.6f), stripe).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                }

                int building = 0;
                float[] heights = { 7f, 12f, 9f, 14f, 8f, 11f };
                for (int side = -1; side <= 1; side += 2)
                {
                    string name = side < 0 ? "L" : "R";
                    Part(parent, PrimitiveType.Cube, "Curb " + name, new Vector3(side * (roadWidth / 2f + 0.2f), 0.15f, SegmentLength / 2f),
                        new Vector3(0.4f, 0.3f, SegmentLength), curb);
                    Part(parent, PrimitiveType.Cube, "Sidewalk " + name, new Vector3(side * (roadWidth / 2f + 4.4f), 0.05f, SegmentLength / 2f),
                        new Vector3(8f, 0.1f, SegmentLength), ground);
                    for (int i = 0; i < 3; i++)
                    {
                        float height = heights[building % heights.Length];
                        Part(parent, PrimitiveType.Cube, $"Building {name}{i + 1}",
                            new Vector3(side * (roadWidth / 2f + 7f + (i % 2) * 1.5f), height / 2f, i * 10f + 5f),
                            new Vector3(6f, height, 8f), buildings[building % buildings.Length]);
                        building++;
                    }
                }
            });

            var segment = root.AddComponent<TrackSegment>();
            var serialized = new SerializedObject(segment);
            serialized.FindProperty("length").floatValue = SegmentLength;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root).GetComponent<TrackSegment>();
        }

        // Модель из Blockbench с именем префаба, если она уже лежит в Models, иначе заглушка из примитивов.
        static Transform AddModel(Transform root, string name, Action<Transform> placeholder)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            GameObject asset = FindModel(name);
            if (asset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.transform.SetParent(model, false);
            }
            else
            {
                placeholder(model);
            }
            return model;
        }

        static GameObject FindModel(string name)
        {
            foreach (string extension in new[] { ".prefab", ".fbx", ".obj" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{name}{extension}");
                if (asset != null) return asset;
            }
            return null;
        }

        static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale,
            Material material, Vector3? euler = null)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        static Material MakeMaterial(string name, Color color, float smoothness = 0.2f, Color? emission = null)
        {
            Directory.CreateDirectory(MaterialsFolder);
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject SavePrefab(GameObject go)
        {
            Directory.CreateDirectory(PrefabsFolder);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsFolder}/{go.name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- Интерфейс ----------

        static HudView MakeHud()
        {
            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasObject.transform;
            var top = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var center = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);

            RectTransform run = Panel(root, "Run Panel", null);
            Text score = Label(run, "Score", "0", 46, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, top, new Vector2(36f, -26f), new Vector2(420f, 60f));
            Text distance = Label(run, "Distance", "0 м", 24, FontStyle.Normal, SoftTextColor, TextAnchor.UpperLeft, top, new Vector2(38f, -82f), new Vector2(420f, 34f));
            Icon(run, "Coin Icon", topRight, new Vector2(-150f, -50f), new Vector2(36f, 36f), AccentColor);
            Text coins = Label(run, "Coins", "0", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, topRight, new Vector2(-124f, -50f), new Vector2(120f, 50f));
            // Тёмная плашка под подсказкой: без неё белый текст теряется на белой разметке дороги.
            RectTransform runHint = Backing(run, "Controls Hint", bottom, new Vector2(0f, 44f), new Vector2(860f, 46f));
            Label(runHint, "Text", "← →  полоса      ↑  прыжок      ↓  подкат      на телефоне свайпы",
                22, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter, center, Vector2.zero, new Vector2(860f, 46f));

            RectTransform start = Panel(root, "Start Panel", new Color(0.08f, 0.1f, 0.14f, 0.5f));
            Label(start, "Title", GameTitle, 80, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, center, new Vector2(0f, 205f), new Vector2(900f, 110f));
            Label(start, "Controls",
                "← →  или  A, D: сменить полосу\n↑,  W  или  пробел: прыжок\n↓  или  S: подкат\nНа телефоне: свайпы в те же стороны",
                28, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter, center, new Vector2(0f, 45f), new Vector2(1000f, 200f));
            Label(start, "Legend",
                "Жёлтый барьер перепрыгни, под красной перекладиной проедь подкатом,\nсиние стены и бирюзовые составы обходи по соседней полосе.",
                21, FontStyle.Normal, SoftTextColor, TextAnchor.MiddleCenter, center, new Vector2(0f, -100f), new Vector2(1200f, 64f));
            Label(start, "Prompt", "Пробел или касание экрана: начать", 32, FontStyle.Bold, AccentColor, TextAnchor.MiddleCenter, center,
                new Vector2(0f, -205f), new Vector2(1000f, 50f));

            RectTransform result = Panel(root, "Result Panel", new Color(0.08f, 0.1f, 0.14f, 0.6f));
            Label(result, "Title", "Забег окончен", 46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, center, new Vector2(0f, 215f), new Vector2(900f, 60f));
            Text resultScore = Label(result, "Score", "0", 104, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, center, new Vector2(0f, 110f), new Vector2(900f, 130f));
            Text resultDetails = Label(result, "Details", "", 28, FontStyle.Normal, SoftTextColor, TextAnchor.MiddleCenter, center, new Vector2(0f, 12f), new Vector2(1000f, 40f));
            Text resultBest = Label(result, "Best", "", 28, FontStyle.Bold, AccentColor, TextAnchor.MiddleCenter, center, new Vector2(0f, -34f), new Vector2(1000f, 40f));
            Button restart = MakeButton(result, "Restart Button", "Ещё раз", new Vector2(0f, -128f), new Vector2(280f, 72f));
            Label(result, "Restart Hint", "или пробел, Enter, R", 20, FontStyle.Normal, SoftTextColor, TextAnchor.MiddleCenter, center,
                new Vector2(0f, -194f), new Vector2(600f, 30f));

            var hud = canvasObject.AddComponent<HudView>();
            Set(hud, "startPanel", start.gameObject);
            Set(hud, "runPanel", run.gameObject);
            Set(hud, "resultPanel", result.gameObject);
            Set(hud, "score", score);
            Set(hud, "distance", distance);
            Set(hud, "coins", coins);
            Set(hud, "runHint", runHint.gameObject);
            Set(hud, "resultScore", resultScore);
            Set(hud, "resultDetails", resultDetails);
            Set(hud, "resultBest", resultBest);
            Set(hud, "restartButton", restart);
            run.gameObject.SetActive(false);
            result.gameObject.SetActive(false);
            return hud;
        }

        // Панель во весь экран, с затемнением или прозрачная.
        static RectTransform Panel(Transform parent, string name, Color? background)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            if (background.HasValue)
            {
                var image = go.AddComponent<Image>();
                image.color = background.Value;
                image.raycastTarget = false;
            }
            return rect;
        }

        static Text Label(Transform parent, string name, string text, int size, FontStyle style, Color color, TextAnchor alignment,
            Vector2 anchor, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(alignment == TextAnchor.UpperLeft || alignment == TextAnchor.MiddleLeft ? 0f : 0.5f,
                alignment == TextAnchor.UpperLeft ? 1f : 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = box;

            var label = go.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.lineSpacing = 1.15f;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            var shadow = go.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return label;
        }

        static RectTransform Backing(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.1f, 0.14f, 0.6f);
            image.raycastTarget = false;
            return rect;
        }

        static void Icon(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            image.color = color;
            image.raycastTarget = false;
        }

        static Button MakeButton(Transform parent, string name, string caption, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = AccentColor;

            Text label = Label(rect, "Caption", caption, 32, FontStyle.Bold, Hex("2E3440"), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, size);
            label.GetComponent<Shadow>().enabled = false;
            return go.GetComponent<Button>();
        }

        static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new ArgumentException($"{target.GetType().Name} has no serialized field '{field}'");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out Color color);
            return color;
        }
    }
}
