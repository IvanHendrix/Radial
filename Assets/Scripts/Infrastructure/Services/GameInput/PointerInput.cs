using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Infrastructure.Services.GameInput
{
    // Mouse and touch share one press action, so both devices feed the same movement path.
    public sealed class PointerInput : IPlayerInput
    {
        private readonly InputAction _press;

        private ButtonControl _activePress;
        private Vector2Control _activePosition;
        private Vector2 _previousPosition;
        private Vector2 _releasePosition;
        private Vector2 _pendingDelta;
        private bool _hasReleasePosition;
        private bool _listening;

        public PointerInput(InputAction press)
        {
            _press = press;
        }

        public static InputAction CreatePressAction()
        {
            var action = new InputAction("Steer Press", InputActionType.PassThrough, expectedControlType: "Button");
            action.AddBinding("<Mouse>/leftButton");
            action.AddBinding("<Touchscreen>/touch*/press");
            return action;
        }

        public void StartListening()
        {
            if (_listening)
                return;

            _listening = true;
            _press.performed += OnPressChanged;
            _press.Enable();
        }

        public void StopListening()
        {
            if (!_listening)
                return;

            _press.performed -= OnPressChanged;
            _press.Disable();
            _listening = false;
            ClearGesture();
        }

        public void ClearGesture()
        {
            _activePress = null;
            _activePosition = null;
            _pendingDelta = default;
            _hasReleasePosition = false;
        }

        public bool TryReadMotion(out Vector2 position, out Vector2 delta)
        {
            delta = _pendingDelta;
            if (_activePosition != null && _activePosition.device.added)
            {
                position = _activePosition.ReadValue();
                delta += position - _previousPosition;
                _previousPosition = position;
            }
            else if (_hasReleasePosition)
                position = _releasePosition;
            else
            {
                ClearGesture();
                position = delta = default;
                return false;
            }

            _pendingDelta = default;
            _hasReleasePosition = false;
            return true;
        }

        private void OnPressChanged(InputAction.CallbackContext context)
        {
            if (context.control is not ButtonControl button)
                return;

            if (button.isPressed)
            {
                if (_activePress != null)
                    return;

                Vector2Control position = button.parent is TouchControl touch
                    ? touch.position
                    : (button.device as Mouse)?.position;

                if (position == null)
                    return;

                _activePress = button;
                _activePosition = position;
                _previousPosition = position.ReadValue();
            }
            else if (button == _activePress)
            {
                if (button.parent is TouchControl touch && touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    ClearGesture();
                    return;
                }

                _releasePosition = _activePosition.ReadValue();
                _pendingDelta += _releasePosition - _previousPosition;
                _hasReleasePosition = true;
                _activePress = null;
                _activePosition = null;
            }
        }
    }
}
