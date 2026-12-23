# ARAM: Mayhem augment selection VFX

Source: League of Legends 16.20 (Riot client), `Game/DATA/FINAL/UI.wad.client`.
The same files are also published on CommunityDragon under
`https://raw.communitydragon.org/latest/game/<source path, lowercase, .tex → .png>`;
the UI layout that places the systems is
`game/clientstates/gameplay/ux/lol/kiwi/kiwiaugmentselection/uibase.cdtb.bin.json`.

## Systems

The UI bin of that WAD defines **25** particle systems under
`ClientStates/Gameplay/UX/LoL/Kiwi/KiwiAugmentSelection/Particles/`.
`kiwi_selection_vfx.json` is a lossless re-encoding of the **21** that the mod
plays (223 emitters). Each one is attached by a `UiElementParticleSystemData`
node in `.../KiwiAugmentSelection/UIBase`; the node and its `Layer` decide when
and where it plays:

| UI node (Layer) | System | Mod trigger |
| --- | --- | --- |
| `RerollButton/GoldenReroll` (5) | `Augment_GoldReroll` | Golden reroll available: loops on the button |
| `GoldenRerollClick` (9) | `Augment_GoldReroll_Click` | Golden reroll pressed |
| `Augment_IdleVFX` (5) | `Augment_<tier>_IdleVFX` | Card on screen: runs until the card is freed, under the card content |
| `Augment_HoverVFX` (6) | `Augment_<tier>_HoverVFX` | Mouse hover or controller focus on the card; fades out on leave, under the content |
| `Augment_NotPickedVFX` (6) | `Augment_StaticVFX` | A choice is confirmed: on every card that was not chosen, under the content |
| `Augment_RefreshVFX` (7) | `Augment_<tier>_RefreshVFX` | Card rerolled: card rebuild, under the content |
| `Augment_FlashInVFX` (21) | `Augment_<tier>_FlashInVFX` | Screen opens: all cards at once, over the content |
| `Augment_RefreshOverlayVFX` (21) | `Augment_<tier>_RefreshOverlayVFX` | Card rerolled: flash over the content (same emitters as FlashIn) |
| `Augment_PickedVFX` (25) | `Augment_<tier>_SelectedVFX` | A choice is confirmed: on the chosen card, over the content |

The UI data names the Silver variant; `<tier>` is replaced by the card's rarity
at runtime. Card icon is Layer 15 and name/description 20, so systems with a
lower Layer are inserted between the card frame and the card content.

Not played by the mod (not exported):

| UI node (Layer) | System | Why |
| --- | --- | --- |
| `AugmentSelection_Background/AugmentSelection_BackgroundVFX` (2) | `Augment_ChoiceBGVFX` | A blue "magic flow" band drawn on the bare screen behind the cards (rect 586×586 centred on the middle card). The mod's cards sit inside a container panel with its own background, so there is no free layer between the panel and the cards to host it without restructuring the layout; left for a later pass. |
| `AugmentQuestGroup/Augment_Quest_VFX` (40) | `Augment_QuestCard_VFX` | Glow on the quest badge of quest augments. The mod has no quest augments. |
| `GuaranteedElementsGroup/NewVFX_Card` (21) | `Augment_TextNew_Card` | Plays with the "guaranteed new" label (`Kiwi_Augment_Guaranteed_New_Text`). The mod has no guaranteed-new rule. |
| `GuaranteedElementsGroup/NewVFX_Text` (7) | `Augment_TextNew_TextGlow` | Glow behind that label. |

The bin's other two entries (`0xbb109c9b`, `0xe0d5fc7e`) are not particle
systems.

## Particle origin

Every card node above has `UIRect` Position `[618, 237]`, Size `[364, 586]` in
the 1600×1200 source layout, Anchors `(0.5, 1.0)` and `IgnoreGlobalScale`.
**The particle origin is the centre of that rect** (800, 530), not the anchor
point. The anchors only say how the rect follows the screen's bottom-centre when
the resolution changes. The data agrees with a centred origin everywhere:

- `BASE_Frame` quads are 2×187.5 units = 590 px at 1.575 px/unit, i.e. the card
  height (586), centred on the origin; with a bottom-centre origin they would
  sit half a card too high.
- Card edge sparkles are placed at y = +180 / −185 and x = ±110 units, symmetric
  about the rect centre (half card = 186 × 116 units).
- On the reroll button (rect `[765, 848]`, 78×48) the edge sparkles sit at
  ±23 / ±14 units, symmetric about the button centre (half button = 24.8 × 15.2
  units).

That is why the mod's FlashIn/Refresh (and now Idle/Hover/Selected/Static) use
the card centre as origin and line up. For the button systems, the rects put the
original card centre 342 px = 217 units above the button centre; the mod anchors
their card-space emitters 200 units above the button (`Sparklies_CENTER` at
y = 200), measured from the mod's actual card centre.

## Selection sequence

What happens in the original after an augment is picked, from the UIBase bin
(`ClientStates/Gameplay/UX/LoL/Kiwi/KiwiAugmentSelection/UIBase`, 16.20) and the
particle data above. Field names were recovered by hashing candidate names
against the bin's FNV-1a field hashes.

| Time | What | Data |
| --- | --- | --- |
| 0 | The chosen `Augment_Button` switches to its selected state. Every state list (`defaultStateElements`, `clickedStateElements`, `selectedStateElements` and two more unnamed ones) holds only `Augment_IdleVFX`; only `hoverStateElements` adds `Augment_HoverVFX`. So the hover glow is dropped outright and the idle glow stays. | `Augment_Button` (`0x2696e894`) |
| 0 | `Augment_PickedVFX` (Layer 25, over the content) plays `Augment_<tier>_SelectedVFX` on the chosen card: frame lightning 0.25–0.35 s, frame-tag flashes 0.2–0.9 s, edge sparkles emitted for 0.3–0.5 s. About 0.9 s for Silver/Gold and 1.6 s for Prismatic until the last particle is gone. | Particle data |
| 0 | `Augment_NotPickedVFX` (Layer 6, under the content) plays `Augment_StaticVFX` on each other card: one alpha-blended quad of `AugmentCard_NotPicked` (a grey/black "dead" card, 2×187.5 units = card size). Particle life is 0.4 s with alpha 1.0 → 0.2 (at 20 %) → 0.1 (50 %) → 0. The card base flashes dark and clears within 0.4 s; icon and text, drawn above it, are not affected. It does **not** remove the card. | Particle data, Layer from UIBase |
| 0 → 1.0 s | The whole `AugmentSelection` scene fades out: `sceneTransitionOut` = `transitionTime` 1.0, `easingType` 18, `startAlpha` 255 → `endAlpha` 0. This covers all three cards (frame, content, idle glow, Selected/Static particles) and the dark backdrop `AugmentSelection_Background` (Layer 1, colour alpha 181). | `UiSceneData` `AugmentSelection` (`0x679414ae`) |
| — | No element of the scene has position, scale or rotation keys, and no element targets the HUD augment bar. The cards neither move, scale nor dissolve; the chosen card is not removed separately. | Absence in UIBase |

For reference, `sceneTransitionIn` is 0.15 s with `easingType` 14, and the
show/hide toggle (`AugmentSelectionToggleScene`) fades in and out over 0.65 s.

Inferred rather than read from data:

- The scene fade starts at the moment of the pick. The data defines the fade but
  not its trigger. The client code hides the scene, and with Picked/NotPicked
  being code-driven too, the three most likely start together.
- The easing curve. The bin stores only the enum values 14 and 18; the client
  executable is packed and holds no enum names. Assuming the usual order (Linear,
  then In/Out/InOut for Sine, Quad, Cubic, Quart, Quint, Expo, …), 14 is OutQuint
  and 18 is InOutExpo. Under InOutExpo the cards stay almost opaque for the first
  ~0.3 s, so most of SelectedVFX is visible before the fade takes over.
- No original footage was recorded: ARAM: Mayhem has no practice mode, so
  recording it would mean playing a live online match.

The mod maps this as follows. On confirm it plays Selected on the chosen card
and Static on the others, and removes hover glows immediately. When the screen
closes, all three card slots fade together over 1.0 s (Expo, InOut) at their
original size and position; the chosen card keeps its selected outline. In
single player the screen closes right after confirm, so this matches the
original. In multiplayer the screen waits for other players first, so the fade
plays later. Two deliberate differences from the original:

- The backdrop and the mod-only elements (panel, title, enemy preview, buttons)
  are hidden at once instead of fading. The fading cards are moved onto a
  CanvasLayer above the map that opens next, and a fading dark panel there
  would show up as a half-transparent black box over the map.
- Forge selection uses the same exit as augment selection.
- The exit layer sits above the overlay stack, so if another overlay is pushed
  while the exit is still fading (consecutive forge choices, a forge choice right
  after an augment, the vanilla card grid after an enchant/remove forge), the
  remaining fade is cut to 0.12 s instead of covering the new screen. The
  original only ever shows one selection at a time, so there is no reference for
  this case. The exit is also dropped at once when the run scene exits.

## Sounds

The selection screen's sounds are Wwise events named by the particle systems and
buttons above. They live in `ASSETS/Sounds/Wwise2016/SFX/Shared/MODE_Kiwi_SFX_events.bnk`
/ `_audio.bnk` (`Game/DATA/FINAL/Maps/Shipping/Map12.wad.client`, checked on 16.23).
Each event plays one random container holding a single embedded Vorbis `.wem`,
decoded to 16-bit PCM with `vgmstream-cli`:

| Event (`Play_sfx_Cherry_Gameplay_HUD_Augment_…`) | Attached to | `.wem` id | Length | Container gain | Mod file (`assets/audio/`) |
| --- | --- | --- | --- | --- | --- |
| `appear` | `Augment_<tier>_FlashInVFX` | 737817763 | 3.185 s | 0 dB | `hextechAppear.wav` |
| `silver_select` | `Augment_Silver_SelectedVFX` | 850009868 | 4.752 s | −3.0 dB | `hextechSelectSilver.wav` |
| `gold_select` | `Augment_Gold_SelectedVFX` | 640238962 | 4.557 s | −3.0 dB | `hextechSelectGold.wav` |
| `prismatic_select` | `Augment_Prismatic_SelectedVFX` | 465641878 | 5.918 s | −3.0 dB | `hextechSelectPrismatic.wav` |
| `refresh` | reroll | 101038438 | 1.750 s | −3.5 dB | `hextechReroll.wav` |

The decoded files are not loudness-matched on their own (integrated loudness
−14.0 / −13.1 / −13.3 / −11.2 / −13.5 LUFS in table order); the original mix comes
from the gain set on each event's random container (property 6 of its initial
parameters). The sound objects set no properties of their own and all five share
the same actor-mixers and output bus, so the mod reproduces the relative mix by
applying the same gains (`*SfxGainDb` in `HextechRuneSelectionScreen.Metrics.cs`).
RTPC curves were not read.

All three cards carry the `appear` event; the mod plays it once per screen open.
The `appear` event also stops the three `*_select` containers and each
`*_select` event stops `appear`, both with a 500 ms transition; the mod fades the
other player out over the same 0.5 s. The event id is the 32-bit FNV-1 hash of
the lower-cased event name; the embedded audio is looked up through the event's
Play action → container → sound → `DIDX` entry of the audio bank.

### Quest completion

`hextechQuestComplete.wav` is `Play_sfx_Kiwi_HUD_Quest_Complete`, the event on the
quest tracker's `Kiwi_Quest_CompleteFX` (`UI.wad.client`, `ModesQuestTracker`).
Same banks, read from `Maps/Shipping/Map30.wad.client`: `.wem` 61597244, 6.725 s,
−10.8 LUFS. Its container is at −8.5 dB under an actor-mixer at −3 dB, while the
selection sounds sit under one at −1.5 dB; both end in bus 145379588 and the
selection sounds' extra buses add no gain. Relative to `appear` (0 dB) that is
−10 dB, the default gain in `HextechQuestNotice.cs`.

Three quests have their own completion sound in the same banks, used instead:

| Event | Attached to | `.wem` id | Gain vs `appear` | Mod file (`assets/audio/`) |
| --- | --- | --- | --- | --- |
| `Play_sfx_Augment_ARAM_Quest_SteelYourHeart_buffactivate` | `Augment_ARAM_Quest_SteelYourHeart` | 229519615 | +1.5 dB | `hextechQuestSteelYourHeart.wav` |
| `Play_sfx_Augment_ARAM_Quest_WoogletsWitchcap_buffactivate` | `Kiwi_Augment_Quest_UI_WoogletsWitchcap` | 813398217 | +1.5 dB | `hextechQuestWoogletsWitchcap.wav` |
| `Play_sfx_Kiwi_Augment_VoidImmolation_celebration` | `223069_Quest_Celebration` | 1011334534 | −13.5 dB | `hextechQuestIcathiasFall.wav` |

Containers are at −2 / −2 / −17 dB on buses that add −4 dB (1820561520), against
−1.5 dB and −6 dB for `appear`. The third container also plays 400 cents lower:
the file has that pitch and −3 dB baked in, so the code uses −10.5 dB. Distance
attenuation and ducking are not reproduced. No sound named after Three Sacred
Treasures (an Arena quest) was found, so it uses the shared one.

## Re-exporting

`tools/kiwi_vfx/export_selection_vfx.py --wad <Game/DATA/FINAL/UI.wad.client>`
rebuilds `kiwi_selection_vfx.json` and the textures from a League client and
compares them with the repository (read-only unless `--write`). It also writes
the raw original data used for the analysis above to `tools/kiwi_vfx/reference/`:
`uibase.json` (every UIBase node with its rect, Layer, state lists and the scene
transitions) and `particle_systems.json` (all 25 systems with the UI node and
Layer that attach them, estimated duration, an emitter summary, and full data
for the four systems the mod does not play). Run against 16.20 it reproduces
the committed data byte for byte.

## Data format

Field names follow the original `VfxEmitterDefinitionData`. Every `Value*` is
normalized to `{t, v, p}`: key times, key values (always float lists), and the
optional per-component probability tables that multiply birth values. Texture
references are paths relative to `images/` without the extension. A particle
lifetime of −1 means the particle stays until the system is stopped (Idle and
Hover use this for the persistent frame glow).

`space` is not an original field. The mod's reroll button is larger relative to
the card than the original (125.6×76 on a 344×592 card instead of 78×48 on
364×586), so in the two golden reroll systems the emitters drawn on the button
outline (`Reroll_Button_Gold_*` masks, edge sparkles and lens flares within 30
units of the button) are tagged `button` and scaled with the button. Every
emitter of a system attached to the card is tagged `card`.

## Textures

Textures were decoded from the `.tex` files (BC1/BC3/BC7) to PNG without
recolouring. `AugmentCard_GoldReroll_CardSwipe` was downscaled from 2048² to
512² and `AugmentHover_Glow_Mask` from 1024² to 512²; the `SheenGlow` frames are
kept at 1024²; the rest are original size. The three card frames are identical
to the existing `images/ui/augmentcard_frame_*.png` and are referenced from
there.

| File | Size | Source |
| --- | --- | --- |
| `effects/kiwi_selection/15.png` | 64x4 | `ASSETS/Shared/Particles/15.tex` |
| `effects/kiwi_selection/3026_base_glow02.png` | 128x128 | `ASSETS/Maps/Particles/Kiwi/3026_Base_Glow02.tex` |
| `effects/kiwi_selection/3026_items_ball32_02.png` | 128x128 | `ASSETS/Maps/Particles/Kiwi/3026_Items_ball32_02.tex` |
| `effects/kiwi_selection/3026_items_noise_02.png` | 128x128 | `ASSETS/Maps/Particles/Kiwi/3026_Items_Noise_02.tex` |
| `effects/kiwi_selection/4636_active_disslovel_1.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/4636_Active_disslovel_1.tex` |
| `effects/kiwi_selection/4636_active_disslovel_wisp_tile.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/4636_Active_disslovel_Wisp_tile.tex` |
| `effects/kiwi_selection/6676_color-goldcoin22.png` | 64x64 | `ASSETS/Maps/Particles/Kiwi/6676_color-goldcoin22.tex` |
| `effects/kiwi_selection/ahri_base_mult_windblast.png` | 64x64 | `ASSETS/Maps/Particles/Kiwi/Ahri_Base_Mult_Windblast.tex` |
| `effects/kiwi_selection/ahri_base_q_speed.png` | 128x64 | `ASSETS/Maps/Particles/Kiwi/Ahri_Base_Q_speed.tex` |
| `effects/kiwi_selection/ahri_skin15_glow_1.png` | 512x512 | `ASSETS/Maps/Particles/Kiwi/Ahri_Skin15_Glow_1.tex` |
| `effects/kiwi_selection/akshan_skin10_colorgrad_02.png` | 128x64 | `ASSETS/Maps/Particles/Kiwi/Akshan_Skin10_colorGrad_02.tex` |
| `effects/kiwi_selection/alphaslice_mesh.png` | 256x256 | `ASSETS/Particles/alphaslice_mesh.tex` |
| `effects/kiwi_selection/alphaslice_mesh2.png` | 512x512 | `ASSETS/Particles/alphaslice_mesh2.tex` |
| `effects/kiwi_selection/ashe_skin84_prestige_speark.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Ashe_Skin84_prestige_speark.tex` |
| `effects/kiwi_selection/augment_ceremony_generic_prism_color.png` | 512x512 | `ASSETS/Maps/Particles/Kiwi/Augment_Ceremony_Generic_Prism_color.tex` |
| `effects/kiwi_selection/augment_chauffeur_shape3.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Augment_Chauffeur_shape3.tex` |
| `effects/kiwi_selection/augment_flashbang_noise_color.png` | 64x64 | `ASSETS/Maps/Particles/Kiwi/Augment_Flashbang_Noise_color.tex` |
| `effects/kiwi_selection/augment_jeweledgauntlet_lens-rainbow.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Augment_JeweledGauntlet_lens-rainbow.tex` |
| `effects/kiwi_selection/augmentcard_bg.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_BG.tex` |
| `effects/kiwi_selection/augmentcard_goldreroll_cardswipe.png` | 512x512 | `ASSETS/UX/Kiwi/Augments/AugmentSelection/AugmentCard_GoldReroll_CardSwipe.tex` |
| `effects/kiwi_selection/augmentcard_notpicked.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_NotPicked.tex` |
| `effects/kiwi_selection/augmentcard_sheenglow_gold.png` | 1024x1024 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_SheenGlow_Gold.tex` |
| `effects/kiwi_selection/augmentcard_sheenglow_prismatic.png` | 1024x1024 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_SheenGlow_Prismatic.tex` |
| `effects/kiwi_selection/augmentcard_sheenglow_silver.png` | 1024x1024 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_SheenGlow_Silver.tex` |
| `effects/kiwi_selection/augmentcard_sheenglow_silver2.png` | 1024x1024 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_SheenGlow_Silver2.tex` |
| `effects/kiwi_selection/augmenthover_glow_mask.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentHover_Glow_Mask.tex` |
| `effects/kiwi_selection/augmenthover_mask.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentHover_Mask.tex` |
| `effects/kiwi_selection/augmentrefresh_mask.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentRefresh_Mask.tex` |
| `effects/kiwi_selection/augmenttag_frame_glow_smaller.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/AugmentTag_Frame_Glow_Smaller.tex` |
| `effects/kiwi_selection/base_glow_2.png` | 256x256 | `ASSETS/UX/Cherry/Augments/AugmentSelection/Base_Glow_2.tex` |
| `effects/kiwi_selection/cherry_gradient_diagonal.png` | 256x256 | `ASSETS/UX/Cherry/Augments/AugmentSelection/Cherry_Gradient_Diagonal.tex` |
| `effects/kiwi_selection/defaultcoloroverlifetime.png` | 8x8 | `ASSETS/Maps/Particles/Cherry/DefaultColorOverlifetime.tex` |
| `effects/kiwi_selection/diana_skin47_r_up_cylinder.png` | 128x128 | `ASSETS/Maps/Particles/Kiwi/Diana_Skin47_R_up_cylinder.tex` |
| `effects/kiwi_selection/gradient_vert.png` | 4x128 | `ASSETS/UX/Cherry/Augments/AugmentSelection/Gradient_Vert.tex` |
| `effects/kiwi_selection/janna_base_r_aura_flames_softer.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Janna_Base_R_Aura_Flames_Softer.tex` |
| `effects/kiwi_selection/kiwi_augmentcard_dissolve_01.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Kiwi_AugmentCard_Dissolve_01.tex` |
| `effects/kiwi_selection/kogmaw_skin55_diamondtexture_1.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/KogMaw_Skin55_DiamondTexture_1.tex` |
| `effects/kiwi_selection/reroll_button_gold_1.png` | 256x128 | `ASSETS/UX/Kiwi/Augments/AugmentSelection/Reroll_Button_Gold_1.tex` |
| `effects/kiwi_selection/reroll_button_gold_2.png` | 256x128 | `ASSETS/UX/Kiwi/Augments/AugmentSelection/Reroll_Button_Gold_2.tex` |
| `effects/kiwi_selection/samira_base_p_screen_flames_soft.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Samira_Base_P_Screen_Flames_Soft.tex` |
| `effects/kiwi_selection/shen_skin49_vertical_mask_z02_01.png` | 256x256 | `ASSETS/Maps/Particles/Kiwi/Shen_Skin49_Vertical_Mask_Z02_01.tex` |
| `effects/kiwi_selection/white.png` | 8x8 | `ASSETS/Maps/Particles/Kiwi/White.tex` |
| `ui/augmentcard_frame_gold.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_Frame_Gold.tex` |
| `ui/augmentcard_frame_prismatic.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_Frame_Prismatic.tex` |
| `ui/augmentcard_frame_silver.png` | 512x512 | `ASSETS/UX/Cherry/Augments/AugmentSelection/AugmentCard_Frame_Silver.tex` |

`reroll_button_gold_1/2.png` replace the earlier copies in `images/ui/`, which
had been quantized to a palette / 1-bit alpha and lost the soft glow edge.
