using System;
using System.Collections.Generic;
using Logic;
using Logic.Balloon;
using Logic.Level.Fragments;
using Logic.Level.InteractableObjects;
using Logic.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EditorTools.Tests
{
    // Mirrors the gameplay step order in GameController.Tick: advance fragments with the hole, then query the balloon sweep.
    public sealed class CapturedFragmentCollisionTests
    {
        private const string TuningPath = "Assets/Content/Configs/Gameplay Tuning.asset";
        // Values from Main.unity: BalloonCollision._radius and the PlayerController visual extent.
        private const float BalloonRadius = 0.25446984f;
        private const float HoleRadius = 0.485f;
        private const float FragmentSize = 0.147f;
        private const float WallBottom = 4.63f;
        private const float WallTop = 7.63f;
        private const float WallHalfWidth = 1.2f;
        private const float StopHeight = 8.5f;

        private readonly List<Object> _created = new List<Object>();
        private GameplayTuning _tuning;
        private Mesh _quad;

        [SetUp]
        public void SetUp()
        {
            _tuning = AssetDatabase.LoadAssetAtPath<GameplayTuning>(TuningPath);
            Assert.That(_tuning, Is.Not.Null, TuningPath);
            Assert.That(_tuning.UseAbsorptionV3, Is.True, "The gameplay profile is expected to use V3 absorption.");
            _quad = CreateQuad();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                if (created != null)
                    Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void HoleDirectlyAheadOfBalloon_DoesNotFail([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(0f, 0.75f), 0f);
            Assert.That(flight.Failed, Is.False, flight.ToString());
        }

        [Test]
        public void PartialOverlapAhead_ClearsPathInTime([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(0f, 0.45f), 0f);
            Assert.That(flight.Failed, Is.False, flight.ToString());
        }

        [Test]
        public void DeepOverlap_HitsDetachedFragment([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(0f, 0.2f), 0f);
            Assert.That(flight.Failed, Is.True, flight.ToString());
            Assert.That(flight.HitStates, Does.Contain(FragmentSimulation.FragmentState.Detached), flight.ToString());
        }

        [Test]
        public void SideOverlap_HitsDetachedFragment([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(0.15f, 0.3f), 0f);
            Assert.That(flight.Failed, Is.True, flight.ToString());
            Assert.That(flight.HitStates, Does.Contain(FragmentSimulation.FragmentState.Detached), flight.ToString());
        }

        [Test]
        public void MassAbsorptionAhead_ClearsPath([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(0f, 1.25f), 0.6f);
            Assert.That(flight.Failed, Is.False, flight.ToString());
            Assert.That(flight.Absorbed, Is.GreaterThan(150), "The sweep should absorb a large share of the wall.");
        }

        [Test]
        public void DetachedFragmentInsideVortex_StillFails([Values(30, 60, 120)] int fps,
            [Values(0.36f, 0.4f)] float distanceFromHole)
        {
            FragmentSimulation simulation = CreateSimulation(out BalloonCollision balloon);
            FragmentView view = AddFragment(simulation, new Vector3(distanceFromHole, 0f, 0f));
            simulation.Initialize(_tuning, Vector3.zero);
            simulation.Advance(1f / fps, Vector3.zero);

            Assert.That(simulation.GetState(0), Is.EqualTo(FragmentSimulation.FragmentState.Detached));
            Vector3 piece = view.transform.position;
            Assert.That(((Vector2)piece).magnitude, Is.LessThan(HoleRadius));
            Assert.That(CrossesFragment(balloon, simulation, piece), Is.True,
                "A detached fragment inside the vortex must end the attempt.");
        }

        [Test]
        public void CapturedFragmentCrossingBalloonDuringFade_IsSafe([Values(30, 60, 120)] int fps)
        {
            float dt = 1f / fps;
            FragmentSimulation simulation = CreateSimulation(out BalloonCollision balloon);
            FragmentView view = AddFragment(simulation, new Vector3(0.3f, 0f, 0f));
            Vector3 hole = Vector3.zero;
            simulation.Initialize(_tuning, hole);

            int frames = 0;
            while (simulation.GetState(0) is FragmentSimulation.FragmentState.Attached or FragmentSimulation.FragmentState.Detached)
            {
                Assert.That(CrossesFragment(balloon, simulation, view.transform.position), Is.True,
                    "The fragment must obstruct this sweep until capture is committed.");
                simulation.Advance(dt, hole);
                Assert.That(++frames, Is.LessThan(fps * 2), "The fragment should be captured next to the hole.");
            }

            int checkedFrames = 0;
            while (simulation.GetState(0) == FragmentSimulation.FragmentState.Captured)
            {
                Vector3 piece = view.transform.position;
                Assert.That(view.GetComponent<MeshRenderer>().enabled, Is.True, "The captured fragment is still visible.");
                Assert.That(CrossesFragment(balloon, simulation, piece), Is.False,
                    $"Captured fragment at {piece} obstructed the balloon.");
                checkedFrames++;
                simulation.Advance(dt, hole);
            }

            Assert.That(checkedFrames, Is.GreaterThan(0), "The fade should span at least one checked frame.");
            Assert.That(simulation.GetState(0), Is.EqualTo(FragmentSimulation.FragmentState.Absorbed));
            Assert.That(simulation.IsHazardous(0), Is.False);
        }

        [Test]
        public void HoleFarFromBalloon_AttachedFragmentStillFails([Values(30, 60, 120)] int fps)
        {
            Flight flight = FlyThroughWall(fps, new Vector2(1.6f, 2.5f), 0f);
            Assert.That(flight.Failed, Is.True, flight.ToString());
            Assert.That(flight.HitStates, Does.Contain(FragmentSimulation.FragmentState.Attached), flight.ToString());
        }

        [Test]
        public void DetachedFragmentOutsideVortex_StillFails([Values(30, 60, 120)] int fps)
        {
            float dt = 1f / fps;
            FragmentSimulation simulation = CreateSimulation(out BalloonCollision balloon);
            FragmentView view = AddFragment(simulation, new Vector3(0f, 2f, 0f));
            Vector3 hole = new Vector3(0.5f, 2f, 0f);
            simulation.Initialize(_tuning, new Vector3(3f, 2f, 0f));

            // One pass inside the detachment radius, then a jerk away beyond the attraction radius.
            simulation.Advance(dt, hole);
            Vector3 away = new Vector3(3f, 2f, 0f);
            for (int i = 0; i < fps / 4; i++)
                simulation.Advance(dt, away);

            Assert.That(simulation.GetState(0), Is.EqualTo(FragmentSimulation.FragmentState.Detached));
            Vector3 piece = view.transform.position;
            Assert.That(((Vector2)(piece - away)).magnitude, Is.GreaterThan(HoleRadius));
            Assert.That(simulation.IsHazardous(0), Is.True);
            Assert.That(CrossesFragment(balloon, simulation, piece), Is.True,
                "A detached fragment outside the vortex must end the attempt.");
        }

        private static bool CrossesFragment(BalloonCollision balloon, FragmentSimulation simulation, Vector3 piece) =>
            balloon.HasContact(simulation, Array.Empty<Obstacle>(), piece + Vector3.down * 0.5f, piece + Vector3.up * 0.5f);

        private Flight FlyThroughWall(int fps, Vector2 holeOffset, float sweepAmplitude)
        {
            float dt = 1f / fps;
            FragmentSimulation simulation = CreateSimulation(out BalloonCollision balloon);
            for (float y = WallBottom; y <= WallTop; y += FragmentSize)
            {
                for (float x = -WallHalfWidth; x <= WallHalfWidth; x += FragmentSize)
                    AddFragment(simulation, new Vector3(x, y, 0f));
            }

            Vector3 position = Vector3.zero;
            Func<float, Vector3> holeAt = time => position +
                new Vector3(holeOffset.x + sweepAmplitude * Mathf.Sin(time * 7f), holeOffset.y, 0f);
            simulation.Initialize(_tuning, holeAt(0f));

            var flight = new Flight { Fps = fps };
            for (float time = dt; position.y < StopHeight; time += dt)
            {
                Vector3 previous = position;
                position += Vector3.up * (_tuning.BalloonSpeed * dt);
                Vector3 hole = holeAt(time);
                simulation.Advance(dt, hole);
                if (!balloon.HasContact(simulation, Array.Empty<Obstacle>(), previous, position))
                    continue;

                flight.Failed = true;
                flight.Height = position.y;
                for (int i = 0; i < simulation.FragmentCount; i++)
                {
                    if (balloon.HitsFragment(simulation, i, previous, position))
                        flight.HitStates.Add(simulation.GetState(i));
                }

                break;
            }

            flight.Absorbed = simulation.AbsorbedCount;
            return flight;
        }

        private FragmentSimulation CreateSimulation(out BalloonCollision balloon)
        {
            var root = new GameObject("Fragment Simulation (Test)");
            _created.Add(root);
            var simulation = root.AddComponent<FragmentSimulation>();
            balloon = root.AddComponent<BalloonCollision>();
            var data = new SerializedObject(balloon);
            data.FindProperty("_radius").floatValue = BalloonRadius;
            data.ApplyModifiedPropertiesWithoutUndo();
            return simulation;
        }

        private FragmentView AddFragment(FragmentSimulation simulation, Vector3 position)
        {
            var piece = new GameObject("Fragment (Test)");
            _created.Add(piece);
            piece.transform.SetPositionAndRotation(position, Quaternion.identity);
            piece.transform.localScale = new Vector3(FragmentSize, FragmentSize, 1f);
            piece.AddComponent<MeshFilter>().sharedMesh = _quad;
            var view = piece.AddComponent<FragmentView>();
            simulation.Register(view);
            return view;
        }

        private Mesh CreateQuad()
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
            };
            mesh.RecalculateBounds();
            _created.Add(mesh);
            return mesh;
        }

        private sealed class Flight
        {
            public int Fps;
            public bool Failed;
            public float Height;
            public int Absorbed;
            // States of the fragments that hit the balloon at the failing step.
            public readonly List<FragmentSimulation.FragmentState> HitStates = new List<FragmentSimulation.FragmentState>();

            public override string ToString() =>
                $"{Fps} FPS: failed={Failed} at y {Height:0.###}, absorbed={Absorbed}, hazard states at failure=[{string.Join(", ", HitStates)}]";
        }
    }
}
