#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

texture2D SourceMap;
sampler2D SourceSampler = sampler_state
{
	Texture = <SourceMap>;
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
	return float4(tex2D(SourceSampler, input.ScreenUv).rgb, 1.0);
}

technique Blit
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
