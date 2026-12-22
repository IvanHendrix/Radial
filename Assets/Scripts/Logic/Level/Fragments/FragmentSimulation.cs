using System.Collections.Generic;
using Logic.Balloon;
using Logic.Level.InteractableObjects;
using Unity.Profiling;
using UnityEngine;

namespace Logic.Level.Fragments
{
    public sealed class FragmentSimulation : MonoBehaviour
    {
        public enum FragmentState { Attached, Detached, Captured, Absorbed }

        private const double StepSeconds = 1d / 120d;
        private const double V3StepSeconds = 1d / 240d;
        private const int MaxStepsPerFrame = 8;
        private const float V3CapturedScale = 0.77f;
        private static readonly ProfilerMarker AdvanceMarker = new ProfilerMarker(ProfilerCategory.Scripts, "RADIAL.FragmentSimulation.Advance");

        [SerializeField] private bool _showRadii;

        private readonly List<Fragment> _fragments = new List<Fragment>();
        private readonly List<Fragment> _v3StepCandidates = new List<Fragment>();
        private readonly List<FragmentVariation> _variations = new List<FragmentVariation>();
        private readonly HashSet<FragmentView> _registeredViews = new HashSet<FragmentView>();
        private readonly HashSet<Obstacle> _obstacles = new HashSet<Obstacle>();
        private GameplayTuning _tuning;
        private double _remainder;
        private Vector3 _lastHolePosition;

        public int FragmentCount => _fragments.Count;
        internal int AbsorbedCount { get; private set; }
        public FragmentState GetState(int index) => _fragments[index].State;
        public bool IsHazardous(int index) => IsHazardous(_fragments[index]);

        internal bool TryGetHazard(int index, out HazardSweep sweep)
        {
            sweep = default;
            if (!IsHazardous(index))
                return false;

            Fragment fragment = _fragments[index];
            if (fragment.Ball != null)
            {
                Vector3 center = fragment.Ball.CollisionCenter;
                sweep = new HazardSweep(fragment.PreviousPosition + fragment.PreviousRotation * center,
                    fragment.Position + fragment.Rotation * center, fragment.Ball.CollisionRadius);
                return true;
            }

            sweep = new HazardSweep(fragment.PreviousPosition, fragment.Position, fragment.PreviousRotation,
                fragment.Rotation, fragment.ScaledMeshCenter, fragment.ScaledMeshExtents);
            return true;
        }

        internal void Initialize(GameplayTuning tuning, Vector3 holePosition)
        {
            _tuning = tuning;
            ResetFragments(holePosition);
        }

        private static bool IsHazardous(Fragment fragment) =>
            fragment.State is FragmentState.Attached or FragmentState.Detached;

        internal void Register(FragmentView view, Obstacle obstacle = null, Transform detachedRoot = null)
        {
            Register(view, obstacle, detachedRoot, null);
        }

        internal void RegisterBall(AbsorbableBall ball)
        {
            Register(ball.GetComponent<FragmentView>(), null, null, ball);
        }

        private void Register(FragmentView view, Obstacle obstacle, Transform detachedRoot, AbsorbableBall ball)
        {
            Mesh mesh = view.GameplayMesh;
            if (mesh == null)
            {
                Debug.LogError("A fragment requires a mesh for its gameplay bounds.", view);
                return;
            }

            if (!_registeredViews.Add(view))
                return;

            if (obstacle != null)
                _obstacles.Add(obstacle);

            view.Initialize();
            if (ball != null)
                ball.Initialize();

            int index = _fragments.Count;
            // The seed is the registration index for every attempt, including Sandbox resets.
            if (index == _variations.Count)
                _variations.Add(new FragmentVariation(index));
            _fragments.Add(new Fragment(view, obstacle, detachedRoot != null ? detachedRoot : transform, ball,
                mesh.bounds, _variations[index]));
        }

        internal void ClearRegistrations()
        {
            AbsorbedCount = 0;
            _fragments.Clear();
            _v3StepCandidates.Clear();
            _registeredViews.Clear();
            _obstacles.Clear();
        }

        internal void ResetFragments(Vector3 holePosition)
        {
            AbsorbedCount = 0;
            _remainder = 0;
            _lastHolePosition = holePosition;

            // Restore body poses before fragments sample their attachment poses.
            foreach (Obstacle obstacle in _obstacles)
                obstacle.ResetBody();

            foreach (Fragment fragment in _fragments)
                fragment.Reset();

            foreach (Obstacle obstacle in _obstacles)
                obstacle.ShowIntact();
        }

        internal void Advance(float deltaTime, Vector3 holePosition)
        {
            using var sample = AdvanceMarker.Auto();
            bool useV3 = _tuning.UseAbsorptionV3;
            double stepSeconds = useV3 ? V3StepSeconds : StepSeconds;
            double frameTime = System.Math.Min(deltaTime, StepSeconds * MaxStepsPerFrame);
            if (frameTime <= 0)
                return;

            // Sample the hole along its path at simulation times instead of applying a whole frame at its final position.
            double timeToStep = stepSeconds - _remainder;
            _remainder += frameTime;
            List<Fragment> stepCandidates = _fragments;
            Vector2 holeMin = default;
            Vector2 holeMax = default;
            if (useV3)
            {
                stepCandidates = _v3StepCandidates;
                stepCandidates.Clear();
                if (stepCandidates.Capacity < _fragments.Count)
                    stepCandidates.Capacity = _fragments.Count;

                // The exact radius checks still run for candidates, including points on sweep boundaries.
                float margin = Mathf.Max(_tuning.DetachmentRadius, _tuning.V3AttractionRadius) + 0.0001f;
                Vector2 padding = Vector2.one * margin;
                holeMin = Vector2.Min(_lastHolePosition, holePosition) - padding;
                holeMax = Vector2.Max(_lastHolePosition, holePosition) + padding;
            }

            foreach (Fragment fragment in _fragments)
            {
                fragment.PreviousPosition = fragment.Position;
                fragment.PreviousRotation = fragment.Rotation;
                // Sample authored transforms even on a frame that doesn't contain a simulation substep.
                if (fragment.State == FragmentState.Attached && fragment.Obstacle != null)
                    fragment.SampleAttachmentPose();
                else if (fragment.State == FragmentState.Detached && fragment.Ball != null)
                    fragment.SampleBallPose();

                if (useV3 && NeedsV3Step(fragment, holeMin, holeMax))
                    stepCandidates.Add(fragment);
            }

            while (_remainder >= stepSeconds)
            {
                float frameFraction = (float)(timeToStep / frameTime);
                Vector3 stepPosition = Vector3.Lerp(_lastHolePosition, holePosition, frameFraction);
                Step(stepCandidates, stepPosition, (float)stepSeconds, frameFraction);
                _remainder -= stepSeconds;
                timeToStep += stepSeconds;
            }

            _lastHolePosition = holePosition;
            foreach (Fragment fragment in _fragments)
            {
                if (fragment.Dirty)
                    Present(fragment);
            }
        }

        private static bool NeedsV3Step(Fragment fragment, Vector2 holeMin, Vector2 holeMax)
        {
            if (fragment.State == FragmentState.Absorbed)
                return false;
            if (fragment.Ball != null || fragment.State == FragmentState.Captured ||
                (fragment.State == FragmentState.Detached && !fragment.Sleeping))
                return true;

            Vector3 current = fragment.Position;
            Vector3 previous = fragment.PreviousPosition;
            // Attachment and hole poses are interpolated linearly inside the frame. Skip only when
            // both endpoints lie beyond the same side of the expanded hole sweep.
            return (current.x >= holeMin.x || previous.x >= holeMin.x) &&
                (current.x <= holeMax.x || previous.x <= holeMax.x) &&
                (current.y >= holeMin.y || previous.y >= holeMin.y) &&
                (current.y <= holeMax.y || previous.y <= holeMax.y);
        }

        internal void FinishCaptureVisuals(float deltaTime, Vector3 holePosition)
        {
            foreach (Fragment fragment in _fragments)
            {
                if (fragment.State != FragmentState.Captured)
                    continue;

                if (_tuning.UseAbsorptionV3 && fragment.Ball == null)
                {
                    float remaining = Mathf.Min(deltaTime, fragment.CaptureDuration - fragment.CaptureElapsed);
                    while (remaining > 0f && fragment.State == FragmentState.Captured)
                    {
                        float dt = Mathf.Min(remaining, (float)V3StepSeconds);
                        StepV3Absorption(fragment, holePosition, dt, 1f - Mathf.Exp(-_tuning.CapturedVelocityResponse * dt));
                        remaining -= dt;
                    }
                }
                else
                {
                    StepAbsorption(fragment, holePosition, Mathf.Min(deltaTime, fragment.CaptureDuration - fragment.CaptureElapsed));
                }
                Present(fragment);
            }
        }

        internal void ApplyHolePull(Vector3 holePosition)
        {
            if (_tuning == null)
                return;

            foreach (Obstacle obstacle in _obstacles)
                obstacle.ApplyHolePull(holePosition, _tuning);
        }

        internal void FreezePhysics()
        {
            foreach (Fragment fragment in _fragments)
            {
                if (fragment.State == FragmentState.Detached && fragment.Ball != null)
                    fragment.Ball.Freeze();
            }

            foreach (Obstacle obstacle in _obstacles)
                obstacle.FreezeBody();
        }

        private void Step(List<Fragment> candidates, Vector3 holePosition, float dt, float frameFraction)
        {
            float linearRetention = Mathf.Exp(-_tuning.LinearDrag * dt);
            float angularRetention = Mathf.Exp(-_tuning.AngularDrag * dt);
            float attractionRadius = _tuning.AttractionRadius;
            float captureRadiusSquared = _tuning.CaptureRadius * _tuning.CaptureRadius;
            bool useV3 = _tuning.UseAbsorptionV3;
            float v3Response = useV3 ? 1f - Mathf.Exp(-_tuning.VelocityResponse * dt) : 0f;
            float v3OutsideRetention = useV3 ? Mathf.Exp(-_tuning.OutsideAttractionDrag * dt) : 0f;
            float v3CapturedResponse = useV3 ? 1f - Mathf.Exp(-_tuning.CapturedVelocityResponse * dt) : 0f;

            foreach (Fragment fragment in candidates)
            {
                if (useV3 && fragment.Ball == null)
                {
                    if (fragment.State == FragmentState.Captured)
                        StepV3Absorption(fragment, holePosition, dt, v3CapturedResponse);
                    else if (fragment.State != FragmentState.Absorbed)
                        StepV3Motion(fragment, holePosition, dt, frameFraction, v3Response, v3OutsideRetention, angularRetention);
                    continue;
                }

                switch (fragment.State)
                {
                    case FragmentState.Attached:
                    case FragmentState.Detached:
                        StepMotion(fragment, holePosition, dt, attractionRadius, captureRadiusSquared, linearRetention, angularRetention);
                        break;
                    case FragmentState.Captured:
                        StepAbsorption(fragment, holePosition, dt);
                        break;
                }
            }
        }

        private void StepV3Motion(Fragment fragment, Vector3 holePosition, float dt, float frameFraction,
            float velocityResponse, float outsideRetention, float angularRetention)
        {
            if (fragment.State == FragmentState.Attached)
            {
                Vector3 attachment = Vector3.Lerp(fragment.PreviousPosition, fragment.Position, frameFraction);
                if (((Vector2)(holePosition - attachment)).sqrMagnitude > _tuning.DetachmentRadius * _tuning.DetachmentRadius)
                    return;

                fragment.Position = attachment;
                fragment.Rotation = Quaternion.Slerp(fragment.PreviousRotation, fragment.Rotation, frameFraction);
                Detach(fragment);
            }

            Vector2 toward = holePosition - fragment.Position;
            bool attracted = toward.sqrMagnitude <= _tuning.V3AttractionRadius * _tuning.V3AttractionRadius;
            if (attracted)
            {
                fragment.Sleeping = false;
                fragment.Velocity = Vector3.Lerp(fragment.Velocity, (Vector3)(toward.normalized * _tuning.TargetSpeed), velocityResponse);
                fragment.AngularVelocity += fragment.SpinAxis * (_tuning.AngularAcceleration * dt);
            }
            else
            {
                if (fragment.Sleeping)
                    return;
                fragment.Velocity *= outsideRetention;
            }

            fragment.AngularVelocity = Vector3.ClampMagnitude(fragment.AngularVelocity * angularRetention, _tuning.MaxAngularSpeed);
            if (!attracted)
                ApplySleepThresholds(fragment);

            fragment.Position += fragment.Velocity * dt;
            Rotate(fragment, dt);

            float coreRadius = _tuning.CaptureCoreRadius;
            bool inCore = ((Vector2)(holePosition - fragment.Position)).sqrMagnitude <= coreRadius * coreRadius;
            fragment.CoreTime = inCore ? fragment.CoreTime + dt : Mathf.Max(0f, fragment.CoreTime - 2f * dt);
            fragment.Scale = Mathf.Lerp(1f, V3CapturedScale, fragment.CoreTime / _tuning.CaptureHoldTime);
            fragment.Dirty = true;
            if (fragment.CoreTime >= _tuning.CaptureHoldTime)
            {
                fragment.State = FragmentState.Captured;
                fragment.CaptureDuration = _tuning.V3AbsorptionDuration;
                fragment.CaptureElapsed = 0f;
            }
        }

        private void StepV3Absorption(Fragment fragment, Vector3 holePosition, float dt, float velocityResponse)
        {
            Vector2 toward = holePosition - fragment.Position;
            fragment.Velocity = Vector3.Lerp(fragment.Velocity, (Vector3)(toward.normalized * _tuning.CapturedTargetSpeed), velocityResponse);
            fragment.Position += fragment.Velocity * dt;
            Rotate(fragment, dt);
            fragment.CaptureElapsed += dt;
            float progress = Mathf.Clamp01(fragment.CaptureElapsed / fragment.CaptureDuration);
            fragment.Scale = Mathf.Lerp(V3CapturedScale, 0f, progress);
            fragment.Opacity = Mathf.Lerp(1f, 0.35f, progress);
            if (progress >= 1f)
                fragment.State = FragmentState.Absorbed;
            fragment.Dirty = true;
        }

        private void StepMotion(Fragment fragment, Vector3 holePosition, float dt, float attractionRadius,
            float captureRadiusSquared, float linearRetention, float angularRetention)
        {
            Vector2 toward = (Vector2)(holePosition - fragment.Position);
            float distanceSquared = toward.sqrMagnitude;
            float attractionDistanceSquared = _tuning.UseFragmentGeometryForAttraction
                ? fragment.AttractionDistanceSquared(holePosition)
                : distanceSquared;
            bool attracted = attractionDistanceSquared <= attractionRadius * attractionRadius;

            if (attracted)
            {
                if (fragment.State == FragmentState.Attached)
                    Detach(fragment);

                fragment.Sleeping = false;

                if (distanceSquared <= captureRadiusSquared)
                {
                    BeginCapture(fragment);
                    return;
                }

                float distance = Mathf.Sqrt(distanceSquared);
                Vector2 direction = toward / distance;
                Vector2 side = new Vector2(-direction.y, direction.x);
                float normalizedDistance = Mathf.Sqrt(attractionDistanceSquared) / attractionRadius;
                float strength = Mathf.Max(0f, _tuning.AttractionFalloffCurve.Evaluate(normalizedDistance));
                Vector3 acceleration = (direction + side * fragment.Bend) * (_tuning.AttractionAcceleration * strength);
                Vector3 angularAcceleration = fragment.SpinAxis * (_tuning.AngularAcceleration * strength);
                if (fragment.Ball != null)
                {
                    fragment.Ball.ApplyAttraction(acceleration, angularAcceleration, dt, _tuning);
                    return;
                }

                fragment.Velocity += acceleration * dt;
                fragment.AngularVelocity += angularAcceleration * dt;
            }
            else if (fragment.State == FragmentState.Attached || fragment.Sleeping || fragment.Ball != null)
            {
                return;
            }

            fragment.Velocity = Vector3.ClampMagnitude(fragment.Velocity * linearRetention, _tuning.MaxLinearSpeed);
            fragment.AngularVelocity = Vector3.ClampMagnitude(fragment.AngularVelocity * angularRetention, _tuning.MaxAngularSpeed);

            if (!attracted)
            {
                ApplySleepThresholds(fragment);
                if (fragment.Sleeping)
                    return;
            }

            fragment.Position += fragment.Velocity * dt;
            Rotate(fragment, dt);
            fragment.Dirty = true;

            if (((Vector2)(holePosition - fragment.Position)).sqrMagnitude <= captureRadiusSquared)
                BeginCapture(fragment);
        }

        private static void Detach(Fragment fragment)
        {
            // Read the source velocity before this fragment's collider leaves a dynamic body and shifts its center of mass.
            if (fragment.Obstacle != null)
            {
                fragment.Velocity = fragment.Obstacle.VelocityAt(fragment.Position);
                fragment.AngularVelocity = fragment.Obstacle.AngularVelocity;
            }

            fragment.View.Detach(fragment.DetachedRoot);
            fragment.WorldScale = fragment.View.transform.lossyScale;
            fragment.State = FragmentState.Detached;
            if (fragment.Obstacle == null)
                return;

            fragment.Obstacle.OnFragmentDetached();
            if (fragment.IsFlat)
                fragment.AngularVelocity = Vector3.forward * fragment.AngularVelocity.z;
        }

        private void ApplySleepThresholds(Fragment fragment)
        {
            if (fragment.Velocity.sqrMagnitude <= _tuning.LinearSleepThreshold * _tuning.LinearSleepThreshold)
                fragment.Velocity = Vector3.zero;
            if (fragment.AngularVelocity.sqrMagnitude <= _tuning.AngularSleepThreshold * _tuning.AngularSleepThreshold)
                fragment.AngularVelocity = Vector3.zero;
            fragment.Sleeping = fragment.Velocity == Vector3.zero && fragment.AngularVelocity == Vector3.zero;
        }

        private void BeginCapture(Fragment fragment)
        {
            if (fragment.Ball != null)
                fragment.Ball.Capture();

            fragment.State = FragmentState.Captured;
            fragment.CapturePosition = fragment.Position;
            fragment.CaptureDuration = _tuning.AbsorptionDuration;
            fragment.CaptureElapsed = 0f;
            fragment.AngularVelocity = fragment.SpinAxis * _tuning.MaxAngularSpeed;
        }

        private void StepAbsorption(Fragment fragment, Vector3 holePosition, float dt)
        {
            fragment.CaptureElapsed += dt;
            float progress = Mathf.Clamp01(fragment.CaptureElapsed / fragment.CaptureDuration);
            float eased = 1f - (1f - progress) * (1f - progress);
            Vector3 target = holePosition + fragment.CaptureOffset * _tuning.AbsorptionOffset;
            fragment.Position = Vector3.Lerp(fragment.CapturePosition, target, eased);
            fragment.Scale = 1f - eased;
            Rotate(fragment, dt);
            if (progress >= 1f)
                fragment.State = FragmentState.Absorbed;

            fragment.Dirty = true;
        }

        private static void Rotate(Fragment fragment, float dt)
        {
            float speed = fragment.AngularVelocity.magnitude;
            if (speed > 0f)
                fragment.Rotation = Quaternion.AngleAxis(speed * dt * Mathf.Rad2Deg, fragment.AngularVelocity / speed) * fragment.Rotation;
        }

        private void Present(Fragment fragment)
        {
            bool visible = fragment.State != FragmentState.Absorbed;
            if (!visible)
                AbsorbedCount++;
            fragment.View.Present(fragment.Position, fragment.Rotation, fragment.Scale, visible, fragment.Opacity);
            fragment.Dirty = false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!_showRadii || _tuning == null)
                return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_lastHolePosition, _tuning.UseAbsorptionV3 ? _tuning.V3AttractionRadius : _tuning.AttractionRadius);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(_lastHolePosition, _tuning.UseAbsorptionV3 ? _tuning.CaptureCoreRadius : _tuning.CaptureRadius);
            if (_tuning.UseAbsorptionV3)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawWireSphere(_lastHolePosition, _tuning.DetachmentRadius);
            }
        }

        private readonly struct FragmentVariation
        {
            public readonly Vector3 CaptureOffset;
            public readonly Vector3 SpinAxis;
            public readonly float Bend;

            public FragmentVariation(int index)
            {
                var random = new System.Random(index);
                float angle = (float)random.NextDouble() * (2f * Mathf.PI);
                CaptureOffset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0.6f) * 0.7f;
                SpinAxis = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f,
                    (float)random.NextDouble() - 0.5f).normalized;
                Bend = (float)random.NextDouble() * 0.5f - 0.25f;
            }
        }

        private sealed class Fragment
        {
            public readonly FragmentView View;
            public readonly Obstacle Obstacle;
            public readonly Transform DetachedRoot;
            public readonly AbsorbableBall Ball;
            public readonly Bounds MeshBounds;
            public readonly bool IsFlat;
            public readonly Vector3 SpinAxis;
            public readonly Vector3 CaptureOffset;
            public readonly float Bend;

            private readonly Transform _attachmentParent;
            private readonly Vector3 _attachmentPosition;
            private readonly Quaternion _attachmentRotation;

            public FragmentState State;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 PreviousPosition;
            public Quaternion PreviousRotation;
            public Vector3 WorldScale;
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
            public Vector3 CapturePosition;
            public float CaptureDuration;
            public float CaptureElapsed;
            public float Scale;
            public float Opacity;
            public float CoreTime;
            public bool Sleeping;
            public bool Dirty;

            public Vector3 ScaledMeshCenter => Vector3.Scale(MeshBounds.center, WorldScale);
            public Vector3 ScaledMeshExtents => Vector3.Scale(MeshBounds.extents,
                new Vector3(Mathf.Abs(WorldScale.x), Mathf.Abs(WorldScale.y), Mathf.Abs(WorldScale.z)));

            public Fragment(FragmentView view, Obstacle obstacle, Transform detachedRoot, AbsorbableBall ball,
                Bounds meshBounds, FragmentVariation variation)
            {
                View = view;
                Obstacle = obstacle;
                DetachedRoot = detachedRoot;
                Ball = ball;
                MeshBounds = meshBounds;
                IsFlat = MeshBounds.size.z < 0.000001f;
                _attachmentParent = view.transform.parent;
                _attachmentPosition = view.transform.localPosition;
                _attachmentRotation = view.transform.localRotation;

                CaptureOffset = variation.CaptureOffset;
                SpinAxis = IsFlat ? Vector3.forward * Mathf.Sign(variation.SpinAxis.z) : variation.SpinAxis;
                Bend = variation.Bend;
                Reset();
            }

            public void SampleAttachmentPose()
            {
                View.transform.GetPositionAndRotation(out Position, out Rotation);
                WorldScale = View.transform.lossyScale;
            }

            public void SampleBallPose()
            {
                Position = Ball.Position;
                Rotation = Ball.Rotation;
            }

            public float AttractionDistanceSquared(Vector3 holePosition)
            {
                if (Ball != null)
                {
                    Vector2 center = Position + Rotation * Ball.CollisionCenter;
                    float gap = Mathf.Max(0f, Vector2.Distance(holePosition, center) - Ball.CollisionRadius);
                    return gap * gap;
                }

                Vector3 centerToHole = holePosition - (Position + Rotation * ScaledMeshCenter);
                centerToHole.z = 0f;
                Vector3 local = Quaternion.Inverse(Rotation) * centerToHole;
                Vector3 extents = ScaledMeshExtents;
                // Use the nearest point on the oriented bounds at the fragment's depth.
                Vector3 gapToBox = new Vector3(
                    Mathf.Max(0f, Mathf.Abs(local.x) - extents.x),
                    Mathf.Max(0f, Mathf.Abs(local.y) - extents.y),
                    Mathf.Max(0f, Mathf.Abs(local.z) - extents.z));
                return gapToBox.sqrMagnitude;
            }

            public void Reset()
            {
                View.Attach(_attachmentParent, _attachmentPosition, _attachmentRotation);
                State = FragmentState.Attached;
                SampleAttachmentPose();
                if (Ball != null)
                {
                    Ball.ResetBody();
                    State = FragmentState.Detached;
                    SampleBallPose();
                }
                PreviousPosition = Position;
                PreviousRotation = Rotation;
                Velocity = Vector3.zero;
                AngularVelocity = Vector3.zero;
                CapturePosition = Vector3.zero;
                CaptureDuration = 0f;
                CaptureElapsed = 0f;
                Scale = 1f;
                Opacity = 1f;
                CoreTime = 0f;
                Sleeping = false;
                Dirty = false;
            }
        }

    }
}
