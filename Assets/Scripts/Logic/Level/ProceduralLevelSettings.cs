using System;
using System.Collections.Generic;
using UnityEngine;

namespace Logic.Level
{
    // Difficulty templates and spacing for generated levels. Read-only during play.
    [CreateAssetMenu(menuName = "RADIAL/Procedural Level Settings")]
    public sealed class ProceduralLevelSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Template
        {
            [SerializeField] private string _name;
            [SerializeField] private BlockDifficulty[] _slots = Array.Empty<BlockDifficulty>();

            public string Name => _name;
            public IReadOnlyList<BlockDifficulty> Slots => _slots;
        }

        [SerializeField] private BlockLibrary _library;
        [SerializeField] private Template[] _templates = Array.Empty<Template>();
        [SerializeField] private Vector3 _startPosition;
        [SerializeField, Min(0f), Tooltip("Distance from the start to the lower extent of the first block.")]
        private float _leadIn = 4.63f;
        [SerializeField, Min(0f), Tooltip("Free distance between the extents of neighbouring blocks.")]
        private float _blockSpacing = 4.5f;
        [SerializeField, Min(0f), Tooltip("Distance from the upper extent of the last block to the finish.")]
        private float _leadOut = 3.165f;
        [SerializeField] private float _blockDepth = -0.15f;
        [SerializeField] private float _finishDepth = 0.25f;

        public BlockLibrary Library => _library;
        public IReadOnlyList<Template> Templates => _templates;
        public Vector3 StartPosition => _startPosition;
        public float LeadIn => _leadIn;
        public float BlockSpacing => _blockSpacing;
        public float LeadOut => _leadOut;
        public float BlockDepth => _blockDepth;
        public float FinishDepth => _finishDepth;

        internal bool TryValidate(out string problems)
        {
            var errors = new List<string>();
            if (_library == null)
                errors.Add($"Procedural level settings '{name}' have no block library.");
            else
                _library.Validate(errors);

            if (_templates == null || _templates.Length == 0)
                errors.Add($"Procedural level settings '{name}' have no templates.");
            else
            {
                for (int i = 0; i < _templates.Length; i++)
                {
                    Template template = _templates[i];
                    if (template == null || template.Slots.Count == 0)
                    {
                        errors.Add($"Template {i} in '{name}' has no slots.");
                        continue;
                    }

                    var reported = new HashSet<BlockDifficulty>();
                    foreach (BlockDifficulty difficulty in template.Slots)
                    {
                        if (_library != null && !HasBlock(difficulty) && reported.Add(difficulty))
                            errors.Add($"Template '{template.Name}' needs {difficulty} blocks, but the library has none with a prefab.");
                    }
                }
            }

            problems = string.Join("\n", errors);
            return errors.Count == 0;
        }

        private bool HasBlock(BlockDifficulty difficulty)
        {
            foreach (BlockLibrary.Entry entry in _library.Blocks)
            {
                if (entry != null && entry.Prefab != null && entry.Difficulty == difficulty)
                    return true;
            }

            return false;
        }
    }
}
