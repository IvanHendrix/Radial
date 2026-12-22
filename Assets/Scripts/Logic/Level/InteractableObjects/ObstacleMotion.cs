using UnityEngine;

namespace Logic.Level.InteractableObjects
{
    [DisallowMultipleComponent]
    public sealed class ObstacleMotion : MonoBehaviour
    {
        private const float Tau = 2f * Mathf.PI;

        [Header("Translation (parent space)")]
        [SerializeField] private Vector3 _translationDirection = Vector3.right;
        [SerializeField, Min(0f)] private float _translationAmplitude;
        [SerializeField, Min(0f)] private float _translationFrequency = 0.34f;
        [SerializeField] private float _translationPhaseDegrees;

        [Header("Rotation (authored local axes)")]
        [SerializeField] private Vector3 _rotationAxis = Vector3.forward;
        [SerializeField, Min(0f)] private float _rotationAmplitudeDegrees;
        [SerializeField, Min(0f)] private float _rotationFrequency = 0.29f;
        [SerializeField] private float _rotationPhaseDegrees;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _elapsed;
        private Rigidbody _body;

        internal Vector3 LinearVelocity { get; private set; }
        internal Vector3 AngularVelocity { get; private set; }
        // A kinematic body on this object is moved by Unity Physics so resting bodies receive its velocity.
        internal bool IsPhysicsDriven => _body != null;

        internal void Initialize(float startTime = 0f)
        {
            _body = TryGetComponent(out Rigidbody body) && body.isKinematic ? body : null;
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            _elapsed = startTime;
            ApplyPose(true);
        }

        internal void Advance(float deltaTime)
        {
            _elapsed += deltaTime;
            ApplyPose(false);
        }

        private void ApplyPose(bool teleport)
        {
            var parent = transform.parent;
            Vector3 translation = _translationDirection.normalized;
            float translationRate = Tau * _translationFrequency;
            float translationAngle = translationRate * _elapsed + _translationPhaseDegrees * Mathf.Deg2Rad;
            Vector3 localVelocity = translation * (_translationAmplitude * translationRate * Mathf.Cos(translationAngle));
            LinearVelocity = parent != null ? parent.TransformVector(localVelocity) : localVelocity;

            Vector3 rotationAxis = _rotationAxis.normalized;
            float rotationRate = Tau * _rotationFrequency;
            float rotationAngle = rotationRate * _elapsed + _rotationPhaseDegrees * Mathf.Deg2Rad;
            Vector3 worldAxis = _restRotation * rotationAxis;
            if (parent != null)
                worldAxis = parent.TransformDirection(worldAxis);

            AngularVelocity = worldAxis * (_rotationAmplitudeDegrees * Mathf.Deg2Rad * rotationRate * Mathf.Cos(rotationAngle));
            Vector3 localPosition = _restPosition + translation * (_translationAmplitude * Mathf.Sin(translationAngle));
            Quaternion localRotation = _restRotation * Quaternion.AngleAxis(_rotationAmplitudeDegrees * Mathf.Sin(rotationAngle), rotationAxis);
            if (_body == null || teleport)
            {
                transform.SetLocalPositionAndRotation(localPosition, localRotation);
                if (_body != null)
                {
                    _body.position = transform.position;
                    _body.rotation = transform.rotation;
                }
                return;
            }

            _body.MovePosition(parent != null ? parent.TransformPoint(localPosition) : localPosition);
            _body.MoveRotation(parent != null ? parent.rotation * localRotation : localRotation);
        }
    }
}
