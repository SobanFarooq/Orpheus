// c0: width, height, corner radius, rim depth in device-independent pixels.
// The source crop extends two rim depths past each edge.
sampler2D backing : register(s0);
float4 lens : register(c0);

float4 main(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uv - 0.5;
    float2 q = abs(p) * lens.xy - (0.5 * lens.xy - lens.z);
    float inside = lens.z - length(max(q, 0)) - min(max(q.x, q.y), 0);
    float edge = saturate(1 - inside / max(lens.w, 0.001));
    float bend = lens.w * (1.7 * edge * edge * edge - 0.32);
    float2 sampleUV = 0.5 + p * (lens.xy + 2 * bend) / (lens.xy + 4 * lens.w);
    return tex2D(backing, sampleUV) * saturate(inside + 0.5);
}
