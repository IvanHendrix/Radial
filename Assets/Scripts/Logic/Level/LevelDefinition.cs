using System;
using System.Collections.Generic;
using UnityEngine;

namespace Logic.Level
{
    [CreateAssetMenu(menuName = "RADIAL/Level Definition")]
    public sealed class LevelDefinition : ScriptableObject
    {
        [Serializable]
        public struct BlockPlacement
        {
            [SerializeField] private GameObject _prefab;
            [SerializeField] private Vector3 _position;
            // Runtime-only start time for the block's ObstacleMotion; authored placements keep 0.
            [NonSerialized] private float _motionTimeOffset;

            public BlockPlacement(GameObject prefab, Vector3 position, float motionTimeOffset = 0f)
            {
                _prefab = prefab;
                _position = position;
                _motionTimeOffset = motionTimeOffset;
            }

            public GameObject Prefab => _prefab;
            public Vector3 Position => _position;
            public float MotionTimeOffset => _motionTimeOffset;
        }

        [SerializeField] private Vector3 _startPosition;
        [SerializeField] private Vector3 _finishPosition = new Vector3(0f, 50f, 0f);
        [SerializeField] private BlockPlacement[] _blocks = Array.Empty<BlockPlacement>();

        public Vector3 StartPosition => _startPosition;
        public Vector3 FinishPosition => _finishPosition;
        public IReadOnlyList<BlockPlacement> Blocks => _blocks;

        internal bool IsValid()
        {
            if (_finishPosition.y <= _startPosition.y || _blocks == null || _blocks.Length == 0)
                return false;

            foreach (BlockPlacement placement in _blocks)
            {
                if (placement.Prefab == null)
                    return false;
            }

            return true;
        }
    }
}
