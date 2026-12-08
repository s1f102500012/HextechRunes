# Divine Intervention VFX textures

Source: League of Legends 16.23 (Riot client),
`Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`. Every PNG is a lossless decode
of the `.tex` of the same name (lowercased) under `ASSETS/Augments/Particles/`.

## Systems

From the map bin `0x7fa9354173c65cf8`,
`Maps/ModeSpecificData/Augments/ARAM_DivineIntervention/Particles/`:

| System | Emitters | Used |
| --- | --- | --- |
| `Augment_ARAM_DivineIntervention_Delay` | 14 | `Ray Timer`, `Ray Timer1`, `Ray Timer2` (light column), `star_fall`, `star_fall_dark` (falling star), `Basic` / `Basic1` (spawn the two companion stars), `Glow`, `glow_grow`, `iner_fast_circle` (landing) |
| `Augment_ARAM_DivineIntervention_Child_Delay` | 7 | `Center_Trail1` (comet tail on the falling star), `Starry_Filler` (sparks shed while falling) |
| `Augment_ARAM_DivineIntervention_Child_Star` | 5 | `Core_White1`, `LensFlare_Pink1` (each companion star) |
| `Augment_ARAM_DivineIntervention_Indicator` | 17 | `GroundFlare` (converging ground ring), `spaceBase` (starry ground circle) |
| `Augment_ARAM_DivineIntervention_AoE` | 15 | `flashBlend`, `flashBlend1`, `smallball`, `dust`, `dust1`, `Snow_Small`, `Nebula_Smoke`, `shockwave_opaque` |
| `Augment_ARAM_DivineIntervention_Buff` | 11 | `flash_glow`, `body_centerglow`, `burst`, `gather_in`, `FocusCone`, `DarkGlow`, `end_timing_circle`, `END_flash`, `END_BEAM` |

`src/Hooks/UI/HextechDivineInterventionRig.cs` rebuilds one sanctuary per
player.

## Timing

The original drops a star for 2.3 s, then the sanctuary makes allies inside
invulnerable for about 2.5 s. The mod grants every player 1 Intangible at the
start of the turn, so:

- Everything before the landing (`_Delay`, `_Indicator` and their children) is
  compressed from 2.3 s to 0.55 s; events after the landing (`Glow`,
  `glow_grow`, `iner_fast_circle`, the whole `_AoE`) play at original speed.
  The sparks shed by the star (`Starry_Filler`) keep their original lifetime so
  they do not just flicker.
- `_Buff` (2.5 s) is compressed to 2.1 s, starting at the landing. The whole
  effect lasts about 2.8 s and never blocks the Intangible application.
- `gather_in` emits most of its particles at the very end (rate 0 → 400/s);
  the mod places 8 particles by the cumulative rate curve and clamps each to
  finish before the buff ends.

## Scale

- The original sanctuary is one circle around the landing point (the indicator
  quads are 450 units in radius). The mod drops one star per player and shrinks
  the ground circle to 0.9 × the player's hitbox width; the light column width
  follows the same ratio.
- The fall height (800 units) maps to 2.4 × the player's height.
- Large glows that cover the whole sanctuary in the original (`smallball`,
  `flashBlend`, `flash_glow`, `DarkGlow`, `FocusCone`, `end_timing_circle`,
  `END_flash`, `END_BEAM`) are drawn at 0.55 × their original size, so the
  glows of players standing side by side do not merge into one blob.
- The closing flash (`END_flash`, `END_BEAM`) is further reduced to 0.45 × size
  and 0.4 / 0.5 opacity, and stretched from 0.15 s to 0.3 s: at close range a
  body-sized white pop on every player at once is glaring.
- Billboards whose position is not set (`flash_glow`, `DarkGlow`,
  `end_timing_circle`) sit at the champion origin (the feet) in the original;
  the mod centres them 100 units up, on the body.

## Inferences

- `Ray Timer` has a `particleColorTexture` (`Cherry_ColorGradient_02`, 128×4,
  pink → orange → cyan → lavender). The lookup type fields are unnamed hashes;
  the mod reads it as colour over particle life and copies the gradient into a
  colour curve (one key every 16 pixels) instead of shipping the texture.
- `Ray Timer` has no particle lifetime; it is taken as the system lifetime
  (2.5 s). The column centre is 230 units underground with a half height of
  1300, so only the upper part of `cherry_base_lineglow01` is above ground;
  the mod shows the top 60 % of the texture, ending at the feet.
- The `textureMult` UV value of `Ray Timer` (0.0074 → 0.1) is read as a
  vertical scroll speed in texture heights per second.
- Blend mode 1 is drawn as alpha blending, 4 as additive; emitters without a
  blend mode use BC1 textures with black backgrounds and are drawn additive.
- The hashed vector field `0x1d779e6a` is read as a spin rate in degrees per
  second (falling star 15–200, companion core 100). It is ignored on
  `body_centerglow`, whose 90° roll is what makes it a tall body glow.
- `FocusCone` rings (radius 150, around the body at height 100) are drawn as
  horizontal halos: far half behind the player, near half in front. Half of
  the original 8 rings are drawn.
- `shockwave_opaque` is a ground shockwave mesh in the original; the mod uses a
  flattened smoke ring with the same textures and an assumed mesh radius of
  130 units.
- `dust` / `dust1` start at ±3000 units/s on every axis; the mod uses 5 sparks
  at 600–1500 units/s so they stay on screen.

## Not rebuilt

- Mesh emitters: the falling gem itself (`star_fall1`, `Taric_Base_Gem_01.scb`),
  the comet core and cone of `_Child_Delay` (`Noise_`, `Noise_1`, `cone_add`),
  the star trails of `_Child_Star` (`Trail2`, `Trail3`), the constellations
  (`Constellations*` in `_Indicator` and `_AoE`), the shield dome (`Shield`),
  ground ring meshes (`AOE_Ring_Loop_MESH`, `mesh_center_lines`,
  `TeamCircle-Red`, `Edge_Streaks`, `Temp_Mesh`), distortion
  (`DistortCenter_Hori*`, `BBAATwirls_`), `edge_ring*`, `Noise_` and `STENCIL`
  of `_AoE`, `spirit_` of `_Delay`.
- `Center_Trail` (alpha-blended beam mask under the comet tail), `Glow` of
  `_Child_Delay`, `BlackGlowDark1` of `_Child_Star`, `Bits_` and
  `fallingsparkles` of `_Delay`, `sparklesPersistSmall`, `dust_flicker` and
  `Feathers` of `_Indicator`: small or redundant next to what is drawn; left
  out to keep the node count down (up to 4 players play at once, 57 layers each).
- `RimLighting` and `avatar_Rim_Light` of `_Buff` outline the champion model;
  not rebuilt.

## Textures read as data

`akshan_base_e_erode` and `olaf_skin25_particles_1_558` are erosion maps and
must stay lossless PNG.
