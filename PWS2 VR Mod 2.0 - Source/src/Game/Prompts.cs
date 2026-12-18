using System;
using System.Reflection;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerWashVR.Game;

internal static class Prompts
{
	private const string Prefix = "PWVR:";

	private static Sprite? blank;

	private static MelonLogger.Instance? log;

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance logger)
	{
		log = logger;
		MethodInfo[] methods = typeof(GlyphProvider).GetMethods();
		foreach (MethodInfo method in methods)
		{
			ParameterInfo[] parameters = method.GetParameters();
			if (method.Name == "GetGlyph" && parameters.Length >= 1 && parameters[0].ParameterType == typeof(InputAction))
			{
				Patch(harmony, method, "AfterGetGlyph");
			}
			else if (method.Name == "GetGlyphs" && parameters.Length >= 1 && parameters[0].ParameterType == typeof(InputAction))
			{
				Patch(harmony, method, "AfterGetGlyphs");
			}
		}
		methods = typeof(TMPLocalizationGlyphProvider).GetMethods();
		foreach (MethodInfo method2 in methods)
		{
			if (method2.Name == "CreateSpriteTag")
			{
				Patch(harmony, method2, "AfterCreateSpriteTag");
			}
		}
	}

	private static void Patch(HarmonyLib.Harmony harmony, MethodInfo method, string handler)
	{
		try
		{
			harmony.Patch(method, null, new HarmonyMethod(typeof(Prompts).GetMethod(handler, BindingFlags.Static | BindingFlags.NonPublic)));
		}
		catch (Exception ex)
		{
			log?.Warning($"prompts: {method.Name} not patched ({ex.GetType().Name})");
		}
	}

	private static void AfterGetGlyph(ref Sprite __result)
	{
		if (!Patches.VrActive)
		{
			return;
		}
		try
		{
			__result = Blank();
		}
		catch
		{
		}
	}

	private static void AfterGetGlyphs(ref Il2CppReferenceArray<Sprite> __result)
	{
		if (!Patches.VrActive)
		{
			return;
		}
		try
		{
			__result = new Il2CppReferenceArray<Sprite>(new Sprite[1] { Blank() });
		}
		catch
		{
		}
	}

	private static void AfterCreateSpriteTag(ref string __result)
	{
		if (Patches.VrActive)
		{
			__result = "";
		}
	}

	private static Sprite Blank()
	{
		if ((object)blank != null && blank != null)
		{
			return blank;
		}
		Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, mipChain: false)
		{
			name = "PWVR:"
		};
		Color32 clear = new Color32(0, 0, 0, 0);
		Color32[] pixels = new Color32[16];
		for (int index = 0; index < pixels.Length; index++)
		{
			pixels[index] = clear;
		}
		texture.SetPixels32(pixels);
		texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		blank = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
		blank.name = "PWVR:";
		UnityEngine.Object.DontDestroyOnLoad(blank);
		UnityEngine.Object.DontDestroyOnLoad(texture);
		return blank;
	}
}
