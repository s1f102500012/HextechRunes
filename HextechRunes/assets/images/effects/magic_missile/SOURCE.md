# Magic Missile VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.
Every PNG is a lossless decode of the `.tex` of the same name (lowercased):
`augment_magicmissile_hitcore*` and `briar_base_e_energywave_alpha1` from `ASSETS/Augments/Particles/`,
`thresh_skin05_z_hold_01` and `tft8_starguardian_noise08` from `ASSETS/Shared/Particles/`, the rest from
`ASSETS/Shared/Particles/Library/HitEffect/`. `hiteffect_shards.png` is `shards.tex` renamed (the
asset tests want an underscore in every file name).

They are the textures of the two ARAM: Mayhem particle systems of the augment
(`Maps/ModeSpecificData/Augments/ARAM_MagicMissile/Particles/`). The augment spell
`Augment_ARAM_MagicMissile` lists resolver `0x9bf0d313` (map bin `0x410b3796f165ef3e`), which maps the
missile key `0xad24b680` of `Augment_ARAM_MagicMissile_Missile1/2/3` to `_Mis_Close` and the hit key
`0xecb6af4c` to `_tar`. The three missile spells fly at 1800 units/s along curved paths with different
start tangents; the mod keeps its own arcs and timing (see `HextechCombatVfx.PlayMissile`).

| System | Emitters | Rebuilt in |
| --- | --- | --- |
| `Augment_ARAM_MagicMissile_Mis_Close` | 3 | `HextechMagicMissileVfx` — energy-wave trail, bright core trail, additive glow trail |
| `Augment_ARAM_MagicMissile_tar` | 5 | `HextechMagicMissileVfx` — dark glow, 2×2 flash, star core + additive core, shards |

`src/Hooks/UI/HextechMagicMissileVfx.cs` holds the emitter data (lifetimes, scale/colour/erosion
curves, draw order); `HextechMissileRig.cs` is the shared missile skeleton (path, trails, sprays).

## Reading the data

- The flying missile has no head model: it is only three ribbon emitters (primitive `0x287851b9`).
  Ribbons are rebuilt as world-space strips; a node lives `particleLifetime` seconds, width and colour
  follow its age, the texture U runs along the age and erosion is taken per node age.
- `bright_flash` / `bright_flash1` use palette `hiteffect_gradient_64` with `0x8bd46035 = 6` of
  `0x9e52382f = 64` rows, read as palette row 6 (black → dark red → orange → near white); U is the
  red channel of the base texture.
- `Flash_darkglow` uses blend mode 2 on a white disc whose alpha is opaque everywhere; it is read as
  subtractive ("darken"), which matches the emitter name. If it looks wrong in game, check this first.
- `isSingleParticle` emitters with a rate above 1 (`shards`, 15) are read as one burst of that many
  particles; 6 shards are drawn. Random ranges marked `+rand` are taken as 0.5–1× unless the
  probability table says otherwise.

Data textures (read by the shader, keep lossless): `hiteffect_gradient_64` (palette),
`tft8_starguardian_noise08` (erosion).
