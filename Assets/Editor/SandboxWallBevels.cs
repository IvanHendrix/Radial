using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EditorTools
{
    // Fixed dimensions for the V3 sandbox fixture. Keep the cell transforms and gameplay quad independent.
    internal static class SandboxWallBevels
    {
        private const string Folder = "Assets/Content/Sandbox/";

        [MenuItem("Tools/RADIAL/Rebuild Sandbox Wall Bevels")]
        public static void Bake()
        {
            const string path = Folder + "V3 Volume Wall.prefab";
            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            Transform root = scope.prefabContentsRoot.transform;
            var wall = Box("Wall Shell", 3f, 0.75f, 0.10f, 0.065f, 6);
            var piece = Box("Wall Cell", 0.15f, 0.15f, 0.022f, 0.015f, 2);
            root.Find("Intact").GetComponent<MeshFilter>().sharedMesh = wall;
            foreach (Transform cell in root.Find("Fragments"))
                cell.GetComponent<MeshFilter>().sharedMesh = piece;
        }

        private static Mesh Box(string name, float width, float height, float radius, float bevel, int segments)
        {
            const float depth = 0.18f;
            var size = new Vector3(width, height, depth);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector4>();
            int count = 4 * (segments + 1);

            // CCW rounded rings. The center of each corner stays fixed across the bevel.
            void Ring(float angle, float side)
            {
                float radial = Mathf.Cos(angle);
                float axial = Mathf.Sin(angle) * side;
                float r = radius - bevel + bevel * radial;
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = (corner == 0 || corner == 3 ? 1 : -1) * (width * 0.5f - radius);
                    float cy = (corner < 2 ? 1 : -1) * (height * 0.5f - radius);
                    for (int j = 0; j <= segments; j++)
                    {
                        float a = (corner + (float)j / segments) * Mathf.PI * 0.5f;
                        float x = Mathf.Cos(a), y = Mathf.Sin(a);
                        vertices.Add(new Vector3((cx + r * x) / width, (cy + r * y) / height,
                            (side * (depth * 0.5f - bevel) + bevel * axial) / depth));
                        // Compensate for the non-uniform scale applied by the wall builder.
                        normals.Add(Vector3.Scale(new Vector3(x * radial, y * radial, axial), size).normalized);
                        uv.Add(new Vector4(width, height, depth, radius));
                    }
                }
            }

            for (int i = 3; i >= 0; i--) Ring(i * Mathf.PI / 6, -1);
            for (int i = 0; i <= 3; i++) Ring(i * Mathf.PI / 6, 1);
            int back = vertices.Count - count;
            int center = vertices.Count;
            foreach (float side in new[] { -1f, 1f })
            {
                vertices.Add(Vector3.forward * (side * 0.5f));
                normals.Add(Vector3.forward * side);
                uv.Add(new Vector4(width, height, depth, radius));
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                triangles.AddRange(new[] { center, next, i, center + 1, back + i, back + next });
            }
            for (int start = 0; start < back; start += count)
            for (int i = 0; i < count; i++)
            {
                int a = start + i, b = start + (i + 1) % count;
                triangles.AddRange(new[] { a, b, b + count, a, b + count, a + count });
            }

            string path = Folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }
    }
}
