using UnityEngine;

namespace Logic.Balloon
{
    public sealed class BalloonMotor : MonoBehaviour
    {
        private GameplayTuning _tuning;
        private Vector3 _initialPosition;

        public Vector3 Position => transform.position;

        internal void Initialize(GameplayTuning tuning)
        {
            if (_tuning == null)
                _initialPosition = transform.position;

            _tuning = tuning;
        }

        internal void ResetPosition(Vector3? levelStart)
        {
            transform.position = levelStart ?? _initialPosition;
        }

        internal void Advance(float deltaTime)
        {
            transform.position += Vector3.up * (_tuning.BalloonSpeed * deltaTime);
        }
    }
}
