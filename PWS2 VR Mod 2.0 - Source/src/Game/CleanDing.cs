using System;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class CleanDing
{
	internal static Haptics? Haptics;

	private static bool installed;

	private static float lastAt = -1f;

	private static int logged;

	private static int seen;

	private static MelonLogger.Instance? log;

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance log)
	{
		if (!installed)
		{
			installed = true;
			CleanDing.log = log;
			Patch(harmony, log, typeof(WashGameplaySession), "CompleteWashTarget", "AfterWashed");
			Patch(harmony, log, typeof(WashGameplaySession), "OnSurfaceCleanedNonHost", "AfterWashed");
			Patch(harmony, log, typeof(HubGameplayStateBase), "ShowFurnitureCleanedToastMessage", "After");
		}
	}

	private static void Patch(HarmonyLib.Harmony harmony, MelonLogger.Instance log, Type type, string name, string postfix)
	{
		try
		{
			harmony.Patch(AccessTools.Method(type, name), null, new HarmonyMethod(typeof(CleanDing), postfix));
		}
		catch (Exception ex)
		{
			log.Msg($"clean ding: {type.Name}.{name} not hooked ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void AfterWashed()
	{
		Rumble(null);
	}

	private static void After(GameplayStateBase __instance)
	{
		Rumble(__instance);
	}

	private static void Rumble(GameplayStateBase? state)
	{
		if (seen++ < 3)
		{
			log?.Msg($"clean ding: item cleaned (VR {Patches.VrActive})");
		}
		if (!Patches.VrActive || Haptics == null)
		{
			return;
		}
		try
		{
			PwsScreenViewport viewport = state?.Viewport;
			if ((object)viewport != null && viewport != null && viewport.ViewportIndex != 0)
			{
				return;
			}
			float now = Time.unscaledTime;
			if (!(now - lastAt < 0.15f))
			{
				lastAt = now;
				Haptics.Pulse(rightHand: true, 0.7f, 0.08f);
				Haptics.Pulse(rightHand: false, 0.7f, 0.08f);
				if (logged++ < 3)
				{
					log?.Msg("clean ding: rumble on both controllers");
				}
			}
		}
		catch
		{
		}
	}
}
