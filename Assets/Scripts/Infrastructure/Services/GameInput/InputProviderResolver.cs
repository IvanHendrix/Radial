using UnityEngine;
using UnityEngine.InputSystem;

namespace Infrastructure.Services.GameInput
{
    [DefaultExecutionOrder(-100)]
    public class InputProviderResolver : MonoBehaviour
    {
        public static InputProviderResolver Instance { get; private set; }

        public static IPlayerInput Input => Instance._input;

        [SerializeField] private InputAction _press = PointerInput.CreatePressAction();

        private IPlayerInput _input;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            // Lives on the gameplay scene root next to GameController, so it is not marked DontDestroyOnLoad.
            Instance = this;
            ResolveInput();
        }

        private void ResolveInput()
        {
            _input = new PointerInput(_press);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                _input?.ClearGesture();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            _input.StopListening();
            Instance = null;
        }
    }
}
