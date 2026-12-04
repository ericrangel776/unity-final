#ifndef DECKARPG_DS_COMMON_INCLUDED
#define DECKARPG_DS_COMMON_INCLUDED

// Shared by DeckArpg/DS Lit and DeckArpg/DS Unlit (docs/specs/m5.2-ds-lookdev.md).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Globals owned by RetroLook (not per material, so they stay outside UnityPerMaterial).
float _DsSnap;       // 0 = off, 1 = snap vertices to the render target's pixel grid
float _DsGridHeight; // lines of the DS grid; the outline width is measured in these pixels (0 = 240)

// Snaps a clip-space position to the pixel grid of the current target. With retro on, the target is the low-res buffer,
// so a vertex moves at most half a DS pixel: a hint of the period, never PS1 wobble.
float4 DsSnap(float4 positionCS)
{
    if (_DsSnap <= 0.0 || positionCS.w <= 0.0) return positionCS;
    float2 halfRes = _ScaledScreenParams.xy * 0.5;
    float2 ndc = positionCS.xy / positionCS.w;
    float2 snapped = round(ndc * halfRes) / halfRes;
    positionCS.xy = lerp(positionCS.xy, snapped * positionCS.w, saturate(_DsSnap));
    return positionCS;
}

float DsGridHeight()
{
    return _DsGridHeight > 0.0 ? _DsGridHeight : 240.0;
}

#endif
