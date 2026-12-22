namespace Logic.Level
{
    // Level 1 is the authored static level; later numbers are generated from their number.
    internal sealed class LevelSequence
    {
        private readonly LevelDefinition _firstLevel;
        private readonly LevelGenerator _generator;

        internal LevelSequence(LevelDefinition firstLevel, LevelGenerator generator)
        {
            _firstLevel = firstLevel;
            _generator = generator;
        }

        internal LevelLayout Get(int levelNumber) => levelNumber <= 1
            ? LevelLayout.FromDefinition(1, _firstLevel)
            : _generator.Generate(levelNumber);
    }
}
