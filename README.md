# Endless Hour

**Time shatters, survival begins.** ✨

A Unity 2D game developed by Group 1, with six levels, combat, platforming, and boss encounters.

## Getting started

1. Install **Unity 2021.3.10f1** through Unity Hub. Use the version recorded in `ProjectSettings/ProjectVersion.txt` to avoid unintended asset upgrades.
2. Clone this repository and add its root folder as a project in Unity Hub.
3. Open the project and allow Unity to import assets and resolve the packages in `Packages/manifest.json`.
4. Open `Assets/Scenes/cutscene.unity` to start from the first configured build scene, or `Assets/Scenes/LV5SceneFight.unity` to work directly on the Chronovar encounter.
5. Enter Play Mode.

MCP for Unity can be installed locally for editor automation. An MCP server is not required to play the game or run tests from Unity's Test Runner.

## Level 5 controls

| Action | Default input |
| --- | --- |
| Move | A / D |
| Run | Hold Left Shift |
| Jump | Space |
| Sword attack | Left mouse click |
| Toggle inventory | I |

Level 5 sword attacks have a recovery window and cooldown. Repeated clicks cannot restart an active swing, and each swing can damage the boss only once.

## Chronovar encounter

The Level 5 rework includes:

- One boss health pool and a decreasing health bar across all three phases of each encounter.
- A separate physics body and animated visual, preventing player contact from pushing the boss and reducing sprite scale changes.
- Updated idle and bite animation sheets, with foot anchoring and visual size stabilization.
- Explicit attack startup, damage, and recovery windows for melee attacks, flight attacks, and phase-three hazards.
- Hitstop, ground collision checks, lava warning markers, and hazard cleanup on encounter reset.
- Player attack timing, HUD layout, camera framing, and inventory input cleanup.
- Scene progression triggered by boss defeat rather than a missing boss reference.

The existing scene sequence is preserved:

```text
LV5Scene1Final → LV5SceneFight → LV5SceneFight2 → LV6Scene1
```

Each Level 5 scene starts a separate encounter with a fresh health pool. Health is shared across phases within an encounter, not across these scenes.

## Tests

In the open editor, choose **Tools → Level 5 → Run Combat Regression Tests**. Alternatively, open **Window → General → Test Runner**, select PlayMode, and run `EndlessHour.Level5.Tests`.

The suite exercises health and phase transitions, attack timing and cooldowns, damage filtering, hitstop, encounter resets, hazards, sprite alignment, camera bounds, HUD layout, and inventory EventSystem cleanup. The editor callback writes results to `Documentation/TestResults/level5-latest.xml`.

For Windows batch validation, close Unity first and run from the repository root:

```powershell
powershell -File Tools/validate-level5.ps1
```

The script defaults to the standard Unity Hub installation path for 2021.3.10f1. Supply `-UnityEditor "C:\path\to\Unity.exe"` for a different installation. Batch mode requires a valid Unity license. Each run writes a uniquely named result file and rejects failed, skipped, or incomplete suites.

### Verified on September 21, 2026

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

- Some legacy Chronovar attack sheets still differ in anatomy and perspective. Size stabilization cannot fully correct inconsistent artwork.
- Fire breath and death feedback use provisional visuals.
- Manual verification of all three phases, player death/reset, and scene transitions remains necessary before merge, along with shared Level 6 combat and inventory checks.
- The validated build reported compiler warnings in TimerScript and Level 1/3 code, an ignored unconditional `machidle_0` Animator transition, a missing script on `PlayerSpawn` in `LV6Scene2`, and a Burst warning concerning `UnityEngine.TestRunner.dll`. A successful build does not resolve these warnings.

## Project layout

| Location | Contents |
| --- | --- |
| `Assets/Scenes/` | Level and transition scenes |
| `Assets/Scripts/LV5/` | Chronovar AI, attacks, hazards, and boss presentation |
| `Assets/Atreus5.cs` | Level 5 player specialization |
| `Assets/Scripts/SuperClasses/` | Shared character behavior |
| `Assets/Animations/LV5/` | Level 5 animation controllers and clips |
| `Assets/EnemySprites/LV5/` | Chronovar sprites and attack clips |
| `Assets/Tests/PlayMode/` | Level 5 regression tests and editor test runner |
| `Tools/` | Validation and sprite-processing utilities |

When contributing Unity assets, include their `.meta` files. Keep generated builds, local editor settings, and unrelated changes out of gameplay pull requests.
