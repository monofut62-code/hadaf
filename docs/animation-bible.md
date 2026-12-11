# Animation Bible

Version 0.1 · Last reviewed 2026-12-11

**Skeleton** (B-008, M2 P0). This document sets the rules that animation work must follow from M2 on. The numbers marked *starting target* are tuned and re-documented in M4 (Master Prompt §7D).

## 1. Principles

1. **The simulation owns position.** Players move by the attribute-driven locomotion in `Hadaf.Simulation`. Animation follows the simulated root and never moves a player by itself (GDD §9: Foundation = blend spaces with contact-frame alignment).
2. **Ball contact is a simulation event.** The simulation decides when and how the ball is struck. Animation picks a clip whose contact frame lands on that tick, and warps to meet the ball.
3. **Deterministic match, cosmetic animation.** Animation state is never part of the state hash. Replays re-simulate, then re-animate.

## 2. Skeleton

- One humanoid rig for all outfield players and goalkeepers. Unity Humanoid avatar, so clips can be retargeted.
- Units are metres. Y is up; the rig faces +Z in the source file. Root bone at ground level, between the feet.
- Required bones (names fixed for metadata):
  - `root`, `hips`, `spine`, `chest`, `neck`, `head`;
  - `l_upperarm`, `l_forearm`, `l_hand` and `r_upperarm`, `r_forearm`, `r_hand`;
  - `l_thigh`, `l_calf`, `l_foot`, `l_toe` and `r_thigh`, `r_calf`, `r_foot`, `r_toe`.
- Contact sockets, as child transforms:
  - `l_foot_instep`, `r_foot_instep`;
  - `l_foot_inside`, `r_foot_inside`;
  - `head_front`;
  - `chest_front`;
  - `l_hand_palm`, `r_hand_palm` (goalkeeper).
- Height variants come from scaling the rig (1.65–1.95 m). The proportions are not re-rigged.

## 3. Clip metadata schema

Every action clip has a JSON sidecar, `<clip>.anim.json`, validated by a test when the first clips arrive (M2 P8 or M4):

| Field | Type | Meaning |
|---|---|---|
| `id` | string | Unique clip id, for example `pass_ground_r_jog` |
| `action` | enum | `pass`, `shot`, `cross`, `tackle_stand`, `tackle_slide`, `header`, `trap`, `throw_in`, `save_dive`, `catch`, `celebrate`, `react`, `locomotion` |
| `foot` | enum | `left`, `right`, `none` |
| `contactFrame` | int | Frame on which the contact bone meets the ball (0 if no contact) |
| `contactBone` | string | One of the contact sockets in §2 |
| `idealBallOffset` | [x, y, z] m | Ball centre relative to the root at the contact frame, in root space |
| `speedRange` | [min, max] m/s | Root speeds the clip is valid for |
| `turnRange` | [min, max] deg | Heading change the clip covers |
| `duration` | s | Clip length at speed 1 |
| `exitWindow` | [start, end] frame | Where blending out to locomotion is allowed |
| `source` | string | Origin and licence; must match `docs/asset-licence-log.md` |

## 4. Contact alignment rules

1. **Clip choice.** Choose the clip of the right action and foot that minimises the distance between `idealBallOffset` and the predicted ball position at the contact tick (`BallPredictor`), within `speedRange` and `turnRange`.
2. **Warping.** Warp root translation and rotation between the clip start and `contactFrame` so the contact bone meets the ball. Warp limits are *starting targets*: up to 0.35 m of translation and 30° of rotation. Beyond them, choose another clip or the fallback "stretch" contact.
3. **IK.** Foot planting and head look-at use IK. Goalkeeper hands use IK in M4.
4. **Partial ragdoll.** Only for falls and impacts; blend back within 0.4 s.

## 5. Quality metrics (Master Prompt §7D; starting targets)

| Metric | Target | How it is measured |
|---|---|---|
| Contact error at the contact frame | median < 5 cm, P95 < 12 cm | Distance from the contact socket to the ball surface, logged for every contact in AI-vs-AI matches |
| Foot sliding | < 2 cm per planted foot per step | Planted-foot world drift between plant and lift |
| Visible pops | none in a 20-minute recorded AI-vs-AI match | Frame review at flagged transitions (pose delta above a threshold) |

## 6. Sources, in order of preference

1. Free engine-vendor samples whose licence allows shipping.
2. CC0 motion data.
3. Our own keyframe animation in Blender.
4. Procedural motion.

Log every source in `docs/asset-licence-log.md`. No captures or likenesses of real players.

## 7. Status

| Item | Milestone |
|---|---|
| Skeleton, schema and rules (this document) | M2 P0 (done) |
| Graybox: capsules with no clips; the event log and ball prediction stand in for contact debugging | M2 |
| First clip set, sidecar validation test, contact-error logging | M4 |
