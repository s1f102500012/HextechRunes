# Hand of Baron VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.

| File | Original |
| --- | --- |
| `base_shield_mult.png` | `ASSETS/Shared/Particles/Base_shield_Mult.tex` |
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
