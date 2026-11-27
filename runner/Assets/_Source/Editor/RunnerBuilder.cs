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
using static BuildSystem.Parts;

namespace BuildSystem
{
    // Собирает раннер из кода: URP с пост-обработкой, небо, материалы, префабы, окружение, интерфейс и сцену.
    // Вместо моделей пока заглушки из примитивов. У каждого префаба логика и хитбокс на корне, а внешний вид в дочернем Model.
    // Если в Assets/_Presentation/Models лежит модель с именем префаба (Runner, Hurdle, Gate, Wall, Train, Coin, TrackSegment,
    // BuildingTower, BuildingBlock, BuildingMid, BuildingShop, Lamp, Tree, Arch), пересборка поставит её вместо заглушки.
    public static class RunnerBuilder
    {
        public const string ScenePath = Root + "/Scenes/Runner.unity";

        const string RenderingFolder = Root + "/Rendering";
        const string SettingsPath = Root + "/Settings/RunnerSettings.asset";
        const string GameTitle = "RUNNER";

        const float TrainLength = 24f;
        const float SegmentLength = 30f;

        static readonly Color HorizonColor = Hex("CFDCEB");

        [MenuItem("Runner/Rebuild Scene and Prefabs", priority = 1)]
        public static void Rebuild()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                Debug.LogError("[RunnerBuilder] Нет TMP Essential Resources: меню Window → TextMeshPro → Import TMP Essential Resources.");
                return;
            }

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
            Scenery[] buildings = SceneryPrefabs.Buildings();
            Scenery lamp = SceneryPrefabs.Lamp();
            Scenery tree = SceneryPrefabs.Tree();
            Scenery arch = SceneryPrefabs.Arch();

            MakeLighting();
            ScreenEffects screenEffects = MakePostProcessing();

            var runnerObject = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab.gameObject);
            var runner = runnerObject.GetComponent<RunnerMotor>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(FollowCamera))
            {
                tag = "MainCamera"
            };
            var view = cameraObject.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.Skybox;
            view.nearClipPlane = 0.3f;
            view.farClipPlane = 260f;
            view.fieldOfView = 58f;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var followCamera = cameraObject.GetComponent<FollowCamera>();
            Set(followCamera, "target", runner.transform);
            cameraObject.transform.SetPositionAndRotation(new Vector3(2.3f, 1.55f, 5.2f), Quaternion.Euler(5f, 200f, 0f));

            var track = new GameObject("Track").AddComponent<TrackGenerator>();
            Set(track, "segmentPrefab", segment);
            Set(track, "hurdlePrefab", hurdle);
            Set(track, "gatePrefab", gate);
            Set(track, "wallPrefab", wall);
            Set(track, "trainPrefab", train);
            Set(track, "coinPrefab", coin);
            Set(track, "buildingPrefabs", buildings);
            Set(track, "lampPrefab", lamp);
            Set(track, "treePrefab", tree);
            Set(track, "archPrefab", arch);

            HudView hud = HudBuilder.Build(GameTitle);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var flow = new GameObject("Game").AddComponent<GameFlow>();
            Set(flow, "settings", settings);
            Set(flow, "runner", runner);
            Set(flow, "runnerView", runner.GetComponent<RunnerView>());
            Set(flow, "track", track);
            Set(flow, "followCamera", followCamera);
            Set(flow, "screenEffects", screenEffects);
            Set(flow, "hud", hud);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[RunnerBuilder] Scene saved: {ScenePath}");
        }

        // WebGL-сборка прямо в web/runner: оттуда её раздают docker compose и GitHub Pages вместе со страницей входа.
        // Итог пишется ещё и в Builds/webgl-build.txt: по нему видно, что сборка закончилась.
        [MenuItem("Runner/Build WebGL", priority = 20)]
        public static void BuildWebGL()
        {
            ApplyProjectSettings();
            Directory.CreateDirectory("Builds");
            File.Delete(BuildReportPath);
            var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WebGLOutput,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            var summary = report.summary;
            string line = $"{summary.result} {summary.totalSize / 1048576f:0.0} MB {summary.totalTime.TotalSeconds:0} s errors {summary.totalErrors}";
            File.WriteAllText(BuildReportPath, line);
            Debug.Log($"[RunnerBuilder] WebGL build {line}: {summary.outputPath}");
            if (Application.isBatchMode && summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        const string WebGLOutput = "../web/runner";
        const string BuildReportPath = "Builds/webgl-build.txt";

        // ---------- Настройки проекта ----------

        static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "OCAVIT";
            PlayerSettings.productName = "Runner";
            PlayerSettings.bundleVersion = "0.2";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            // Хостинг может не отдавать заголовок Content-Encoding для готовых .br, тогда файлы распаковывает сам загрузчик.
            PlayerSettings.WebGL.template = "PROJECT:Runner";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        // Forward, а не Forward+: так URP одинаково работает в редакторе и в браузере. HDR нужен для свечения монет и фонарей.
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
            pipeline.supportsHDR = true;
            pipeline.shadowDistance = 80f;
            pipeline.shadowCascadeCount = 1;
            pipeline.mainLightShadowmapResolution = 2048;
            EditorUtility.SetDirty(pipeline);

            EnsureAmbientOcclusion(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RenderingFolder + "/RunnerRenderer.asset"));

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

        // SSAO: мягкая тень в углах и стыках, у блочных моделей появляется объём.
        // Половинное разрешение и мало выборок, чтобы WebGL-сборка не просела.
        static void EnsureAmbientOcclusion(UniversalRendererData renderer)
        {
            if (renderer == null) return;
            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            {
                if (feature is ScreenSpaceAmbientOcclusion existing) ssao = existing;
            }

            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "Screen Space Ambient Occlusion";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                var data = new SerializedObject(renderer);
                SerializedProperty features = data.FindProperty("m_RendererFeatures");
                SerializedProperty map = data.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            var settings = new SerializedObject(ssao);
            settings.FindProperty("m_Settings.Downsample").boolValue = true;
            settings.FindProperty("m_Settings.Intensity").floatValue = 1.2f;
            settings.FindProperty("m_Settings.Radius").floatValue = 0.3f;
            settings.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.3f;
            settings.FindProperty("m_Settings.Falloff").floatValue = 60f;
            SerializedProperty samples = settings.FindProperty("m_Settings.Samples");
            samples.enumValueIndex = System.Array.IndexOf(samples.enumNames, "Low");
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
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

        // Тёплое солнце пониже, чтобы тени были длиннее, и прохладный рассеянный свет сверху: так город выглядит как ранним вечером.
        static void MakeLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("FFE2BE");
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(34f, -42f, 0f);

            string skyPath = RenderingFolder + "/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.95f);
            sky.SetColor("_SkyTint", Hex("6F9EE0"));
            sky.SetColor("_GroundColor", Hex("6B7486"));
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);

            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("A9C2E8");
            RenderSettings.ambientEquatorColor = Hex("C2B6A8");
            RenderSettings.ambientGroundColor = Hex("57536A");
            // Туман в цвет горизонта: новые куски дороги появляются вдали незаметно.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonColor;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 175f;
        }

        // Пост-обработка:
        // - тёплое свечение ярких мест: монет, фонарей, фар;
        // - мягкая тональная компрессия, чуть больше контраста и насыщенности;
        // - тёплые светлые места и прохладные тени (split toning), лёгкий тёплый баланс белого;
        // - размытие дали в тумане, мягкая виньетка, едва заметное зерно;
        // - хроматическая аберрация и бочка линзы заданы слабо: их усиливает ScreenEffects на скорости и при ударе.
        static ScreenEffects MakePostProcessing()
        {
            string path = RenderingFolder + "/RunnerVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            Bloom bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.94f, 0.86f));
            bloom.highQualityFiltering.Override(false);

            Tonemapping tonemapping = Effect<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colors = Effect<ColorAdjustments>(profile);
            colors.postExposure.Override(0.2f);
            colors.contrast.Override(16f);
            colors.saturation.Override(18f);
            colors.colorFilter.Override(new Color(1f, 0.985f, 0.96f));

            WhiteBalance balance = Effect<WhiteBalance>(profile);
            balance.temperature.Override(8f);
            balance.tint.Override(3f);

            SplitToning toning = Effect<SplitToning>(profile);
            toning.shadows.Override(Hex("3E5C8A"));
            toning.highlights.Override(Hex("FFD7A0"));
            toning.balance.Override(-10f);

            DepthOfField depth = Effect<DepthOfField>(profile);
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianStart.Override(55f);
            depth.gaussianEnd.Override(150f);
            depth.gaussianMaxRadius.Override(1f);
            depth.highQualitySampling.Override(false);

            Vignette vignette = Effect<Vignette>(profile);
            vignette.color.Override(new Color(0.05f, 0.07f, 0.12f));
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);

            ChromaticAberration aberration = Effect<ChromaticAberration>(profile);
            aberration.intensity.Override(0.05f);

            LensDistortion distortion = Effect<LensDistortion>(profile);
            distortion.intensity.Override(0f);
            distortion.scale.Override(1f);

            FilmGrain grain = Effect<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);
            grain.response.Override(0.8f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volumeObject = new GameObject("Post Processing");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            var effects = volumeObject.AddComponent<ScreenEffects>();
            Set(effects, "volume", volume);
            return effects;
        }

        static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T effect))
            {
                effect = profile.Add<T>(true);
                effect.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(effect, profile);
            }
            effect.active = true;
            return effect;
        }

        // ---------- Префабы с заглушками ----------

        static RunnerMotor MakeRunner()
        {
            var root = new GameObject("Runner");
            Transform model = AddModel(root.transform, "Runner", parent =>
            {
                Material suit = Lit("Runner", Hex("FF8A3D"), 0.35f);
                Material dark = Lit("Runner Dark", Hex("2E3440"), 0.6f);
                Material glow = Lit("Runner Visor", Hex("7FE7FF"), 0.8f, Hex("54D8FF") * 1.6f);
                Part(parent, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.8f, 0.85f, 0.8f), suit);
                Part(parent, PrimitiveType.Cube, "Visor", new Vector3(0f, 1.38f, 0.33f), new Vector3(0.52f, 0.16f, 0.12f), glow, shadows: false);
                Part(parent, PrimitiveType.Cube, "Backpack", new Vector3(0f, 1.0f, -0.4f), new Vector3(0.5f, 0.55f, 0.22f), dark);
            }, keepHierarchy: true);

            root.AddComponent<RunnerMotor>();
            var view = root.AddComponent<RunnerView>();
            Set(view, "model", model);

            // У модели из Blockbench свой Animator с контроллером из её клипов. Корень двигает RunnerMotor, а не анимация.
            Animator animator = null;
            if (HasModel("Runner") && model.childCount > 0)
            {
                GameObject instance = model.GetChild(0).gameObject;
                animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                animator.runtimeAnimatorController = RunnerAnimator.Build(ModelsFolder + "/Runner.fbx");
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Set(view, "animator", animator);
            return SavePrefab(root).GetComponent<RunnerMotor>();
        }

        // Низкий барьер: перепрыгнуть. Жёлтый.
        static Obstacle MakeHurdle()
        {
            var size = new Vector3(2.2f, 0.9f, 0.4f);
            var root = new GameObject("Hurdle");
            AddModel(root.transform, "Hurdle", parent =>
            {
                Material yellow = Lit("Hurdle", Hex("FFC83D"));
                Material stripe = Lit("Hurdle Stripe", Hex("2E3440"));
                Material post = Lit("Post", Hex("4C566A"));
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(parent, PrimitiveType.Cube, side < 0 ? "Post L" : "Post R",
                        new Vector3(side * (size.x / 2f - 0.08f), size.y / 2f, size.z / 2f), new Vector3(0.14f, size.y, 0.14f), post);
                }
                Part(parent, PrimitiveType.Cube, "Board Top", new Vector3(0f, size.y - 0.18f, size.z / 2f), new Vector3(size.x, 0.32f, 0.1f), yellow);
                for (int i = 0; i < 4; i++)
                {
                    Part(parent, PrimitiveType.Cube, $"Stripe {i + 1}", new Vector3(-0.75f + i * 0.5f, size.y - 0.18f, size.z / 2f - 0.06f),
                        new Vector3(0.18f, 0.3f, 0.02f), stripe, new Vector3(0f, 0f, 35f), false);
                }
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
                Material red = Lit("Gate", Hex("E5484D"));
                Material white = Lit("Gate Stripe", Hex("ECEFF4"), 0.2f, Hex("ECEFF4") * 0.15f);
                Material post = Lit("Post", Hex("4C566A"));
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
                Material body = Lit("Wall", Hex("6E7FA3"));
                Material cap = Lit("Wall Cap", Hex("4C566A"));
                Material warning = Lit("Wall Warning", Hex("FFC83D"), 0.3f, Hex("FFB800") * 0.5f);
                Part(parent, PrimitiveType.Cube, "Block", new Vector3(0f, size.y / 2f, size.z / 2f), size, body);
                Part(parent, PrimitiveType.Cube, "Cap", new Vector3(0f, size.y + 0.06f, size.z / 2f), new Vector3(size.x + 0.1f, 0.12f, size.z + 0.1f), cap);
                Part(parent, PrimitiveType.Cube, "Warning", new Vector3(0f, 1.7f, -0.02f), new Vector3(1.4f, 0.22f, 0.04f), warning, shadows: false);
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
                Material body = Lit("Train", Hex("2EA39A"));
                Material windows = Lit("Train Windows", Hex("2E3440"), 0.85f);
                Material lights = Lit("Train Lights", Hex("FFE08A"), 0.5f, Hex("FFD24A") * 2.5f);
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
                        new Vector3(side * 0.7f, 1.0f, 0.13f), new Vector3(0.4f, 0.25f, 0.06f), lights, shadows: false);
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
                Material gold = Lit("Coin", Hex("FFD23F"), 0.75f, Hex("FFB800") * 1.4f);
                Material rim = Lit("Coin Rim", Hex("E8A21F"), 0.75f, Hex("FF9F1A") * 0.8f);
                Part(parent, PrimitiveType.Cylinder, "Disc", Vector3.zero, new Vector3(0.7f, 0.05f, 0.7f), gold, new Vector3(90f, 0f, 0f), false);
                Part(parent, PrimitiveType.Cylinder, "Rim", Vector3.zero, new Vector3(0.78f, 0.035f, 0.78f), rim, new Vector3(90f, 0f, 0f), false);
            }, emission: 1.1f);
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Радиус сбора чуть больше самой монеты. Стоящий бегун (1,7 м) дотягивается до монет ниже 2,1 м.
            var sphere = root.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.4f;
            var coin = root.AddComponent<Coin>();
            Set(coin, "model", model);
            return SavePrefab(root).GetComponent<Coin>();
        }

        // Кусок дороги на 30 м: асфальт, пунктир между полосами, бордюры и тротуары. Дома и фонари ставит генератор.
        static TrackSegment MakeSegment(LaneLayout lanes)
        {
            float roadWidth = lanes.count * lanes.width + 1f;
            var root = new GameObject("TrackSegment");
            AddModel(root.transform, "TrackSegment", parent =>
            {
                Material road = Lit("Road", Hex("3B4252"), 0.1f);
                Material stripe = Lit("Stripe", Hex("E5E9F0"), 0.1f);
                Material edge = Lit("Road Edge", Hex("FFC83D"), 0.1f);
                Material curb = Lit("Curb", Hex("7B8496"), 0.1f);
                Material sidewalk = Lit("Sidewalk", Hex("566074"), 0.05f);
                Material tile = Lit("Sidewalk Tile", Hex("4E586B"), 0.05f);

                Part(parent, PrimitiveType.Cube, "Road", new Vector3(0f, -0.1f, SegmentLength / 2f), new Vector3(roadWidth, 0.2f, SegmentLength), road);
                for (int lane = 1; lane < lanes.count; lane++)
                {
                    float x = (lanes.X(lane - 1) + lanes.X(lane)) / 2f;
                    for (int dash = 0; dash < 10; dash++)
                    {
                        Part(parent, PrimitiveType.Cube, $"Dash {lane}.{dash}", new Vector3(x, 0.006f, dash * 3f + 1.5f),
                            new Vector3(0.1f, 0.01f, 1.6f), stripe, shadows: false);
                    }
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    string name = side < 0 ? "L" : "R";
                    Part(parent, PrimitiveType.Cube, "Edge Line " + name, new Vector3(side * (roadWidth / 2f - 0.25f), 0.006f, SegmentLength / 2f),
                        new Vector3(0.12f, 0.01f, SegmentLength), edge, shadows: false);
                    Part(parent, PrimitiveType.Cube, "Curb " + name, new Vector3(side * (roadWidth / 2f + 0.2f), 0.15f, SegmentLength / 2f),
                        new Vector3(0.4f, 0.3f, SegmentLength), curb);
                    Part(parent, PrimitiveType.Cube, "Sidewalk " + name, new Vector3(side * (roadWidth / 2f + 4.4f), 0.05f, SegmentLength / 2f),
                        new Vector3(8f, 0.1f, SegmentLength), sidewalk);
                    for (int i = 0; i < 5; i++)
                    {
                        Part(parent, PrimitiveType.Cube, $"Tile {name}{i + 1}", new Vector3(side * (roadWidth / 2f + 2.2f), 0.104f, i * 6f + 3f),
                            new Vector3(2.6f, 0.01f, 0.12f), tile, shadows: false);
                    }
                }
            });

            var segment = root.AddComponent<TrackSegment>();
            Set(segment, "length", SegmentLength);
            return SavePrefab(root).GetComponent<TrackSegment>();
        }
    }
}
