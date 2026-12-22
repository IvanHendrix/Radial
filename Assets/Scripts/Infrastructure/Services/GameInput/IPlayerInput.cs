using UnityEngine;

namespace Infrastructure.Services.GameInput
{
    public interface IPlayerInput
    {
        void StartListening();
        void StopListening();
        void ClearGesture();
        bool TryReadMotion(out Vector2 position, out Vector2 delta); // screen-space pointer position and accumulated delta
    }
}
