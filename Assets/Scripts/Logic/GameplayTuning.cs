using UnityEngine;

namespace Logic
{
    [CreateAssetMenu(menuName = "RADIAL/Gameplay Tuning")]
    public sealed class GameplayTuning : ScriptableObject
    {
        [SerializeField, Min(0f)] private float _balloonSpeed = 2f;

        [Header("Fragment Attraction")]
        [SerializeField, Min(0.01f)] private float _attractionRadius = 1.10f;
        [SerializeField] private bool _useFragmentGeometryForAttraction;
        [SerializeField, Min(0.01f)] private float _captureRadius = 0.24f;
        [SerializeField, Min(0f)] private float _attractionAcceleration = 37f;
        [SerializeField] private AnimationCurve _attractionFalloffCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.18f);
        [SerializeField, Min(0f)] private float _maxLinearSpeed = 4.8f;
        [SerializeField, Min(0f)] private float _angularAcceleration = 30f;
        [SerializeField, Min(0f)] private float _maxAngularSpeed = 12f;

        [Header("Fragment Coasting and Sleep")]
        [SerializeField, Min(0.01f)] private float _linearDrag = 4.2f;
        [SerializeField, Min(0.01f)] private float _angularDrag = 4.8f;
        [SerializeField, Min(0.001f)] private float _linearSleepThreshold = 0.045f;
        [SerializeField, Min(0.001f)] private float _angularSleepThreshold = 0.11f;

        [Header("Fragment Absorption")]
        [SerializeField, Min(0.01f)] private float _absorptionDuration = 0.24f;
        [SerializeField, Min(0f)] private float _absorptionOffset = 0.18f;

        [Header("V3 Fragment Absorption")]
        [SerializeField] private bool _useAbsorptionV3;
        [SerializeField, Min(0f)] private float _detachmentRadius = 0.519f;
        [SerializeField, Min(0f)] private float _v3AttractionRadius = 0.694f;
        [SerializeField, Min(0f)] private float _targetSpeed = 4.028f;
        [SerializeField, Min(0f)] private float _velocityResponse = 19f;
        [SerializeField, Min(0f)] private float _outsideAttractionDrag = 12f;
        [SerializeField, Min(0f)] private float _captureCoreRadius = 0.250f;
        [SerializeField, Min(0.001f)] private float _captureHoldTime = 0.033f;
        [SerializeField, Min(0f)] private float _capturedTargetSpeed = 5.278f;
        [SerializeField, Min(0f)] private float _capturedVelocityResponse = 22f;
        [SerializeField, Min(0.001f)] private float _v3AbsorptionDuration = 0.075f;

        public float BalloonSpeed => _balloonSpeed;
        public float AttractionRadius => _attractionRadius;
        public bool UseFragmentGeometryForAttraction => _useFragmentGeometryForAttraction;
        public float CaptureRadius => Mathf.Min(_captureRadius, _attractionRadius * 0.95f);
        public float AttractionAcceleration => _attractionAcceleration;
        public AnimationCurve AttractionFalloffCurve => _attractionFalloffCurve;
        public float MaxLinearSpeed => _maxLinearSpeed;
        public float LinearDrag => _linearDrag;
        public float AngularAcceleration => _angularAcceleration;
        public float MaxAngularSpeed => _maxAngularSpeed;
        public float AngularDrag => _angularDrag;
        public float LinearSleepThreshold => _linearSleepThreshold;
        public float AngularSleepThreshold => _angularSleepThreshold;
        public float AbsorptionDuration => _absorptionDuration;
        public float AbsorptionOffset => _absorptionOffset;
        public bool UseAbsorptionV3 => _useAbsorptionV3;
        public float DetachmentRadius => _detachmentRadius;
        public float V3AttractionRadius => _v3AttractionRadius;
        public float TargetSpeed => _targetSpeed;
        public float VelocityResponse => _velocityResponse;
        public float OutsideAttractionDrag => _outsideAttractionDrag;
        public float CaptureCoreRadius => _captureCoreRadius;
        public float CaptureHoldTime => _captureHoldTime;
        public float CapturedTargetSpeed => _capturedTargetSpeed;
        public float CapturedVelocityResponse => _capturedVelocityResponse;
        public float V3AbsorptionDuration => _v3AbsorptionDuration;
    }
}
