#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

float4x4 cWorld;
float4x4 cViewProjection;

struct VSInput
{
	float4 Position : POSITION0;
	float3 Normal : NORMAL0;
	float2 TexCoord : TEXCOORD0;
};

struct VSOutput
{
	float4 Position : OUT_POSITION;
	float4 PosCopy : TEXCOORD0;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	float4 worldPosition = mul(float4(input.Position.xyz, 1.0), cWorld);
	output.Position = mul(worldPosition, cViewProjection);
	output.PosCopy = output.Position;
	return output;
}

float4 PS(VSOutput input) : OUT_COLOR
{
	// Projected (clip-space) depth of the nearest opaque surface, stored in the red channel.
	// Water.fx converts it to a linear camera distance using the near/far planes.
	float depth = input.PosCopy.z / input.PosCopy.w;
	return float4(depth, 0.0, 0.0, 1.0);
}

technique Depth
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
