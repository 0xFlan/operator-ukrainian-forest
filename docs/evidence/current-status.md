# Current evidence status

## Candidate 0.4.16 static state

Forest companion `0.4.16`, map manifest `0.3.18`, Modded Operations `0.3.19`,
and Operator Mod API `0.2.0-alpha.3` add a fixed Forest-only PVE AI profile.
The schema/API, manifest ownership, native marker writes, 70 by 140 m geometry,
spawn-distance calculations, 38 m delayed native wander, and exact activation
of all 274 authored `AI_VisionBlock` barberry triggers are `PROVEN-STATIC`.

This candidate does not change PVP, vanilla operations, another package,
weapon accuracy, bullet damage, or the two Unity bundles. It still requires a
fresh first-run and repeat-run physical behavior test. Read
[Forest PVE AI geometry, sight, and search profile](../gameplay/forest-pve-ai-geometry-and-sight.md).

The exact candidate artifacts are:

```text
OperatorUkrainianForest.dll
bytes=297472
sha256=1B93F389137EEB003A37FF3DAB30B11DC21B159D0D4FD5A78E25BA6393407D7D

OperatorUkrainianForestStandalone_v0.4.16.zip
bytes=654833608
sha256=EB23FF1F35C3DE8D4BB32A5C6B77EAC61B921452DA3293646B52BBB8C3CEEE1E

OperatorUkrainianForestComplete_v0.4.17.zip
bytes=655763669
sha256=CFEE7BFC6DA59D698DB2913F661302AC0C1CAF3AFFFC10F8743B98AE46EC806B
```

Both ZIPs passed complete 7-Zip integrity tests. The changed DLLs and manifest
were deployed with OPERATOR closed, and installed hashes match the stages.

## Accepted live result

The player accepted current tree levels on 2026-08-04. This accepts the
family-aware one-sixth datum, the broad-oak bounded lower-root contact, and the
0.25 m oak embed for the tested map build.

## Rejected results

Forest companion `0.4.11` logged three failures:

```text
Complete raw pine material state FAILED for pine_bark
Complete raw pine material state FAILED for Pine_Needle
Complete raw pine material state FAILED for Trunk_pine_var4
```

The companion attempted to discover a framework-owned bundle through global
Unity bundle enumeration. That method did not return the required asset in the
live IL2CPP path. The map fell back to incomplete proxy state. The player saw
white lower pine geometry.

Forest `0.4.12` then called the framework verified dependency-asset API. The
live log still recorded all three assets as absent. It recorded zero borrowed-
asset lines and zero complete-state-applied lines. The fallback changes made
all pine branches white. This direct player-camera result rejects `0.4.12`.

## Current candidate

Forest `0.4.13` is also rejected. It assigned
`Shader Graphs/BotD_Graph_Lit` to `pine_bark` and `Trunk_pine_var4`. The live
material audit proved that assignment. The player camera showed white trunks
and branches.

Read-only inspection of the installed vanilla objects then established the
exact contract:

- `sharedassets21.assets` material path ID `11`, `Pine_Needle`, points to
  shader path ID `242`;
- material path IDs `7` and `14`, `pine_bark` and `Trunk_pine_var4`, point to
  shader path ID `237`;
- `globalgamemanagers.assets` resolves path ID `242` to
  `Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff` and path ID `237` to
  `Shader Graphs/SeedMesh_Tree_Bark`;
- the SeedMesh shader consumes `_MainTex`, `Normal_vegetation`, and
  `mask_vegetation`.

Forest `0.4.14` implemented this exact mapping. Live testing confirmed that
white trunks and branches were fixed. The player then reported glossy pine
surfaces and a blinding sun. Direct shader-property inspection proved that
the active SeedMesh smoothness property is `Vector1_DDCDCAD2`, not the generic
`_Smoothness` properties used by the audit. Direct vanilla scene inspection
also proved that `0.4.14` used the brighter `PVP map` sun and post stack:
52,241.375 lux, bloom `0.359`, and screen-space lens-flare intensity `1`.

Forest `0.4.15` keeps the accepted shader and texture mapping. It adds the
exact hashed SeedMesh properties from material path IDs `7` and `14`. The map
manifest selects `native-outdoor-v1`; Modded Operations `0.3.18` owns and
applies the corresponding `level11/PVP Woods Warehouse` day Volume: 30,000
lux, 5,500 K, bounce intensity `5`, bloom `0.03`, and lens-flare intensity
`0.5`. The companion compiles with zero warnings and zero errors. The private
and public runtime source files are byte-identical. The active standalone frame
loop no longer calls the legacy
map-local `ProcessModdedCerberusUi` route. Modded Operations is the only
Cerberus and launch owner. The staged and installed 296,960-byte private-build
DLL has SHA-256
`86F9FC38CC519A68B1AC3B0E506828519D7E064CA9FD0468886C7D183A9A7903`.
Unity `6000.3.8f1` rebuilt both bundles from the current manual layout. The
630,271,199-byte dependency bundle has SHA-256
`09679986BEC2ABD40A4FE45D2D4559E645A9C30183D6D2926D0709AF18475138`.
The 17,598,605-byte scene bundle has SHA-256
`EDA200913A03F478C08D70C75D0CADD91D30BFAC30D37525CA8E1F5EFC40A6FE`.
The in-editor terrain and scene gates passed. The external bundle validator
passed with zero errors.

The `0.3.17` four-file package and companion `0.4.15` were staged and deployed
with OPERATOR closed. All staged and installed manifest records match their
declared byte lengths and SHA-256 values. This deployment result does not close
the live acceptance gates below.

The 2026-08-04 local live matrix accepts these results on the pinned build:

- one physical Cerberus Confirm starts the first 11:00 operation;
- the player spawns above live terrain with camera, body, weapon, and movement;
- both opaque pine slots are brown and textured without the rejected white or
  glossy surface;
- foliage uses visible green alpha-cutout needles;
- the 30,000-lux Woods Warehouse day profile has no rejected sun washout;
- all 36 PVE markers are grounded, in bounds, and on the A* graph;
- the chosen PVE populations were 15 and 10, both inside the manifest range;
- leaving the operation returns to the main menu without a hallway hold;
- Lone Wolf re-entry and one repeat Confirm load the cached scene without the
  `MAP LOADED !BUG!` loop;
- the repeat player spawns above terrain; and
- the 02:00 view uses four-tube white phosphor, shows terrain outside ECOTI,
  and logs `nightAmbient=True` and `whitePhosphor=True`.

The 2026-08-04 bounded KIA test used the normal Cerberus PVE launch. It killed
the owned player through the current native `Health` command handler, observed
the native dead state, invoked the current `GameManagerNetwork`
fail-operation RPC handler, and invoked the real
`MissionFailedPopup/RestartOperation` control. The restarted operation loaded
the exact Forest scene with a new scene handle. It restored one owned playable
player and created 14 active `BrainAI` instances in the Forest scene. All 14
AI instances were grounded. The largest absolute AI-to-Terrain height
difference was 0.03 m. This result accepts the same-process KIA restart gate.

The accepted framework DLL is 151,552 bytes with SHA-256
`71F21527FF959DBCF3C7AD1894937F56A9D931E0BF1A6B038C857249861A745C`.
The accepted companion and bundle identities remain the values above.

## Other open gates

- Forest `0.4.16` first-launch and same-process repeat-launch AI search,
  foliage occlusion, acquisition, and reciprocal firearm behavior.
- PVE reciprocal firearm damage.
- Host/remote PVP team-side and round lifecycle.
