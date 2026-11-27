using UnityEditor;
using UnityEngine;

namespace BuildSystem
{
    // Настройки импорта звука из Assets/_Presentation/Audio. Для WebGL важен размер сборки:
    // голос, эффекты и фон в моно, музыка в стерео с более сильным сжатием.
    sealed class AudioImport : AssetPostprocessor
    {
        const string Folder = Parts.Root + "/Audio/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (AudioImporter)assetImporter;
            bool musicTrack = assetPath.StartsWith(Folder + "Music/");
            bool longLoop = musicTrack || assetPath.StartsWith(Folder + "Ambience/");
            importer.forceToMono = !musicTrack;
            importer.loadInBackground = longLoop;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = longLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = musicTrack ? 0.45f : longLoop ? 0.4f : 0.6f;
            if (assetPath.StartsWith(Folder + "Voice/")) settings.loadType = AudioClipLoadType.CompressedInMemory;
            importer.defaultSampleSettings = settings;
        }
    }
}
