using System.Collections.Generic;
using UnityEngine;

namespace EditorTools
{
    internal static class BalloonMesh
    {
        public static Mesh Create()
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();

            void Strip(Vector3 lower, Vector3 upper, float lowRadius, float highRadius, int count,
                Color color, bool fabric = false)
            {
                Vector3 axis = (upper - lower).normalized;
                Vector3 right = Vector3.Cross(axis, Vector3.forward).normalized;
                Vector3 forward = Vector3.Cross(right, axis);
                for (int i = 0; i < count; i++)
                {
                    int start = vertices.Count;
                    int panel = i / 6;
                    for (int j = i; j <= i + 1; j++)
                    {
                        float angle = 2f * Mathf.PI * j / count;
                        float puff = fabric ? 1f + 0.05f * Mathf.Sin((j % 6) * Mathf.PI / 6f) : 1;
                        Vector3 direction = (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * puff;
                        vertices.Add(lower + lowRadius * direction);
                        vertices.Add(upper + highRadius * direction);
                        Color stripe = fabric && panel % 2 == 0 ? new Color(1f, 0.032f, 0.012f) : color;
                        colors.Add(stripe);
                        colors.Add(stripe);
                    }
                    triangles.AddRange(new[] { start, start+1, start+3, start, start+3, start+2 });
                }
            }

            var cream = new Color(1f, 0.92f, 0.68f);
            Vector2[] profile = { new(.048f,-.266f), new(.074f,-.224f), new(.141f,-.154f),
                new(.212f,-.071f), new(.252f,.008f), new(.265f,.078f), new(.251f,.153f),
                new(.218f,.210f), new(.158f,.258f), new(.09f,.287f), new(.001f,.302f) };
            for (int i = 1; i < profile.Length; i++)
                Strip(Vector3.up * profile[i-1].y, Vector3.up * profile[i].y,
                    profile[i-1].x, profile[i].x, 72, cream, true);
            int envelope = vertices.Count;

            Color leather = new(0.21f,0.052f,0.014f);
            Color amber = new(.78f,.29f,.041f);
            for (int i = -1; i <= 1; i += 2)
                Strip(new Vector3(i*.054f,-.345f,0), new Vector3(i*.073f,-.229f,0), .008f,.008f,6,leather);
            Strip(Vector3.down*.268f,Vector3.down*.243f,.055f,.065f,16,amber);
            Strip(Vector3.down*.427f,Vector3.down*.34f,.056f,.072f,10,leather);
            Strip(Vector3.down*.365f,Vector3.down*.336f,.077f,.077f,10,amber);
            Strip(Vector3.down*.409f,Vector3.down*.379f,.061f,.068f,10,amber);
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            // Blend rib facets with the envelope normal while keeping panel colors separate.
            var normals = mesh.normals;
            for (int i = 0; i < envelope; i++)
            {
                Vector3 round = (vertices[i] - Vector3.up * .05f).normalized;
                normals[i] = Vector3.Slerp(normals[i], round, .75f);
            }
            mesh.SetNormals(normals);
            return mesh;
        }
    }
}
