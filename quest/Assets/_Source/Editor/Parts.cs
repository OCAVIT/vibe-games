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

        // Внешний вид префаба лежит в дочернем Model. Если в Models есть модель с именем префаба, она встаёт вместо заглушки.
        // Неподвижная модель сливается в один меш, анимированная (keepHierarchy) остаётся деревом костей-групп.
        // emission: насколько модель светится своими цветами палитры, например монета.
        public static Transform AddModel(Transform root, string name, Action<Transform> placeholder, bool keepHierarchy = false, float emission = 0f)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            GameObject asset = FindModel(name);
            if (asset == null)
            {
                placeholder(model);
                return model;
            }

            Material material = ModelMaterial(name, emission);
            if (keepHierarchy)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.transform.SetParent(model, false);
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            }
            else
            {
                Merge(model, asset, name, material);
            }
            return model;
        }

        public static bool HasModel(string name) => FindModel(name) != null;

        // Blockbench отдаёт отдельный меш на каждую деталь. Детали сливаются в один меш с одним материалом палитры:
        // один рендерер вместо сотни, что заметно для WebGL.
        static void Merge(Transform model, GameObject asset, string name, Material material)
        {
            var instance = (GameObject)Object.Instantiate(asset);
            var parts = new List<CombineInstance>();
            int vertices = 0;
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                Mesh source = filter.sharedMesh;
                if (source == null) continue;
                vertices += source.vertexCount;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    parts.Add(new CombineInstance { mesh = source, subMeshIndex = sub, transform = filter.transform.localToWorldMatrix });
                }
            }

            var mesh = new Mesh
            {
                name = name,
                indexFormat = vertices > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(instance);

            string folder = ModelsFolder + "/Merged";
            Directory.CreateDirectory(folder);
            string path = $"{folder}/{name}.asset";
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

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(model, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Материал URP на палитре модели: матовый, без бликов пластика, при желании светится своими цветами.
        static Material ModelMaterial(string name, float emission)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelsFolder}/{name}.png");
            Material material = Lit(name + " Model", Color.white, 0.12f, emission > 0f ? Color.white * emission : (Color?)null);
            material.SetTexture("_BaseMap", palette);
            material.SetTexture("_MainTex", palette);
            if (emission > 0f) material.SetTexture("_EmissionMap", palette);
            EditorUtility.SetDirty(material);
            return material;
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
