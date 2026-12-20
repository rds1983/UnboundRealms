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
float3 cWaterTint;
float3 cWaterColor;
float3 cSkyHorizonColor;
float3 cSkyZenithColor;
float cTime;
float cWaveStrength;
float cSpecularPower;
float cNearPlane;
float cFarPlane;
float cEdgeFactor;
float cMurkinessStart;
float cMurkinessFactor;

texture2D SceneDepthMap;
sampler2D SceneDepthSampler = sampler_state
{
	Texture = <SceneDepthMap>;
	MinFilter = Point;
	MagFilter = Point;
	MipFilter = None;
	AddressU = Clamp;
	AddressV = Clamp;
};

texture2D ScreenMap;
sampler2D ScreenSampler = sampler_state
{
	Texture = <ScreenMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = None;
	AddressU = Clamp;
	AddressV = Clamp;
};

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
	// Screen-space UV multiplied by clip w; the pixel shader divides by the interpolated w so the
	// lookups stay exact across the whole water plane.
	float4 ScreenPos : TEXCOORD2;
	// Clip-space position; z / w is the water surface's projected depth.
	float4 PosCopy : TEXCOORD3;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	float4 worldPosition = mul(float4(input.Position.xyz, 1.0), cWorld);
	float4 clip = mul(worldPosition, cViewProjection);
	output.Position = clip;
	output.PosCopy = clip;
	output.WorldPosition = worldPosition.xyz;
	output.Normal = input.Normal;
	output.ScreenPos = float4(
		clip.x * 0.5 + clip.w * 0.5,
		-clip.y * 0.5 + clip.w * 0.5,
		0.0,
		clip.w);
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

float Edge(float depth)
{
	// Projected depth (z / w, 0..1) to distance along the camera's forward axis (from Nursia's Water.fx).
	return 2.0 * cNearPlane * cFarPlane / (cFarPlane + cNearPlane - (2.0 * depth - 1.0) * (cFarPlane - cNearPlane));
}

float4 PS(VSOutput input) : OUT_COLOR
{
	float3 normal = ComputeWaterNormal(input.WorldPosition.xz, cTime);
	float3 viewDir = normalize(cCameraPosition - input.WorldPosition);
	float ndotv = saturate(dot(normal, viewDir));

	// Schlick Fresnel: reflective at grazing angles, transparent-looking water when looking down.
	float freööösnel = 0.02 + 0.98 * pow(1.0 - ndotv, 5.0);
	float3 sunDir = normalize(cSunDirection);
	float3 reflectedDir = reflect(-viewDir, normal);

	float3 skyReflection = lerp(
		cSkyHorizonColor,
		cSkyZenithColor,
		pow(saturate(reflectedDir.y), 0.55));
	float sunSpecular = pow(saturate(dot(reflectedDir, sunDir)), cSpecularPower);
	float3 reflected = skyReflection + cSunColor * sunSpecular;

	// Shoreline transition (Nursia Water.fx): the scene depth buffer stores the projected depth of
	// the terrain behind this water pixel; comparing the linearized terrain and water distances
	// gives the view-space water depth, and alpha grows with it over cEdgeFactor metres so shallow
	// water fades smoothly into the terrain underneath.
	float2 screenUV = input.ScreenPos.xy / input.ScreenPos.w;
	float sceneDepth = tex2D(SceneDepthSampler, screenUV).r;
	float floorDistance = Edge(sceneDepth);
	float waterDistance = Edge(input.PosCopy.z / input.PosCopy.w);
	float waterDepth = floorDistance - waterDistance;
	float alpha = clamp(waterDepth / cEdgeFactor, 0.0, 1.0);

	// Refraction/transparency (Nursia Water.fx): the opaque scene rendered beneath the water is
	// sampled from the screen map and tinted by the water color; Fresnel blends it toward the
	// reflected sky at grazing angles.
	float3 refractColor = tex2D(ScreenSampler, screenUV).rgb * cWaterTint;

	// Murkiness: deeper water absorbs the refracted scene and fades into the opaque water color
	// (Nursia's MurkinessStart/MurkinessFactor; factor 0 disables the fade). This keeps the lakebed
	// visible in the shallows while deep water looks opaque and water-colored.
	float murkiness = exp((waterDepth - cMurkinessStart) * -(cMurkinessFactor / 10.0));
	murkiness = 1.0 - saturate(murkiness);
	refractColor = lerp(refractColor, cWaterColor, murkiness);

	float3 color = lerp(refractColor, reflected, fresnel);

	return float4(saturate(color), alpha);
}

technique Water
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
