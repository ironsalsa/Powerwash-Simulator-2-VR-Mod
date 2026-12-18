using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class Player2Save
{
	private static readonly string Folder = Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR");

	private static readonly string FilePath = Path.Combine(Folder, "LocalPlayers.txt");

	private static readonly string OldFilePath = Path.Combine(Folder, "Player2.txt");

	private const int Slots = 2;

	private static MelonLogger.Instance? log;

	private static bool installed;

	private static bool restoring;

	private static readonly ConfigurationManager?[] washer = new ConfigurationManager[2];

	private static readonly CosmeticsManager?[] cosmetics = new CosmeticsManager[2];

	private static readonly IntPtr[] pendingWasher = new IntPtr[2];

	private static readonly int[]?[] savedWasher = new int[2][];

	private static readonly int[]?[] savedCosmetics = new int[2][];

	private static float writeAt = -1f;

	internal static CosmeticsManager? Local;

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance logger)
	{
		if (!installed)
		{
			installed = true;
			log = logger;
			Load();
			Patch(harmony, typeof(ConfigurationManager), "Init", null, "AfterWasherInit");
			string[] array = new string[4] { "SetConfiguration", "SwitchCurrentConfiguration", "UpdateExtension", "UpdateNozzle" };
			foreach (string name in array)
			{
				Patch(harmony, typeof(ConfigurationManager), name, null, "AfterWasherChange");
			}
			Patch(harmony, typeof(CosmeticsManager), "Init", "BeforeCosmeticsInit", "AfterCosmeticsInit");
			array = new string[8] { "ApplyWasherSkin", "ApplyBoots", "ApplyGloves", "ApplyOutfit", "ApplyMask", "ApplyWaterColor", "ApplyWaterEffect", "ApplyVanSkin" };
			foreach (string name2 in array)
			{
				Patch(harmony, typeof(CosmeticsManager), name2, null, "AfterCosmeticChange");
			}
		}
	}

	private static void Patch(HarmonyLib.Harmony harmony, Type target, string method, string? prefix, string? postfix)
	{
		try
		{
			MethodInfo found = AccessTools.Method(target, method);
			if ((object)found == null)
			{
				log?.Msg($"local players: {target.Name}.{method} not found");
			}
			else
			{
				harmony.Patch(found, (prefix == null) ? null : new HarmonyMethod(typeof(Player2Save), prefix), (postfix == null) ? null : new HarmonyMethod(typeof(Player2Save), postfix));
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"local players: {target.Name}.{method} not patched ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static bool Extra(int index)
	{
		if (index >= 1)
		{
			return index < 2;
		}
		return false;
	}

	private static void AfterWasherInit(ConfigurationManager __instance)
	{
		for (int index = 1; index < 2; index++)
		{
			if (pendingWasher[index] != IntPtr.Zero && __instance.Pointer == pendingWasher[index])
			{
				pendingWasher[index] = IntPtr.Zero;
				GiveWasher(index, __instance);
			}
		}
	}

	private static void GiveWasher(int index, ConfigurationManager manager)
	{
		washer[index] = manager;
		int[] saved = savedWasher[index];
		if (saved == null)
		{
			return;
		}
		restoring = true;
		try
		{
			manager.SetConfiguration(saved[0], saved[1], saved[2]);
			log?.Msg($"player {index + 1}: washer {saved[0]} (extension {saved[1]}, nozzle {saved[2]}) given back");
		}
		catch (Exception ex)
		{
			log?.Msg($"player {index + 1}: washer not given back ({ex.GetType().Name}: {ex.Message})");
		}
		finally
		{
			restoring = false;
		}
	}

	private static void AfterWasherChange(ConfigurationManager __instance)
	{
		if (restoring)
		{
			return;
		}
		try
		{
			for (int index = 1; index < 2; index++)
			{
				ConfigurationManager known = washer[index];
				if (known != null && known != null && known.Pointer == __instance.Pointer)
				{
					writeAt = Time.unscaledTime + 1f;
					break;
				}
			}
		}
		catch
		{
		}
	}

	private static void BeforeCosmeticsInit(int viewportIndex, bool remotePlayer)
	{
		if (Extra(viewportIndex) && !remotePlayer)
		{
			restoring = true;
		}
	}

	private static void AfterCosmeticsInit(CosmeticsManager __instance, EquipmentManager equipmentManager, int viewportIndex, bool remotePlayer)
	{
		if (viewportIndex == 0 && !remotePlayer)
		{
			Local = __instance;
		}
		if (!Extra(viewportIndex) | remotePlayer)
		{
			return;
		}
		cosmetics[viewportIndex] = __instance;
		try
		{
			ConfigurationManager manager = equipmentManager?.ConfigurationManager;
			if (manager != null)
			{
				if (manager.Initialized)
				{
					GiveWasher(viewportIndex, manager);
				}
				else
				{
					washer[viewportIndex] = manager;
					pendingWasher[viewportIndex] = manager.Pointer;
				}
			}
			restoring = true;
			int[] saved = savedCosmetics[viewportIndex];
			if (saved != null)
			{
				CosmeticIds ids = new CosmeticIds
				{
					WasherSkinId = saved[0],
					GloveId = saved[1],
					OutfitId = saved[2],
					BootsId = saved[3],
					MaskId = saved[4],
					WaterColorId = saved[5],
					WaterEffectId = saved[6],
					VanSkinId = saved[7]
				};
				__instance.SetCosmetics(ids);
				log?.Msg($"player {viewportIndex + 1}: cosmetics given back");
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"player {viewportIndex + 1}: cosmetics not given back ({ex.GetType().Name}: {ex.Message})");
		}
		finally
		{
			restoring = false;
		}
	}

	private static void AfterCosmeticChange(CosmeticsManager __instance)
	{
		if (restoring)
		{
			return;
		}
		try
		{
			int index = __instance.m_viewportIndex;
			if (Extra(index) && !__instance.m_remotePlayer && __instance.Initialized)
			{
				cosmetics[index] = __instance;
				writeAt = Time.unscaledTime + 1f;
			}
		}
		catch
		{
		}
	}

	internal static void Update()
	{
		if (writeAt < 0f || Time.unscaledTime < writeAt)
		{
			return;
		}
		writeAt = -1f;
		try
		{
			for (int index = 1; index < 2; index++)
			{
				ConfigurationManager manager = washer[index];
				if (manager != null && manager != null && manager.Initialized)
				{
					WasherConfiguration config = manager.CurrentConfiguration;
					if (config != null && (object)config.PressureGun != null)
					{
						savedWasher[index] = new int[3]
						{
							config.PressureGun.UniqueId,
							((object)config.Extension == null) ? (-1) : config.Extension.UniqueId,
							((object)config.Nozzle == null) ? (-1) : config.Nozzle.UniqueId
						};
					}
				}
				CosmeticsManager look = cosmetics[index];
				if ((object)look != null && look != null && look.Initialized)
				{
					CosmeticIds ids = look.GetIds();
					savedCosmetics[index] = new int[8] { ids.WasherSkinId, ids.GloveId, ids.OutfitId, ids.BootsId, ids.MaskId, ids.WaterColorId, ids.WaterEffectId, ids.VanSkinId };
				}
			}
			Write();
		}
		catch (Exception ex)
		{
			log?.Msg($"local players: choices not saved ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void Write()
	{
		Directory.CreateDirectory(Folder);
		List<string> lines = new List<string> { "# PowerWash VR - splitscreen player 2: washer (gun extension nozzle) and cosmetics" };
		for (int index = 1; index < 2; index++)
		{
			int[] w = savedWasher[index];
			if (w != null)
			{
				lines.Add($"p{index + 1} washer " + string.Join(' ', w));
			}
			int[] c = savedCosmetics[index];
			if (c != null)
			{
				lines.Add($"p{index + 1} cosmetics " + string.Join(' ', c));
			}
		}
		File.WriteAllLines(FilePath, lines);
		log?.Msg("local players: washers and cosmetics saved");
	}

	private static void Load()
	{
		try
		{
			if (File.Exists(FilePath))
			{
				string[] array = File.ReadAllLines(FilePath);
				for (int i = 0; i < array.Length; i++)
				{
					string[] parts = array[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
					if (parts.Length >= 3 && parts[0].Length == 2 && parts[0][0] == 'p' && int.TryParse(parts[0].Substring(1), out var player))
					{
						Read(player - 1, parts[1], parts.Skip(2));
					}
				}
			}
			else
			{
				if (!File.Exists(OldFilePath))
				{
					return;
				}
				string[] array = File.ReadAllLines(OldFilePath);
				for (int i = 0; i < array.Length; i++)
				{
					string[] parts2 = array[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
					if (parts2.Length >= 2)
					{
						Read(1, parts2[0], parts2.Skip(1));
					}
				}
			}
		}
		catch
		{
		}
	}

	private static void Read(int index, string kind, IEnumerable<string> numbers)
	{
		if (!Extra(index))
		{
			return;
		}
		int[] values = numbers.Select((string part) => (!int.TryParse(part, out var result)) ? int.MinValue : result).ToArray();
		if (!values.Contains(int.MinValue))
		{
			if (kind == "washer" && values.Length == 3)
			{
				savedWasher[index] = values;
			}
			else if (kind == "cosmetics" && values.Length == 8)
			{
				savedCosmetics[index] = values;
			}
		}
	}
}
