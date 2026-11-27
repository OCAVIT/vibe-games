using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace BuildSystem
{
    // Шрифтовые ассеты TextMesh Pro из Rubik (Assets/_Support/Fonts/Rubik, лицензия OFL).
    // Латиница, кириллица и знаки препинания заранее лежат в атласе, остальные символы атлас добирает сам по ходу игры.
    static class FontKit
    {
        const string SourceFolder = "Assets/_Support/Fonts/Rubik";
        const string Folder = Parts.Root + "/Fonts";
        const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~«»·…№" +
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";

        public static TMP_FontAsset Get(string style)
        {
            string path = $"{Folder}/Rubik-{style} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>($"{SourceFolder}/Rubik-{style}.ttf");
            if (font == null) throw new FileNotFoundException($"Нет шрифта {SourceFolder}/Rubik-{style}.ttf");

            Directory.CreateDirectory(Folder);
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, false);
            asset.name = $"Rubik-{style} SDF";
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTextures[0].name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);

            asset.TryAddCharacters(Charset, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[FontKit] {asset.name}: нет символов {missing}");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // Вариант материала с мягкой тенью под буквами: текст читается поверх яркой сцены.
        public static Material Shadowed(TMP_FontAsset font)
        {
            string path = $"{Folder}/{font.name} Shadow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material) { name = font.name + " Shadow" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_MainTex", font.atlasTexture);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.5f));
            material.SetFloat("_UnderlayOffsetX", 0.3f);
            material.SetFloat("_UnderlayOffsetY", -0.45f);
            material.SetFloat("_UnderlayDilate", 0.15f);
            material.SetFloat("_UnderlaySoftness", 0.5f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
