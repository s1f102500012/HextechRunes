# Twin Flames VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.
Every PNG is a lossless decode of the `.tex` of the same name (lowercased) used by the friendly-side
particle systems of the augment (`Maps/ModeSpecificData/Augments/TwinFire/Particles/`, map bin
`0x7fa9354173c65cf8`), except the two offline renders below. `Augment_TwinFire_Mis_Enemy` (enemy
colours) is not used.

| System | Emitters | Rebuilt in |
| --- | --- | --- |
| `Augment_TwinFire_Mis` | 17 | `HextechFirecrackerMissileVfx` (emitters) + `HextechTwinFlamesVfx` (textures) |
| `Augment_TwinFire_Tar` | 10 | same |

The emitter data is identical to `Kiwi_Augment_Set_Firecracker_Mis/Tar` (used by Light 'Em Up!,
see `light_em_up/SOURCE.md`); only a few textures are swapped for other skins' copies
(`fiora_skin80_3026_items_glow_03`, `3026_items_einstein_01_mult`, `aurelionsol_base_r_animeshapes02`,
`teemo_base_smoke_01`, `tristana_skin41_noise`). The shared textures are duplicated per directory on
purpose: each effect directory is owned by one source file.

## Offline renders (not 1:1 decodes)

- `base_kiwi_augment_firecrackeronhitmissile_side.png`: the rocket mesh
  `Base_Kiwi_Augment_FirecrackerOnHitMissile.scb` (radius 0.396, length 2.244) rendered orthographically
  from the side with its texture `Base_Kiwi_Augment_FirecrackerOnHitMissile_Friendly.tex`, nose
  pointing right (+U = flight direction). In game it is scaled by `birthScale` [30, 30, 42]; the black
  outline is the same image tinted black at `Rocket_Obj_2`'s size [40, 40, 46].
- `base_head_trail01c_2x2.png`: the flame shell mesh `Base_Head.scb` (half capsule, radius 24.7, length
  65.9, dome forward) rendered from the side with `Base_Trail01C.tex`, additively summing front and back
  faces, length stretched ×2.2 (birth scale 4 × the ~0.55 the scale curve reaches during a flight).
  Four frames shifted by 1/4 in U form the 2×2 atlas; cycling at 12 frames/s stands in for the
  original U scroll of −3/s. The render loses the roll of the rocket (`0x1d779e6a` [0, 1500, 0]).

## Reading the data

- In the missile emitter space Y is the flight direction (the rocket mesh is rotated 90° about X, nose
  at +Y). Emitter Y offsets are laid along the flight tangent, relative to the rocket centre (Y = 10);
  the −10 Z offsets are dropped. The three smoke trails (`SMOKE`, `SMOKE1`, `SMOKE2`) are not drawn: the smoke lingers on
  the flight path for most of a second, and several missiles stack it into a grey band between the two
  characters.
- The whole missile (sizes, offsets, velocities) is drawn at 0.45 × the original. In League this is an
  area explosion (rocket ≈ 0.7 champion widths long, scorch radius 180 units); in the mod it is a volley
  of 3–6 single-target missiles, and at full size it dwarfs the characters. Ratios between emitters are
  unchanged.
- `Spikes2` (primitive `0xa14bd4d0`) is drawn as a ray anchored at the hit point, as for Circle of
  Death; its random X/Y birth rotation is approximated by a random foreshortening (cos of a random
  angle, at least 0.3).
- Not rebuilt: the smoke trails (see above); the rocket reflection definition. Particle counts are reduced to what is alive at once: tail sparks keep
  2 recycled slots per emitter, hit smoke 2 of 7, motes 2 of 4 per colour, flying shapes 1 of 2,
  blast spikes 2 of 3.

Data textures (read by the shader, keep lossless): `base_noisec`, `3026_items_einstein_01_mult`,
`teemo_skin37_r_erosionshapes01`, `tristana_skin41_noise`, `sett_skin19_ba_impacttero` (all erosion).
