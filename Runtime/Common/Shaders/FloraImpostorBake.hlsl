#ifndef FLORA_IMPOSTOR_BAKE_INCLUDED
#define FLORA_IMPOSTOR_BAKE_INCLUDED

// How a plant's far picture is packed: one picture of colour before light, one of the way each point faces in the
// plant's own space with how open it is to the sky. A plant's bake pass (LightMode "FloraImpostorBake") draws the
// still plant at full detail and returns FloraImpostorTexelsOf; Flora/Impostor reads them back and lights them.

struct FloraImpostorTexels
{
    half4 albedo : SV_Target0;
    half4 normal : SV_Target1;
};

// albedo - colour before light; normalOS - facing in the plant's own space; skyOpen - 0 deep inside, 1 open.
FloraImpostorTexels FloraImpostorTexelsOf(half3 albedo, float3 normalOS, half skyOpen)
{
    FloraImpostorTexels texels;
    texels.albedo = half4(albedo, 1);
    texels.normal = half4(normalize(normalOS) * 0.5 + 0.5, skyOpen);
    return texels;
}

// The facing stored by FloraImpostorTexelsOf, in the plant's own space.
float3 FloraImpostorNormal(half4 packed)
{
    return normalize(packed.xyz * 2.0 - 1.0);
}

#endif
