# Monkey Jungle Adventure - Stage 2 (Player, Animation, Camera, Health)

Copy the `Assets` folder into your Unity 2022.3.62f3 project, then open `Assets/Scenes/PlayGround.unity` and press Play.
Works with the old Input Manager and with the new Input System package (GameInput.cs picks whichever is active).

## Controls
| Key | Action |
|---|---|
| A / Left Arrow, D / Right Arrow | Move |
| Space | Jump (press again in the air = double jump). Release early = short hop |
| Gamepad | left stick / d-pad + South button |

## What is inside
| Path | What |
|---|---|
| `Scripts/Player/MonkeyController.cs` | movement, jump, double jump, coyote time, jump buffer, smooth flip, Bounce() and Knockback() for later platforms/enemies |
| `Scripts/Player/GroundChecker.cs` | ground detection (circle at the feet, ignores own colliders, no layers needed) |
| `Scripts/Player/HealthSystem.cs` | health, lives, damage flicker, invincibility, checkpoint respawn, pit death, Game Over events |
| `Scripts/Player/MonkeyAnimationController.cs` | feeds the Animator; PlayCollect() and PlayVictory() are called by other systems |
| `Scripts/Utilities/CameraFollow2D.cs` | smooth follow, look-ahead, level bounds, Shake() |
| `Scripts/Utilities/GameInput.cs` | input for both input systems |
| `Animations/Monkey/` | 10 clips + `MonkeyAnimator.controller` (all states and transitions) |
| `Prefabs/Player/Monkey.prefab` | ready player: Rigidbody2D, capsule collider, all scripts, Visual + GroundCheck children, tag Player |
| `Scenes/PlayGround.unity` | test level: ground, platforms, a pit with a stepping stone that needs the double jump |
| `Art/` | monkey sprites (stage 1) and a white square for blocks |

## Tuning (select the Monkey prefab)
- **MonkeyController:** Move Speed, Jump Force, Double Jump Force, Max Jumps, Coyote Time, Gravity values.
- **HealthSystem:** Max Health, Starting Lives, Invincibility Time, Kill Y (height that counts as falling in a pit).
- **CameraFollow2D:** Offset, Smooth Time, Use Bounds + Min/Max Bounds (yellow box in Scene view).

## Hooking things up (used by the next stages)
- Hazard: `health.TakeDamage(1, hazardPosition)` or `health.Kill()`.
- Checkpoint: `health.SetCheckpoint(position)`.
- Banana picked up: `animationController.PlayCollect()`.
- Level finished: `animationController.PlayVictory()`.
- Bounce pad: `controller.Bounce(force)`.
- UI listens to `HealthSystem.OnHealthChanged / OnLivesChanged / OnGameOver`.

## Notes
- The monkey faces right in the art; the controller flips the `Visual` child (not the root) so colliders stay stable.
- Moving platforms (stage 3) will carry the monkey by parenting it to the platform, because the monkey's physics material has zero friction.
- Everything here was written without running Unity. The C# scripts were compile-checked against a stub of the Unity API; the scene, prefab, clips and controller were generated as Unity YAML and validated as YAML only. If Unity shows an import error, send me the Console text.
