# Combat review · December 14, 2026

This reviews the nine supplied findings. The Level 5 animation pass includes the Chronovar changes below. Other levels were inspected without changing their gameplay.

## High priority

1. **Confirmed in Play Mode. Hannibal cannot win through health damage.** In `LV1Scene2`, applying lethal damage through `PlayerSuperclass.TakeDamage` restored 20 HP at the same position. No active LevelManager was present. The same wiring gap exists in `lv3scene2`, but the scene review found no active attacker there. For Hannibal, restart the encounter on defeat or provide a checkpoint with an explicit boss reset. A plain teleport leaves boss health unchanged.

2. **Confirmed risk, overstated damage estimate.** `Assets/Scripts/LV1/SwordHitbox.cs` has no per-swing limit. Fifteen ticks of sustained overlap at 5 damage could deal 75. In the loaded Hannibal scene the sword and player colliders shared a center. The sword half-extents were 0.85 × 0.86, inside the solid body's 1.02 × 2.30. In a controlled 15-step contact probe at 0.02 seconds per step, the player touched Hannibal for 14 steps and the sword trigger touched him for zero. His HP went from 120 to 115. The probe used the actual scene colliders and scripted physics with movement AI disabled. It does not establish the damage of every possible swing.

3. **Confirmed body damage.** During that probe the player was facing away from Hannibal. `NewEnemyController.OnCollisionStay2D` accepts an attacking player without checking direction. Hannibal calls this inherited path. Removing it alone risks making Hannibal unhittable because of the recessed trigger. Move the sword volume in front of the player, mirror it with facing and use a single damage route with per-target swing tracking. Check Monster and Archer separately. The two guards in `LV3scene1` use `lvl3playercontroller.OnTriggerStay2D`, a separate path with per-swing tracking but no facing check.

## Medium priority

4. **Confirmed by inspection.** `Assets/Scripts/LV1/arrow.cs` destroys a shot on player contact only. Add a lifetime or arena boundary and resolve the player via its parent before dealing damage. The missing-component exception is a conditional risk. The inspected player has the component.

5. **Confirmed by inspection.** The shared attack handler used in Levels 1, 2 and 4 polls the mouse while inventory is open. Level 3 also has independent mouse handling. Share a UI blocking predicate across these entry points, while preserving each controller's input semantics and shield release.

7. **Confirmed coverage gap.** Level 5 tests cover health validation and checkpoint reset. Add separate tests for lethal damage without a manager and for one hit per swing, including body contact from behind and the next swing. The Play Mode probes above are diagnostic observations, not automated regressions.

## Cleanup and Level 5

6. **Mostly confirmed by reference search.** No scene or prefab wiring was found for `EnemyController`, `EnemyHealth`, `Archers`, `GoalPoint` or `TimerScript`. GoalPoint references TimerScript, so treat them as a pair. These five scripts remain in place. Removed the unused Chronovar dive wrapper, empty collision callback and unused midRange field including its prefab value. The tests still use GetGroundPoint and Phase3Attack1Routine.

8. **Confirmed and corrected.** Phase 3 now uses the horizontal gap for sweep selection, matching Phase 1. Actual damage still requires a hitbox overlap.

9. **Confirmed and corrected.** Chronovar's ground check now reads the collider cached in Awake. The lookup previously happened while landing or entering the final phase. No performance improvement was measured.
