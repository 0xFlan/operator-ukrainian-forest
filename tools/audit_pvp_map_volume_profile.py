from __future__ import annotations

"""Read-only provenance audit for OPERATOR's shipped PVP-map HDRP Volume.

This does not try to deserialize stripped HDRP MonoBehaviour fields.  Instead
it follows the real ``Volume.sharedProfile`` PPtr record, verifies every
component object/name/raw hash, and verifies the external 32^3 LUT payload.
That gives later field-by-field decoders a stable, game-build-specific source
record and prevents a source update from being silently treated as the same
lighting profile.
"""

import argparse
import hashlib
import json
import struct
import sys
from pathlib import Path
from typing import Any

import UnityPy


DEFAULT_GAME_DATA = Path(
    r"C:\Program Files (x86)\Steam\steamapps\common\OPERATOR\OPERATOR_Data"
)
PVP_SHARED_ASSETS = "sharedassets6.assets"
LUT_SHARED_ASSETS = "sharedassets3.assets"
PVP_PROFILE_PATH_ID = 425
LUT_PATH_ID = 1776

# The profile's component PPtrs are ordered exactly as serialized in the
# shipped PVP-map Global Volume.  The raw hashes deliberately guard the source
# evidence, including components that are intentionally not copied to the
# forest until their override fields are decoded or live-audited.
EXPECTED_COMPONENTS: dict[int, tuple[str, str]] = {
    429: ("Exposure", "1b325c24649a9ea781b7f8d02d2884ffcc7ef16516eed0129559ab223d8d5437"),
    420: ("ProbeVolumesOptions", "be0f504049a1f31ca949e48ffe3f8c5ad578a65f70c571f81a91b1ce1e5fa039"),
    434: ("GlobalIllumination", "1a7ad7cf5ddda0e461de86e33ef5001b3377486cf03068caa6481701a4ca7b07"),
    417: ("ScreenSpaceReflection", "0db73b62316efd8028704fd3ad5f22065e814ba4d02aa338006046a34606b6a0"),
    431: ("Tonemapping", "fcaeb946a03b1eac2dccb9ad3788ef45ad095d8f8e3a12efbcc3deba71bcaa2f"),
    433: ("Bloom", "1802995100dbb2745b2c517200e02fd6db33bcd41e83ab44780cc8791f1852a0"),
    419: ("ScreenSpaceLensFlare", "7070720ea00c5ca8ce9ecff51162d67825ec34bc64cd3d23aa4aeb03d679b9ff"),
    421: ("HDShadowSettings", "e8eafe5b6dec9504b70e44547aa3e5c4ef6df7b6fee8fdf411dc94b3319993ff"),
    435: ("ColorAdjustments", "25072206c0e0966982a00eac3f4029beaa1100e486fa37c2fe08806eeb5c8971"),
    415: ("IndirectLightingController", "cc6de2b2e9666871d8d346bbcc84001860e7b6029bd28d3c991341b2fd9cc4f8"),
    413: ("LiftGammaGain", "c37d5de82cf32ccb0ab3e2c9efd96f54f408ee01c3cc91470f09e349f3f2a9ae"),
    428: ("WhiteBalance", "4de60d06b2a5b7226eab777fe8c2b5a5c54bb3ebc40b8ee3b1e8a80281bc2e53"),
    414: ("ShadowsMidtonesHighlights", "6a86252768286655b7c11e60be47cbd100a8844a4463f9302bd7b3ea883bbffe"),
}
EXPECTED_PROFILE_NAME = "PVP map volume"
EXPECTED_LUT = {
    "name": "AgX - Powerful",
    "width": 32,
    "height": 32,
    "depth": 32,
    "format": 48,  # R16G16B16A16_SFloat / RGBAHalf
    "colorSpace": 0,
    "mipCount": 1,
    "dataSize": 262144,
    "payloadSha256": "71352890a0560d680be154567e5e01cbd9b41fa0eb5997029ec7cedb3a42795f",
}
# Direct scalar-field decode for `Exposure` path 429.  These offsets are
# relative to the first field after the serialized MonoBehaviour name.  Unity
# serializes `VolumeComponent.active` as a standalone bool, then serializes a
# scalar `VolumeParameter` as `m_OverrideState` followed by `m_Value` (the
# field order declared by the installed HDRP core source).  Curve/vector
# fields are intentionally excluded until their individual layouts/override
# bits are decoded with equal evidence.
EXPECTED_EXPOSURE_DIRECT_CONTROLS: dict[str, dict[str, Any]] = {
    "componentActive": {"kind": "component-active", "offset": 0, "value": True},
    "mode": {"overrideOffset": 4, "valueOffset": 8, "format": "i", "value": 4, "override": True},
    "meteringMode": {"overrideOffset": 12, "valueOffset": 16, "format": "i", "value": 2, "override": True},
    "luminanceSource": {"overrideOffset": 20, "valueOffset": 24, "format": "i", "value": 1, "override": False},
    "fixedExposure": {"overrideOffset": 28, "valueOffset": 32, "format": "f", "value": 8.32, "override": True},
    "compensation": {"overrideOffset": 36, "valueOffset": 40, "format": "f", "value": 0.0, "override": True},
    "limitMin": {"overrideOffset": 44, "valueOffset": 48, "format": "f", "value": 11.660274, "override": True},
    "limitMax": {"overrideOffset": 52, "valueOffset": 56, "format": "f", "value": 12.358905, "override": True},
    # Each preceding AnimationCurveParameter is a source-hash-guarded 76-byte
    # record. Their three records occupy offsets 60..287 in this installed
    # profile; these scalar parameters begin immediately after them.
    "adaptationMode": {"overrideOffset": 288, "valueOffset": 292, "format": "i", "value": 1, "override": False},
    "adaptationSpeedDarkToLight": {"overrideOffset": 296, "valueOffset": 300, "format": "f", "value": 3.0, "override": True},
    "adaptationSpeedLightToDark": {"overrideOffset": 304, "valueOffset": 308, "format": "f", "value": 3.0, "override": True},
}

# These records are flat scalar/vector components on the installed Unity 6000.3
# HDRP build: component `active`, the base-class quality parameter, then every
# listed scalar parameter.  They are diagnostic evidence only.  The PVP
# profile marks both components inactive, so the forest deliberately does not
# instantiate or activate GI/SSR merely because individual stored fields have
# true override bits.
EXPECTED_GLOBAL_ILLUMINATION_SCALAR_CONTROLS: tuple[tuple[str, str, Any, bool], ...] = (
    ("quality", "i", 3, True),
    ("enable", "bool", True, True),
    ("tracing", "i", 1, False),
    ("rayMiss", "i", 3, False),
    ("adaptiveProbeVolumesLayerMask", "I", 1, False),
    ("depthBufferThickness", "f", 0.1, False),
    ("fullResolutionSS", "bool", True, True),
    ("m_MaxRaySteps", "i", 32, True),
    ("m_DenoiseSS", "bool", True, True),
    ("m_HalfResolutionDenoiserSS", "bool", False, True),
    ("m_DenoiserRadiusSS", "f", 0.75, True),
    ("m_SecondDenoiserPassSS", "bool", True, True),
    ("lastBounceFallbackHierarchy", "i", 3, False),
    ("ambientProbeDimmer", "f", 0.0, False),
    ("layerMask", "i", -1, False),
    ("textureLodBias", "f", 7.0, False),
    ("m_RayLength", "f", 50.0, False),
    ("m_ClampValue", "f", 100.0, False),
    ("mode", "i", 2, False),
    ("m_FullResolution", "bool", False, False),
    ("sampleCount", "i", 2, False),
    ("bounceCount", "i", 1, False),
    ("m_Denoise", "bool", True, False),
    ("m_HalfResolutionDenoiser", "bool", False, False),
    ("m_DenoiserRadius", "f", 0.6, False),
    ("m_SecondDenoiserPass", "bool", True, False),
    ("m_MaxMixedRaySteps", "i", 48, False),
    ("receiverMotionRejection", "bool", True, False),
)

EXPECTED_SCREEN_SPACE_REFLECTION_SCALAR_CONTROLS: tuple[tuple[str, str, Any, bool], ...] = (
    ("quality", "i", 3, True),
    ("enabled", "bool", False, True),
    ("enabledTransparent", "bool", False, True),
    ("tracing", "i", 1, False),
    ("m_MinSmoothness", "f", 0.0, True),
    ("m_SmoothnessFadeStart", "f", 0.9, True),
    ("reflectSky", "bool", True, True),
    ("usedAlgorithm", "i", 1, True),
    ("depthBufferThickness", "f", 0.01, False),
    ("screenFadeDistance", "f", 0.1, False),
    ("accumulationFactor", "f", 0.75, True),
    ("biasFactor", "f", 0.5, False),
    ("speedRejectionParam", "f", 0.5, False),
    ("speedRejectionScalerFactor", "f", 0.2, False),
    ("speedSmoothReject", "bool", False, False),
    ("speedSurfaceOnly", "bool", True, False),
    ("speedTargetOnly", "bool", True, False),
    ("enableWorldSpeedRejection", "bool", False, False),
    ("m_RayMaxIterations", "i", 128, True),
    ("rayMiss", "i", 3, False),
    ("lastBounceFallbackHierarchy", "i", 3, False),
    ("ambientProbeDimmer", "f", 1.0, False),
    ("layerMask", "i", -1, False),
    ("textureLodBias", "f", 1.0, False),
    ("m_RayLength", "f", 50.0, False),
    ("m_ClampValue", "f", 100.0, False),
    ("m_Denoise", "bool", True, False),
    ("m_DenoiserRadius", "f", 0.75, False),
    ("m_DenoiserAntiFlickeringStrength", "f", 1.0, False),
    ("mode", "i", 2, False),
    ("m_FullResolution", "bool", False, False),
    ("sampleCount", "i", 1, False),
    ("bounceCount", "i", 1, False),
    ("m_RayMaxIterationsRT", "i", 48, False),
    ("adaptiveProbeVolumesLayerMask", "I", 1, False),
)

EXPECTED_PROBE_VOLUMES_OPTIONS_CONTROLS: tuple[tuple[str, str, Any, bool], ...] = (
    ("normalBias", "f", 0.05, True),
    ("viewBias", "f", 0.0, True),
    ("scaleBiasWithMinProbeDistance", "bool", False, True),
    ("samplingNoise", "f", 0.1, True),
    ("animateSamplingNoise", "bool", True, True),
    ("leakReductionMode", "i", 2, True),
    ("minValidDotProductValue", "f", 0.1, False),
    ("occlusionOnlyReflectionNormalization", "bool", True, True),
    ("intensityMultiplier", "f", 1.0, True),
    ("skyOcclusionIntensityMultiplier", "f", 1.0, True),
    ("worldOffset", "vector3", (0.0, 0.0, 0.0), False),
)

# The remaining active PVP-map components below are fully flat records on this
# installed Unity 6000.3 build.  They are decoded field-by-field instead of
# inferred from their inspector defaults.  This is intentionally broader than
# the forest's runtime copy: inactive stored values are audit evidence, not
# permission to force them into the forest profile.
EXPECTED_TONEMAPPING_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("mode", "i", 4, True),
    ("useFullACES", "bool", True, True),
    ("toeStrength", "f", 0.0, False),
    ("toeLength", "f", 0.5, False),
    ("shoulderStrength", "f", 0.0, False),
    ("shoulderLength", "f", 0.5, False),
    ("shoulderAngle", "f", 0.0, False),
    ("gamma", "f", 1.0, False),
    ("lutTexture", "pptr", (6, 1776), True),
    ("lutContribution", "f", 1.0, False),
    ("neutralHDRRangeReductionMode", "i", 2, False),
    ("acesPreset", "i", 3, False),
    ("fallbackMode", "i", 1, False),
    ("hueShiftAmount", "f", 0.0, False),
    ("detectPaperWhite", "bool", False, False),
    ("paperWhite", "f", 300.0, False),
    ("detectBrightnessLimits", "bool", True, False),
    ("minNits", "f", 0.005, False),
    ("maxNits", "f", 1000.0, False),
)

EXPECTED_BLOOM_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    # `quality` belongs to VolumeComponentWithQuality and is serialized before
    # Bloom's declared fields.
    ("quality", "i", 3, True),
    ("threshold", "f", 0.9, True),
    ("intensity", "f", 0.359, True),
    ("scatter", "f", 0.866, True),
    ("tint", "vector4", (1.0, 1.0, 1.0, 1.0), False),
    ("dirtTexture", "pptr", (0, 0), False),
    ("dirtIntensity", "f", 0.0, False),
    ("anamorphic", "bool", True, True),
    ("m_Resolution", "i", 2, True),
    ("m_HighQualityPrefiltering", "bool", False, True),
    ("m_HighQualityFiltering", "bool", False, True),
)

EXPECTED_SCREEN_SPACE_LENS_FLARE_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("intensity", "f", 1.0, True),
    ("tintColor", "vector4", (1.0, 1.0, 1.0, 1.0), False),
    ("bloomMip", "i", 1, False),
    ("firstFlareIntensity", "f", 1.0, False),
    ("secondaryFlareIntensity", "f", 1.0, False),
    ("warpedFlareIntensity", "f", 1.0, False),
    ("warpedFlareScale", "vector2", (1.0, 1.0), False),
    ("samples", "i", 1, False),
    ("sampleDimmer", "f", 0.5, False),
    ("vignetteEffect", "f", 1.0, False),
    ("startingPosition", "f", 1.25, False),
    ("scale", "f", 1.5, False),
    ("streaksIntensity", "f", 1.0, True),
    ("streaksLength", "f", 0.091, True),
    ("streaksOrientation", "f", 0.0, False),
    ("streaksThreshold", "f", 0.25, False),
    ("resolution", "i", 4, False),
    ("spectralLut", "pptr", (0, 0), False),
    ("chromaticAbberationIntensity", "f", 0.5, False),
    ("chromaticAbberationSampleCount", "i", 3, False),
)

EXPECTED_HD_SHADOW_SETTINGS_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    # This field is a member of HDShadowSettings, not a VolumeParameter.
    ("interCascadeBorders", "standalone-bool", True, None),
    ("maxShadowDistance", "f", 200.0, True),
    ("directionalTransmissionMultiplier", "f", 1.0, False),
    ("cascadeShadowSplitCount", "i", 4, False),
    ("cascadeShadowSplit0", "f", 0.05, True),
    ("cascadeShadowSplit1", "f", 0.15, False),
    ("cascadeShadowSplit2", "f", 0.3, False),
    ("cascadeShadowBorder0", "f", 0.0, False),
    ("cascadeShadowBorder1", "f", 0.0, False),
    ("cascadeShadowBorder2", "f", 0.0, False),
    ("cascadeShadowBorder3", "f", 0.0, False),
)

EXPECTED_COLOR_ADJUSTMENTS_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("postExposure", "f", -0.3, True),
    ("contrast", "f", 30.0, True),
    ("colorFilter", "vector4", (1.0, 1.0, 1.0, 1.0), False),
    ("hueShift", "f", 0.0, False),
    ("saturation", "f", -22.0, True),
)

EXPECTED_INDIRECT_LIGHTING_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("indirectDiffuseLightingMultiplier", "f", 2.0, True),
    ("indirectDiffuseLightingLayers", "i", 65535, False),
    ("reflectionLightingMultiplier", "f", 1.0, True),
    ("reflectionLightingLayers", "i", 65535, False),
    ("reflectionProbeIntensityMultiplier", "f", 1.0, True),
)

EXPECTED_LIFT_GAMMA_GAIN_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("lift", "vector4", (1.0, 1.0, 1.0, 0.018338092), True),
    ("gamma", "vector4", (1.0, 1.0, 1.0, -0.11919764), True),
    ("gain", "vector4", (1.0, 1.0, 1.0, 0.045845274), True),
)

EXPECTED_WHITE_BALANCE_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("temperature", "f", 10.0, True),
    ("tint", "f", 10.0, True),
)

EXPECTED_SHADOWS_MIDTONES_HIGHLIGHTS_CONTROLS: tuple[tuple[str, str, Any, bool | None], ...] = (
    ("shadows", "vector4", (0.95, 0.99583334, 1.0, 0.0), True),
    ("midtones", "vector4", (0.95, 0.98416668, 1.0, 0.0), True),
    ("highlights", "vector4", (0.95, 0.985, 1.0, 0.0), False),
    ("shadowsStart", "f", 0.0, False),
    ("shadowsEnd", "f", 0.3, False),
    ("highlightsStart", "f", 0.55, False),
    ("highlightsEnd", "f", 1.0, False),
)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def find_object(environment: Any, path_id: int) -> Any:
    for obj in environment.objects:
        if obj.path_id == path_id:
            return obj
    raise KeyError(f"missing path ID {path_id}")


def parse_mono_behaviour_name(raw: bytes) -> tuple[str, int]:
    """Return the serialized MonoBehaviour name and the next 4-byte offset.

    The installed Unity 6000 records have the common MonoBehaviour header at
    bytes 0..27 followed by a length-prefixed, four-byte-aligned name.  Keep
    this deliberately narrow: a layout change should fail the audit instead
    of producing a plausible but wrong PPtr table.
    """

    if len(raw) < 32:
        raise ValueError(f"record is too short for a MonoBehaviour name: {len(raw)} bytes")
    name_length = struct.unpack_from("<I", raw, 28)[0]
    name_end = 32 + name_length
    if name_end > len(raw):
        raise ValueError(f"name length {name_length} runs past {len(raw)}-byte record")
    name = raw[32:name_end].decode("utf-8", errors="strict")
    return name, (name_end + 3) & ~3


def parse_volume_profile_component_ptrs(raw: bytes) -> tuple[str, list[dict[str, int]]]:
    name, offset = parse_mono_behaviour_name(raw)
    if offset + 4 > len(raw):
        raise ValueError("profile record has no component array length")
    count = struct.unpack_from("<I", raw, offset)[0]
    offset += 4
    pointers: list[dict[str, int]] = []
    for index in range(count):
        if offset + 12 > len(raw):
            raise ValueError(f"component PPtr {index} runs past profile record")
        file_id, path_id = struct.unpack_from("<iq", raw, offset)
        pointers.append({"index": index, "fileId": file_id, "pathId": path_id})
        offset += 12
    if offset != len(raw):
        raise ValueError(f"profile PPtr table ends at {offset}, expected record length {len(raw)}")
    return name, pointers


def parse_exposure_direct_controls(raw: bytes) -> dict[str, dict[str, Any]]:
    """Decode only the scalar Exposure fields whose layout is verified.

    The source record hash is validated before this parser is used.  Do not add
    curve, vector, texture, SSR, GI, or fog controls here without first mapping
    both the serialized field layout and its independent override state.
    """

    name, first_field = parse_mono_behaviour_name(raw)
    if name != "Exposure":
        raise ValueError(f"expected Exposure record, got {name!r}")
    controls: dict[str, dict[str, Any]] = {}
    for control_name, layout in EXPECTED_EXPOSURE_DIRECT_CONTROLS.items():
        if layout.get("kind") == "component-active":
            offset = first_field + int(layout["offset"])
            if offset + 4 > len(raw):
                raise ValueError(f"Exposure component active flag runs past {len(raw)}-byte record")
            controls[control_name] = {
                "value": bool(struct.unpack_from("<I", raw, offset)[0]),
                "override": None,
                "offset": offset,
            }
            continue
        value_offset = first_field + int(layout["valueOffset"])
        override_offset = first_field + int(layout["overrideOffset"])
        if value_offset + struct.calcsize("<" + str(layout["format"])) > len(raw) or override_offset + 4 > len(raw):
            raise ValueError(f"Exposure control {control_name} runs past {len(raw)}-byte record")
        value = struct.unpack_from("<" + str(layout["format"]), raw, value_offset)[0]
        override_state = bool(struct.unpack_from("<I", raw, override_offset)[0])
        controls[control_name] = {
            "value": value,
            "override": override_state,
            "offset": value_offset,
            "overrideOffset": override_offset,
        }
    return controls


def exposure_control_matches(actual: dict[str, Any], expected: dict[str, Any]) -> bool:
    if "override" in expected and actual.get("override") != expected["override"]:
        return False
    expected_value = expected["value"]
    actual_value = actual.get("value")
    if isinstance(expected_value, float):
        return isinstance(actual_value, float) and abs(actual_value - expected_value) <= 0.00001
    return actual_value == expected_value


def parse_flat_volume_component(
    raw: bytes,
    expected_name: str,
    field_layout: tuple[tuple[str, str, Any, bool | None], ...],
) -> dict[str, dict[str, Any]]:
    """Decode a hash-guarded flat HDRP VolumeComponent record.

    `active` is a component bool.  Every following field is a
    VolumeParameter with m_OverrideState then m_Value, except a layout entry
    explicitly named ``standalone-bool``.  The final-length check
    intentionally rejects an added/reordered field.
    """

    name, first_field = parse_mono_behaviour_name(raw)
    if name != expected_name:
        raise ValueError(f"expected {expected_name} record, got {name!r}")
    if first_field + 4 > len(raw):
        raise ValueError(f"{expected_name} record has no component active flag")
    controls: dict[str, dict[str, Any]] = {
        "componentActive": {
            "value": bool(struct.unpack_from("<I", raw, first_field)[0]),
            "override": None,
            "offset": first_field,
        }
    }
    offset = first_field + 4
    for field_name, value_kind, _, _ in field_layout:
        if value_kind == "standalone-bool":
            if offset + 4 > len(raw):
                raise ValueError(f"{expected_name} standalone field {field_name} runs past {len(raw)}-byte record")
            controls[field_name] = {
                "value": bool(struct.unpack_from("<I", raw, offset)[0]),
                "override": None,
                "offset": offset,
            }
            offset += 4
            continue

        value_sizes = {
            "bool": 4,
            "i": 4,
            "I": 4,
            "f": 4,
            "vector2": 8,
            "vector3": 12,
            "vector4": 16,
            "pptr": 12,
        }
        value_size = value_sizes.get(value_kind)
        if value_size is None:
            raise ValueError(f"unsupported {expected_name} control type {value_kind!r} for {field_name}")
        if offset + 4 + value_size > len(raw):
            raise ValueError(f"{expected_name} control {field_name} runs past {len(raw)}-byte record")
        override_state = bool(struct.unpack_from("<I", raw, offset)[0])
        if value_kind == "bool":
            value = bool(struct.unpack_from("<I", raw, offset + 4)[0])
        elif value_kind == "vector2":
            value = struct.unpack_from("<2f", raw, offset + 4)
        elif value_kind == "vector3":
            value = struct.unpack_from("<3f", raw, offset + 4)
        elif value_kind == "vector4":
            value = struct.unpack_from("<4f", raw, offset + 4)
        elif value_kind == "pptr":
            value = struct.unpack_from("<iq", raw, offset + 4)
        else:
            value = struct.unpack_from("<" + value_kind, raw, offset + 4)[0]
        controls[field_name] = {
            "value": value,
            "override": override_state,
            "offset": offset + 4,
            "overrideOffset": offset,
        }
        offset += 4 + value_size
    if offset != len(raw):
        raise ValueError(
            f"{expected_name} scalar field layout ends at {offset}, expected raw record length {len(raw)}"
        )
    return controls


def flat_scalar_component_matches(
    controls: dict[str, dict[str, Any]],
    expected_active: bool,
    field_layout: tuple[tuple[str, str, Any, bool | None], ...],
) -> list[str]:
    errors: list[str] = []
    active = controls["componentActive"]
    if active["value"] != expected_active or active["override"] is not None:
        errors.append(
            f"componentActive changed: expected value={expected_active!r} override=None, got {active!r}"
        )
    for field_name, value_kind, expected_value, expected_override in field_layout:
        actual = controls[field_name]
        if actual["override"] != expected_override:
            errors.append(
                f"{field_name} override changed: expected {expected_override!r}, got {actual['override']!r}"
            )
            continue
        actual_value = actual["value"]
        if value_kind == "f":
            if abs(float(actual_value) - float(expected_value)) > 0.00001:
                errors.append(
                    f"{field_name} value changed: expected {expected_value!r}, got {actual_value!r}"
                )
        elif value_kind in ("vector2", "vector3", "vector4"):
            if any(abs(float(a) - float(b)) > 0.00001 for a, b in zip(actual_value, expected_value)):
                errors.append(
                    f"{field_name} value changed: expected {expected_value!r}, got {actual_value!r}"
                )
        elif actual_value != expected_value:
            errors.append(f"{field_name} value changed: expected {expected_value!r}, got {actual_value!r}")
    return errors


def read_external_texture_payload(game_data: Path, texture_data: Any) -> bytes:
    stream = texture_data.m_StreamData
    stream_path = game_data / stream.path
    if not stream_path.is_file():
        raise FileNotFoundError(f"missing Texture3D stream: {stream_path}")
    with stream_path.open("rb") as handle:
        handle.seek(stream.offset)
        payload = handle.read(stream.size)
    if len(payload) != stream.size:
        raise ValueError(
            f"Texture3D stream returned {len(payload)} bytes, expected {stream.size} from {stream_path}"
        )
    return payload


def audit(game_data: Path) -> dict[str, Any]:
    errors: list[str] = []
    pvp_asset = game_data / PVP_SHARED_ASSETS
    lut_asset = game_data / LUT_SHARED_ASSETS
    report: dict[str, Any] = {
        "gameData": str(game_data),
        "pvpSharedAssets": str(pvp_asset),
        "lutSharedAssets": str(lut_asset),
        "pvpProfilePathId": PVP_PROFILE_PATH_ID,
        "lutPathId": LUT_PATH_ID,
        "errors": errors,
    }
    if not pvp_asset.is_file() or not lut_asset.is_file():
        if not pvp_asset.is_file():
            errors.append(f"missing {pvp_asset}")
        if not lut_asset.is_file():
            errors.append(f"missing {lut_asset}")
        report["pass"] = False
        return report

    pvp_environment = UnityPy.load(str(pvp_asset))
    profile_object = find_object(pvp_environment, PVP_PROFILE_PATH_ID)
    profile_raw = profile_object.get_raw_data()
    report["pvpProfileRawSha256"] = sha256_bytes(profile_raw)
    profile_name, pointers = parse_volume_profile_component_ptrs(profile_raw)
    report["pvpProfileName"] = profile_name
    report["profileComponentPointers"] = pointers
    if profile_name != EXPECTED_PROFILE_NAME:
        errors.append(f"expected profile name {EXPECTED_PROFILE_NAME!r}, got {profile_name!r}")

    expected_paths = list(EXPECTED_COMPONENTS)
    actual_paths = [pointer["pathId"] for pointer in pointers]
    if actual_paths != expected_paths:
        errors.append(f"profile PPtr order changed: expected {expected_paths}, got {actual_paths}")
    if any(pointer["fileId"] != 0 for pointer in pointers):
        errors.append(f"profile contains an external component PPtr: {pointers}")

    component_records: list[dict[str, Any]] = []
    direct_component_raw: dict[int, bytes] = {}
    for path_id in actual_paths:
        record: dict[str, Any] = {"pathId": path_id}
        try:
            obj = find_object(pvp_environment, path_id)
            raw = obj.get_raw_data()
            name, _ = parse_mono_behaviour_name(raw)
            record.update(
                {
                    "type": obj.type.name,
                    "name": name,
                    "rawSize": len(raw),
                    "rawSha256": sha256_bytes(raw),
                }
            )
            expected = EXPECTED_COMPONENTS.get(path_id)
            if expected is None:
                errors.append(f"unexpected PVP profile component path {path_id}: {name}")
            else:
                expected_name, expected_hash = expected
                if name != expected_name:
                    errors.append(
                        f"component path {path_id} changed name: expected {expected_name!r}, got {name!r}"
                    )
                if record["rawSha256"] != expected_hash:
                    errors.append(
                        f"component path {path_id} ({name}) raw hash changed: "
                        f"expected {expected_hash}, got {record['rawSha256']}"
                    )
                if path_id in EXPECTED_COMPONENTS:
                    direct_component_raw[path_id] = raw
        except Exception as exc:  # report every source-record issue together
            errors.append(f"could not audit component path {path_id}: {exc}")
        component_records.append(record)
    report["components"] = component_records
    exposure_raw = direct_component_raw.get(429)
    if exposure_raw is not None:
        exposure_controls = parse_exposure_direct_controls(exposure_raw)
        report["exposureDirectControls"] = exposure_controls
        for control_name, expected in EXPECTED_EXPOSURE_DIRECT_CONTROLS.items():
            actual = exposure_controls[control_name]
            if not exposure_control_matches(actual, expected):
                errors.append(
                    f"Exposure {control_name} changed: expected value={expected['value']!r} "
                    f"override={expected['override']}, got value={actual['value']!r} "
                    f"override={actual['override']}"
                )
    else:
        errors.append("could not decode Exposure direct controls because path 429 was not read")

    flat_component_specs = (
        (
            431,
            "tonemappingControls",
            "Tonemapping",
            True,
            EXPECTED_TONEMAPPING_CONTROLS,
        ),
        (
            433,
            "bloomControls",
            "Bloom",
            True,
            EXPECTED_BLOOM_CONTROLS,
        ),
        (
            419,
            "screenSpaceLensFlareControls",
            "ScreenSpaceLensFlare",
            True,
            EXPECTED_SCREEN_SPACE_LENS_FLARE_CONTROLS,
        ),
        (
            421,
            "hdShadowSettingsControls",
            "HDShadowSettings",
            True,
            EXPECTED_HD_SHADOW_SETTINGS_CONTROLS,
        ),
        (
            435,
            "colorAdjustmentsControls",
            "ColorAdjustments",
            True,
            EXPECTED_COLOR_ADJUSTMENTS_CONTROLS,
        ),
        (
            415,
            "indirectLightingControls",
            "IndirectLightingController",
            True,
            EXPECTED_INDIRECT_LIGHTING_CONTROLS,
        ),
        (
            413,
            "liftGammaGainControls",
            "LiftGammaGain",
            True,
            EXPECTED_LIFT_GAMMA_GAIN_CONTROLS,
        ),
        (
            428,
            "whiteBalanceControls",
            "WhiteBalance",
            True,
            EXPECTED_WHITE_BALANCE_CONTROLS,
        ),
        (
            414,
            "shadowsMidtonesHighlightsControls",
            "ShadowsMidtonesHighlights",
            True,
            EXPECTED_SHADOWS_MIDTONES_HIGHLIGHTS_CONTROLS,
        ),
        (
            420,
            "probeVolumesOptionsControls",
            "ProbeVolumesOptions",
            True,
            EXPECTED_PROBE_VOLUMES_OPTIONS_CONTROLS,
        ),
        (
            434,
            "globalIlluminationScalarControls",
            "GlobalIllumination",
            False,
            EXPECTED_GLOBAL_ILLUMINATION_SCALAR_CONTROLS,
        ),
        (
            417,
            "screenSpaceReflectionScalarControls",
            "ScreenSpaceReflection",
            False,
            EXPECTED_SCREEN_SPACE_REFLECTION_SCALAR_CONTROLS,
        ),
    )
    for path_id, report_key, component_name, expected_active, layout in flat_component_specs:
        raw = direct_component_raw.get(path_id)
        if raw is None:
            errors.append(f"could not decode {component_name} controls because path {path_id} was not read")
            continue
        controls = parse_flat_volume_component(raw, component_name, layout)
        report[report_key] = controls
        for mismatch in flat_scalar_component_matches(controls, expected_active, layout):
            errors.append(f"{component_name} {mismatch}")

    lut_environment = UnityPy.load(str(lut_asset))
    lut_object = find_object(lut_environment, LUT_PATH_ID)
    lut = lut_object.read()
    payload = read_external_texture_payload(game_data, lut)
    lut_details = {
        "type": lut_object.type.name,
        "name": lut.m_Name,
        "width": lut.m_Width,
        "height": lut.m_Height,
        "depth": lut.m_Depth,
        "format": lut.m_Format,
        "colorSpace": lut.m_ColorSpace,
        "mipCount": lut.m_MipCount,
        "dataSize": lut.m_DataSize,
        "streamPath": lut.m_StreamData.path,
        "streamOffset": lut.m_StreamData.offset,
        "streamSize": lut.m_StreamData.size,
        "payloadSha256": sha256_bytes(payload),
    }
    report["externalLut"] = lut_details
    for key, expected in EXPECTED_LUT.items():
        if lut_details.get(key) != expected:
            errors.append(
                f"external LUT {key} changed: expected {expected!r}, got {lut_details.get(key)!r}"
            )

    report["pass"] = not errors
    return report


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--game-data",
        type=Path,
        default=DEFAULT_GAME_DATA,
        help="OPERATOR_Data directory (defaults to the installed game path)",
    )
    arguments = parser.parse_args()
    try:
        report = audit(arguments.game_data)
    except Exception as exc:
        report = {
            "gameData": str(arguments.game_data),
            "errors": [f"fatal audit error: {type(exc).__name__}: {exc}"],
            "pass": False,
        }
    print(json.dumps(report, indent=2, sort_keys=True))
    return 0 if report["pass"] else 1


if __name__ == "__main__":
    raise SystemExit(main())

