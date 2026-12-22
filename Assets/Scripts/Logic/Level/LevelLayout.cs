using System.Collections.Generic;
using UnityEngine;

namespace Logic.Level
{
    // Resolved configuration of one level number. It is immutable and kept for every attempt at that level.
    internal sealed class LevelLayout
    {
        private readonly LevelDefinition.BlockPlacement[] _blocks;
        private readonly string[] _blockIds;

        internal int LevelNumber { get; }
        internal string TemplateName { get; }
        internal Vector3 StartPosition { get; }
        internal Vector3 FinishPosition { get; }
        internal IReadOnlyList<LevelDefinition.BlockPlacement> Blocks => _blocks;
        internal IReadOnlyList<string> BlockIds => _blockIds;

        internal LevelLayout(int levelNumber, string templateName, Vector3 startPosition, Vector3 finishPosition,
            LevelDefinition.BlockPlacement[] blocks, string[] blockIds)
        {
            LevelNumber = levelNumber;
            TemplateName = templateName;
            StartPosition = startPosition;
            FinishPosition = finishPosition;
            _blocks = blocks;
            _blockIds = blockIds;
        }

        internal static LevelLayout FromDefinition(int levelNumber, LevelDefinition definition)
        {
            var blocks = new LevelDefinition.BlockPlacement[definition.Blocks.Count];
            var ids = new string[blocks.Length];
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = definition.Blocks[i];
                ids[i] = blocks[i].Prefab.name;
            }

            return new LevelLayout(levelNumber, definition.name, definition.StartPosition, definition.FinishPosition, blocks, ids);
        }

        public override string ToString() =>
            $"Level {LevelNumber} [{TemplateName}]: {string.Join(" > ", _blockIds)}, finish y {FinishPosition.y:0.###}";
    }
}
