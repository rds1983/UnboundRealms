#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

float4x4 cInverseViewProjection;
float3 cCameraPosition;
float3 cSunDirection;
float3 cSunColor;
float3 cZenithColor;
float3 cHorizonColor;
float3 cGroundColor;
float cSunSize;
float cAtmosphereStrength;

struct VSInput
{
	float4 Position : POSITION0;
	float2 ScreenNdc : TEXCOORD0;
};

struct VSOutput
{
	float4 Position : OUT_POSITION;
	float2 ScreenNdc : TEXCOORD0;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	// Sky quad vertices are already in clip space; full-screen triangle covers NDC [-1, 1].
	output.Position = float4(input.Position.xy, 1.0, 1.0);
	output.ScreenNdc = input.ScreenNdc;
	return output;
}

float4 PS(VSOutput input) : OUT_COLOR
{
	// Reconstruct the world-space view direction from the near/far clip position.
	float4 farWorld = mul(float4(input.ScreenNdc, 1.0, 1.0), cInverseViewProjection);
	float3 ray = normalize(farWorld.xyz / farWorld.w - cCameraPosition);
	float height = ray.y;

	// Vertical gradient: horizon to zenith, fading into ground haze below the horizon.
	float up = saturate(height);
	float3 sky = lerp(cHorizonColor, cZenithColor, pow(up, 0.55));
	sky = lerp(sky, cGroundColor, saturate(-height * 4.0));

	// Atmospheric haze concentrated near the horizon.
	float horizonBand = pow(1.0 - saturate(abs(height)), 3.0);
	sky = lerp(sky, cHorizonColor, horizonBand * 0.35 * cAtmosphereStrength);

	// Warm scattering glow around the sun, stronger near the horizon.
	float sunDot = saturate(dot(ray, normalize(cSunDirection)));
	float sunHaze = pow(sunDot, 8.0) * pow(1.0 - saturate(abs(height)), 2.0);
	sky += cSunColor * sunHaze * 0.25 * cAtmosphereStrength;

	// Sun halo and soft-edged disc.
	float halo = pow(sunDot, 256.0) * 0.6 + pow(sunDot, 32.0) * 0.15;
	sky += cSunColor * halo * cAtmosphereStrength;

	float disc = smoothstep(cos(cSunSize * 1.6), cos(cSunSize), sunDot);
	sky = lerp(sky, cSunColor * 1.4, disc);

	return float4(saturate(sky), 1.0);
}

technique Sky
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
