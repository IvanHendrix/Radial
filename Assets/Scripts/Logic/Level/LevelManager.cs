using UnityEngine;

namespace Logic.Level
{
    // Instantiates the current layout for one attempt. The layout itself is configuration and is never changed here.
    // The next attempt can be instantiated in advance, inactive, so the Retry or Next Level frame only activates it.
    internal sealed class LevelManager
    {
        private readonly Transform _finishMarker;
        private LevelLayout _layout;
        private Transform _instance;
        private Transform[] _blockInstances = System.Array.Empty<Transform>();
        private LevelLayout _preparedLayout;
        private Transform _prepared;
        private Transform[] _preparedBlocks = System.Array.Empty<Transform>();

        internal LevelLayout Layout => _layout;
        internal Vector3 StartPosition => _layout.StartPosition;
        internal float FinishY => _layout.FinishPosition.y;

        internal LevelManager(Transform finishMarker)
        {
            _finishMarker = finishMarker;
        }

        // Takes effect on the next Build; the current instance stays until Release.
        internal void SetLayout(LevelLayout layout) => _layout = layout;

        // Instantiates an inactive copy of the layout for the next Build. A later Build of another layout discards it.
        internal void Prepare(LevelLayout layout)
        {
            DiscardPrepared();
            _preparedLayout = layout;
            _prepared = CreateInactive(layout, out _preparedBlocks);
        }

        internal Transform Build()
        {
            _finishMarker.position = _layout.FinishPosition;
            if (_prepared != null && _preparedLayout == _layout)
            {
                _instance = _prepared;
                _blockInstances = _preparedBlocks;
                _prepared = null;
                _preparedLayout = null;
                _preparedBlocks = System.Array.Empty<Transform>();
            }
            else
            {
                DiscardPrepared();
                _instance = CreateInactive(_layout, out _blockInstances);
            }

            _instance.gameObject.SetActive(true);
            return _instance;
        }

        internal float MotionTimeOffset(Transform member)
        {
            for (int i = 0; i < _blockInstances.Length; i++)
            {
                if (_blockInstances[i] != null && member.IsChildOf(_blockInstances[i]))
                    return _layout.Blocks[i].MotionTimeOffset;
            }

            return 0f;
        }

        internal void Release()
        {
            _blockInstances = System.Array.Empty<Transform>();
            DestroyInstance(ref _instance);
        }

        internal void DiscardPrepared()
        {
            _preparedLayout = null;
            _preparedBlocks = System.Array.Empty<Transform>();
            DestroyInstance(ref _prepared);
        }

        private static Transform CreateInactive(LevelLayout layout, out Transform[] blocks)
        {
            Transform root = new GameObject($"Level {layout.LevelNumber} (Attempt)").transform;
            root.gameObject.SetActive(false);
            blocks = new Transform[layout.Blocks.Count];
            for (int i = 0; i < blocks.Length; i++)
            {
                LevelDefinition.BlockPlacement placement = layout.Blocks[i];
                var block = Object.Instantiate(placement.Prefab, placement.Position, placement.Prefab.transform.rotation, root);
                block.name = placement.Prefab.name;
                blocks[i] = block.transform;
            }

            return root;
        }

        private static void DestroyInstance(ref Transform instance)
        {
            if (instance == null)
                return;

            instance.gameObject.SetActive(false);
            Object.Destroy(instance.gameObject);
            instance = null;
        }
    }
}
