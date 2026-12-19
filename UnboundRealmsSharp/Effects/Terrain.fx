#if OPENGL
	#define OUT_POSITION POSITION
	#define OUT_COLOR COLOR0
#else
	#define OUT_POSITION SV_POSITION
	#define OUT_COLOR SV_TARGET
#endif

float4x4 cViewProjection;
float3 cSunDirection;
float3 cSunColor;
float3 cAmbientColor;
float4 cSplatParams;
float2 cDetailTiling;
float4 cTint;

texture2D SplatMap;
sampler2D SplatSampler = sampler_state
{
	Texture = <SplatMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = Linear;
	AddressU = Clamp;
	AddressV = Clamp;
};

texture2D GrassMap;
sampler2D GrassSampler = sampler_state
{
	Texture = <GrassMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = Linear;
	AddressU = Wrap;
	AddressV = Wrap;
};

texture2D RockMap;
sampler2D RockSampler = sampler_state
{
	Texture = <RockMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = Linear;
	AddressU = Wrap;
	AddressV = Wrap;
};

texture2D SnowMap;
sampler2D SnowSampler = sampler_state
{
	Texture = <SnowMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = Linear;
	AddressU = Wrap;
	AddressV = Wrap;
};

texture2D SandMap;
sampler2D SandSampler = sampler_state
{
	Texture = <SandMap>;
	MinFilter = Linear;
	MagFilter = Linear;
	MipFilter = Linear;
	AddressU = Wrap;
	AddressV = Wrap;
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
	float2 TexCoord : TEXCOORD2;
};

VSOutput VS(VSInput input)
{
	VSOutput output;
	output.Position = mul(float4(input.Position.xyz, 1.0), cViewProjection);
	output.WorldPosition = input.Position.xyz;
	output.Normal = input.Normal;
	output.TexCoord = input.TexCoord;
	return output;
}

float4 PS(VSOutput input) : OUT_COLOR
{
	float2 splatUV = input.WorldPosition.xz * cSplatParams.xy + cSplatParams.zw;
	float4 splat = tex2D(SplatSampler, splatUV);

	float2 detailUV = input.TexCoord * cDetailTiling;
	float4 grass = tex2D(GrassSampler, detailUV);
	float4 rock = tex2D(RockSampler, detailUV);
	float4 snow = tex2D(SnowSampler, detailUV);
	float4 sand = tex2D(SandSampler, detailUV);

	float weightGrass = splat.r * (0.75 + 0.5 * grass.a);
	float weightRock = splat.g * (0.75 + 0.5 * rock.a);
	float weightSnow = splat.b * (0.75 + 0.5 * snow.a);
	float weightSand = splat.a * (0.75 + 0.5 * sand.a);
	float weightSum = weightGrass + weightRock + weightSnow + weightSand;

	if (weightSum < 0.0001)
	{
		weightGrass = 1.0;
		weightSum = 1.0;
	}

	float3 albedo = (
		grass.rgb * weightGrass +
		rock.rgb * weightRock +
		snow.rgb * weightSnow +
		sand.rgb * weightSand) / weightSum;

	float3 normal = normalize(input.Normal);
	float diffuse = saturate(dot(normal, normalize(cSunDirection)));
	float3 lighting = cAmbientColor + cSunColor * diffuse;

	float3 color = albedo * lighting;
	color = lerp(color, cTint.rgb, cTint.a);
	return float4(color, 1.0);
}

technique Terrain
{
	pass Pass1
	{
		VertexShader = compile vs_3_0 VS();
		PixelShader = compile ps_3_0 PS();
	}
}
