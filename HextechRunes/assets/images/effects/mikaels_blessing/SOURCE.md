# Mikael's Blessing VFX textures

Source: League of Legends 16.23 (Riot client),
`Game/DATA/FINAL/Champions/Milio.wad.client`. Every PNG is a lossless decode of
the `.tex` of the same name (lowercased) under
`ASSETS/Characters/Milio/Skins/Base/Particles/`. The ground sigil
`milio_base_r_aoe_rune.png` in the parent directory comes from the same folder.

## Why Milio

ARAM: Mayhem has no augment called Mikael's Blessing and no particle system with
that name. What the client data has is the item-upgrade entry
`UpgradeMikaelsBlessingAugmentItemUpgradeModifier` and the string key
`Kiwi_Upgrade_MikaelsBlessing_MilioR`: the upgraded item casts Milio's ultimate
(Breath of Life: heal and cleanse nearby allies). Which particles the server
script actually plays is not in the client data, so "it uses Milio's R" is an
inference from that key.

## Systems

From the base skin bin (`0x77a258cdc8efdc23`),
`Characters/Milio/Skins/Skin0/Particles/`:

| System | Emitters | Used |
| --- | --- | --- |
| `Milio_Base_R_AoE` | 11 | Ground sigil (3 layers) and floor glow, shrunk from the 800-unit cast radius to the target's feet |
| `Milio_Base_R_Tar` | 12 | Light shafts, three converging rings, rising embers, floor shockwave, rainbow end ring |
| `Milio_Base_R_Tar_Chest` | 6 | Chest cleanse rings, dark backing, rainbow flashes, shards |
| `Milio_Base_R_Tenacity` | 6 | Ground glow pulses, rings and rising sparkles |
| `Milio_Base_R_Cast` | 18 | Not used: the caster-only part |

`src/Hooks/UI/HextechMikaelsBlessingRig.cs` rebuilds the per-target part.

## Differences from the original

- The original sigil is one circle around the caster covering the whole cast
  range; the mod draws one under every cleansed target.
- The three converging rings are a helix mesh (`Milio_Base_R_Helix_Mesh.scb`)
  in the original; the mod uses three flattened `milio_base_r_ring_glow` rings,
  far half behind the character and near half in front.
- `Avatar_Base` / `Avatar_Fresnel` tint the champion model itself; not rebuilt.
- `AlphaRing1`, `Indicator_Swirl`, `rippleWaves`, `edge_ring`, `FloorShockwave1`
  and `Distort_OuterRing` of `R_AoE` mark the edge of the 700-unit cast range
  (most of them on meshes); not rebuilt, since there is no range to mark.
- `Flame_Back1` of `R_Tenacity` (a small flame behind the champion) is left out.
- The Tenacity afterglow follows a 3-second buff in the original; the mod has no
  such buff and plays it for a fixed 2 seconds.
- `milio_spotlight` peaks at about 0.15 brightness; the mod multiplies it by 2.5.
