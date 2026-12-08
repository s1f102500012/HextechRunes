# Circle of Death VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.
Every PNG is a lossless decode of the `.tex` of the same name (lowercased) under
`ASSETS/Augments/Particles/` — except `common_ball32_02`, from
`ASSETS/Shared/Particles/Library/HitEffect/`.

They are the textures of the two ARAM: Mayhem particle systems of the augment
(`Maps/ModeSpecificData/Augments/ARAM_CircleofDeath/Particles/`), defined in the
map bin `0x7fa9354173c65cf8`:

| System | Emitters | Rebuilt in |
| --- | --- | --- |
| `Kiwi_CircleofDeath_DamageBeam` | 13 | `HextechCircleOfDeathRig` — launch flames, beam trails, direction motes |
| `Kiwi_CircleofDeath_Target` | 6 | `HextechCircleOfDeathRig` — flash, shockwave, dark backer, motes, glow |

`src/Hooks/UI/HextechCircleOfDeathRig.cs` rebuilds them emitter by emitter with
the original lifetimes, delays, scale/colour/erosion curves and draw order.

## Reading the data

- Colour comes from the three `augment_circleofdeath_color*` palettes
  (`VfxPaletteDefinitionData`): U is the red channel of the base texture, V is a
  per-emitter curve over particle life running from 1 (bottom row: dark green to
  yellow-green) to 0 (top row: maroon to red). Hence the green-to-crimson shift.
- Quad `birthScale` is a half extent (same convention as the selection-screen
  data, see `kiwi_selection/SOURCE.md`). Beam emitters (primitive `0x68753673`)
  give a half width; the texture's V axis runs along the beam with V = 0 at the
  caster. Launch emitters (primitive `0xa14bd4d0`) are treated as rays anchored
  at the caster and extending toward the target by twice the Y scale.
- The primitive field `0x8c784fc7` (`[0, 500, 0]`, `[0, 1800, 0]`) is read as
  the beam length covered by one texture repeat.

These three points are inferred from the values and how the textures are drawn;
the field names are still hashes. If the effect looks wrong in game, check them
first.

## Not rebuilt

`launch_cone_dir` uses the mesh `Augment_CircleofDeath_cone.scb`; there is no
Godot counterpart, so that emitter and its two textures are left out.
