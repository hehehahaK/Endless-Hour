# Atreus visual tuning

## Restored version

Level 5 Atreus is rolled back to the original black-cloak art, with its original clips and controller. This replaces the white-mask art and its timings. **Do not run the newer art generators or installers over it** (Tools/BakeHourKnight.ps1 -Install, Tools/BuildAtreusClips.ps1 without -WhatIfOnly, Tools/SliceAtreus.ps1, Tools/InstallVeilSprites.ps1): they can overwrite the restored images, import settings or clips.

The three Reforged scenes use CharacterVisuals on MC in LV5Scene1Final, LV5SceneFight and LV5SceneFight2. Edit the component for live pose tuning and Assets/Prefabs/AtreusFootFX.prefab for shared dust and shadow settings. The other Level 5 scenes still use their original controllers.

## Movement and contact

| Setting | Default | Effect |
|---|---|---|
| Jump | 0.032 | Stretch on a successful jump, including buffered jumps |
| Land | 0.044 | Maximum compression at 8 units/s of downward speed |
| Dash | 0.025 | Compression on dodge entry |
| Settle Seconds | 0.14 | Duration of the pulse, including a 12% rebound |
| Lean Degrees | 0.9 | Forward shear at 10 units/s, corrected for facing |
| Breathing | 0.005 | Idle height oscillation with a 3.6 s period |
| Flash Seconds | 0.075 | Warm flash in real time during hit stop |

AtreusRim applies pose offsets around the feet and leaves the physical root, hitbox, shadow and recorded echoes unchanged. Its local vertex math requires DisableBatching. The Sprites/Default fallback keeps ordinary tints but omits deformation and flash. The root has a zero Z scale, so each player creates a separate world-space emitter and shadow. The shadow is 1.55 by 0.14 units at 24% opacity. It disappears when a center ray finds no support within 0.06 units below the feet, including at ledge edges.

The particle budget is 12. The restored walk and run clips have no Footstep events, so walking and sprinting raise no dust. Supported jumps emit three. Landings emit two above 2 units/s and five above 6 units/s. Landing strength uses the previous rendered velocity, so a very short fall can be missed at low frame rates. The arena shares its five ghost renderers between boss and player. Player dodges use a 52 ms interval, 140 ms lifetime and 20% peak opacity. Attacks do not emit player ghosts.

## Animation

The Reforged controller uses zero-duration transitions without exit time. Atreus5 suppresses the stale ground overlap during upward takeoff and locks attack selection through recovery. Walk and run play at a fixed rate (no GaitRate parameter). Rise and fall blend on vertical speed. The dodge is a single painting, Resources/Level5Art/Atreus-dodge, held for the whole dodge; echoes still record the animator's frame.

| Clip | Frames | Length |
|---|---|---|
| Walk | 16 | 0.89 s, loops |
| Run | 16 | 0.8 s, loops |
| Jump | 18 | 0.81 s |
| Fall | 16 | 0.67 s |
| Ground and air attack | 22 each | 0.35 s |

Idle is a 23.5 s loop. Atreus5 shows the separate slash effect when the strike opens and hides it when the window closes: 126–216 ms on the ground, 140–242 ms in the air.

Sprite dimensions, PPU and pivots differ between paintings. Do not normalize them; each .meta holds the values the art was fitted with. All use bilinear filtering.

## Verification

Run CharacterVisualsTests in the Unity Play Mode Test Runner. The three cases use the actual scenes, Animator events, collision surface, particle system, player shader and arena ghost pool. The flash check compares the same pose before and during damage with a 128 × 128 player-layer camera. The tests also check the dodge painting and its release, and that the slash appears and clears.

At the smallest target resolution, pan past a floor mark in both directions. Check the cloak and boots, then try a short hop, jump plus attack, landing during an air swing, dodge into a counter and a perfect dodge in slow motion. Keep the interpolated Rigidbody2D unsnapped.

## Level 6 character art

Level 6 renders the knight in HourPlayers.Knight. Tools/BakeHourKnight.ps1 uses that geometry to render replacement frames for the Level 5 sprite pipeline. Those are not the restored art. Run it without switches in PowerShell 7.5 on Windows to preview in Library/HourKnight. Leave -Install off (see Restored version).
