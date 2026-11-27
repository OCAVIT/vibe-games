using UnityEditor;
using UnityEngine;

namespace BuildSystem
{
    // Настройки импорта моделей из Blockbench в Assets/_Presentation/Models.
    // Палитра: клетки по 8 пикселей, поэтому без фильтрации, мипмапов и сжатия, иначе соседние цвета смешиваются.
    // Неподвижные модели без анимаций. У моделей из AnimatedModels есть анимации, ожидание и разговор зациклены.
    sealed class ModelImport : AssetPostprocessor
    {
        const string Folder = Parts.ModelsFolder + "/";
        static readonly string[] AnimatedModels = { };
        static readonly string[] LoopedClips = { "Idle", "Talk" };

        static bool Ours(string path) => path.StartsWith(Folder) && !path.Contains("/Merged/");

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
        }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.importBlendShapes = false;
            bool animated = System.Array.Exists(AnimatedModels, name => assetPath.EndsWith("/" + name + ".fbx"));
            importer.animationType = animated ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.importAnimation = animated;
        }

        void OnPreprocessAnimation()
        {
            if (!Ours(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = System.Array.Exists(LoopedClips, name => clip.name.EndsWith(name));
            }
            importer.clipAnimations = clips;
        }
    }
}
