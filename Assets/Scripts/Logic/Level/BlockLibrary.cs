using System;
using System.Collections.Generic;
using Logic.Level.InteractableObjects;
using UnityEngine;

namespace Logic.Level
{
    public enum BlockDifficulty { Easy, Medium }

    // Reusable block prefabs shared by static and generated levels. Entries are authored data and read-only in play.
    [CreateAssetMenu(menuName = "RADIAL/Block Library")]
    public sealed class BlockLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField, Tooltip("Stable identifier used in logs and generated layouts.")]
            private string _id;
            [SerializeField] private GameObject _prefab;
            [SerializeField] private BlockDifficulty _difficulty;
            [SerializeField, Tooltip("Lowest local Y reached by the block, including authored motion. Use Measure Block Extents.")]
            private float _bottom;
            [SerializeField, Tooltip("Highest local Y reached by the block, including authored motion. Use Measure Block Extents.")]
            private float _top;
            [SerializeField, Min(0f), Tooltip("Extra clearance below the measured extent for physical displacement, such as tilting cups.")]
            private float _marginBelow;
            [SerializeField, Min(0f), Tooltip("Extra clearance above the measured extent for physical displacement.")]
            private float _marginAbove;
            [SerializeField, Min(0f), Tooltip("Distance from the level start to the block origin for which its motion phases were authored.")]
            private float _motionReferenceDistance;

            public string Id => _id;
            public GameObject Prefab => _prefab;
            public BlockDifficulty Difficulty => _difficulty;
            public float ExtentBelow => _marginBelow - _bottom;
            public float ExtentAbove => _top + _marginAbove;
            public float MotionReferenceDistance => _motionReferenceDistance;

#if UNITY_EDITOR
            internal void SetMeasuredExtent(float bottom, float top)
            {
                _bottom = bottom;
                _top = top;
            }
#endif
        }

        [SerializeField] private Entry[] _blocks = Array.Empty<Entry>();

        public IReadOnlyList<Entry> Blocks => _blocks;

        internal void Validate(List<string> errors)
        {
            if (_blocks == null || _blocks.Length == 0)
            {
                errors.Add($"Block library '{name}' has no blocks.");
                return;
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _blocks.Length; i++)
            {
                Entry entry = _blocks[i];
                string label = $"Block library '{name}' entry {i}";
                if (entry == null)
                {
                    errors.Add($"{label} is empty.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.Id))
                    errors.Add($"{label} has no identifier.");
                else if (!ids.Add(entry.Id))
                    errors.Add($"{label} repeats the identifier '{entry.Id}'.");
                if (entry.Prefab == null)
                    errors.Add($"{label} ('{entry.Id}') has no prefab.");
                if (entry.ExtentBelow + entry.ExtentAbove <= 0f)
                    errors.Add($"{label} ('{entry.Id}') has no height. Run Measure Block Extents.");
            }
        }

#if UNITY_EDITOR
        // Authoring helper: bounds of the prefab renderers in block space, widened by the vertical reach of ObstacleMotion.
        [ContextMenu("Measure Block Extents")]
        private void MeasureBlockExtents()
        {
            UnityEditor.Undo.RecordObject(this, "Measure Block Extents");
            foreach (Entry entry in _blocks)
            {
                if (entry?.Prefab == null)
                    continue;

                if (!TryMeasure(entry.Prefab.transform, out float bottom, out float top))
                {
                    Debug.LogWarning($"Block '{entry.Id}' has no renderers to measure.", entry.Prefab);
                    continue;
                }

                entry.SetMeasuredExtent(bottom, top);
            }

            UnityEditor.EditorUtility.SetDirty(this);
        }

        private static bool TryMeasure(Transform root, out float bottom, out float top)
        {
            bottom = float.PositiveInfinity;
            top = float.NegativeInfinity;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Bounds bounds = renderer.bounds;
                float reach = MotionReach(renderer.transform, root, bounds);
                bottom = Mathf.Min(bottom, root.InverseTransformPoint(bounds.min).y - reach);
                top = Mathf.Max(top, root.InverseTransformPoint(bounds.max).y + reach);
            }

            return bottom <= top;
        }

        private static float MotionReach(Transform member, Transform root, Bounds bounds)
        {
            float reach = 0f;
            for (Transform current = member; current != null && current != root.parent; current = current.parent)
            {
                if (!current.TryGetComponent(out ObstacleMotion motion))
                    continue;

                var data = new UnityEditor.SerializedObject(motion);
                Vector3 direction = data.FindProperty("_translationDirection").vector3Value.normalized;
                float amplitude = data.FindProperty("_translationAmplitude").floatValue;
                Transform space = current.parent != null ? current.parent : current;
                reach += Mathf.Abs(root.InverseTransformVector(space.TransformVector(direction * amplitude)).y);
                if (data.FindProperty("_rotationAmplitudeDegrees").floatValue > 0f)
                {
                    // Rotation sweeps the renderer around its driver; use the farthest bounds corner as a conservative radius.
                    float radius = Vector3.Distance(current.position, bounds.center) + bounds.extents.magnitude;
                    reach += Mathf.Max(0f, radius - bounds.extents.y);
                }
            }

            return reach;
        }
#endif
    }
}
