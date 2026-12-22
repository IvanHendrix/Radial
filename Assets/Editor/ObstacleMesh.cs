using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EditorTools
{
    // Extrude the existing XY footprints in wall units. Preserve the original pivot and transform scale.
    internal static class ObstacleMesh
    {
        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static List<Vector2> Rectangle(Vector2 size)
        {
            Vector2 h = size * 0.5f;
            return new List<Vector2> { -h, new(h.x, -h.y), h, new(-h.x, h.y) };
        }

        public static Vector2[] Circle(float radius) => Enumerable.Range(0, 48).Select(i =>
        {
            float a = i * Mathf.PI / 24;
            return radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }).ToArray();

        // Trace the exposed grid edges of the two existing open brackets.
        public static List<Vector2> Bracket(Transform cells)
        {
            var edges = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (Transform cell in cells)
            {
                var corners = Rectangle(cell.localScale).Select(p =>
                    Vector2Int.RoundToInt((p + (Vector2)cell.localPosition) * 10000f)).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    var a = corners[i];
                    var b = corners[(i + 1) % 4];
                    if (!edges.Remove((b, a))) edges.Add((a, b));
                }
            }
            var next = edges.ToDictionary(e => e.Item1, e => e.Item2);
            var start = next.Keys.OrderBy(p => p.y).ThenBy(p => p.x).First();
            var cursor = start;
            var points = new List<Vector2>();
            do
            {
                points.Add((Vector2)cursor / 10000f);
                cursor = next[cursor];
                if (points.Count > edges.Count) throw new InvalidOperationException("Invalid bracket contour");
            } while (cursor != start);
            if (points.Count != edges.Count) throw new InvalidOperationException("Disconnected bracket contour");
            return points;
        }

        // Ear clipping is needed for the reentrant corners of the cups.
        private static List<int> Cap(List<Vector2> p)
        {
            var open = Enumerable.Range(0, p.Count).ToList();
            var triangles = new List<int>();
            while (open.Count > 2)
            {
                int count = open.Count;
                for (int j = 0; j < count; j++)
                {
                    int a = open[(j + count - 1) % count], b = open[j], c = open[(j + 1) % count];
                    if (Cross(p[b] - p[a], p[c] - p[a]) <= 0f) continue;
                    if (open.Any(k => k != a && k != b && k != c &&
                        Cross(p[b] - p[a], p[k] - p[a]) >= -1e-8f &&
                        Cross(p[c] - p[b], p[k] - p[b]) >= -1e-8f &&
                        Cross(p[a] - p[c], p[k] - p[c]) >= -1e-8f)) continue;
                    triangles.AddRange(new[] { a, b, c });
                    open.RemoveAt(j);
                    break;
                }
                if (count == open.Count) throw new InvalidOperationException("Cannot triangulate obstacle");
            }
            return triangles;
        }

        public static Mesh Extrude(List<Vector2> p, Vector3 scale, float depth, float bevel)
        {
            for (int i = p.Count - 1; i >= 0 && p.Count > 3; i--)
            {
                Vector2 prev = p[(i + p.Count - 1) % p.Count], next = p[(i + 1) % p.Count];
                if (Mathf.Abs(Cross(p[i] - prev, next - p[i])) < 1e-8f) p.RemoveAt(i);
            }
            if (p.Count < 3) throw new ArgumentException("Missing cell footprint");
            int n = p.Count;
            var inset = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var a = p[i] - p[(i + n - 1) % n];
                var b = p[(i + 1) % n] - p[i];
                var bisector = Vector2.Perpendicular(a.normalized + b.normalized);
                inset[i] = bisector / (1f + Vector2.Dot(a.normalized, b.normalized));
                bevel = Mathf.Min(bevel, Mathf.Min(a.magnitude, b.magnitude) * 0.35f / inset[i].magnitude);
            }
            var cap = p.Select((point, i) => point + inset[i] * bevel).ToList();
            var indices = Cap(cap);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            float half = depth * 0.5f;
            void Vertex(Vector2 pt, float z, Vector3 normal)
            {
                vertices.Add(new Vector3(pt.x / scale.x, pt.y / scale.y, z / scale.z));
                normals.Add(Vector3.Scale(normal, scale).normalized);
                uv.Add(new Vector2(pt.y, Mathf.Abs(z) / half));
            }
            foreach (int sign in new[] { -1, 1 })
            {
                int start = vertices.Count;
                foreach (var point in cap) Vertex(point, half * sign, Vector3.forward * sign);
                foreach (int k in sign < 0 ? indices.AsEnumerable().Reverse() : indices)
                    triangles.Add(start + k);
            }

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 outward = -Vector2.Perpendicular(p[j] - p[i]).normalized;
                // Split the side normals at each corner, but interpolate across the bevel.
                void Ring(float d, float z, float nz, bool connect)
                {
                    int k = vertices.Count;
                    Vector3 normal = Vector3.Lerp(outward, Vector3.forward * Mathf.Sign(nz), Mathf.Abs(nz)).normalized;
                    Vertex(p[i] + inset[i] * d, z, normal);
                    Vertex(p[j] + inset[j] * d, z, normal);
                    if (connect) triangles.AddRange(new[] { k-2,k-1,k+1, k-2,k+1,k });
                }
                Ring(bevel, -half, -1, false);
                Ring(bevel * 0.27f, -half + bevel * 0.27f, -0.5f, true);
                Ring(0, -half + bevel, 0, true);
                Ring(0, half - bevel, 0, true);
                Ring(bevel * 0.27f, half - bevel * 0.27f, 0.5f, true);
                Ring(bevel, half, 1, true);
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
