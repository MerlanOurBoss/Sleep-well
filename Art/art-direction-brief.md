# Art direction brief — "Sleep Tight"

Based on the `gamedev:create-game-assets` skill template. The contract for the models in `Art/blender/bedroom.py`.
On 2026-11-27 two sets were compared: A (modelled on "Without Tears") and B (following the skill's pipeline). B was kept;
the results are in `Art/asset-manifest.json`.

## Game frame

- **Player fantasy:** I'm lying in bed in a dark room and can't fall asleep; someone is nearby.
- **Actions:** close the eyes, open them slowly or sharply, fix the blanket, break out of paralysis.
- **Engine and rendering:** Unity 6.6, URP. The `SleepWell/Retro PS1` shader: per-vertex lighting (up to 4 point
  lights, no shadows), affine textures, 15-bit color with dithering. A VHS pass goes on top.
- **Platforms:** iOS and Android, PC later.
- **Camera:** first person, lying on your back. Unity (0, 0.82, −1.5), tilted up 22°, vertical FOV 75°.
  In frame: the ceiling, the window, the wardrobe on the right, the door and the carpet on the left, the edge of the blanket at the bottom.
- **Native resolution:** 240 lines, Point upscaling (`RetroLook`).
- **On-screen size:** the bed and blanket take the bottom third of the frame; the wardrobe is ~40 lines wide; the chair in the corner ~25 lines.

## Visual system

- **Shapes:** boxy Soviet furniture of the 70s–80s with 1–2 cm bevels, fabrics with heavy folds.
  Danger is thin and elongated (the creature). Unease is whatever looks like a person but isn't
  (a coat on a chair, a wardrobe left ajar).
- **Silhouettes that must read:** the gap of the wardrobe left ajar, the "seated figure" on the chair, the window cross,
  the bump of the body under the blanket, a leg sticking out at the side.
- **Value:** three bands — dark (the room), mid (moonlit), light (the window, the gap under the door, the clock).
- **Color by role:** surroundings — sage wallpaper, red-brown wood, burgundy carpet;
  cold key light — the moon from the window (0.45, 0.55, 1); warm — the hallway under the door and headlights;
  uneasy accent — the green glow of the clock; threat — an absolutely black unlit silhouette.
- **Materials:** 13+ `Retro_*` materials (see `Art/blender/lib.py`, `MATS`). Textures are 32–64 px.
- **Edges:** no outlines; bevels catch the vertex lighting.
- **Light:** point lights only in Unity; corner shading (AO) is baked into vertex colors in Blender.
- **Detail:** densest near the camera (blanket, pillow, nightstand), sparsest on the ceiling and by the window.
- **Exclusions:** lettering, logos, modern objects, gloss.

## Technical contract

- **Texel density:** uniform — 128 px/m (32 px ≈ 0.25 m, 64 px ≈ 0.5 m), sizes are in `Art/blender/lib.py` (`MATS`).
  The exception is the ceiling, 64 px/m: at 128 px/m the leak stains turn into ripples at 240 lines.
- **Grid:** surfaces are subdivided at ≤ 0.25 m so per-vertex light falls evenly.
- **Budget:** the whole scene ≤ 25,000 triangles, the creature ≤ 4,000.
- **Pivots:** static geometry — from the world origin; the door and the wardrobe doors are separate objects
  pivoted on their hinges; the creature — between the feet, facing +Y (Unity +Z); the leg — at the hip.
- **Axes:** Blender (X, Y, Z) → Unity (X, Z, Y); FBX with `bake_space_transform`, Bake Axis Conversion in Unity.
- **Filtering:** Point, no mipmaps, sRGB.
- **Names:** collection → `Assets/_Project/Models/<Collection>.fbx`.
- **Checks:** `Art/blender/check_models.py` — 0 zero-area faces, loose vertices and edges with 3+ faces.

## Visual reference

- The reference asset is the bed with the blanket and the pillow, approved from an in-game frame at 240 lines.
- Comparison captures are in `Temp/Captures/compare_*.png`.
- Decision owner: Merlan. Set B approved on 2026-11-27.
