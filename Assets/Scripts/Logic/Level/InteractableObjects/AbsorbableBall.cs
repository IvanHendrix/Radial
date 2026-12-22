using Logic.Level.Fragments;
using UnityEngine;

namespace Logic.Level.InteractableObjects
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(FragmentView))]
    public sealed class AbsorbableBall : MonoBehaviour
    {
        private Rigidbody _body;
        private SphereCollider _shape;
        private CollisionDetectionMode _collisionMode;

        internal Vector3 Position => _body.position;
        internal Quaternion Rotation => _body.rotation;
        internal Vector3 CollisionCenter => Vector3.Scale(_shape.center, transform.lossyScale);
        internal float CollisionRadius
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return _shape.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            }
        }

        internal void Initialize()
        {
            _body = GetComponent<Rigidbody>();
            _shape = GetComponent<SphereCollider>();
            _collisionMode = _body.collisionDetectionMode;
        }

        internal void ResetBody()
        {
            _body.position = transform.position;
            _body.rotation = transform.rotation;
            _body.isKinematic = false;
            _body.collisionDetectionMode = _collisionMode;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _shape.enabled = true;
        }

        internal void ApplyAttraction(Vector3 acceleration, Vector3 angularAcceleration, float deltaTime, GameplayTuning tuning)
        {
            _body.linearVelocity = Vector3.ClampMagnitude(_body.linearVelocity + acceleration * deltaTime, tuning.MaxLinearSpeed);
            _body.angularVelocity = Vector3.ClampMagnitude(_body.angularVelocity + angularAcceleration * deltaTime, tuning.MaxAngularSpeed);
        }

        internal void Capture()
        {
            _shape.enabled = false;
            Freeze();
        }

        internal void Freeze()
        {
            if (_body.isKinematic)
                return;

            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _body.isKinematic = true;
        }
    }
}
