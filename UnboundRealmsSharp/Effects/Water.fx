#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

float4x4 cWorld;
float4x4 cViewProjection;
float3 cCameraPosition;
float3 cSunDirection;
float3 cSunColor;
float3 cAmbientColor;
float3 cWaterColor;
float3 cSkyHorizonColor;
float3 cSkyZenithColor;
float cTime;
float cWaveStrength;
float cSpecularPower;

struct VSInput
{
	float4 Position : POSITION0;
	float3 Normal : NORMAL0;
	float2 TexCoord : TEXCOORD0;
};

struct VSOutput
{
	float4 Position : OUT_POSITION;
	float3 WorldPosition : TEXCOORD0;
	float3 Normal : TEXCOORD1;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	float4 worldPosition = mul(float4(input.Position.xyz, 1.0), cWorld);
	output.Position = mul(worldPosition, cViewProjection);
	output.WorldPosition = worldPosition.xyz;
	output.Normal = input.Normal;
	return output;
}

float3 ComputeWaterNormal(float2 p, float t)
{
	// Sum of scrolling directional sine waves; the analytic gradient gives a smooth
	// animated ripple normal without sampling a normal map.
	float2 gradient = float2(0.0, 0.0);
	float phase;

	phase = dot(p, float2(0.82, 0.57)) * 0.35 + t * 1.15;
	gradient += float2(0.82, 0.57) * (0.20 * 0.35) * cos(phase);

	phase = dot(p, float2(-0.45, 0.89)) * 0.55 + t * 1.55;
	gradient += float2(-0.45, 0.89) * (0.12 * 0.55) * cos(phase);

	phase = dot(p, float2(0.97, -0.24)) * 0.82 + t * 1.95;
	gradient += float2(0.97, -0.24) * (0.08 * 0.82) * cos(phase);

	phase = dot(p, float2(-0.62, -0.78)) * 1.35 + t * 2.55;
	gradient += float2(-0.62, -0.78) * (0.05 * 1.35) * cos(phase);

	gradient *= cWaveStrength;
	return normalize(float3(-gradient.x, 1.0, -gradient.y));
}

float4 PS(VSOutput input) : OUT_COLOR
{
	float3 normal = ComputeWaterNormal(input.WorldPosition.xz, cTime);
	float3 viewDir = normalize(cCameraPosition - input.WorldPosition);
	float ndotv = saturate(dot(normal, viewDir));

	// Schlick Fresnel: reflective at grazing angles, transparent-looking water when looking down.
	float fresnel = 0.02 + 0.98 * pow(1.0 - ndotv, 5.0);
	float3 sunDir = normalize(cSunDirection);
	float3 reflectedDir = reflect(-viewDir, normal);

	float3 skyReflection = lerp(
		cSkyHorizonColor,
		cSkyZenithColor,
		pow(saturate(reflectedDir.y), 0.55));
	float sunSpecular = pow(saturate(dot(reflectedDir, sunDir)), cSpecularPower);
	float3 reflected = skyReflection + cSunColor * sunSpecular;

	float diffuse = saturate(dot(normal, sunDir));
	float3 waterBody = cWaterColor * (cAmbientColor + cSunColor * diffuse);
	float3 color = lerp(waterBody, reflected, fresnel);

	return float4(saturate(color), 1.0);
}

technique Water
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
