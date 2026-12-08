# Hand of Baron VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.

| File | Original |
| --- | --- |
| `base_shield_mult.png` | `ASSETS/Shared/Particles/Base_shield_Mult.tex` |
| `sru_junglebuff_baron_meleemin_avataroverlay.png` | `ASSETS/Shared/Particles/SRU_JungleBuff_Baron_MeleeMin_AvatarOverlay.tex` (`Maps/Shipping/Map11.wad.client`) |
| `../jungle_buff_baron.png` | `ASSETS/Augments/Particles/Jungle_Buff_Baron.tex` |
| `../ring_soft_02.png` | `ASSETS/Shared/Particles/Ring_Soft_02.tex` |
| `../srx_infernal_smoke_trail.png` | `ASSETS/Shared/Particles/SRX_Infernal_Smoke_Trail.tex` |

The augment's persistent system is `Kiwi_ARAM_HandOfBaron_VFX`
(`Maps/ModeSpecificData/Augments/HandOfBaron/Particles/`, map bin
`0x7fa9354173c65cf8`), four emitters, rebuilt in
`src/Hooks/UI/HandOfBaronAuraRig.cs`:

| Emitter | What it draws |
| --- | --- |
| `card-ground` | Dark purple soft ring, one every 1/0.7 s, shrinking from radius 60 to 30 |
| `Decal_Persist` | The Baron rune, radius 50, additive, turning 40°/s, with a cloud mult turning 45°/s; starts after 0.5 s |
| `Decal_Proc` | The same rune once on spawn, 0.5 s: 1.6× → 2.25× → 1×, turning 300–360°/s |
| `Wispies_Parent` | Invisible parent of `SRX_Buf_Baron_Child` (Summoner's Rift Baron buff): six trail emitters at radius 35, 0°/120°/240° |

## Reading the data

- `card-ground` has no particle lifetime in the data; 1 second is assumed.
- The field `0x1d779e6a` (`[0, -40, 0]`, and a curve on `Decal_Proc`) is read as
  rotational velocity in degrees per second.
- The trails take `birthAcceleration [500, 500, 0]` as "outward along the emit
  direction" and "up". The trail width (40 units) is a visual estimate.
- The original starts the proc rune and the persistent rune at unrelated
  angles; the mod continues the persistent rune from where the proc ends.
- Trails wrap around the champion in 3D. The mod draws a trail behind the
  character while its emit point is on the far side and in front while it is on
  the near side.

## Body overlay

`sru_junglebuff_baron_meleemin_avataroverlay.png` is the texture Riot made for
Baron-empowered melee minions ("avatar overlay"). In 16.23 no particle system
for the minion buff itself is left in the client data; the only emitter that
still uses the texture is `Avatar` in `SRE_Dragon_ChemTech_Soul_Stasis_Start`
(map bin `0x4081e5c462798b73`), and the mod takes its parameters from there:

| Field | Value |
| --- | --- |
| primitive | `VfxPrimitiveAttachedMesh` (the unit's own skinned mesh, drawn again) |
| birthScale0 | 1.01 |
| blendMode | 4 (additive) |
| birthUVScrollRate | `[0.4, 0.2]` |
| numFrames | 4 |
| disableBackfaceCull | 1 |
| particleLifetime / particleLinger | -1 / 3.0 |

Rebuilt in `src/Hooks/UI/HandOfBaronOverlayVisual.cs`. A 2D sprite has no
second mesh to draw, so the texture is added to the sprite's own colour inside
its material, masked by the sprite's alpha.

- The overlay is added at half strength; at the original's full additive
  strength a 2D sprite turns solid purple.
- Like the original, the pattern lives in texture space: it is laid out on each
  sprite layer's own atlas coordinates, so every body part carries its own
  piece and neighbouring parts do not line up. The mod tiles the whole 2x2
  sheet instead of one frame and halves the scroll rate to `[0.2, 0.1]` sheet
  widths per second. Whether the original picks one frame at random or always
  the first cannot be read from the data.
- Vanilla atlases are exported at anything from 1/6 to 2/3 of skeleton size, so
  the tile is sized from the atlas itself: 0.35 x sqrt(total page area), about
  half a body width on screen.
- Atlas regions packed rotated show the pattern (and its scroll direction)
  rotated.
- Each sample is averaged with eight more on a ring of 5% of the sheet around
  it, which softens the edge between the bright veins and the dark base.
- Pixels below half opacity (ground shadows) get no overlay.
