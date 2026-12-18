using System;
using System.Reflection;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class Couch
{
	private static MelonLogger.Instance? log;

	private static bool installed;

	private static PwsScreenViewport? cursorViewport;

	private static int cursorIndex;

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance logger)
	{
		if (!installed)
		{
			installed = true;
			log = logger;
			Patch(harmony, typeof(GameplayStateBase), "OnPaused", "BeforePaused", null);
			Patch(harmony, typeof(ControllerCursor), "Update", "BeforeCursorUpdate", "AfterCursorUpdate");
		}
	}

	private static void Patch(HarmonyLib.Harmony harmony, Type target, string method, string? prefix, string? postfix)
	{
		try
		{
			MethodInfo found = AccessTools.Method(target, method);
			if ((object)found == null)
			{
				log?.Msg($"couch: {target.Name}.{method} not found");
			}
			else
			{
				harmony.Patch(found, (prefix == null) ? null : new HarmonyMethod(typeof(Couch), prefix), (postfix == null) ? null : new HarmonyMethod(typeof(Couch), postfix));
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"couch: {target.Name}.{method} not patched ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static bool BeforePaused(GameplayStateBase __instance)
	{
		if (Patches.VrActive)
		{
			return true;
		}
		try
		{
			if (__instance.m_paused)
			{
				return true;
			}
			PwsScreenViewport viewport = __instance.Viewport;
			if ((object)viewport == null || viewport == null || viewport.ViewportIndex == 0)
			{
				return true;
			}
			if (!viewport.IsCommonMenuFullyHidden)
			{
				return false;
			}
			__instance.ClearAllViewportOverlays();
			Transform menu = viewport.m_commonMenuTransform;
			if ((object)menu != null && menu != null && !menu.gameObject.activeSelf)
			{
				menu.gameObject.SetActive(value: true);
				log?.Msg($"couch: player {viewport.ViewportIndex + 1}'s pause menu switched on");
			}
			__instance.ShowCommonMenu();
			return false;
		}
		catch (Exception ex)
		{
			log?.Msg($"couch: pause for player 2 failed ({ex.GetType().Name}: {ex.Message})");
			return true;
		}
	}

	private static void BeforeCursorUpdate(ControllerCursor __instance)
	{
		cursorViewport = null;
		if (Patches.VrActive)
		{
			return;
		}
		try
		{
			PwsScreenViewport viewport = __instance.m_viewport;
			if ((object)viewport != null && !(viewport == null))
			{
				int index = viewport.ViewportIndex;
				if (index != 0 && !viewport.IsCommonMenuFullyHidden)
				{
					cursorViewport = viewport;
					cursorIndex = index;
					viewport._ViewportIndex_k__BackingField = 0;
				}
			}
		}
		catch
		{
			cursorViewport = null;
		}
	}

	private static void AfterCursorUpdate()
	{
		if ((object)cursorViewport != null)
		{
			try
			{
				cursorViewport._ViewportIndex_k__BackingField = cursorIndex;
			}
			catch
			{
			}
			cursorViewport = null;
		}
	}
}
