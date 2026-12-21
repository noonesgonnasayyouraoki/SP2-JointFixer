# SP2-JointFixer

Fixes joint wobble, sway, and snapping on heavy builds in SimplePlanes 2 without breaking separation, rotation, or legacy SP1 wings.

## What It Does
- **Weapons & Detachers:** Replaces the game's undamped `Free` spring joints (`positionDamper = 0`) on missiles, bombs, rockets, rocket pods, guns, and detachers/pylons with rigid damped joints, and stops `massScale="0"` parts from snapping off on spawn.
- **Rotators & Hinges:** Evens out extreme parent-to-child mass ratios across rotator joints and scales torque and damping to the attached load, so heavy turrets stop swaying without needing massive XML `damperMultiplier` values.
- **Pistons:** Boosts piston hold force and damping under load so extended pistons stop sagging and auto-breaking.
- **Leaves ControlBases & SP1 Wings Alone:** Joystick/gimbal control bases and legacy SP1 wings stay completely stock.

## Install
1. Install **BepInEx 5** for SimplePlanes 2.
2. Drop `JointFixer.dll` into `SimplePlanes 2\BepInEx\plugins\`.
3. Run the game once to generate `BepInEx\config\com.simpleplanes2.jointfixer.cfg` if you want to tweak any multipliers.
