using System;
using Logic.Balloon;
using Logic.Level.Fragments;
using UnityEngine;

namespace Logic.Level.InteractableObjects
{
    public sealed class Obstacle : MonoBehaviour
    {
        private enum ObstacleKind { Fragmentable, Indestructible }

        [SerializeField] private ObstacleKind _kind;
        [SerializeField] private Transform _fragmentRoot;
        [SerializeField] private Renderer _intactRenderer;
        [SerializeField] private BoxCollider[] _solidColliders = Array.Empty<BoxCollider>();
        [Tooltip("Smooth collider used while the shape is intact. The first detachment replaces it with the attached fragments' colliders.")]
        [SerializeField] private Collider _intactCollider;
        [Tooltip("Scales the whole-object attraction applied through attached fragments to a dynamic body. Zero disables it.")]
        [SerializeField, Min(0f)] private float _holePull;

        private ObstacleMotion _motion;
        // A non-kinematic Rigidbody on this object makes the obstacle dynamic, independently of its kind.
        private Rigidbody _body;
        private Vector3 _startLocalPosition;
        private Quaternion _startLocalRotation;
        private FragmentView[] _fragmentViews;
        private int _attachedCount;
        private Pose[] _previousSolidPoses;

        internal bool IsIndestructible => _kind == ObstacleKind.Indestructible;
        internal int SolidShapeCount => _previousSolidPoses?.Length ?? 0;
        internal Vector3 AngularVelocity => _body != null ? _body.angularVelocity
            : _motion != null ? _motion.AngularVelocity : Vector3.zero;

        internal void Initialize(FragmentSimulation simulation, Transform detachedRoot, bool animate)
        {
            _motion = animate ? GetComponentInParent<ObstacleMotion>() : null;
            if (_motion != null && !_motion.isActiveAndEnabled)
                _motion = null;

            _body = TryGetComponent(out Rigidbody body) && !body.isKinematic ? body : null;
            if (_body != null && _motion != null)
            {
                Debug.LogError("A dynamic obstacle cannot also follow an ObstacleMotion.", this);
                _motion = null;
            }

            transform.GetLocalPositionAndRotation(out _startLocalPosition, out _startLocalRotation);

            if (!IsIndestructible)
            {
                RegisterFragments(simulation, detachedRoot);
                return;
            }

            if (_solidColliders.Length == 0 || Array.Exists(_solidColliders, shape =>
                    shape == null || !shape.transform.IsChildOf(transform)))
            {
                Debug.LogError("An indestructible obstacle requires box colliders in its own hierarchy.", this);
                return;
            }

            _previousSolidPoses = new Pose[_solidColliders.Length];
            RecordSolidPoses();
        }

        internal void RecordSolidPoses()
        {
            for (int i = 0; i < SolidShapeCount; i++)
            {
                Transform shape = _solidColliders[i].transform;
                _previousSolidPoses[i] = new Pose(shape.position, shape.rotation);
            }
        }

        internal bool TryGetSolidHazard(int index, out HazardSweep sweep)
        {
            BoxCollider shape = _solidColliders[index];
            if (!shape.enabled || !shape.gameObject.activeInHierarchy)
            {
                sweep = default;
                return false;
            }

            Transform pose = shape.transform;
            Vector3 scale = pose.lossyScale;
            Vector3 center = Vector3.Scale(shape.center, scale);
            Vector3 extents = Vector3.Scale(shape.size * 0.5f,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            Pose previous = _previousSolidPoses[index];
            sweep = new HazardSweep(previous.position, pose.position, previous.rotation, pose.rotation, center, extents);
            return true;
        }

        internal Vector3 VelocityAt(Vector3 worldPosition) => _body != null ? _body.GetPointVelocity(worldPosition)
            : _motion != null ? _motion.LinearVelocity + Vector3.Cross(_motion.AngularVelocity, worldPosition - _motion.transform.position)
            : Vector3.zero;

        internal void ResetBody()
        {
            if (_body == null)
                return;

            _body.isKinematic = false;
            _body.detectCollisions = true;
            transform.SetLocalPositionAndRotation(_startLocalPosition, _startLocalRotation);
            _body.position = transform.position;
            _body.rotation = transform.rotation;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.WakeUp();
        }

        internal void FreezeBody()
        {
            if (_body == null || _body.isKinematic)
                return;

            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.isKinematic = true;
        }

        private void RegisterFragments(FragmentSimulation simulation, Transform detachedRoot)
        {
            if (_fragmentRoot == null || !_fragmentRoot.IsChildOf(transform))
            {
                Debug.LogError("Obstacle requires a fragment root in its own hierarchy.", this);
                return;
            }

            _fragmentViews = _fragmentRoot.GetComponentsInChildren<FragmentView>();
            if (_fragmentViews.Length == 0)
            {
                Debug.LogError("The obstacle has no authored FragmentView objects.", this);
                return;
            }

            foreach (FragmentView fragment in _fragmentViews)
                simulation.Register(fragment, this, detachedRoot);

            ShowIntact();
        }

        internal void ShowIntact()
        {
            _attachedCount = _fragmentViews.Length;
            if (_intactCollider != null)
            {
                _intactCollider.enabled = true;
                foreach (FragmentView view in _fragmentViews)
                    view.SetSupportEnabled(false);
            }

            if (_intactRenderer == null)
                return;

            foreach (FragmentView view in _fragmentViews)
                view.SetVisible(false);

            _intactRenderer.enabled = true;
        }

        internal void OnFragmentDetached()
        {
            ShowPreparedFragments();
            _attachedCount--;
            // Each detached fragment has already removed its own collider; an empty body stops simulating.
            if (_attachedCount == 0 && _body != null)
            {
                FreezeBody();
                _body.detectCollisions = false;
            }
        }

        // Pulls a dynamic body through its attached fragments, so the parts nearest the hole lead its motion.
        internal void ApplyHolePull(Vector3 holePosition, GameplayTuning tuning)
        {
            if (_holePull <= 0f || _body == null || _body.isKinematic || _attachedCount == 0)
                return;

            float radius = tuning.AttractionRadius;
            float fragmentMass = _body.mass / _fragmentViews.Length;
            foreach (FragmentView view in _fragmentViews)
            {
                if (view.transform.parent != _fragmentRoot)
                    continue;

                Vector3 position = view.transform.position;
                Vector2 toward = holePosition - position;
                float distanceSquared = toward.sqrMagnitude;
                if (distanceSquared > radius * radius || distanceSquared < 0.000001f)
                    continue;

                float distance = Mathf.Sqrt(distanceSquared);
                float strength = Mathf.Max(0f, tuning.AttractionFalloffCurve.Evaluate(distance / radius));
                Vector3 force = (Vector3)(toward / distance) * (tuning.AttractionAcceleration * strength * _holePull * fragmentMass);
                _body.AddForceAtPosition(force, position, ForceMode.Force);
            }
        }

        private void ShowPreparedFragments()
        {
            // Swap the smooth intact collider for the remaining fragments' colliders in the same step.
            if (_intactCollider != null && _intactCollider.enabled)
            {
                _intactCollider.enabled = false;
                foreach (FragmentView view in _fragmentViews)
                {
                    if (view.transform.parent == _fragmentRoot)
                        view.SetSupportEnabled(true);
                }

                if (_body != null)
                    _body.WakeUp();
            }

            if (_intactRenderer == null || !_intactRenderer.enabled)
                return;

            _intactRenderer.enabled = false;
            foreach (FragmentView view in _fragmentViews)
                view.SetVisible(true);
        }
    }
}
