# Light 'Em Up! VFX textures

Source: League of Legends 16.23 (Riot client), `Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`.
Every PNG is a lossless decode of the `.tex` of the same name (lowercased), from
`ASSETS/Maps/Particles/Kiwi/` and `ASSETS/Characters/Teemo/Skins/Skin37/Particles/` (and
`common_ball32_02` from `ASSETS/Shared/Particles/Library/HitEffect/`), except the two offline renders.

The augment has no particle folder of its own. Its spells `Augment_ARAM_LightemUp_Spell` /
`_Spell2` (missile speed 3000, mirrored left/right start tangents) carry the missile key `0xa88a5f15`,
which the shared resolver `0x91c152af` (map bin `0x929042894b990d88`) maps to
`Kiwi_Augment_Set_Firecracker_Mis`; the hit key maps to `Kiwi_Augment_Set_Firecracker_Tar` in the same
table.

| System | Emitters | Rebuilt in |
| --- | --- | --- |
| `Kiwi_Augment_Set_Firecracker_Mis` | 17 | `HextechFirecrackerMissileVfx` (emitters) + `HextechLightEmUpVfx` (textures) |
| `Kiwi_Augment_Set_Firecracker_Tar` | 10 | same |

These are the same emitters as Twin Flames (`Augment_TwinFire_Mis/Tar`) with the original Kiwi /
Teemo skin textures; the two effects therefore look almost the same, as in the original. Offline
renders (`base_kiwi_augment_firecrackeronhitmissile_side`, `base_head_trail01c_2x2`), the coordinate
reading, approximations and the emitters left out are described in `twin_flames/SOURCE.md` and apply
here unchanged. The shared textures are duplicated per directory on purpose: each effect directory is
owned by one source file.

Data textures (read by the shader, keep lossless): `base_noisec`, `base_einstein_01_mult`,
`teemo_skin37_r_erosionshapes01`, `teemo_skin37_noise`, `sett_skin19_ba_impacttero` (all erosion).
