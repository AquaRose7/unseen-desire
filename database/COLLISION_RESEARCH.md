# Field collision / walkable geometry — research (2026-09-19, static, fork session)

For the pathfinder (Haru's goal: guided self-walking). Nothing here touched the mod or the game.
Tools written: `database\tools\gfs_collision.py` (extractor), `database\tools\walkgrid.py`
(top-down walk grid + flood fill + ASCII map).

## 1. Where collision lives

**There is no separate collision file.** A field's collision is a set of meshes INSIDE its
field model `MODEL\FIELD_TEX\Fmmm_nnn_0.GFS`, under a node carrying the user property
**`fldCollisObj` (int 1)** — "atari" = hit. Survey of all 752 field models:

- 696 contain `fldCollisObj`; **694 in the `_0` file** (one each in `_1` / `_2`); all 696 parse.
- 58 fields have none (event rooms, `F012_0xx`, `F013_0xx`… — not walkable or share another's).
- The marked node is named `atari` (256 files), `atari_root` (205), `Dm_atari` (64),
  `Dummy_atari` (51), `AtariDummy`, `Atari`, `root_atari`, `Dm_atari120`… — **find it by the
  property, never by name.** Two layouts:
  - a mesh-less ROOT with the property and child mesh nodes (`atari_root/atari`, `/atari2`);
  - the property directly on the node that owns the mesh (`F001_001`).
- One model covers the WHOLE field, all divisions: Leblanc `atari` = café (div 0), `atari2` =
  attic (div 1); Shujin `F002_002` holds three floors in one mesh (flat faces at y = 0, 360,
  720 — div 1 = 2F = y 360). **Divisions are separated by position/height, not by file.**

Ruled out as collision (small fixed tables, no geometry): `FIELD\HIT\*.HTB` (hit definitions,
RE_FINDINGS §21), `FIELD\SHT\*.SHT`, `FIELD\OBJECT_TABLE\*.POL`, `FIELD\OBJECT\*.OBL`,
`FIELD\DATA\*.PCD` / `.FPA` / `.CMR` (all 100–1,600 bytes for Leblanc). `cam_hit*` nodes in the
same GFS (`fldFixCmrHit*` properties) are CAMERA collision, not the player's.

## 2. Format, as far as decoded (GFD v0x01105100, big-endian)

The extractor does NOT parse the whole GFS; it locates the marked node and parses the node
subtree from there.

```
string  = u16 length, bytes, u32 hash (hash only when length > 0)
node    = string name, vec3 translation, quat rotation (x,y,z,w), vec3 scale,
          u32 attachmentCount, attachments…, u8 hasProperties, [u32 count, properties…],
          f32, u32 childCount, children… (recursive)
attach  = u32 type (4 = mesh; only meshes occur under the collision node), payload
mesh    = u32 flags, u32 vertexAttributeFlags, [flags&4: u32 triangleCount, u16 indexType(1=u16)],
          u32 vertexCount, u32, vertices…, triangles (3 × u16), [flags&2: string material],
          [flags&8: 6 f32 bbox], [flags&16: 4 f32 bsphere], [flags&0x1000: 2 f32]
vertex  = position 3f (attr 0x2), normal 3f (0x10), … (collision meshes: 0x12 = pos + normal, 24 bytes)
property= u32 type (1 int, 2 float…), string name, u32 size, value
```

- Collision meshes use flags `0x8000001E`, attrs `0x12`, material `gfdDefaultMat0`.
- `atari_root` carries rotation (-0.7071, 0, 0, 0.7071) = -90° about X (Z-up authoring → Y-up
  world); children carry small translations. The extractor composes TRS down the subtree.
  ⚠ For the mesh-owning layout the ANCESTORS are not read (identity assumed). It checked out on
  `F001_001` (collision bounds x 5744..12524, y 1337..2520, z -8133..-1576 contain that field's
  FBN trigger at (7061, 1611, -5455)) and on 32 of 34 fields that have triggers to test
  (exceptions `F005_001` 10/81, `F012_029` 2/3 — unexamined). Verify a field against one live
  player position before trusting it.

## 3. Evidence against Haru's live positions

`python gfs_collision.py <GFS> --test x,z …` — every ground-truth point lies on a FLAT collision
triangle at the right height:

| field | points | result |
|---|---|---|
| Leblanc 3_2 div 0 | (-92.7,757.2) (53.8,817.7) (-106.1,621.8) (-161,-173.4) (121.4,445.3) (-64.5,236.8) | all on `atari`, flat, y≈0 |
| Leblanc attic div 1 | (158.7,-1062.6) (203.7,-895.5) (266.1,-1489.7) | all on `atari2`, flat, y 0–4 |
| Shujin 2_2 div 1 | (210.8,343.2) (-86.6,254.9) (104.4,-80.9) (298.8,343.2) | all on `atari`, flat faces at y 360 (also 0 and 720 = other floors) |
| 10_3 | (-1.6,770.2) (0.9,813.4) | on `atari`, flat, y≈0 |

Walk grid (`walkgrid.py`, 20–25 cm cells; floor = flat triangle within 30 of the floor height;
blocked = any triangle spanning floor+15..floor+160; 4-neighbour flood from a known point):

- Leblanc café: the map is recognisably the room (long room, counter island, booths, stairs
  top-left). ⚠ **Doorways are OPEN in the collision mesh** — the floor is one big quad
  (±614 × 1472) and the flood leaks outside through the front door and the stairs. Sealing them
  with the two FBN EXIT trigger shapes (Entryway line z=862, Attic box) closes it:
  **24.9 m² reachable, not touching the grid edge, all six points reachable.**
- Attic: closed as is, 38.8 m², all three points reachable.
- Shujin 2F (floorY 360, all three meshes `atari`, `atari_01`, `atari_pillar`): closed,
  432 m², all four points reachable.

## 4. Unknown / open

- ✅ **SOLVED 2026-09-28 (RE_FINDINGS §57a, `NAVIGATION_PREP.md` §1):** a Metaverse field is assembled from room models
  listed in `FIELD\MAP\Dmmm_nnn.MAP` (model, grid position, quarter turns); D151_001 = F051_010, as guessed below.
  Nine room models (F057_…) and the overworld's F005_001 lie on their side in the shipped walk maps (ancestor turn).
- **Metaverse model mapping** (the original note). Runtime field 151_001 has `FIELD\DATA\F151_001_00.FBN` but NO
  `F151_*` model; Palace models are `F051_0xx_0.GFS` (major − 100, a different minor scheme:
  000, 010, 020, 021, 030…). Haru's 151_1 positions (265,0,-590), (954,0,-2939.7),
  (-1759,300,-3176.7) all sit on flat floor in `F051_010` (and its variant `F051_051`), so
  151_001 → 051_010 is likely, but the table that maps them was not found (`FIELD\DATA\*.PCD`
  / `.FPA`, or an FTD, are the places to look; the `F151_001_NNN.PCD` files are per-"pos").
  Mementos is procedural (`FLDATDNG*` tables) — tiles, not one model. Haru's expectation that
  the Metaverse needs its own answer is right.
- Dynamic blockers are not in the mesh: doors that open, NPCs, story barricades, furniture
  that appears with a flag (the attic's cleaning stages). Objects placed via `.OBL` / `.POL`
  may carry their own collision (`fldCollisObj` also appears in object models?) — not checked.
- Which mesh triangles are "walkable floor" vs "low obstacle" is inferred by height here;
  the mesh has no per-face attribute. Stairs/ramps (attic y -59..120) need a slope rule rather
  than a single floor height.
- The 2 survey exceptions and the 58 fields without collision were not examined.
- The player's collision radius, measured 2026-10-28: pressed against a wall Joker's centre stays 40 – 45 cm off it (559 of
  707 "[Bump] ... a wall" log lines). The auto walk's rail ignores it — a stop 12 cm from a wall put Joker through the wall
  (151_7), so `WalkMap.SafeStop` keeps the walk's last stop 50 cm off.

## 5. Recommendation

**Precompute offline, ship small grids.** Parsing a 1–5 MB GFS and rasterising is ~0.1–2 s of
Python per field; the result (a bit grid per division at 20–25 cm, plus origin/cell size/floor
height) is a few KB. Build all ~700 once with `gfs_collision.py` + a batch `walkgrid`, bundle
them with the mod (also removes the dev dependency on `D:\P5R_Extracted`), and do A* at runtime
on a worker thread (grids are ≤ ~300×300 cells — milliseconds). Per division: pick floor faces
near the division's height (take it from the division's FBN entrances' Y), seal with that
division's FBN exit triggers, inflate by the player radius, flood from an entrance position to
drop unreachable pockets.

Runtime alternative (not recommended first): the loaded model is in memory as the same node
tree (the game resolves `fldCollisObj` at load and keeps a collision object list —
`fldCollisObj` / `FLD_OBJ_MODEL_COLLIS` / `FLD_UNIT_SET_COLLIS` are the code leads), and
`FLD_CHECK_RAY_HIT(a, b)` exists as a builtin. A live ray/segment test would include dynamic
blockers the file cannot know, so it is the right SECOND layer (validate the next path segment,
detect a closed door), but hunting the in-memory structure costs play sessions, while the
on-disk route is already verified against every live position we have.
