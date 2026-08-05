# DoorV2 source prefab

OPERATOR developers confirmed that normal doors are part of the authored
prefab or scene. The game does not construct the normal door graph at runtime.

The authorized source record has these identities:

| Item | Value |
| --- | --- |
| File | `_DoorV2_BASE.prefab` |
| Size | 260,206 bytes |
| SHA-256 | `BAB5287B2DE809143BBDE71B90F8D0BE454DD724B4DEC110FB4AF1FC0CF06FF6` |
| Meta size | 154 bytes |
| Meta SHA-256 | `A0A8276DBBEE98B532AA2E8E4392C016C618D6A707899E67F705B100E9B4A2F4` |
| GUID | `803422c907641034e99a99778ef7d30b` |
| Root | `_DoorV2_BASE`, tag `Door` |

Do not publish the developer prefab without permission.

Use the complete graph. It includes one `DoorV2`, two `DoorHandleV2`, one
`DoorHitBox`, three `ShootableDoorPart`, one `MilkRigidbodySync`, its base
`MilkTransformSync`, `NetworkIdentity`, `NavmeshCut`, two `NodeLink2`, FinalIK
interaction objects, audio, damage parts, and destroyed-door bodies.

The official `DoorV2` relationships include:

| Field | File ID or asset |
| --- | --- |
| `PivotTransform` | `5655903686974966660` |
| `HandleFront` | `832021001818567380` |
| `HandleBack` | `4888901979659399756` |
| `rb` | `8147755104391239385` |
| `DoorPhysicsSync` | `3606556160028973740` |
| `DoorHitBox` | `5080948964878468503` |
| `latchCollider` | `204089381160518279` |
| `HingeTopCollider` | `1421661395952267286` |
| `HingeBottomCollider` | `1695107359955193892` |
| `NavMeshCut` | `8569563404815454737` |
| `DoorWalkableNavLink` | `6111292927718465430` |
| `DoorOpenableNavLink` | `3900576627820490214` |
| `audioSource` | `3977039335228634899` |

`DoorModelParent`, `DoorMask`, `navCutOpenSize`, and `navCutCloseSize` have no
active current-build read in `DoorV2`. Preserve them because they are public
serialized compatibility data. `latchCollider`, `HingeTopCollider`, and
`HingeBottomCollider` are live because `SlapChargeExplosive` reads them.

Run
[`ValidateDoorV2Prefab.cs`](../../source/runtime_bundle_project/Assets/Editor/ValidateDoorV2Prefab.cs)
before scene placement. Require zero missing scripts, all exact references,
distinct reciprocal handles, distinct links, local graph ownership, non-empty
audio arrays, and the pinned scalar values. Then test interaction, damage,
breach, AI link traversal, host/client state, late join, restart, and unload.
