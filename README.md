# Endless Hour

**Time shatters, survival begins.** ✨

A Unity 2D game developed by Group 1, with six levels, combat, platforming, and boss encounters.

## Getting started

1. Install **Unity 2021.3.10f1** through Unity Hub. Use the version recorded in `ProjectSettings/ProjectVersion.txt` to avoid unintended asset upgrades.
2. Clone this repository and add its root folder as a project in Unity Hub.
3. Open the project and allow Unity to import assets and resolve the packages in `Packages/manifest.json`.
4. Open `Assets/Scenes/cutscene.unity` to start from the first configured build scene, or `Assets/Scenes/LV5SceneFight.unity` to work directly on the Chronovar encounter.
5. Enter Play Mode.

The project includes [MCP for Unity](https://github.com/CoplayDev/unity-mcp) from the `MCPForUnity` directory on `main`. Unity resolves the revision in `Packages/packages-lock.json`. Running the MCP server is optional for gameplay and Unity's Test Runner.

## Level 5 controls

| Action | Default input |
| --- | --- |
| Move | A / D |
| Sprint | Hold Left or Right Shift |
| Jump | Space |
| Sword attack | Left mouse click |
| Toggle inventory | I |
| Dodge in your movement direction or forward | Tap Left or Right Shift, or F |
| Skip a cinematic or continue from the results | Escape |
| Switch between Normal and Nightmare after unlocking it | N during the opening |
| Counter (reflect) a ghost strike in loop 3 | Q when the ring turns gold |

Level 5 sword attacks have a recovery window and cooldown. Repeated clicks cannot restart an active swing, and each swing can damage the boss only once.

A dodge lasts 0.20 seconds and protects you for 0.24 seconds. Evade a hit during that window to slow time to 30% for 0.6 real seconds. Atreus turns gold and the next sword swing deals 2.5 times normal damage, rounded up. A miss uses the bonus. You can dodge out of an attack, but the sword still needs to recover.

The Level 5 sword hitbox requests 0.14 seconds of hit stop when Chronovar loses health. Atreus takes a 0.10 second pause on nonlethal damage. Misses, immunity and the respawn reset skip the effect. Both durations use real time so the freeze can end while simulation time is stopped.

## Chronovar encounter

Atreus's health is on the left. Chronovar's health, loop and phase are on the right. Gold marks indicate phase thresholds. The colored fill shows current health, and the gold trail briefly shows damage from recent hits. Press **I** to pause combat while the inventory is open.

| Phase | What to watch for |
| --- | --- |
| I · Ground | Chronovar closes the gap with a lunge. In close quarters he varies bites and tail sweeps. |
| II · Flight | At 65% health he takes flight and alternates fire breath with a dive. Move clear of the clock dial before the hand completes a turn. |
| III · Enraged | At 35% health he lands, pursues between casts and drops lava on locked positions. Keep moving through volleys and watch for a close-range sweep. |

The shared prefab in `Assets/Prefabs/LV5/Chronovar 1.prefab` controls thresholds, range, warning duration and effect shaders. Its `Visual` child uses the `Chronovar Test 2_0` controller. All three encounters use the same ten animation states.

The new atlases use the original idle and bite sheets as visual references. Unity imports the active poses at 70 pixels per unit. Keep the custom sprite pivots when replacing artwork. The walk uses the first four cells of `ChronovarGround`. The flight and fire clips share 12 torso-aligned poses with a jaw offset in `ChronovarFireBreath.cs`. The four `ChronovarDescent_Dive_` poses use airborne pivots, followed by eight ground-aligned impact and recovery poses. The remaining sheets use foot pivots. Wing and tail movement must never drive the scale of the whole animal.

Defeating Chronovar advances the scene sequence.

```text
LV5Scene1Final → LV5SceneFight → LV5SceneFight2 → LV6Scene1
```

Each loop starts a fresh encounter. Chronovar has 200 health (270 in Nightmare after the 1.35 multiplier), enough for every phase to show its full attack pattern, and keeps his remaining health across all three phases within a loop. When Atreus dies, the clock rewinds to phase one of the current loop. Defeating Chronovar in the first two loops plays the same [rewind sound](Assets/LevelAssets/LV5/HourRewind.wav) and advances the loop counter. The third victory breaks the cycle.

Loop 1 gives each attack its own recovery window. From loop 2 onward, Chronovar follows fire breath with a dive. On the ground, he can chain attacks when Atreus is within reach. Loop 3 adds delayed echo strikes, even after a single attack. The arena, health panel and Chronovar's skin show more cracks with each loop.

A contracting violet ring around Chronovar warns of a follow-up and deals no damage. A ghost marks an echo strike. Its ring locks onto the center of Atreus's body when the ghost appears. Move clear before it closes, about 1.1 seconds later. Both warnings pause with the game clock.

For a counterattack, stay inside the ghost ring and tap Q during the final third of a second, when the ring turns gold and the REFLECT prompt appears. Chronovar takes the hit instead. You get one attempt per ghost. If you press early, dodge out. Rings around Chronovar himself cannot be reflected.

The camera frames Chronovar and Atreus automatically. Scrolling takes manual control of the zoom for the rest of the encounter.

The game synthesizes Chronovar's growls, wingbeats, claw scrapes, fire, footfalls, impacts and clock ticks at startup. Impact sounds continue through hit stop. Opening the inventory pauses these effects, and a rewind silences them so the existing rewind clip plays alone.

### Music credits

The opening uses [The Summoning](https://www.scottbuckley.com.au/library/the-summoning/). The three encounters use [Juggernaut](https://www.scottbuckley.com.au/library/juggernaut/), [Goliath](https://www.scottbuckley.com.au/library/goliath/) and [Fate and Fortune](https://www.scottbuckley.com.au/library/fate-and-fortune/), respectively. All four recordings are by [Scott Buckley](https://www.scottbuckley.com.au/), released under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The game adjusts levels, skips quiet heads, loops and crossfades the supplied recordings during playback.

After the results, the credits roll until the Still Atrium interrupts. Escape advances the roll to the interruption. The music fades into the existing Level 6 ambience.

## Level 6 · The Still Atrium

The third Chronovar victory opens the Atrium. The chapter uses its own illustrated characters and controls. Advance dialogue with Space, E or a click. Escape skips dialogue or toggles pause while walking. Hold Tab outside combat to view the map. The campaign inventory stays closed in both Level 6 scenes.

Use J or left click to strike, K or Left Shift to dash, L or right click to guard, and Q for the echo. Collect the two seals to reach the Crown. Victory there loads Midnight with a fresh player and carries over relics and the optional memory.

## Tests

In the open editor, choose **Tools → Level 5 → Run Combat Regression Tests**. Alternatively, open **Window → General → Test Runner**, select PlayMode, and run `EndlessHour.Level5.Tests`.

The suite exercises health and phase transitions, attack timing and cooldowns, damage filtering, encounter resets, hazards, sprite alignment, camera bounds, HUD layout and inventory persistence. The editor callback writes the `EndlessHour.Level5.Tests` assembly results to `Documentation/TestResults/level5-latest.xml`. The assembly also runs two animation-driven hit stop tests in `HitStopTests` and a separate Level 6 transition test.

For Windows batch validation, close Unity first and run from the repository root:

```powershell
powershell -File Tools/validate-level5.ps1
```

The script defaults to the standard Unity Hub installation path for 2021.3.10f1. Supply `-UnityEditor "C:\path\to\Unity.exe"` for a different installation. Batch mode requires a valid Unity license. Each run writes a uniquely named result file and rejects failed, skipped, or incomplete suites.

### PlayMode verification on December 14, 2026 (before the Level 6 rework)

The December 14 results predate the Chronovar combat and presentation changes in this revision. Unity 2021.3.10f1 passed all 62 tests through MCP on that earlier version. The saved Level 5 report covers 56 of those tests. Three arena tests check camera framing at both walls, dive approach contact and lava impact timing. The other three check sword hit stop, incoming damage hit stop and the Level 6 phase transition. A standalone build was not run for this revision.

### Earlier build verification on September 21, 2026

| Check | Result |
| --- | --- |
| Level 5 PlayMode suite | **46 passed, 0 failed, 0 skipped** |
| Windows x64 development build | **Succeeded; 0 errors, 16 warnings** |
| Configured build scenes | 18 |

These results describe the tested revision, not an automatic guarantee for later changes. The tests include controlled combat probes and do not replace a full manual playthrough.

## Building

Open **File → Build Settings**, use the existing enabled scene list, select **PC, Mac & Linux Standalone → Windows → x86_64**, and build into a folder under `Builds/`. Build output is excluded from version control.

The latest validation build used Development Build and was written locally to `Builds/PRValidation/EndlessHour.exe`; it is not a checked-in release.

## Known limitations and remaining checks

- Small differences in rune shapes and line weight remain between drawn poses. Review changes in motion at gameplay scale, especially at the transition into the folded-wing sweep.
- The [combat review](Documentation/CombatReview.md) records the separate Hannibal death and damage probes and the remaining shared gameplay risks.
- Check the fire and ember shaders on the target graphics hardware. The editor uses the same prefab across the three encounters.
- Rerun PlayMode after the Level 6 merge. The progression test now checks the handoff to the Atrium, and the transition test checks that memory and relics survive the move from the Crown to Midnight. The December 14 report predates these changes.
- Check the HUD, controls and audio during a full campaign transition. Earlier runs logged transient duplicate EventSystem warnings during scene loads.
- Recheck the September build's Burst warning concerning `UnityEngine.TestRunner.dll` in the next standalone build.

## Project layout

| Location | Contents |
| --- | --- |
| `Assets/Scenes/` | Level and transition scenes |
| `Assets/LevelAssets/` | Per-level source assets and imported environment packs |
| `Assets/Resources/Level5Music/` | Streaming audio for the opening and three loops |
| `Assets/Prefabs/SceneObjects/` | Reusable scene UI, cameras and characters |
| `Assets/Input/` | Input action maps |
| `Assets/Scripts/LV5/` | Chronovar AI, attacks, hazards, and boss presentation |
| `Assets/Scripts/LV5/Atreus5.cs` | Level 5 player specialization |
| `Assets/Scripts/SuperClasses/` | Shared character behavior |
| `Assets/Animations/LV5/` | Level 5 animation controllers and clips |
| `Assets/EnemySprites/LV5/` | Chronovar sprites and attack clips |
| `Assets/Tests/PlayMode/` | Level 5 regression tests and editor test runner |
| `Tools/` | Validation and sprite-processing utilities |

When contributing Unity assets, include their `.meta` files. Keep generated builds, local editor settings, and unrelated changes out of gameplay pull requests.
