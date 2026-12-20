namespace Unity.FallGuys;

/// <summary>
/// The main character material. Handles patterns, colors, and costume masks.
/// </summary>
internal static class FallGuyMaterial
{
	public static Material Create( GameMount mount, string path, MaterialData data )
	{
		var shader = mount.ShaderName( data.Shader );
		var material = Material.Create( path, "shaders/unity/fallguy_shader.shader" );

		bool unlit = shader.Contains( "Unlit", StringComparison.OrdinalIgnoreCase );
		bool additive = shader.Contains( "Additive", StringComparison.OrdinalIgnoreCase ) || data.Float( "_DstBlend" ) == 1;
		bool translucent = additive || data.RenderQueue >= 3000
			|| data.Keywords.Overlaps( ["_SURFACE_TYPE_TRANSPARENT", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON"] );

		material.Set( "g_bUnlit", unlit );
		material.SetFeature( "F_TRANSLUCENT", translucent ? 1 : 0 );
		material.SetFeature( "F_ADDITIVE", additive ? 1 : 0 );
		material.SetFeature( "F_ALPHA_TEST", !translucent && data.Keywords.Contains( "_ALPHATEST_ON" ) ? 1 : 0 );
		material.SetFeature( "F_RENDER_BACKFACES", unlit || data.Float( "_Cull", 2 ) == 0 ? 1 : 0 );

		var colorSlot = data.Textures.ContainsKey( "_BaseMap" ) ? "_BaseMap" : "_MainTex";
		material.SetTexture( mount, "g_tColor", data, colorSlot );
		material.SetTransform( data, colorSlot );

		var baseColor = data.Color( "_BaseColor", data.Color( "_Color", Color.White ) );
		if ( data.Colors.TryGetValue( "_TintColor", out var tint ) )
			baseColor = (tint * 2).WithAlpha( tint.a * 2 );
		material.Set( "g_vMainColor", baseColor.ToLinear() );
		material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );

		var faceplateColor = data.Color( "_FaceColor", Color.White );
		material.Set( "g_vFaceplateColor", faceplateColor.ToLinear() );

		var eyeColor = data.Color( "_EyeColor", Color.Black );
		material.Set( "g_vEyeColor", eyeColor.ToLinear() );

		if ( data.Textures.ContainsKey( "_MetallicRoughness" ) )
		{
			material.SetTexture( mount, "g_tMetallicRoughness", data, "_MetallicRoughness" );
			material.Set( "g_bUseMetallicRoughness", true );
			material.Set( "g_bInvertRoughness", false );
		}
		else if ( data.Textures.ContainsKey( "_MetallicSmoothness" ) )
		{
			material.SetTexture( mount, "g_tMetallicRoughness", data, "_MetallicSmoothness" );
			material.Set( "g_bUseMetallicRoughness", true );
			material.Set( "g_bInvertRoughness", true );
		}
		else
		{
			material.Set( "g_bUseMetallicRoughness", false );
			material.Set( "g_bInvertRoughness", false );
			material.Set( "g_flMetalness", data.Float( "_Metallic" ) );
			material.Set( "g_flRoughness", 1 - data.Float( "_Smoothness", data.Float( "_Glossiness", 0.5f ) ) );
		}

		bool hasMasks = data.Textures.ContainsKey( "_BodyMask" )
		|| data.Textures.ContainsKey( "_CostumeMaskBottom" )
		|| data.Textures.ContainsKey( "_CostumeMaskTop" )
		|| data.Textures.ContainsKey( "_FaceMap" )
		|| data.Textures.ContainsKey( "_SkinPattern" );

		if ( hasMasks )
		{
			material.SetFeature( "F_USE_MASKS", 1 );
			material.SetFeature( "F_ALPHA_TEST", 1 );
			material.Set( "g_bUseMasks", true );

			material.SetTexture( mount, "g_tHideMaskUpper", data, "_CostumeMaskTop" );
			material.SetTexture( mount, "g_tHideMaskLower", data, "_CostumeMaskBottom" );

			material.SetTextureOrDefault( mount, "g_tPatternMask", data, "_SkinPattern", Texture.Black );
			material.SetTextureOrDefault( mount, "g_tFaceEyesMask", data, "_BodyMask", Texture.Black );
		}

		material.Set( "g_flRoughnessRange", data.Float( "_RoughnessRange", 1f ) );

		var normalSlot = data.Textures.ContainsKey( "_NormalMap" ) ? "_NormalMap" : "_BumpMap";
		if ( material.SetTexture( mount, "g_tNormal", data, normalSlot ) )
			material.Set( "g_flNormalStrength", data.Float( "_BumpScale", 1f ) );

		var emissionColor = data.Color( "_EmissionColor", Color.Black );
		float emissivePower = data.Float( "_EmissivePower", 1f );
		bool hasEmission = data.Keywords.Contains( "_EMISSION" ) || data.Textures.ContainsKey( "_EmissionMap" );
		if ( hasEmission )
		{
			if ( hasEmission && data.Textures.ContainsKey( "_EmissionMap" ) )
			{
				material.SetTexture( mount, "g_tEmission", data, "_EmissionMap" );
			}
			else
			{
				material.Set( "g_tEmission", Texture.Black );
			}
			material.SetTexture( mount, "g_tEmission", data, "_EmissionMap" );
			material.Set( "g_vEmissionColor", emissionColor.ToVector() * emissivePower );
			material.Set( "g_fEmissionMin", data.Float( "_EmissionMin", 0f ) );
			material.Set( "g_flEmissionMax", data.Float( "_EmissionMax", 999f ) );
		}

		material.Set( "g_vRimColor", data.Color( "_RimColor", Color.Black ).ToVector() );
		material.Set( "g_flRimPower", data.Float( "_RimPower", 3f ) );

		bool useScrolling = MathF.Abs( data.Float( "_UseScrollingTex", 0f ) ) > 0.5f && data.Textures.ContainsKey( "_ScrollingTex" );
		material.Set( "g_bUseScrollingTex", useScrolling );
		if ( useScrolling )
			material.SetTexture( mount, "g_tScrollingTex", data, "_ScrollingTex" );

		return material;
	}

	public static bool SetTextureOrDefault( this Material material, GameMount mount, string name, MaterialData data, string slot, Texture fallback )
	{
		var texture = mount.LoadTexture( data.Texture( slot ) );
		material.Set( name, texture ?? fallback );
		return texture is not null;
	}

}

/// <summary>
/// Costume material. Colorizable and handles some of the rim features.
/// </summary>
internal static class FallGuyCostumeMaterial
{
	public static Material Create( GameMount mount, string path, MaterialData data )
	{
		var shader = mount.ShaderName( data.Shader );
		var material = Material.Create( path, "shaders/unity/fallguy_costume.shader" );

		bool unlit = shader.Contains( "Unlit", StringComparison.OrdinalIgnoreCase );
		bool additive = shader.Contains( "Additive", StringComparison.OrdinalIgnoreCase ) || data.Float( "_DstBlend" ) == 1;
		bool translucent = additive || data.RenderQueue >= 3000
			|| data.Keywords.Overlaps( ["_SURFACE_TYPE_TRANSPARENT", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON"] );

		material.Set( "g_bUnlit", unlit );
		material.SetFeature( "F_TRANSLUCENT", translucent ? 1 : 0 );
		material.SetFeature( "F_ADDITIVE", additive ? 1 : 0 );
		material.SetFeature( "F_ALPHA_TEST", !translucent && data.Keywords.Contains( "_ALPHATEST_ON" ) ? 1 : 0 );
		material.SetFeature( "F_RENDER_BACKFACES", unlit || data.Float( "_Cull", 2 ) == 0 ? 1 : 0 );

		var colorSlot = data.Textures.ContainsKey( "_BaseMap" ) ? "_BaseMap" : "_MainTex";
		material.SetTexture( mount, "g_tColor", data, colorSlot );
		material.SetTransform( data, colorSlot );

		var baseColor = data.Color( "_BaseColor", data.Color( "_Color", Color.White ) );
		if ( data.Colors.TryGetValue( "_TintColor", out var tint ) )
			baseColor = (tint * 2).WithAlpha( tint.a * 2 );
		material.Set( "g_vMainColor", baseColor.ToLinear() );
		material.Set( "g_flAlphaTestReference", data.Float( "_Cutoff", 0.5f ) );

		var teamColor = data.Color( "_TeamColor", Color.White );
		material.Set( "g_vTeamColor", teamColor.ToLinear() );

		if ( data.Textures.ContainsKey( "_MetallicRoughness" ) )
		{
			material.SetTexture( mount, "g_tMetallicRoughness", data, "_MetallicRoughness" );
			material.Set( "g_bUseMetallicRoughness", true );
			material.Set( "g_bInvertRoughness", false );
		}
		else if ( data.Textures.ContainsKey( "_MetallicSmoothness" ) )
		{
			material.SetTexture( mount, "g_tMetallicRoughness", data, "_MetallicSmoothness" );
			material.Set( "g_bUseMetallicRoughness", true );
			material.Set( "g_bInvertRoughness", true );
		}
		else
		{
			material.Set( "g_bUseMetallicRoughness", false );
			material.Set( "g_bInvertRoughness", false );
			material.Set( "g_flMetalness", data.Float( "_Metallic" ) );
			material.Set( "g_flRoughness", 1 - data.Float( "_Smoothness", data.Float( "_Glossiness", 0.5f ) ) );
		}

		material.Set( "g_flRoughnessRange", data.Float( "_RoughnessRange", 1f ) );

		var normalSlot = data.Textures.ContainsKey( "_NormalMap" ) ? "_NormalMap" : "_BumpMap";
		if ( material.SetTexture( mount, "g_tNormal", data, normalSlot ) )
			material.Set( "g_flNormalStrength", data.Float( "_BumpScale", 1f ) );

		var emissionColor = data.Color( "_EmissionColor", Color.Black );
		float emissivePower = data.Float( "_EmissivePower", 1f );
		bool hasEmission = data.Keywords.Contains( "_EMISSION" ) || data.Textures.ContainsKey( "_EmissionMap" );
		if ( hasEmission )
		{
			if ( hasEmission && data.Textures.ContainsKey( "_EmissionMap" ) )
			{
				material.SetTexture( mount, "g_tEmission", data, "_EmissionMap" );
			}
			else
			{
				material.Set( "g_tEmission", Texture.Black );
			}
			material.SetTexture( mount, "g_tEmission", data, "_EmissionMap" );
			material.Set( "g_vEmissionColor", emissionColor.ToVector() * emissivePower );
			material.Set( "g_fEmissionMin", data.Float( "_EmissionMin", 0f ) );
			material.Set( "g_flEmissionMax", data.Float( "_EmissionMax", 999f ) );
		}

		material.Set( "g_vRimColor", data.Color( "_RimColor", Color.Black ).ToVector() );
		material.Set( "g_flRimPower", data.Float( "_RimPower", 3f ) );

		bool useScrolling = MathF.Abs( data.Float( "_UseScrollingTex", 0f ) ) > 0.5f && data.Textures.ContainsKey( "_ScrollingTex" );
		material.Set( "g_bUseScrollingTex", useScrolling );
		if ( useScrolling )
			material.SetTexture( mount, "g_tScrollingTex", data, "_ScrollingTex" );

		return material;
	}
}
