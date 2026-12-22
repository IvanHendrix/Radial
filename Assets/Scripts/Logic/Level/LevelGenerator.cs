using System;
using System.Collections.Generic;
using UnityEngine;

namespace Logic.Level
{
    // Builds a level layout from the level number alone. Uses its own seeded random source, never UnityEngine.Random.
    internal sealed class LevelGenerator
    {
        private readonly ProceduralLevelSettings _settings;
        private readonly float _balloonSpeed;
        private readonly Dictionary<BlockDifficulty, List<BlockLibrary.Entry>> _blocksByDifficulty =
            new Dictionary<BlockDifficulty, List<BlockLibrary.Entry>>();

        internal LevelGenerator(ProceduralLevelSettings settings, float balloonSpeed)
        {
            if (!settings.TryValidate(out string problems))
                throw new ArgumentException(problems, nameof(settings));

            _settings = settings;
            _balloonSpeed = balloonSpeed;
            foreach (BlockLibrary.Entry entry in settings.Library.Blocks)
            {
                if (!_blocksByDifficulty.TryGetValue(entry.Difficulty, out List<BlockLibrary.Entry> blocks))
                    _blocksByDifficulty.Add(entry.Difficulty, blocks = new List<BlockLibrary.Entry>());
                blocks.Add(entry);
            }
        }

        internal LevelLayout Generate(int levelNumber)
        {
            var random = new System.Random(Seed(levelNumber));
            IReadOnlyList<ProceduralLevelSettings.Template> templates = _settings.Templates;
            ProceduralLevelSettings.Template template = templates[random.Next(templates.Count)];

            Vector3 start = _settings.StartPosition;
            var placements = new LevelDefinition.BlockPlacement[template.Slots.Count];
            var ids = new string[placements.Length];
            float lowerEdge = start.y + _settings.LeadIn;
            for (int i = 0; i < placements.Length; i++)
            {
                List<BlockLibrary.Entry> candidates = _blocksByDifficulty[template.Slots[i]];
                BlockLibrary.Entry block = candidates[random.Next(candidates.Count)];
                if (i > 0)
                    lowerEdge += _settings.BlockSpacing;

                float originY = lowerEdge + block.ExtentBelow;
                // Shift authored motion time so the block reaches the balloon in the phase it was authored for.
                float motionTimeOffset = _balloonSpeed > 0f
                    ? (block.MotionReferenceDistance - (originY - start.y)) / _balloonSpeed
                    : 0f;
                placements[i] = new LevelDefinition.BlockPlacement(block.Prefab,
                    new Vector3(start.x, originY, _settings.BlockDepth), motionTimeOffset);
                ids[i] = block.Id;
                lowerEdge = originY + block.ExtentAbove;
            }

            var finish = new Vector3(start.x, lowerEdge + _settings.LeadOut, _settings.FinishDepth);
            return new LevelLayout(levelNumber, template.Name, start, finish, placements, ids);
        }

        // Spreads consecutive level numbers across the seed space.
        private static int Seed(int levelNumber) => unchecked((int)((uint)levelNumber * 2654435761u));
    }
}
