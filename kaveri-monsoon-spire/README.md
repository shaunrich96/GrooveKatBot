# Kaveri: Monsoon Spire

A side-scrolling pixel-art Metroidvania bullet-rain game.

## Protagonist

**Kaveri** — a temple dancer from the Chola coast with brown skin, pink hair, and blue Jasmine-like silks with a gold belt. She wields her ancestral Veena-Blade and monsoon chants.

## Story

The Drought Asura choked the celestial monsoon behind nine gates atop the Spire of Nine Skies. Kaveri ascends the spire to restore the rain. A major boss guards every third level; the final boss waits at the Eclipse Core.

## Features

- **10 levels** in an extensible level registry (bosses auto every 3rd level, final boss on the last). Easy to add more levels later.
- **Procedural generation** per run: floors, pits, platforms, breakable walls, secret alcoves, chests, pots, exit doors.
- **Boss every 3 levels** (levels 3/6/9 + final), each with distinct phases and bullet patterns. Clearing a boss permanently unlocks the next gate.
- **Bullet-rain combat**: player projectiles + enemy aimed/radial/burst/spiral patterns, knockback, invulnerability frames, pit death.
- **Roguelike replay**: per-run ephemeral powerups (rapid fire, spread, damage, shield, speed, heal), raindrop currency banked on death, randomized layouts/enemy placement, ~30% hidden Monsoon Sanctum bonus levels after clears.
- **Weapon arsenal (5 playstyles)**: Veena Blade (balanced melee), Thunder Bow (piercing sniper), Monsoon Gourd (spread crowd control), Temple Bell (heavy knockback), Lotus Shuriken (fast dual throws). Unlock via skill tree; switch with 1–5.
- **Persistent skill tree** (12 nodes, localStorage): damage, fire rate, max HP, move speed, piercing, spread, shield, weapon unlocks, Archmage — persists between runs.
- **Hidden treasures & bonus levels**: breakable walls hide chests; hidden Monsoon Sanctum bonus levels appear now and then.
- **Music & audio**: Web Audio chiptune synth, per-level theme, SFX.

## Controls

- Arrows / WASD — Move
- Space / W — Jump
- Z — Shoot
- X — Dash
- 1–5 — Switch weapon
- S — Skill tree (from hub)
- Esc — Pause

## Play

Open `kaveri-monsoon-spire/index.html` directly in any modern browser. All art and audio are generated in-code — no external assets required.

Or serve locally:

```bash
cd kaveri-monsoon-spire
python -m http.server 8000
# open http://localhost:8000
```

## Project layout

```
kaveri-monsoon-spire/
├── index.html      # Single-file game (all art + audio generated in-code)
├── package.json    # Project metadata
└── README.md       # This file
```

## License

MIT
