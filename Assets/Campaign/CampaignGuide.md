# Alien Shooter • Campaign greybox

Open `Assets/Campaign/Scenes/Boot.unity` and press Play. Each numbered scene also works independently. The original SampleScene and project build list are separate. For a Windows build use **Tools → Alien Shooter → Build Windows Campaign**, targeting an empty output folder.

Clear all waves and enter the green gate. The screen edge label points toward the nearest live enemy or unlocked exit. The recovery interval between groups is 2.5 seconds. Press **F5** to restart a stage with full health, or **Enter** after defeat to retry. Enter after victory begins another run.

| Area | Size | Waves | Exit (X,Y) |
|---|---|---|---|
| Landing Zone | 30×18 | 2 / 3 / 4 | 15,16 |
| Storage Bay | 34×20 | 3 / 5 / 6 | 30,18 |
| Crossroads | 32×32 | 9 / 8 / 8 / 9 (34 total) | 16,30 |
| Foundry | 26×46 | 9 / 13 / 15 / 12 / 14 (63 total) | 13,44 |
| Hive Spine | 60×22 | 9 / 17 / 9 / 19 / 15 / 21 (90 total) | 58,12 |
| Core | 52×40 | 1 boss (2400 max health) | Defeat the boss |

Health and armor transfer at each gate. From Map 4 onward, each weapon's reserve resets to 200 rounds on entry; magazine capacity and weapon stats remain unchanged.

## Enemy progression

| Area | Blue | Ghost | Imp | Spider | Beholder | Special enemies |
|---|---:|---:|---:|---:|---:|---|
| Landing Zone | 9 | 0 | 0 | 0 | 0 | — |
| Storage Bay | 8 | 3 | 3 | 0 | 0 | — |
| Crossroads | 13 | 6 | 7 | 4 | 0 | Sporeback 1, Waxcap 2, SiltBloom 1 |
| Foundry | 22 | 10 | 15 | 6 | 6 | Sporeback 2, Waxcap 2 |
| Hive Spine | 25 | 14 | 17 | 14 | 13 | Sporeback 3, Waxcap 3, SiltBloom 1 |

Storage Bay introduces the slower, low-health Ghost before the first fast Imp in wave 2. Crossroads uses one Spider per wave: it matches player speed, so prioritize it before circling the hub. Foundry's Beholders appear in waves 2, 3 and 5. Wave 4 gives a break from heavy enemies before the final chamber. Hive Spine's waves 4 and 6 each contain three Spiders and three Beholders.

Crossroads, Foundry and Hive Spine now deploy about 1.5× as many enemies in each wave as before: 34, 63 and 90 spawn markers respectively. Their existing waves and the Core's single-boss encounter are preserved. The Core boss's maximum health is 2400 (three times its previous 800).

## Editing

- `Assets/Prefabs/Player.prefab` is shared by SampleScene and all six playable areas. Edit the prefab directly for shared changes. Scene instances keep their own spawn position and HUD references; Foundry, Hive Spine and Core also override reserve ammo. Avoid applying these scene-specific overrides to the prefab.

- The named stage root holds `StageController` and `EnemyWaveDirector`. Expand its wave groups to move spawn markers. Each marker specifies its own **wave number** and **enemy prefab**. The hierarchy names are organizational.
- A wave deploys up to the peak simultaneously. Interval applies only to overflow or delayed spawns. A blocked marker can use a nearby safe marker. Keep centers at least 7 units from entry, 2 apart and 0.8 clear of solids. The director replaces random spawning for these scenes.
- Regular markers use the animated `Assets/Prefabs/Enemy_*.prefab` assets. All five use straight-line melee AI. Some groups require moving toward distant enemies or walking around cover to draw them out.
- The Core contains a large melee placeholder at (26,30). The player starts at (26,9). No custom boss attacks, summons, or pathfinding are included.
- Landing Zone uses `Assets/Campaign/Outpost` prefabs. Fortifications and cargo provide solid cover; helipad markings, beacons, ground details and scenery beyond the fence are decorative. Fuel drums do not explode. Contact shadows move with the solid props.
- Storage Bay now uses tiled cargo-bay bulkheads and crate faces instead of the flat placeholder faces. Cargo stacks and storage racks use solid, non-triggering `BoxCollider2D` components; drains and floor marks remain decorative.
- Crossroads uses laboratory bulkheads and equipment faces. Containment pods and research consoles are solid physical obstacles; diagnostic rails, beacons and floor markings remain decorative.
- Foundry uses tiled, hot-metal bulkhead and cover faces with furnaces, vents, drains and pipe dressing. Hive Spine uses tiled chitin panels, tendrils, infested floor patches and decorative brood eggs. The Core uses tiled relic panels around the crystal and rune decorations. Existing wall/cover colliders and boss-room spawn are unchanged.
- In the other scenes, Deck objects are visual only. Static geometry uses solid BoxCollider2D objects with separate face and rim sprites. Move the face and rim with the collider when adjusting cover.
- Removed the numbered area-sign props from Storage Bay through the Core; stage titles remain in the HUD.
