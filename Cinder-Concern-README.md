# Cinder Concern

A solo-developed third-person mech roguelite prototype in Unity 6. The project is in active development. Phase 0 is the current baseline: movement, chassis data, jump jets, and a test suite for how the mech feels.

**Status:** Phase 0 baseline, still in development.

## Requirements

- Unity 6.6 or later
- Input System package (the project's `InputSystem_Actions` asset is included)

## What Phase 0 covers

- **Movement:** `MechMotor` handles leg and torso motion, ground probing, fall recovery, and fuel management for jump jets.
- **Chassis:** Three chassis (Anvil, Driftwork, Sparrow) are defined as `ChassisData` ScriptableObjects. They are authored in Unreal-scale units and converted to meters at runtime. Swapping chassis at runtime keeps remaining jet fuel as a fraction of capacity.
- **Jump jets:** Spool-up and spool-down, fuel burn and refill, a hover ceiling, and air control.
- **Overdrive:** A placeholder ability. It temporarily tightens turning and raises top speed, with a cooldown.
- **Controls and camera:** `MechController` ties input to motion. `AimCameraRig` handles the aim camera, and `Phase0Hud` displays the state.
- **Greybox scene:** `Greybox` and `Phase0Bootstrap` set up a test environment.

## Feel self-test

`MechFeelSelfTest.Run(roster)` runs a set of numerical checks on the mech's behavior and returns a list of failures. The checks cover:

- corrective turning and aim-relative movement
- airborne behavior and torso tracking
- falling, climbing, and the hover ceiling
- landing settle
- fuel burn, refill, and swap behavior
- ice-like momentum and turn bleed
- reverse handling and the reverse gate
- jet spool-down and grounded release
- per-chassis asset values matching the runtime conversion

The test requires the Driftwork, Anvil, and Sparrow chassis assets to be present in the roster.

## Known limitations

- Overdrive is a stand-in. It is not a finished mechanic.
- The gun (`PlaceholderGun`) is a placeholder.
- The environment is greybox geometry, not final art.

## Structure

```
Assets/CinderConcern/Phase0/   Phase 0 scripts and resources
Assets/Scenes/                 Scenes
Assets/Settings/               Project settings assets
Assets/TutorialInfo/           Tutorial info assets
```
