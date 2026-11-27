using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildSystem
{
    // Общие детали сборки: материалы, заглушки из примитивов, сохранение префабов и модели из Blockbench вместо заглушек.
    static class Parts
    {
        public const string Root = "Assets/_Presentation";
        public const string MaterialsFolder = Root + "/Materials";
        public const string PrefabsFolder = Root + "/Prefabs";
        public const string ModelsFolder = Root + "/Models";

        // Внешний вид лежит в дочернем Model. Если в Models есть модель с этим именем, она встаёт вместо заглушки.
        // Неподвижная модель сливается в один меш, анимированная (keepHierarchy) остаётся деревом костей-групп.
        // emission: модель светится своими цветами палитры, например ключ.
        // glow: светятся только эти цвета палитры (стекло, угли, руны), остальное матовое.
        // chunk: большие модели вроде комнат режутся на куски такого размера в метрах. У каждого куска свой набор
        // ближних источников света: в Forward на объект их не больше восьми.
        // hot: предмет для задачи, его подсветку задаёт Hotspot.
        public static Transform AddModel(Transform root, string name, Action<Transform> placeholder, bool keepHierarchy = false, float emission = 0f,
            string[] glow = null, float chunk = 0f, bool hot = false)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            GameObject asset = FindModel(name);
            if (asset == null)
            {
                placeholder(model);
                return model;
            }

            Material material = ModelMaterial(name, emission, glow, hot);
            if (keepHierarchy)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.transform.SetParent(model, false);
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            }
            else
            {
                Merge(model, asset, name, material, chunk);
            }
            return model;
        }

        public static bool HasModel(string name) => FindModel(name) != null;

        // Blockbench отдаёт отдельный меш на каждую деталь. Детали сливаются в один меш с одним материалом палитры:
        // один рендерер вместо сотни, что заметно для WebGL. С chunk детали сначала раскладываются по клеткам сетки.
        static void Merge(Transform model, GameObject asset, string name, Material material, float chunk)
        {
            var instance = (GameObject)Object.Instantiate(asset);
            var groups = new SortedDictionary<string, List<CombineInstance>>(StringComparer.Ordinal);
            var counts = new Dictionary<string, int>();
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                Mesh source = filter.sharedMesh;
                if (source == null) continue;
                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                string key = "";
                if (chunk > 0f)
                {
                    Vector3 centre = matrix.MultiplyPoint3x4(source.bounds.center);
                    key = $"{Mathf.FloorToInt(centre.x / chunk) + 50:000}_{Mathf.FloorToInt(centre.z / chunk) + 50:000}";
                }
                if (!groups.TryGetValue(key, out List<CombineInstance> parts)) groups[key] = parts = new List<CombineInstance>();
                counts.TryGetValue(key, out int vertices);
                counts[key] = vertices + source.vertexCount;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    parts.Add(new CombineInstance { mesh = source, subMeshIndex = sub, transform = matrix });
                }
            }
            Object.DestroyImmediate(instance);

            string folder = ModelsFolder + "/Merged";
            Directory.CreateDirectory(folder);
            int index = 0;
            foreach (KeyValuePair<string, List<CombineInstance>> group in groups)
            {
                string meshName = groups.Count == 1 ? name : $"{name} {++index}";
                var mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = counts[group.Key] > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };
                mesh.CombineMeshes(group.Value.ToArray(), true, true);
                mesh.RecalculateBounds();

                string path = $"{folder}/{meshName}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(mesh, existing);
                    Object.DestroyImmediate(mesh);
                    mesh = existing;
                    EditorUtility.SetDirty(mesh);
                }
                else
                {
                    AssetDatabase.CreateAsset(mesh, path);
                }

                var go = new GameObject(meshName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(model, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        // Материал URP на палитре модели: матовый, без бликов пластика.
        static Material ModelMaterial(string name, float emission, string[] glow, bool hot)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelsFolder}/{name}.png");
            string materialName = name + (hot ? " Hot" : "") + " Model";
            Material material;
            if (hot)
            {
                // Эмиссия включена и чёрная: свечение добавляет Hotspot через MaterialPropertyBlock.
                material = Lit(materialName, Color.white, 0.12f, Color.black);
                material.SetTexture("_EmissionMap", null);
            }
            else if (glow != null && glow.Length > 0)
            {
                material = Lit(materialName, Color.white, 0.12f, Color.white * (emission > 0f ? emission : 1.6f));
                material.SetTexture("_EmissionMap", GlowMask(name, glow));
            }
            else
            {
                material = Lit(materialName, Color.white, 0.12f, emission > 0f ? Color.white * emission : (Color?)null);
                material.SetTexture("_EmissionMap", emission > 0f ? palette : null);
            }
            material.SetTexture("_BaseMap", palette);
            material.SetTexture("_MainTex", palette);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Карта свечения из палитры: клетки нужных цветов остаются, остальные чёрные.
        static Texture2D GlowMask(string name, string[] glow)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes($"{ModelsFolder}/{name}.png"));
            var wanted = new List<Color32>();
            foreach (string hex in glow) wanted.Add(Hex(hex));
            Color32[] pixels = texture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                bool keep = false;
                foreach (Color32 w in wanted)
                {
                    if (Mathf.Abs(p.r - w.r) <= 2 && Mathf.Abs(p.g - w.g) <= 2 && Mathf.Abs(p.b - w.b) <= 2)
                    {
                        keep = true;
                        break;
                    }
                }
                if (!keep) pixels[i] = new Color32(0, 0, 0, 255);
            }
            texture.SetPixels32(pixels);
            string folder = ModelsFolder + "/Glow";
            Directory.CreateDirectory(folder);
            string path = $"{folder}/{name}_Glow.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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

        public static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale,
            Material material, Vector3? euler = null, bool shadows = true)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadows) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        public static Material Lit(string name, Color color, float smoothness = 0.2f, Color? emission = null)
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
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        public static GameObject SavePrefab(GameObject go)
        {
            Directory.CreateDirectory(PrefabsFolder);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsFolder}/{go.name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, float value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = Find(serialized, field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, string value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, bool value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, Color value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).colorValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, Color[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = Find(serialized, field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).colorValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static SerializedProperty Find(SerializedObject serialized, string field)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new ArgumentException($"{serialized.targetObject.GetType().Name} has no serialized field '{field}'");
            return property;
        }

        public static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out Color color);
            return color;
        }
    }
}
