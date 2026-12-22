using Logic;
using Logic.Balloon;
using Logic.Level.Fragments;
using Logic.Level.InteractableObjects;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EditorTools.Tests
{
    public sealed class VolumeWallTests
    {
        private const string Folder = "Assets/Content/Sandbox/";

        private sealed class Wall
        {
            public readonly FragmentSimulation Simulation;
            public readonly FragmentView[] Cells;
            public readonly Renderer Intact;

            public Wall(Transform parent, string name)
            {
                var root = new GameObject(name).transform;
                root.SetParent(parent, false);
                Simulation = root.gameObject.AddComponent<FragmentSimulation>();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
                var wall = Object.Instantiate(prefab, root);
                Cells = wall.GetComponentsInChildren<FragmentView>();
                Intact = wall.transform.Find("Intact").GetComponent<Renderer>();
                wall.GetComponent<Obstacle>().Initialize(Simulation, root, false);
                Simulation.Initialize(AssetDatabase.LoadAssetAtPath<GameplayTuning>(Folder + "V3.1 Absorption.asset"),
                    Vector3.down * 2.1f);
            }
        }

        [Test]
        public void BoxesShareClosedMeshWithOutwardNormals()
        {
            var wall = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "V3 Volume Wall.prefab");
            var shell = wall.transform.Find("Intact").GetComponent<MeshFilter>().sharedMesh;
            var mesh = wall.GetComponentInChildren<FragmentView>().GetComponent<MeshFilter>().sharedMesh;
            Assert.AreNotSame(shell, mesh);
            CheckBevel(shell);
            CheckBevel(mesh);
            Assert.IsEmpty(wall.GetComponentsInChildren<Rigidbody>());
            foreach (var cell in wall.GetComponentsInChildren<FragmentView>())
            {
                Assert.AreSame(mesh, cell.GetComponent<MeshFilter>().sharedMesh);
                Assert.Greater(cell.transform.localScale.z * mesh.bounds.size.z, 0f);
                Assert.Less(cell.GameplayMesh.bounds.size.z, 0.000001f);
            }
        }

        private static void CheckBevel(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var indices = mesh.triangles;
            Assert.Greater(indices.Length, 36);
            var edges = new System.Collections.Generic.HashSet<(int, int)>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]];
                Vector3 normal = Vector3.Cross(vertices[indices[i + 1]] - a, vertices[indices[i + 2]] - a).normalized;
                Assert.Greater(Vector3.Dot(normal, a), 0f);
                for (int j = 0; j < 3; j++)
                {
                    int from = indices[i + j], to = indices[i + (j + 1) % 3];
                    Assert.Greater(Vector3.Dot(normals[from], normal), 0f);
                    if (!edges.Remove((to, from)))
                        Assert.IsTrue(edges.Add((from, to)));
                }
            }
            Assert.IsEmpty(edges, "Every edge must have a matching opposite edge.");
        }

        [TestCase(1.25f, false, 30)]
        [TestCase(4.17f, false, 30)]
        [TestCase(9.17f, false, 20)]
        [TestCase(12.50f, false, 10)]
        [TestCase(12.50f, true, 18)]
        public void VolumeMatchesFlatAtAllRates(float speed, bool reverse, int expectedAbsorbed)
        {
            foreach (int fps in new[] { 30, 60, 120 })
            {
                var root = new GameObject("Wall comparison");
                try
                {
                    var flat = new Wall(root.transform, "V3 Square Wall");
                    var volume = new Wall(root.transform, "V3 Volume Wall");
                    var collision = root.AddComponent<BalloonCollision>();
                    using var settings = new SerializedObject(collision);
                    settings.FindProperty("_radius").floatValue = 0.25446984f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    Assert.AreEqual(100, flat.Simulation.FragmentCount);
                    Assert.AreEqual(100, volume.Simulation.FragmentCount);
                    float dt = 1f / fps;
                    float length = reverse ? 5f : 4.2f;
                    float distance = 0f;
                    bool rotated = false;
                    for (int frame = 0; frame < Mathf.CeilToInt(length / speed * fps) + fps; frame++)
                    {
                        distance = Mathf.Min(length, distance + speed * dt);
                        float y = (reverse && distance > 2.5f ? length - distance : distance) - 2.1f;
                        flat.Simulation.Advance(dt, Vector3.up * y);
                        volume.Simulation.Advance(dt, Vector3.up * y);
                        for (int i = 0; i < 100; i++)
                        {
                            Transform a = flat.Cells[i].transform;
                            Transform b = volume.Cells[i].transform;
                            Vector3 probe = b.position + Vector3.right * 0.33f;
                            if (flat.Simulation.GetState(i) != volume.Simulation.GetState(i) ||
                                !a.position.Equals(b.position) || !a.rotation.Equals(b.rotation) ||
                                b.rotation.x != 0f || b.rotation.y != 0f ||
                                a.localScale.x != b.localScale.x || a.localScale.y != b.localScale.y ||
                                collision.HitsFragment(flat.Simulation, i, probe, probe + Vector3.up * dt) !=
                                collision.HitsFragment(volume.Simulation, i, probe, probe + Vector3.up * dt))
                                Assert.Fail($"Divergence at {fps} FPS, frame {frame}, cell {i}");
                            rotated |= Mathf.Abs(b.rotation.z) > 0.001f;
                        }
                    }
                    Assert.IsTrue(rotated);
                    Assert.IsFalse(volume.Intact.enabled);
                    Assert.AreEqual(expectedAbsorbed, volume.Simulation.AbsorbedCount, $"{fps} FPS");
                    foreach (Wall wall in new[] { flat, volume })
                    {
                        wall.Simulation.ResetFragments(Vector3.down * 2.1f);
                        Assert.IsTrue(wall.Intact.enabled);
                        Assert.AreEqual(0, wall.Simulation.AbsorbedCount);
                        for (int i = 0; i < wall.Cells.Length; i++)
                        {
                            Assert.AreEqual(FragmentSimulation.FragmentState.Attached, wall.Simulation.GetState(i));
                            Assert.IsFalse(wall.Cells[i].GetComponent<Renderer>().enabled);
                            Assert.AreEqual(Quaternion.identity, wall.Cells[i].transform.localRotation);
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
