# Lagoon environment asset sources

No new third-party or downloaded art assets are used by this environment pass.

## Generated in this project

The beach, island shore/slope, and expanded seabed meshes are generated once in the Unity Editor by `RedesignLagoonEnvironment.cs` and saved as permanent `.asset` mesh files under `Assets/LagoonFishing/Environment/Meshes`. They are referenced by permanent prefabs and scene objects; no redesign geometry is generated at runtime.

## Reused project art

- Palm geometry and the `Dock Timber` / `Palm Leaves` materials come from the existing palms in `Assets/Scenes/Lagoon.unity`.
- Shore rock geometry and `Shore Rocks` material come from the existing shore rocks in `Assets/Scenes/Lagoon.unity`.
- Sand, seabed, and water materials are the project's existing Lagoon Fishing materials.
- Reef decorations reuse `Coral_Fan_A.prefab`, `Coral_Tube_A.prefab`, and `Reef_Deco_A.prefab` from `Assets/LagoonFishing/Prefabs/Reef`.
- The additional submerged reef is a permanent prefab composition based on the existing `Lagoon Reef Shelf.prefab`.

The custom `Assets/Shaders/Water/LagoonWater.shadergraph` and its material are intentionally left unchanged.
