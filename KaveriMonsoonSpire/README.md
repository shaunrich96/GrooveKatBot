# Kaveri: Monsoon Spire — Unity Project

A 2D pixel-art Metroidvania bullet-rain game rebuilt in Unity.

## Story

The Drought Asura choked the celestial monsoon behind nine gates atop the Spire of Nine Skies. **Kaveri** — a temple dancer from the Chola coast with brown skin, pink hair, and blue Jasmine-like silks with a gold belt — wields her ancestral Veena-Blade and monsoon chants to climb the spire, restore the rain, and face a major boss every 3 levels.

## Features (Unity Implementation)

| Feature | Description |
|---------|-------------|
| **10 levels** | Extensible `LevelGenerator` — bosses auto every 3rd level, final boss on level 10. Add more level defs to expand past 10. |
| **Procedural rooms** | Floor, pits, platforms, breakable walls, secret alcoves with chests, pots, exit doors. Randomized per run. |
| **Boss every 3 levels** | Levels 3, 6, 9 + final boss on level 10. Distinct phases and attack patterns via `BossBase`. |
| **Bullet-rain combat** | Object-pooled bullets, enemy aimed/radial/burst patterns, player melee + ranged weapons, knockback, invuln frames. |
| **Roguelike replay** | Per-run power-ups (rapid fire, spread, damage, shield, speed, heal), raindrop currency banked on death, randomized layouts. |
| **Hidden treasures** | Breakable walls hide chests; ~30% hidden Monsoon Sanctum bonus levels after clears. |
| **Weapon arsenal (5)** | Veena Blade (melee), Thunder Bow (piercing sniper), Monsoon Gourd (spread), Temple Bell (heavy knockback), Lotus Shuriken (fast dual throws). Switch with 1–5. |
| **Persistent skill tree** | 12 nodes (damage, fire rate, max HP, move speed, piercing, spread, shield, weapon unlocks, Archmage). Persists via PlayerPrefs between runs. |
| **Chiptune audio** | `AudioManager` with SFX + music hooks. Ready for .wav/.mp3 imports. |

## Controls

| Input | Action |
|-------|--------|
| A/D or Left/Right | Move |
| Space / W | Jump |
| Z | Shoot |
| X | Dash |
| 1–5 | Switch weapon |
| S | Open skill tree (from hub) |
| Esc | Pause |

### Xbox / PlayStation Controller

| Controller Button | Action |
|-------------------|--------|
| Left Stick / D-pad | Move |
| A (Xbox) / Cross (PS) | Jump |
| B (Xbox) / Circle (PS) | Dash |
| X (Xbox) / Square (PS) | Shoot |
| Right Trigger | Shoot (alt) |
| Right Stick | Aim direction (shoot toward stick) |
| Y (Xbox) / Triangle (PS) | Open skill tree |
| Start / Options | Pause |
| D-pad Left/Right | Switch weapon |
| D-pad Up/Down | Menu navigation |
| A / Cross (in menus) | Confirm / select |
| B / Circle (in menus) | Back / secondary |

**Rumble feedback:** Jump, dash, take damage, shield block, weapon switch, enemy hit.

To enable controller support in Unity:
1. Install the **Input System package** via Package Manager (Window → Package Manager → Unity Registry → Input System).
2. Set the `InputManager.useInputSystemPackage` checkbox on the `InputManager` GameObject.
3. Create `Assets/Input/InputActions.inputactions` with the action bindings listed in `InputManager.cs`, or use the legacy fallback (controller buttons map to keyboard axes automatically).

Without the Input System package, the game falls back to legacy keyboard input — controllers will not be detected but keyboard play works fully.

## Project Structure

```
KaveriMonsoonSpire/
├── Assets/
│   ├── Scenes/            # Hub.unity, Level.unity, MainMenu.unity
│   ├── Scripts/
│   │   ├── Core/          # GameManager, SaveSystem, CameraController
│   │   ├── Player/        # PlayerController, PlayerStats, PowerUp
│   │   ├── Combat/        # WeaponSystem, Bullet, BulletPool
│   │   ├── Enemies/       # EnemyBase, EnemyAI, BossBase
│   │   ├── Level/         # LevelGenerator, ItemSpawner, LevelLoader
│   │   ├── UI/            # UIManager, SkillTreeUI
│   │   └── Audio/         # AudioManager
│   ├── Sprites/           # Import pixel art here (Filter Mode: Point)
│   ├── Audio/             # SFX and music .wav/.mp3
│   ├── Prefabs/           # Player, enemy, bullet, tile prefabs
│   ├── Materials/         # Pixel-unlit materials
│   ├── Shaders/           # Pixel-perfect shaders
│   └── Fonts/             # Bitmap fonts
├── ProjectSettings/       # Unity project settings (auto-generated)
└── README.md
```

## Setup Instructions

### 1. Create the Unity Project
1. Open Unity Hub → **New Project** → 2D (Core or URP).
2. Name it `KaveriMonsoonSpire`.
3. Copy the `Assets/Scripts/` folder from this repo into your new project's `Assets/`.
4. Copy `Assets/Sprites/`, `Assets/Audio/`, etc. as you create art assets.

### 2. Pixel Art Import Settings (Critical)
For every sprite texture imported into `Assets/Sprites/`:
- **Texture Type:** Sprite (2D and UI)
- **Sprite Mode:** Single
- **Pixels Per Unit:** 16
- **Filter Mode:** Point (no filter)
- **Compression:** None
- **Generate Mip Maps:** Off

### 3. Camera Setup
- Main Camera: **Orthographic**, Size `5.625` (for 180px reference height at 16 PPU), or set via `CameraController`.
- Add `CameraController` component to Main Camera.
- Assign the Player as `target`.

### 4. Scenes
Create three scenes and add to Build Settings (File → Build Settings):
1. **Hub** — Temple of Prayers hub with "Enter Spire" and "Skill Tree" buttons.
2. **Level** — Contains `LevelGenerator`, `LevelLoader`, `CameraController`, `GameManager`, `SaveSystem`, `AudioManager`, `UIManager`, `BulletPool`.
3. **MainMenu** — Or combine Hub and MainMenu into one scene.

### 5. Singleton GameObjects
Add these as empty GameObjects in your Level scene and attach the matching script:
- `GameManager` → `GameManager.cs`
- `SaveSystem` → `SaveSystem.cs`
- `AudioManager` → `AudioManager.cs`
- `BulletPool` → `BulletPool.cs` (assign a bullet prefab)
- `UIManager` → `UIManager.cs` (assign panels, buttons, text)
- `CameraController` → `CameraController.cs`

### 6. Player Prefab
Create a Player prefab with:
- `SpriteRenderer` (Kaveri pixel sprite)
- `Rigidbody2D` (Gravity Scale 1, Freeze Rotation Z)
- `Collider2D` (BoxCollider2D)
- `PlayerController` (assign `PlayerStats`, ground check transform)
- `WeaponSystem` (assign `firePoint` transform)

### 7. Skill Tree
- Create a Canvas with panels for each skill node.
- Assign `nodeButtonPrefab` and `nodeContainer` on `SkillTreeUI`.
- Buttons call `BuySkill(index)` via the `SkillTreeUI` component.

## Extending the Game

### Add More Levels
Edit `LevelGenerator.cs` — increase `chunks`, add new `LevelConfig` definitions, or add new level scenes to `Build Settings`. Bosses auto-trigger every 3rd level via `(index + 1) % 3 == 0`.

### Add New Weapons
1. Add a new entry to the `WeaponType` enum.
2. Add a new `WeaponData` in `WeaponSystem.SetupDefaultWeapons()`.
3. Add a skill node to unlock it in `SkillTreeUI.SetupDefaultSkills()`.
4. Handle firing in `WeaponSystem.TryShoot()`.

### Add New Enemy Types
1. Add to `EnemyType` enum.
2. Add a behavior case in `EnemyAI.RunBehavior()`.
3. Create a prefab with `EnemyBase` + `EnemyAI` + a bullet prefab reference.

## Audio

Drop `.wav` or `.mp3` files into `Assets/Audio/` and assign them to the `AudioManager` inspector fields:
- shoot, shoot2, jump, dash, hit, enemyHit, die, coin, powerUp, chestOpen, bossAlert

Music tracks can be assigned via `AudioManager.PlayMusic(clip)`.

## License

MIT
