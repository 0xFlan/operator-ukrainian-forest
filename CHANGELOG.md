# Changelog

## Map package 0.3.25 / companion 0.4.23 / framework 0.3.33 — 2026-08-31

- Rebuild and load-verify the dependency and streamed-scene bundles with 240
  deterministic, terrain-grounded enemy candidates and a private 10..60 PVE
  range. Sixty is the package maximum; the framework does not alter Tier 1 or
  any vanilla operation range.
- Keep the companion exact-scene and validation-only. Modded Operations alone
  owns protocol-v6 peer agreement, game modes, one-shot owner-local placement,
  native AI spawning, completion, Restart, and teardown.
- Keep PVE and PVP insertion sets mode-isolated. PVP retains a 12-player cap
  with six accepted markers per team and zero PVE AI.
- Preserve OPERATOR/Mirror ownership of movement, bullets, hits, damage,
  animation, death, PVP scoring, and respawn; no Forest-specific replication
  path is added.
- Pass the repository audit, standalone readiness checks, both zero-warning
  loader builds, exact runtime-pair audit, package/bundle closure, archive
  entry verification, and live-folder byte verification. Separate-PC PVE and
  PVP acceptance remains pending.
- Pin BepInEx companion SHA-256
  `26C2F8E68036D5FBB3446B5B370DEA8744FB11A18466B7B47D288BBA8F9B413C`
  and MelonLoader companion SHA-256
  `8AE6BCD8D2E9359D1C628B01589F54C93C9A05E49063847F2F6A04DB06ECC559`.

## Map package 0.3.23 / framework 0.3.30 lifecycle hotfix

- Rebuild both Unity bundles from the current source with 240 deterministic,
  terrain-grounded PVE enemy candidates and a selectable 10..100 range.
- Enforce at least 2 m planar spacing in authoring; the emitted scene contract
  records 2.485 m minimum spacing and keeps player spawns on the north side and
  enemy spawns on the south side.
- Pass the emitted terrain and standalone-scene contracts with 240 PVE enemy
  markers, the native TerrainCollider, the locked extraction trigger, and all
  authored spawn sets.
- Record dependency bundle `631340591` bytes / SHA-256
  `64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0`.
- Record scene bundle `17633893` bytes / SHA-256
  `04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98`.
- Require installation under the canonical `OPERATOR/OperatorMods` package
  root. Duplicate copies under `BepInEx/OperatorMods` are unsupported because
  duplicate operation IDs make map discovery and loading ambiguous.

## Companion 0.4.20 / framework 0.3.30 source candidate

- Build isolated BepInEx and MelonLoader companions against Modded Operations
  `0.3.30` and bundled Operator Mod API `0.2.0-alpha.7`.
- Make the exact framework generation the single runtime owner. The companion
  validates Forest world/render/collision/navigation/markers and bypasses its
  legacy player, raid, PVE, and spawn path so it cannot duplicate framework
  networking or actors.
- Keep the private modded-PVE enemy selector at the package-certified 10..100
  range with 240 deterministic terrain-grounded candidates. Do not modify
  Tier 1, vanilla operation arrays/ranges, or PVP.
- Pass `8/8` readiness regressions, repository audit, and both zero-warning
  loader builds. Paired host/remote PVE and exact-100 performance/completion/
  Restart/teardown remain live release gates.
- Freeze BepInEx at 328,704 bytes / SHA-256
  `EEDE7742D63FAF46E3ED08CDA9836D3BCCC85C2F282D34E68C22989B6531F8DA`
  and MelonLoader at 329,216 bytes / SHA-256
  `DE340A33CA32EC7333DB842747853CCF9552BB8C85168FFFD7B4E1842472761E`.

## Map package 0.3.21 and companion 0.4.19

- Move `PVE_ExfilZone_00` to the northern Team 1/PVE insertion area. Its root
  is `(0, HeightAtExterior(0,7)+0.03, 7)` and the emitted scene position is
  `(0.000,0.112,7.000)`.
- Preserve the exact current-build `level16` trigger center
  `(1.3259258,2.066852,1.6703243)` and size
  `(25.236944,7.376298,15.531027)`. The trigger covers the primary `z=7` and
  backup `z=12` player insertion groups and remains inside the playable wall.
- Keep the extraction marker inactive and data-only in the scene bundle. The
  required Modded Operations `0.3.22` framework creates the shipped
  `RaidManager`, `ExfilZone`, native 15-second timer, success flow, and exact
  current-build ATAK marker.
- Use `HeightAtExterior` for the extraction, all 32 ordinary enemy markers,
  and all four HVT markers so every marker matches the reconstructed live
  TerrainData and TerrainCollider surface.
- Inset the runtime recast graph to `66 m` by `136 m`. This keeps nearest-node
  snapping inside the existing two-meter playable-wall clearance.
- Verify all 36 enemy/HVT markers as grounded, contained, and walkable. Verify
  the complete extraction BoxCollider as contained.
- Record dependency bundle `630326573` bytes / SHA-256
  `b58bf6c4e4bc7ddf4ad753f7496e3ca9a116c2aeb685428faeb8a83cc0c465a1`.
- Record scene bundle `17613729` bytes / SHA-256
  `0e67bee91488c9f66f28454d15a177d0eda2debf6a7944c625932b334f1712a8`.
- Accept the release-version native lifecycle through all enemies dead,
  extraction unlock, ATAK activation, physical occupancy, Mission Successful,
  and direct player confirmation of the insertion-area exfil.

## Map package 0.3.19 and companion 0.4.17

- Upgrade the manifest to schema version 2 and require Modded Operations
  `0.3.20` with Operator Mod API `0.2.0-alpha.3`.
- Add the PVE-only `dense-forest-balanced-v1` profile: 45 m detection range,
  90-degree FOV, native-prefab maximum effective range, 38 m native wander,
  communications enabled, and counter-suppression disabled.
- Derive the values from the exact 70 by 140 m playable volume and measured
  player-to-enemy marker gaps. The nearest solo gap is 78.87 m and its half
  distance is 39.44 m.
- Restore every authored barberry `AI Collider` trigger on OPERATOR layer 18,
  `AI_VisionBlock`, before the Forest publishes readiness. Require exactly
  79 direct and 104 perimeter blockers, for 183 total. The 118 direct plus
  156 perimeter bush objects use a Barberry 2, Barberry 3, Juniper cycle. The
  91 Junipers do not ship the native blocker child and receive no synthetic
  replacement.
- Preserve the shipped `RaidManager.ServerSpawnAI(false)` population route,
  native AI prefab timing, weapons, projectile damage, and accuracy. Do not
  change PVP, vanilla operations, or another map package.
- Keep both Unity bundles byte-identical to package 0.3.17. The release
  changes only the manifest and managed runtime artifacts.
- Create or reuse the map-scoped `AstarPath` and require an enabled,
  co-located `Pathfinding.RVO.RVOSimulator`, matching vanilla `level16`.
- Measure native BOT V2 movement from the `AgentController` child through
  `BrainAI.agent.position`, not the stationary network-root transform.
- Accept two complete 120-second exact-package runs with 12 and 10 native
  bots, positive native delays, 12 and 9 moved bots, 4 and 4 bots moving toward
  insertion, and authored vegetation sight-obstruction evidence.
- Add exact geometry, native RVA/offset, schema, sight-layer, search-movement,
  diagnostic, and physical-acceptance documentation.

## Map package 0.3.17 and repository closure

- Rebuild both Windows bundles with Unity `6000.3.8f1` after the exact
  PVP-Woods lighting change.
- Record dependency bundle `630271199` bytes / SHA-256
  `09679986BEC2ABD40A4FE45D2D4559E645A9C30183D6D2926D0709AF18475138`.
- Record scene bundle `17598605` bytes / SHA-256
  `EDA200913A03F478C08D70C75D0CADD91D30BFAC30D37525CA8E1F5EFC40A6FE`.
- Pass the in-editor TerrainData and standalone-scene gates and the external
  bundle validator with zero errors.
- Publish the exact Unity version/package metadata, the read-only PVP Volume
  audit tool, complete authored source, an ILSpy `10.1.1.8388` snapshot of the
  296,960-byte companion DLL, and explicit placeholders for every omitted
  prefab, texture, image, LUT, and AssetBundle payload.

## Companion 0.4.15

- Decode the property table of
  `globalgamemanagers.assets` shader path ID `237`,
  `Shader Graphs/SeedMesh_Tree_Bark`.
- Stop treating `_Smoothness`, `_SmoothnessRemapMin`, and
  `_SmoothnessRemapMax` as active properties on this Shader Graph. The graph
  does not declare them.
- Apply the exact material-record controls `Vector1_DDCDCAD2` (Smoothness
  Remap), `Vector1_16F2F1E4` (AO Intensity), `Vector1_813F3AD6` (Thickness),
  `_Wetness_sm`, `_Vertex_AO_sm`, and `_cutoff`.
- Replace the 11:00 `PVP map` daylight donor with the closest installed
  vanilla wooded-map donor, `PVP Woods Warehouse` (`level11`).
- Apply its exact `Nice Sun` rotation, 30,000-lux intensity, 5,500 K colour
  temperature, bounce intensity `5`, and active Global Volume overrides.
- Reduce day bloom from `0.359` to the vanilla woods value `0.03` and day
  screen-space lens-flare intensity from `1` to `0.5`.
- Keep the 02:00 PVP-map moon, ambient, and post-processing branch separate.
- Extend the live foliage audit and the static validator for the new material
  and lighting contracts.

## Companion 0.4.14

- Compare the complete `Pine_var10` and `Pine_var11` vanilla prefab records in
  `sharedassets21.assets` instead of inferring a shader family from proxies.
- Assign `Pine_Needle` to
  `Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff`.
- Assign `pine_bark` and `Trunk_pine_var4` to
  `Shader Graphs/SeedMesh_Tree_Bark`.
- Bind the opaque normal and mask textures to the shader's exact
  `Normal_vegetation` and `mask_vegetation` properties.
- Restore the vanilla asset-type, covering-position, UV-set, sidedness,
  queue, colour, and SSR state for the two opaque slots.
- Extend the static validator so a BotD opaque fallback or generic-only
  normal/mask mapping cannot pass.
- Live testing confirmed that this version removed the white trunk and branch
  failure. It also exposed glossy highlights and an over-bright sun. The
  lighting and active smoothness controls were not yet at vanilla woods
  parity. Rejected as a release candidate.

## Companion 0.4.13

- Reject the live `0.4.12` complete-raw-state experiment and restore generic
  proxy texture destinations. Live testing later proved that the opaque BotD
  shader assignment still rendered the trunk and branches white. Rejected.
- Keep the accepted one-sixth pine grounding and family-aware oak grounding.
- Keep all later standalone, AI, PVP, restart, and teardown corrections.

## Companion 0.4.12

- Attempt to borrow exact raw pine records from the framework-owned dependency
  bundle. Live testing proved that the three records were still absent at the
  call site. The fallback path rendered all pine branches white. Rejected.

## Companion 0.4.11

- Add family-aware one-sixth grounding and broad-oak cross-slope contact.
- Live pine raw-state transfer failed and remained rejected.
