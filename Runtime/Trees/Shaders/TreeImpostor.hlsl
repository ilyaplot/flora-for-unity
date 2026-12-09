#ifndef FLORA_TREE_IMPOSTOR_INCLUDED
#define FLORA_TREE_IMPOSTOR_INCLUDED

// The far picture of a tree: one card standing on the tree's base and turned to the camera, showing the picture baked
// from the side the camera looks from. Its colour and facing come from the bake, the light from the scene's sun now,
// so far trees darken and brighten with the near ones.

TEXTURE2D(_ImpostorAlbedo);
SAMPLER(sampler_ImpostorAlbedo);
TEXTURE2D(_ImpostorNormal);
SAMPLER(sampler_ImpostorNormal);
float4 _ImpostorAlbedo_TexelSize;
// x - pictures around the tree, y - variants (rows of the atlas)
float2 _ImpostorLayout;

struct ImpostorAttributes
{
    // x - across the card, y - up, metres at tree scale 1
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    // x - this variant's row in the atlas
    float2 row : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ImpostorVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
    // x, y - cosine and sine of the tree's turn, z - tree tint
    half3 turn : TEXCOORD2;
    half fogFactor : TEXCOORD3;
};

ImpostorVaryings ImpostorVertex(ImpostorAttributes input)
{
    ImpostorVaryings output = (ImpostorVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    BushInstance tree = CurrentTree();
    float fade = saturate((_MaxDistance - length(tree.position - _WorldSpaceCameraPos)) / max(_FadeDistance, TREE_MIN_SCALE));
    float scale = max(tree.scale * fade, TREE_MIN_SCALE);

    float2 toCamera = _WorldSpaceCameraPos.xz - tree.position.xz;
    float2 view = toCamera / max(length(toCamera), TREE_MIN_SCALE);
    float3 right = float3(-view.y, 0, view.x);
    float3 positionWS = tree.position + right * (input.positionOS.x * scale)
                        + float3(0, input.positionOS.y * scale * tree.heightScale, 0);

    // The side of the tree the camera sees, in the tree's own space, picks the picture.
    float cosine = cos(tree.yaw);
    float sine = sin(tree.yaw);
    float2 objectView = float2(cosine * view.x - sine * view.y, sine * view.x + cosine * view.y);
    float frames = _ImpostorLayout.x;
    float frame = fmod(round(atan2(objectView.x, objectView.y) / TREE_TWO_PI * frames) + frames, frames);

    output.positionWS = positionWS;
    output.positionCS = TransformWorldToHClip(positionWS);
    output.uv = float2((frame + input.uv.x) / frames, (input.row.x + input.uv.y) / _ImpostorLayout.y);
    output.turn = half3(cosine, sine, tree.tint);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Cuts the tree out of its card; far mips keep the crown full, as on leaf cards.
half4 ImpostorAlbedo(float2 uv)
{
    half4 albedo = SAMPLE_TEXTURE2D(_ImpostorAlbedo, sampler_ImpostorAlbedo, uv);
    float2 texels = uv * _ImpostorAlbedo_TexelSize.zw;
    float2 dx = ddx(texels);
    float2 dy = ddy(texels);
    half mip = max(0.0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy))));
    clip(albedo.a * (1.0 + mip * _MipAlphaBoost) - _Cutoff);
    return albedo;
}

half4 ImpostorFragment(ImpostorVaryings input) : SV_Target
{
    half4 albedo = ImpostorAlbedo(input.uv);
    half4 packed = SAMPLE_TEXTURE2D(_ImpostorNormal, sampler_ImpostorNormal, input.uv);
    half3 normalOS = packed.xyz * 2.0 - 1.0;
    half cosine = input.turn.x;
    half sine = input.turn.y;
    TreeSurface surface;
    surface.normalWS = normalize(half3(cosine * normalOS.x + sine * normalOS.z, normalOS.y, -sine * normalOS.x + cosine * normalOS.z));
    surface.albedo = albedo.rgb * (1.0 + (input.turn.z * 2.0 - 1.0) * _TintVariation);
    surface.openness = packed.a;
    half3 color = LightTreeSurface(surface, input.positionWS, input.positionCS, 1.0);
    return half4(MixFog(color, input.fogFactor), 1);
}

half ImpostorDepthFragment(ImpostorVaryings input) : SV_Target
{
    ImpostorAlbedo(input.uv);
    return input.positionCS.z;
}

half4 ImpostorNormalsFragment(ImpostorVaryings input) : SV_Target
{
    ImpostorAlbedo(input.uv);
    half4 packed = SAMPLE_TEXTURE2D(_ImpostorNormal, sampler_ImpostorNormal, input.uv);
    half3 normalOS = packed.xyz * 2.0 - 1.0;
    half3 normalWS = half3(input.turn.x * normalOS.x + input.turn.y * normalOS.z, normalOS.y,
                           -input.turn.y * normalOS.x + input.turn.x * normalOS.z);
    return half4(normalize(normalWS), 0);
}

#endif
