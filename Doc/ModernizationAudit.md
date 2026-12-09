# Arcade modernization baseline

December 9, 2026 · fork baseline `49dd0331bedf5b04fd745ee224a4f47c86b8ba00`

## Unity and dependencies

The host Unity project uses Unity 2022.3.22f1 and VRChat Base and Worlds SDK 3.10.6. These match the official Unity version and latest listed VRChat SDK release at the time of this audit. The installed Worlds package includes UdonSharp and depends on TextMesh Pro 3.0.6. The arcade scripts use UdonSharp, the VRChat SDK, Unity APIs, and TMP. The host project also installs HierarchyPlus. No arcade asset or script reference to it was found.

[VRChat Unity version](https://creators.vrchat.com/sdk/upgrade/current-unity-version/) · [SDK releases](https://creators.vrchat.com/releases/)

The fork baseline matches the published upstream v2.0.4 commit. That release added fallback scoreboards and changed collision layers, fruit weights, and audio. Its notes describe forcing UdonSharp to recompile after imports as a workaround for older SDK issues. Upstream issue #3 reports choppy Melon spectating and distorted audio. The snapshot implementation accounts for the visible stepping. The audio report needs a separate reproduction.

[Upstream releases](https://github.com/MyroG/MyroP-s-Arcade-Machine/releases) · [Upstream issue #3](https://github.com/MyroG/MyroP-s-Arcade-Machine/issues/3)

## Source and serialized assets

The review covered 18 tracked C# scripts, nine prefabs, 16 materials, two render textures, and the bundled hologram shader. The asset repository has no Unity scene. Its host project contains `Assets/Scenes/VRCDefaultWorldScene.unity`, which was included in the reference scan. Both games retain local physical input through the shared joystick, pickup, and button scripts.

The serialized reference scan resolved 140 of 144 distinct non-builtin GUIDs against the host project's Assets and packages. The four unresolved GUIDs are two textures and two host-scene lighting assets. The two cabinet screen materials point to the same missing metallic/gloss texture. The HeliCave wall and background materials point to the same missing main texture. The bundled hologram shader names `HologramShaderGUI` as a custom editor, and the source tree has no matching editor class. Check current appearance and material inspectors in Unity before changing any of these settings.

There were 39 pre-existing modified files in the checkout, covering prefabs, UdonSharp program assets, and texture importer metadata. The host project has generated `Assets/SerializedUdonPrograms` referenced by the current working prefabs. Keep those generated references and existing overrides intact when reviewing changes. The project time settings set physics to 0.02 seconds per step.

## Confirmed by source inspection

| Area | Baseline behavior |
| --- | --- |
| Melon snapshots | The owner requests snapshots every 0.2 seconds during play. Each snapshot allocates three arrays, indexed by the live fruit list. Spectators snap to received poses. Merges change list indices, so indices do not reliably identify fruits between snapshots. Creation and removal both use loop bounds that shrink while looping. Spectator creation also calls a helper that adds gameplay points locally. |
| Melon lifecycle | Out-of-area deserialization skips local presentation. Re-entry only sets a flag. The finish path requests serialization without rebuilding the fruit arrays after destroying the held fruit. The ownership callback only clears the outgoing owner's held-fruit reference. |
| Score attribution | HeliCave's finish display handler calls `Insert(Networking.LocalPlayer, ...)` on both the owner and spectators. A late joiner or repeated finish snapshot can re-enter the same handler. Melon submits from its game-over path and retains a minimum score of 33. |
| Score storage | The dictionary key is the score, which overwrites a different player's equal score. The display narrows score keys to Int32 although the submission API accepts Int64. Every submitter takes ownership and serializes its view of the full dictionary. The code already calls out a simultaneous-submit race. |
| HeliCave timing | Flight integrates acceleration with frame delta, then applies the resulting displacement once per render frame. Scoring also adds round age once per render frame. Wall translation already uses delta time and wall recycling uses a distance accumulator. Cave width derives from server time since round start, while progress derives from locally accumulated active time. New-round resets and collision callbacks need runtime coverage when changing the clock. |
| Rendering | Each cabinet camera writes to a 640 × 480 single-sample render texture. Multiple copies using the same assigned texture write to the same target. The proximity trigger deactivates a game sub-prefab containing its render camera. Verify idle camera draws, audio on re-entry, and activation behavior with both stock and customized prefabs. |
| Idle CPU and memory | HeliCave's shipped cabinet spawns 38 wall objects and one pawn on first activation. During play it revisits wall scales and rotations and rebuilds HUD strings each frame. Melon allocates snapshot arrays and creates/destroys local fruits for normal gameplay and spectator updates. These are observed operations, with runtime cost still to be measured. |

The nominal Melon request rate is five per second. A 12-byte position, 16-byte rotation, and 2-byte rank give 30 bytes per fruit in the source representation, before SDK encoding or transport overhead. This is an estimate of the fields being populated. Record the actual byte count and delivery cadence in VRChat.

## Validation procedure

1. Use Unity 2022.3.22f1 with Worlds SDK 3.10.6. Run **Compile All UdonSharp Programs**, enter Play Mode, test both cabinets in ClientSim, and check missing-reference and console errors.
2. Run a local VRChat Build & Test instance with at least two clients. Exercise both games in desktop and VR, verify the joystick and buttons, submit distinct and tied scores from two cabinets at once, and compare scores and display names on both clients.
3. Join during play and after finish. Leave and re-enter the arcade during both states. Disconnect the active player and verify recovery after ownership transfer, followed by a reset and repeated play. Verify the surviving client can start a new game.
4. At 30, 60, 90, 120, and 144 FPS, apply the same HeliCave input timings and compare flight displacement, wall travel, difficulty, round duration, and score. Use 60 FPS as the original tuning reference.
5. Profile a quiet scene, the same scene with idle cabinets, and one and two active cabinets. Record frame times, GC allocations, camera draws, render texture memory, and per-object Udon bytes and sends with the VRChat network stats/debug views. Keep hardware, platform, scene, and cabinet count constant across before/after runs.
6. Once personal best persistence is implemented, leave and revisit the world with two players. Check that data is read after restoration, that scores are independent by game, and that multiple cabinets contribute to the same game's records.

## Validation results

- The static review and serialized GUID scan ran on the original checkout. Unity 2022.3.22f1 compiled the arcade programs with the installed Worlds SDK and UdonSharp in an isolated copy of the host project.
- The VRChat Worlds SDK validated and exported a local Windows world bundle containing the four test cabinets.
- The isolated ClientSim smoke test started both games, dropped the held Melon fruit, confirmed that out-of-area cabinets start inactive and HeliCave defers its pawn, and verified that two copies of the Melon prefab receive distinct render texture objects. The scene validator reported zero issues across four cabinet instances.
- Additional ClientSim checks preserved two equal runs submitted through the parameterized network entry point, reconciled a spectator sample from four fruit IDs to two, and wrote a HeliCave best of 500 to local PlayerData. The scoreboard check used one simulated client and the persistence check covered a write after restoration. Distinct-player submissions and restoration across live world visits still need testing.
- The numerical HeliCave check modeled the original and new flight and scoring formulas for one second of held input. The original result changed from 0.90625 units and 15.5 points at 30 FPS to 4.46875 units and 72.5 points at 144 FPS. Its 60 FPS result was 1.84375 units and 30.5 points. The fixed-step formula matched the 60 FPS result at 50, 60, and 100 simulation steps per second.

## Performance changes from source review

| Operation | Baseline | Modernized |
| --- | --- | --- |
| Melon array allocations at a steady fruit count | Three arrays per snapshot request | Snapshot arrays reused once sized |
| Melon snapshot fields per fruit | 30 bytes in the source representation | 34 bytes including a stable Int32 fruit ID. The nominal request interval remains 0.2 seconds. |
| HeliCave first idle frame | 38 walls and a pawn initialized by the default cabinet | Spawn deferred until first use or a nearby spectator needs the objects |
| HeliCave wall transforms during movement | Position, scale, and rotation repeatedly written for each wall | Only position changes during travel. The other transforms update when placing or recycling walls. |
| Duplicated default cabinet screens | Both cameras could write to the same assigned asset | Each cabinet gets a separate target and uses the template's resolution by default |

These counts describe the code paths and field sizes. Collect transmitted bytes, managed allocations, and CPU/GPU timings on the target VRChat platforms using the procedure above.

## Remaining validation and known limits

- The local VRChat launch was skipped because another VRChat client was already active. Run a multi-client VRChat test for simultaneous scores from distinct players, late joins, owner disconnects and transfer, persistence across visits, and desktop and VR controls. ClientSim exercised one simulated client.
- Melon recovers an abandoned run by returning the cabinet to game over so another player can start. The previous owner's live Rigidbody simulation is local to that client.
- HeliCave flight is fixed-step. Its spectator cave is reconstructed locally from the round seed, so joining in the middle of a round or after a pause can show a different wall sequence from the active player's.
- The instance scoreboard keeps up to 64 runs. Persistent mode tracks available personal bests for current players. Standard VRChat ownership and caller checks cover ordinary gameplay and score attribution. As with other client-authoritative Udon games, this is not anti-cheat.
- The texture and host-scene lighting references noted above still need inspection in Unity. The original materials and licenses are retained.
- Fruit pooling and VPM packaging were evaluated as follow-up work. The current installation path uses the supplied Unity assets with their existing GUIDs.
