# Alien Shooter • Campaign greybox

Open `Assets/Scenes/MainMenu.unity` and press Play to see the start menu; choose **START GAME** to begin the campaign. For direct stage testing, open `Assets/Campaign/Scenes/Boot.unity` or a numbered scene. The Windows campaign build also starts at the main menu; create it with **Tools → Alien Shooter → Build Windows Campaign**, targeting an empty output folder.

Clear all waves and enter the green gate. After the waves are cleared, the screen edge marker points toward the exit; no hostile-direction markers are shown. The recovery interval between groups is 2.5 seconds. Press **F5** to restart a stage with full health, or **Enter** after defeat to retry. Enter after victory begins another run.

| Area | Size | Waves | Exit (X,Y) |
|---|---|---|---|
| Landing Zone | 30×18 | 4 / 5 / 6 (15 total) | 15,16 |
| Storage Bay | 34×20 | 6 / 8 / 9 (23 total) | 30,18 |
| Crossroads | 32×32 | 12 / 11 / 11 / 12 (46 total) | 16,30 |
| Foundry | 26×46 | 9 / 13 / 15 / 12 / 14 (63 total) | 13,44 |
| Hive Spine | 60×22 | 9 / 17 / 9 / 19 / 15 / 21 (90 total) | 58,12 |
| Core | 52×40 | 1 boss (8000 max health) | Defeat the boss |

Health and armor transfer at each gate. From Map 4 onward, each weapon's reserve resets to 200 rounds on entry; magazine capacity and weapon stats remain unchanged.

## Enemy progression

The table shows authored marker counts. Supplemental enemies on Maps 2–3 copy a type already assigned to that wave, so the exact type totals vary per run.

| Area | Blue | Ghost | Imp | Spider | Beholder | Special enemies |
|---|---:|---:|---:|---:|---:|---|
| Landing Zone | 15 | 0 | 0 | 0 | 0 | — |
| Storage Bay | 8 | 3 | 3 | 0 | 0 | — |
| Crossroads | 13 | 6 | 7 | 4 | 0 | Sporeback 1, Waxcap 2, SiltBloom 1 |
| Foundry | 22 | 10 | 15 | 6 | 6 | Sporeback 2, Waxcap 2 |
| Hive Spine | 25 | 14 | 17 | 14 | 13 | Sporeback 3, Waxcap 3, SiltBloom 1 |

Storage Bay introduces the slower, low-health Ghost before the first fast Imp in wave 2. Crossroads uses one Spider per wave: it matches player speed, so prioritize it before circling the hub. Foundry's Beholders appear in waves 2, 3 and 5. Wave 4 gives a break from heavy enemies before the final chamber. Hive Spine's waves 4 and 6 each contain three Spiders and three Beholders.

Maps 1–3 now add 2, 3 and 3 extra enemies to every wave respectively, bringing their totals to 15, 23 and 46. Spawn peaks for Maps 1–5 are now 6, 8, 8, 9 and 11 enemies. The Core remains a single-boss encounter; its boss has 8000 health, moves at 5 units/second, dashes after its fireball volley, and only starts the five-ring fireball attack when the player is at least 9 units away.

## Editing

- `Assets/Prefabs/Player.prefab` is shared by SampleScene and all six playable areas. Edit the prefab directly for shared changes. Scene instances keep their own spawn position and HUD references; Foundry, Hive Spine and Core also override reserve ammo. Avoid applying these scene-specific overrides to the prefab.

- The named stage root holds `StageController` and `EnemyWaveDirector`. Expand its wave groups to move spawn markers. Each marker specifies its own **wave number** and **enemy prefab**. The hierarchy names are organizational.
- A wave deploys up to the peak simultaneously. Interval applies only to overflow or delayed spawns. Maps 1–3 also add a few extra enemies at runtime near clear marker positions. The director replaces random spawning for these scenes.
- Regular markers use the animated `Assets/Prefabs/Enemy_*.prefab` assets. Their melee AI can route around solid cover.
- The Core boss at (26,30) has 8000 health, moves at 6 units/second, dashes into the player every 3 seconds when in range after its fireball volley, and emits five rotating rings of eight runtime fireballs every 5 seconds only at long range. It uses the `boss_demon_slime_FREE_v1.0` art for idle, walk, cleave, hit and death animations, flipping horizontally to face left. The player starts at (26,9).
- Landing Zone uses `Assets/Campaign/Outpost` prefabs. Fortifications and cargo provide solid cover; helipad markings, beacons, ground details and scenery beyond the fence are decorative. Fuel drums do not explode. Contact shadows move with the solid props.
- Storage Bay now uses tiled cargo-bay bulkheads and crate faces instead of the flat placeholder faces. Cargo stacks and storage racks use solid, non-triggering `BoxCollider2D` components; drains and floor marks remain decorative.
- Crossroads uses laboratory bulkheads and equipment faces. Containment pods and research consoles are solid physical obstacles; diagnostic rails, beacons and floor markings remain decorative.
- Foundry uses tiled, hot-metal bulkhead and cover faces with furnaces, vents, drains and pipe dressing. Hive Spine uses tiled chitin panels, tendrils, infested floor patches and decorative brood eggs. The Core uses tiled relic panels around the crystal and rune decorations. Existing wall/cover colliders and boss-room spawn are unchanged.
- In the other scenes, Deck objects are visual only. Static geometry uses solid BoxCollider2D objects with separate face and rim sprites. Move the face and rim with the collider when adjusting cover.
- Removed the numbered area-sign props from Storage Bay through the Core; stage titles remain in the HUD.
