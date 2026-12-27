# Neon Arena Shooter — Unity 6 (6000.0.24f1)

A first-person arena shooter prototype. This project targets Unity Editor **6000.0.24f1**.

## Features

- Five weapons with alternate fire, recoil, muzzle flashes and weapon-specific reload animations.
- Double jump, wall-running, slow motion, grenades and self-damage-free rocket jumping.
- Portal device with paired linked-view portals and teleportation for the player and physics objects.
- Peaceful lobby, arena entry door, three jetpack snipers, five rifle soldiers and an exit unlocked after the arena is cleared.
- Health, ammo and grenade pickups with clear world-space labels.
- Main menu, pause menu, audio and mouse sensitivity settings.

## First-person view

The weapon model stays in the lower-right part of the frame. Rifle aiming uses a small screen-space centre marker; the physical front sight is not pushed over the target. Compact hands are positioned at the weapon grip and fore-end; pistol and portal device use a one-handed pose. Each weapon has its own reload animation.

## Enemies and textures

The two supplied enemy GLBs are included with the project:

- `JetpackSniper.glb`: three jetpack snipers with slow powerful shots (30% max HP, 115 m/s) and controlled hovering/jet effects.
- `BasicSoldier.glb`: five rifle soldiers with fast weak fire (2% max HP, 38 m/s).

The supplied 2048×2048 PNG atlases are included in `Assets/Resources/Textures/Enemies/` and directly assigned to opaque `Unlit/Texture` materials. The GLBs retain their skeletons, UVs and animation data; meshes are optimized to approximately 45,000 triangles each.

## Controls

WASD move; mouse look; LMB fire; RMB alternate fire; Space jump/double jump; hold C to crouch; Shift sprint/wall-run; 1–6 select weapons; R reload; E open the safe-zone door; G grenade; T slow motion; Esc pause.

## Open the project

1. Extract the archive.
2. In Unity Hub choose **Add → Add project from disk** and select `NeonArenaShooter`.
3. Use Unity Editor **6000.0.24f1**.
4. Wait for C# compilation, GLB import and any first-run CC0 model downloads to finish in the Console.
5. Open `Assets/Scenes/Main.unity` and press Play. The Editor setup script creates the scene on first project launch if it does not exist yet.

The manifest uses glTFast 6.15.1 and enables the built-in Animation, Particle System, Physics and Audio modules.

## Validation notes

Project version, package manifest, asset presence, layer setup, C# brace/structure checks and ZIP integrity are checked. Unity Editor is not installed in the authoring environment, so actual Unity compilation, Play Mode and an executable build have not been verified. No `.exe` is included.

Startup recovery: the project includes Assets/Scenes/Main.unity with an enabled Main Camera and ArenaBootstrap. If either is removed, use Neon Arena > Repair Startup Scene and Build Settings. A runtime fallback creates the bootstrap if the active scene is missing it.
