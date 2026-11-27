using System.Collections.Generic;
using System.IO;
using AudioSystem;
using CameraSystem;
using GameSystem;
using LocationSystem;
using SpellSystem;
using StorySystem;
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
    // Собирает квест из кода: настройки проекта, URP с пост-обработкой, свет, четыре локации, камеру с Фитилём,
    // след заклинаний, искры, озвучку, музыку и звуки, интерфейс и сцену.
    // Модели из Blockbench встают вместо заглушек из примитивов, если лежат в Models под тем же именем.
    public static class QuestBuilder
    {
        public const string ScenePath = Root + "/Scenes/Quest.unity";
        public const string StoryPath = Root + "/Story/story.json";

        const string RenderingFolder = Root + "/Rendering";
        const string AudioFolder = Root + "/Audio";
        const string WebGLOutput = "../web/quest";
        const string BuildReportPath = "Builds/webgl-build.txt";

        static readonly Color Backdrop = Hex("0B0A1E");

        [MenuItem("Quest/Rebuild Scene", priority = 1)]
        public static void Rebuild()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                Debug.LogError("[QuestBuilder] Нет TMP Essential Resources: меню Window → TextMeshPro → Import TMP Essential Resources.");
                return;
            }
            var story = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryPath);
            if (story == null)
            {
                Debug.LogError($"[QuestBuilder] Нет сюжета {StoryPath}");
                return;
            }
            if (!ValidateStory(story)) return;

            ApplyProjectSettings();
            EnsureRenderPipeline();

            // Сцена создаётся первой: новая сцена выгружает загруженные ассеты, и ссылки обнулились бы.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeLighting();
            MakePostProcessing();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(ShotCamera)) { tag = "MainCamera" };
            var view = cameraObject.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Backdrop;
            view.nearClipPlane = 0.05f;
            view.farClipPlane = 150f;
            view.fieldOfView = 50f;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            Character fitil = MakeFitil(cameraObject.transform, view, out Light fitilGlow);
            SpellCaster caster = MakeCaster(cameraObject.transform, view);
            ParticleSystem burst = MakeBurst();
            VoicePlayer voice = MakeAudio(out SoundBoard sounds, out MusicPlayer music);
            Location[] locations = LocationBuilder.BuildAll(fitilGlow.gameObject);
            QuestHud hud = QuestHudBuilder.Build();
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var flow = new GameObject("Quest").AddComponent<QuestFlow>();
            Set(flow, "story", story);
            Set(flow, "locations", locations);
            Set(flow, "companions", new Object[] { fitil });
            Set(flow, "shotCamera", cameraObject.GetComponent<ShotCamera>());
            Set(flow, "caster", caster);
            Set(flow, "hud", hud);
            Set(flow, "voice", voice);
            Set(flow, "sounds", sounds);
            Set(flow, "music", music);
            Set(flow, "burst", burst);

            // Локация заставки уже стоит в кадре, остальные выключены: так сцена в редакторе выглядит как начало игры.
            foreach (Location location in locations) location.gameObject.SetActive(location.Id == "hall");
            Transform title = locations[0].Shot("title").transform;
            cameraObject.transform.SetPositionAndRotation(title.position, title.rotation);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[QuestBuilder] Scene saved: {ScenePath}");
        }

        [MenuItem("Quest/Validate Story", priority = 2)]
        public static void ValidateStoryMenu()
        {
            var story = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryPath);
            if (story != null && ValidateStory(story)) Debug.Log("[QuestBuilder] Сюжет цел");
        }

        static bool ValidateStory(TextAsset story)
        {
            StoryGraph graph = StoryGraph.Parse(story.text);
            var problems = graph.Validate();
            problems.AddRange(MissingAudio(graph));
            foreach (string problem in problems) Debug.LogError($"[Story] {problem}");
            return problems.Count == 0;
        }

        // Музыка, фон и звуки из сюжета должны лежать в Audio, иначе в игре тишина там, где автор ждал звук.
        static List<string> MissingAudio(StoryGraph graph)
        {
            var names = new HashSet<string>();
            foreach (string folder in new[] { "Sfx", "Music", "Ambience" })
            {
                foreach (AudioClip clip in Clips(folder))
                {
                    names.Add(clip.name);
                    int cut = clip.name.LastIndexOf('_');
                    if (cut > 0 && int.TryParse(clip.name.Substring(cut + 1), out _)) names.Add(clip.name.Substring(0, cut));
                }
            }
            var missing = new List<string>();
            void Check(string id, string where)
            {
                if (!string.IsNullOrEmpty(id) && !names.Contains(id)) missing.Add($"{where}: нет звука {id} в {AudioFolder}");
            }
            foreach (StoryChapter chapter in graph.Chapters)
            {
                Check(chapter.music, "глава " + chapter.id);
                Check(chapter.ambience, "глава " + chapter.id);
            }
            foreach (StoryEnding ending in graph.Endings)
            {
                Check(ending.sound, "концовка " + ending.id);
                Check(ending.music, "концовка " + ending.id);
            }
            foreach (StoryNode node in graph.Nodes)
            {
                Check(node.sound, "узел " + node.id);
                Check(node.music, "узел " + node.id);
            }
            return missing;
        }

        static AudioClip[] Clips(string folder)
        {
            var clips = new List<AudioClip>();
            string path = $"{AudioFolder}/{folder}";
            if (!AssetDatabase.IsValidFolder(path)) return clips.ToArray();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { path }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null) clips.Add(clip);
            }
            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return clips.ToArray();
        }

        // WebGL-сборка прямо в web/quest: оттуда её раздают docker compose и GitHub Pages вместе со страницей входа.
        // Итог пишется в Builds/webgl-build.txt: по нему видно, что сборка закончилась.
        [MenuItem("Quest/Build WebGL", priority = 20)]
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
            Debug.Log($"[QuestBuilder] WebGL build {line}: {summary.outputPath}");
            if (Application.isBatchMode && summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        // ---------- Настройки проекта ----------

        static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "OCAVIT";
            PlayerSettings.productName = "MoonKey";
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
            PlayerSettings.WebGL.template = "PROJECT:Quest";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        // Forward, а не Forward+: так URP одинаково работает в редакторе и в браузере. HDR нужен для свечения свечей и заклинаний.
        static void EnsureRenderPipeline()
        {
            string pipelinePath = RenderingFolder + "/QuestPipeline.asset";
            string rendererPath = RenderingFolder + "/QuestRenderer.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                Directory.CreateDirectory(RenderingFolder);
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.renderingMode = RenderingMode.Forward;
                AssetDatabase.CreateAsset(renderer, rendererPath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            pipeline.msaaSampleCount = 4;
            pipeline.supportsHDR = true;
            pipeline.shadowDistance = 35f;
            pipeline.shadowCascadeCount = 1;
            pipeline.mainLightShadowmapResolution = 2048;
            pipeline.maxAdditionalLightsCount = 8;
            EditorUtility.SetDirty(pipeline);
            EnsureAmbientOcclusion(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath));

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

        // SSAO: мягкая тень в углах и стыках, у блочных моделей появляется объём. Половинное разрешение, мало выборок.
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
            settings.FindProperty("m_Settings.Intensity").floatValue = 1.1f;
            settings.FindProperty("m_Settings.Radius").floatValue = 0.3f;
            settings.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.3f;
            settings.FindProperty("m_Settings.Falloff").floatValue = 40f;
            SerializedProperty samples = settings.FindProperty("m_Settings.Samples");
            samples.enumValueIndex = System.Array.IndexOf(samples.enumNames, "Low");
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
        }

        // Ночь: неба нет, фон глубокий индиго, рассеянный свет холодный сверху и тёплый у пола от свечей.
        // Туман в цвет фона даёт глубину залам, плотность у каждой локации своя.
        static void MakeLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("4A4F8A");
            RenderSettings.ambientEquatorColor = Hex("3A3356");
            RenderSettings.ambientGroundColor = Hex("1E1A2C");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Backdrop;
            RenderSettings.fogDensity = 0.03f;
        }

        // Пост-обработка:
        // - свечение огня, заклинаний и луны;
        // - мягкая тональная компрессия, чуть больше контраста;
        // - холодные тени и тёплые светлые места, прохладный баланс белого;
        // - заметная виньетка, лёгкая аберрация и зерно.
        static void MakePostProcessing()
        {
            string path = RenderingFolder + "/QuestVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            Bloom bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.15f);
            bloom.scatter.Override(0.75f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.85f));
            bloom.highQualityFiltering.Override(false);

            Tonemapping tonemapping = Effect<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colors = Effect<ColorAdjustments>(profile);
            colors.postExposure.Override(0.35f);
            colors.contrast.Override(14f);
            colors.saturation.Override(12f);

            WhiteBalance balance = Effect<WhiteBalance>(profile);
            balance.temperature.Override(-4f);
            balance.tint.Override(4f);

            SplitToning toning = Effect<SplitToning>(profile);
            toning.shadows.Override(Hex("3A3F8C"));
            toning.highlights.Override(Hex("FFC98A"));
            toning.balance.Override(-15f);

            Vignette vignette = Effect<Vignette>(profile);
            vignette.color.Override(new Color(0.03f, 0.02f, 0.08f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.45f);

            ChromaticAberration aberration = Effect<ChromaticAberration>(profile);
            aberration.intensity.Override(0.04f);

            FilmGrain grain = Effect<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.14f);
            grain.response.Override(0.8f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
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

        // ---------- Камера и её спутники ----------

        // Фонарь Фитиль висит у левого края кадра и летит вместе с камерой через все сцены.
        // ViewportAnchor держит его в одной точке экрана и одного размера при любом угле обзора.
        static Character MakeFitil(Transform cameraTransform, Camera view, out Light glow)
        {
            var root = new GameObject("Fitil").transform;
            root.SetParent(cameraTransform, false);
            root.localPosition = new Vector3(-0.52f, 0.02f, 1f);
            root.localRotation = Quaternion.Euler(0f, 160f, 0f);
            var anchor = root.gameObject.AddComponent<ViewportAnchor>();
            Set(anchor, "view", view);
            Material frame = Lit("Lantern Frame", Hex("3A2E22"), 0.4f);
            Material glass = Lit("Lantern Glass", Hex("FFB84D"), 0.6f, Hex("FF9A2E") * 1.7f);
            Material eye = Lit("Lantern Eye", Hex("1B1420"), 0.2f);
            Transform model = AddModel(root, "Fitil", m =>
            {
                Part(m, PrimitiveType.Cube, "Cap", new Vector3(0f, 0.12f, 0f), new Vector3(0.15f, 0.03f, 0.15f), frame, null, false);
                Part(m, PrimitiveType.Cube, "Base", new Vector3(0f, -0.11f, 0f), new Vector3(0.15f, 0.03f, 0.15f), frame, null, false);
                Part(m, PrimitiveType.Cube, "Glass", Vector3.zero, new Vector3(0.11f, 0.19f, 0.11f), glass, null, false);
                Part(m, PrimitiveType.Cube, "Ring", new Vector3(0f, 0.16f, 0f), new Vector3(0.05f, 0.05f, 0.012f), frame, null, false);
                Part(m, PrimitiveType.Cube, "Eye L", new Vector3(-0.025f, 0.02f, 0.057f), new Vector3(0.018f, 0.03f, 0.004f), eye, null, false);
                Part(m, PrimitiveType.Cube, "Eye R", new Vector3(0.025f, 0.02f, 0.057f), new Vector3(0.018f, 0.03f, 0.004f), eye, null, false);
            }, glow: new[] { "FFB84D", "FFD27A" }, emission: 1.5f);
            if (HasModel("Fitil"))
            {
                // Модель из Blockbench стоит на земле и высотой около метра: опускаем её на половину, чтобы фонарь висел центром в точке,
                // и сообщаем якорю настоящую высоту для экранного размера.
                model.localPosition = new Vector3(0f, -0.54f, 0f);
                Set(anchor, "modelHeight", 1.08f);
            }
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.type = LightType.Point;
            glow.color = Hex("FFC070");
            glow.intensity = 1.2f;
            glow.range = 2.5f;
            glow.shadows = LightShadows.None;

            var fitil = root.gameObject.AddComponent<Character>();
            Set(fitil, "id", "fitil");
            Set(fitil, "body", model);
            Set(fitil, "glow", glow);
            return fitil;
        }

        // След росчерка: светящаяся линия у самой камеры, хвост тоньше и прозрачнее.
        static SpellCaster MakeCaster(Transform cameraTransform, Camera view)
        {
            var trailObject = new GameObject("Spell Trail", typeof(LineRenderer));
            trailObject.transform.SetParent(cameraTransform, false);
            var line = trailObject.GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 0;
            line.widthMultiplier = 0.0045f;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 1f));
            line.numCapVertices = 6;
            line.numCornerVertices = 4;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = Additive("Spell Trail", new Color(2.4f, 1.9f, 1.1f, 1f), null);

            var caster = new GameObject("Spell Caster").AddComponent<SpellCaster>();
            Set(caster, "view", view);
            Set(caster, "trail", line);
            return caster;
        }

        // Искры заклинания: короткий всплеск мягких точек, цвет задаёт задача.
        static ParticleSystem MakeBurst()
        {
            var go = new GameObject("Spell Burst", typeof(ParticleSystem));
            var particles = go.GetComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Additive("Spell Spark", new Color(2.6f, 2.6f, 2.6f, 1f), UiSprites.Glow.texture);
            return particles;
        }

        // Озвучка, звуки и музыка: клипы берутся из папок Audio/Voice, Audio/Sfx, Audio/Music и Audio/Ambience.
        static VoicePlayer MakeAudio(out SoundBoard sounds, out MusicPlayer music)
        {
            var go = new GameObject("Audio");
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var voice = go.AddComponent<VoicePlayer>();
            Set(voice, "source", source);
            Set(voice, "lines", Clips("Voice"));

            sounds = go.AddComponent<SoundBoard>();
            Set(sounds, "clips", Clips("Sfx"));

            music = go.AddComponent<MusicPlayer>();
            Set(music, "tracks", Clips("Music"));
            Set(music, "beds", Clips("Ambience"));
            Set(music, "voice", voice);
            return voice;
        }

        // Прозрачный материал с добавлением света: след и искры подсвечивают кадр и попадают в свечение пост-обработки.
        static Material Additive(string name, Color color, Texture texture)
        {
            Directory.CreateDirectory(MaterialsFolder);
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", color);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
