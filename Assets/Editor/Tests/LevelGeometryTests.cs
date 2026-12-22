using System.Collections.Generic;
using Logic.Level.Fragments;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EditorTools.Tests
{
    public sealed class LevelGeometryTests
    {
        [TestCase("Wall Square", 25)]
        [TestCase("Wall Triangle", 80)]
        [TestCase("Bracket Cup", 48)]
        [TestCase("Bracket Box", 108)]
        [TestCase("Ball Small", 9)]
        [TestCase("Ball Large", 36)]
        public void LevelObstacleRetainsFlatGameplay(string name, int count)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Content/Prefabs/Obstacles/Reference/{name}.prefab");
            var cells = root.GetComponentsInChildren<FragmentView>();
            Assert.AreEqual(count, cells.Length);
            var shell = root.transform.Find("Intact");
            Assert.IsTrue(shell.GetComponent<Renderer>().enabled);
            if (root.TryGetComponent(out SphereCollider sphere))
            {
                Vector3 size = Vector3.Scale(shell.GetComponent<MeshFilter>().sharedMesh.bounds.size, shell.localScale);
                foreach (float diameter in new[] { size.x, size.y, size.z })
                    Assert.AreEqual(sphere.radius * 2, diameter, .001f);
            }

            var meshes = new HashSet<Mesh> { shell.GetComponent<MeshFilter>().sharedMesh };
            foreach (var cell in cells)
            {
                Assert.IsFalse(cell.GetComponent<Renderer>().enabled);
                Assert.IsNull(cell.GetComponent<Rigidbody>());
                Assert.Less(cell.GameplayMesh.bounds.size.z, 1e-6f);
                var visual = cell.GetComponent<MeshFilter>().sharedMesh;
                meshes.Add(visual);
                var bounds = cell.GameplayMesh.bounds;
                Assert.LessOrEqual(visual.bounds.max.x, bounds.max.x + .0001f);
                Assert.LessOrEqual(visual.bounds.max.y, bounds.max.y + .0001f);
                Assert.GreaterOrEqual(visual.bounds.min.x, bounds.min.x - .0001f);
                Assert.GreaterOrEqual(visual.bounds.min.y, bounds.min.y - .0001f);
            }
            foreach (var mesh in meshes)
            {
                Assert.Greater(mesh.bounds.size.z, .001f, mesh.name);
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                int[] indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    Vector3 face = Vector3.Cross(vertices[b]-vertices[a], vertices[c]-vertices[a]);
                    Assert.Greater(Vector3.Dot(face, normals[a]+normals[b]+normals[c]), 0f, mesh.name);
                }
            }
        }
    }
}
