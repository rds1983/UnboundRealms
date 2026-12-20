#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

float cMaxDepth;
float cNearPlane;
float cFarPlane;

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

struct VSInput
{
	float4 Position : POSITION0;
	float2 ScreenNdc : TEXCOORD0;
};

struct VSOutput
{
	float4 Position : OUT_POSITION;
	float2 ScreenUv : TEXCOORD0;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	output.Position = float4(input.Position.xy, 1.0, 1.0);
	output.ScreenUv = input.ScreenNdc * float2(0.5, -0.5) + 0.5;
	return output;
}

float4 PS(VSOutput input) : OUT_COLOR
{
	float depth = tex2D(SceneDepthSampler, input.ScreenUv).r;
	// Linearize the stored projected depth back to camera-forward distance for the debug view.
	float viewDistance = cNearPlane * cFarPlane / (cFarPlane - depth * (cFarPlane - cNearPlane));
	float value = depth > 0.0001 ? saturate(1.0 - viewDistance / max(cMaxDepth, 0.001)) : 0.0;
	return float4(value, value, value, 1.0);
}

technique DepthView
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
