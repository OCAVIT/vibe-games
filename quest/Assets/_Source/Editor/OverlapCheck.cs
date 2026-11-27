using System.Collections.Generic;
using System.Text;
using LocationSystem;
using UnityEditor;
using UnityEngine;

namespace BuildSystem
{
    // Ищет в сцене грани разных объектов, которые лежат в одной плоскости, смотрят в одну сторону и перекрываются.
    // Такие грани в игре мерцают рябью: буфер глубины не может решить, какая из них ближе.
    // Внутри одной модели это ловит проверка при выгрузке из Blockbench, здесь проверяются соседи по сцене.
    public static class OverlapCheck
    {
        const float PlaneTolerance = 0.0015f;

        struct Tri
        {
            public int Owner;
            public Vector3 A, B, C, Normal;
            public float D;
        }

        [MenuItem("Quest/Check Overlapping Faces", priority = 3)]
        public static void Run()
        {
            var report = Check();
            if (report.Count == 0) Debug.Log("[Overlap] Совпадающих граней нет");
            foreach (string line in report) Debug.LogWarning("[Overlap] " + line);
        }

        public static List<string> Check()
        {
            var problems = new List<string>();
            foreach (Location location in Object.FindObjectsByType<Location>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var owners = new List<Renderer>();
                var tris = new List<Tri>();
                foreach (MeshRenderer renderer in location.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    int owner = owners.Count;
                    owners.Add(renderer);
                    Mesh mesh = filter.sharedMesh;
                    Vector3[] vertices = mesh.vertices;
                    int[] indices = mesh.triangles;
                    Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        Vector3 a = matrix.MultiplyPoint3x4(vertices[indices[i]]);
                        Vector3 b = matrix.MultiplyPoint3x4(vertices[indices[i + 1]]);
                        Vector3 c = matrix.MultiplyPoint3x4(vertices[indices[i + 2]]);
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        if (n.magnitude < 1e-6f) continue;
                        n.Normalize();
                        tris.Add(new Tri { Owner = owner, A = a, B = b, C = c, Normal = n, D = Vector3.Dot(n, a) });
                    }
                }

                var buckets = new Dictionary<string, List<int>>();
                for (int i = 0; i < tris.Count; i++)
                {
                    Tri t = tris[i];
                    string key = $"{Mathf.RoundToInt(t.Normal.x * 50)},{Mathf.RoundToInt(t.Normal.y * 50)},{Mathf.RoundToInt(t.Normal.z * 50)}|{Mathf.RoundToInt(t.D / 0.01f)}";
                    if (!buckets.TryGetValue(key, out List<int> list)) buckets[key] = list = new List<int>();
                    list.Add(i);
                }

                var pairs = new HashSet<string>();
                foreach (List<int> list in buckets.Values)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        for (int j = i + 1; j < list.Count; j++)
                        {
                            Tri a = tris[list[i]], b = tris[list[j]];
                            if (a.Owner == b.Owner) continue;
                            if (Mathf.Abs(a.D - b.D) > PlaneTolerance || Vector3.Dot(a.Normal, b.Normal) < 0.999f) continue;
                            if (!Overlaps(a, b) && !Overlaps(b, a)) continue;
                            string first = Path(owners[a.Owner].transform, location.transform), second = Path(owners[b.Owner].transform, location.transform);
                            string pair = string.CompareOrdinal(first, second) < 0 ? $"{first} / {second}" : $"{second} / {first}";
                            if (pairs.Add(pair)) problems.Add($"{location.Id}: {pair} (нормаль {a.Normal.ToString("F1")})");
                        }
                    }
                }
            }
            return problems;
        }

        static bool Overlaps(Tri a, Tri b)
        {
            for (int i = 1; i < 6; i++)
            {
                for (int j = 1; j < 6 - i; j++)
                {
                    int k = 6 - i - j;
                    Vector3 p = (a.A * i + a.B * j + a.C * k) / 6f;
                    if (Inside(p, b)) return true;
                }
            }
            return false;
        }

        static bool Inside(Vector3 p, Tri t)
        {
            Vector3 v0 = t.C - t.A, v1 = t.B - t.A, v2 = p - t.A;
            float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1);
            float den = d00 * d11 - d01 * d01;
            if (Mathf.Abs(den) < 1e-12f) return false;
            float v = (d11 * d20 - d01 * d21) / den, w = (d00 * d21 - d01 * d20) / den;
            return v > 0.02f && w > 0.02f && v + w < 0.98f;
        }

        static string Path(Transform t, Transform root)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null && p != root; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}
