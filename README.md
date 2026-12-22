# Radial

Radial is a portrait Unity prototype. Drag a vortex to clear a path through obstacles for a rising balloon. The first course is hand-authored, and later levels combine reusable blocks using the level number as a seed.

## Run locally

1. Open the project in **Unity 6000.3.30f1**. The first import requires network access for Unity Package Manager.
2. Open [Init.unity](Assets/Scenes/Init.unity), select a portrait Game view, and press **Play**.
3. Hold the left mouse button or drag with one finger to move the vortex. Release to hold its screen position.

For Android, install Android Build Support with the SDK, NDK, and OpenJDK for this Unity version, then select Android in **File > Build Profiles**. The project targets ARM64 with IL2CPP.

## Project highlights

- [Fragment simulation](Assets/Scripts/Logic/Level/Fragments/FragmentSimulation.cs) runs the active obstacle-fragment profile at a fixed 240 Hz, filters candidates along the vortex path, and tracks each fragment from attachment through absorption.
- [Swept collision](Assets/Scripts/Logic/Balloon/BalloonCollision.cs) checks the balloon against moving hazards and treats a fragment as safe once capture commits.
- [Level generation](Assets/Scripts/Logic/Level/LevelGenerator.cs) assembles seeded layouts from blocks with authored extents and motion phases.
- [Fragment Sandbox](Assets/Scenes/FragmentSandbox.unity) provides an interactive scene for inspecting absorption and fragment states.

[Third-party notices](THIRD_PARTY_NOTICES.md)
