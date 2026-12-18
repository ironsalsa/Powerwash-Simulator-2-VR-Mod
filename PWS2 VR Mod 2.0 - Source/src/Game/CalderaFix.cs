using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using Il2CppSystem.Collections.Generic;
using Il2CppSystem.Threading.Tasks;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class CalderaFix
{
	private static MelonLogger.Instance? log;

	private static bool installed;

	private static readonly System.Collections.Generic.Dictionary<long, bool> calderaJob = new System.Collections.Generic.Dictionary<long, bool>();

	private static readonly System.Collections.Generic.List<(Il2CppSystem.Collections.Generic.Dictionary<int, FreePlaySaveData> Jobs, int Id, FreePlaySaveData Save)> setAside = new System.Collections.Generic.List<(Il2CppSystem.Collections.Generic.Dictionary<int, FreePlaySaveData>, int, FreePlaySaveData)>();

	private static Task? cleanup;

	private static float giveBackBy;

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance logger)
	{
		if (installed)
		{
			return;
		}
		installed = true;
		log = logger;
		try
		{
			harmony.Patch(AccessTools.Method(typeof(SaveManagerCampaigns), "IsGameModeInProgress"), new HarmonyMethod(typeof(CalderaFix), "BeforeInProgress"));
			harmony.Patch(AccessTools.Method(typeof(SaveManagerCampaigns), "CleanUpModeProgress"), new HarmonyMethod(typeof(CalderaFix), "BeforeCleanUp"), new HarmonyMethod(typeof(CalderaFix), "AfterCleanUp"));
		}
		catch (Exception ex)
		{
			logger.Msg($"caldera fix: not installed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static bool BeforeInProgress(SaveManagerCampaigns __instance, GameMode __0, CampaignSaveData __1, GameJob __2, ref bool __result)
	{
		if (__0 != GameMode.BonusJob)
		{
			return true;
		}
		try
		{
			Il2CppSystem.Collections.Generic.Dictionary<int, FreePlaySaveData> jobs = __1?.Jobs?.m_bonusJobs;
			if (jobs == null || (object)__2 == null)
			{
				return true;
			}
			Campaign campaign = __instance.m_gameDataManifest?.GetCampaign(__1.CampaignUniqueId);
			int starting = __2.UniqueId;
			bool other = false;
			bool skipped = false;
			foreach (Il2CppSystem.Collections.Generic.KeyValuePair<int, FreePlaySaveData> item in jobs)
			{
				FreePlaySaveData save = item.Value;
				if (save != null && save.JobUniqueID != starting)
				{
					if (FinishedCaldera(campaign, save))
					{
						skipped = true;
					}
					else
					{
						other = true;
					}
				}
			}
			if (!skipped)
			{
				return true;
			}
			__result = other;
			log?.Msg(other ? "caldera fix: another bonus job is in progress (finished Caldera Chronicles levels not counted)" : "caldera fix: no bonus-progress reset asked (only finished Caldera Chronicles levels were saved)");
			return false;
		}
		catch (Exception ex)
		{
			log?.Msg($"caldera fix: check left to the game ({ex.GetType().Name}: {ex.Message})");
			return true;
		}
	}

	private static void BeforeCleanUp(SaveManagerCampaigns __instance, GameMode __0)
	{
		if (__0 != GameMode.BonusJob)
		{
			return;
		}
		try
		{
			GiveBack();
			Il2CppSystem.Collections.Generic.List<CampaignSaveData> campaigns = __instance.m_saveManager?.PlayerSaveData?.Progress?.m_campaigns;
			if (campaigns == null)
			{
				return;
			}
			for (int index = 0; index < campaigns.Count; index++)
			{
				CampaignSaveData saveData = campaigns[index];
				Il2CppSystem.Collections.Generic.Dictionary<int, FreePlaySaveData> jobs = saveData?.Jobs?.m_bonusJobs;
				if (jobs == null)
				{
					continue;
				}
				Campaign campaign = __instance.m_gameDataManifest?.GetCampaign(saveData.CampaignUniqueId);
				System.Collections.Generic.List<(int, FreePlaySaveData)> keep = new System.Collections.Generic.List<(int, FreePlaySaveData)>();
				foreach (Il2CppSystem.Collections.Generic.KeyValuePair<int, FreePlaySaveData> entry in jobs)
				{
					FreePlaySaveData save = entry.Value;
					if (save != null && FinishedCaldera(campaign, save))
					{
						keep.Add((entry.Key, save));
					}
				}
				foreach (var (id, save2) in keep)
				{
					jobs.Remove(id);
					setAside.Add((jobs, id, save2));
				}
			}
			if (setAside.Count > 0)
			{
				log?.Msg($"caldera fix: {setAside.Count} finished Caldera Chronicles level(s) kept out of the bonus progress reset");
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"caldera fix: reset not guarded ({ex.GetType().Name}: {ex.Message})");
			GiveBack();
		}
	}

	private static void AfterCleanUp(Task __result)
	{
		if (setAside.Count != 0)
		{
			cleanup = __result;
			giveBackBy = Time.unscaledTime + 60f;
		}
	}

	internal static void Update()
	{
		if (setAside.Count == 0)
		{
			return;
		}
		try
		{
			if (cleanup != null && !cleanup.IsCompleted && Time.unscaledTime < giveBackBy)
			{
				return;
			}
		}
		catch
		{
		}
		GiveBack();
	}

	private static void GiveBack()
	{
		if (setAside.Count == 0)
		{
			return;
		}
		int back = 0;
		foreach (var (jobs, id, save) in setAside)
		{
			try
			{
				if (!jobs.ContainsKey(id))
				{
					jobs.Add(id, save);
					back++;
				}
			}
			catch
			{
			}
		}
		setAside.Clear();
		cleanup = null;
		log?.Msg($"caldera fix: {back} finished Caldera Chronicles level(s) given back after the reset");
	}

	private static bool FinishedCaldera(Campaign? campaign, FreePlaySaveData save)
	{
		if (save.WashProgress >= 0.9999f)
		{
			return IsCaldera(campaign, save.JobUniqueID);
		}
		return false;
	}

	private static bool IsCaldera(Campaign? campaign, int jobId)
	{
		if ((object)campaign == null)
		{
			return false;
		}
		long key = ((long)campaign.UniqueId << 32) | (uint)jobId;
		if (calderaJob.TryGetValue(key, out var known))
		{
			return known;
		}
		System.Collections.Generic.List<string> text = new System.Collections.Generic.List<string>();
		System.Collections.Generic.List<string> campaignText = new System.Collections.Generic.List<string>();
		try
		{
			campaignText.Add(campaign.name);
		}
		catch
		{
		}
		try
		{
			campaignText.Add(campaign.m_uniqueName ?? "");
		}
		catch
		{
		}
		try
		{
			campaignText.Add(campaign.LocalizationId ?? "");
		}
		catch
		{
		}
		try
		{
			GameJob job = campaign.GetGameJob(jobId);
			if ((object)job != null)
			{
				text.Add(job.name);
				text.Add(job.m_uniqueName ?? "");
				CampaignJobPackReference pack = null;
				if (campaign.FindJobPack(job, out pack) && pack != null)
				{
					try
					{
						text.Add(pack.DLCPackSettings?.TitleLocalized ?? "");
					}
					catch
					{
					}
					try
					{
						text.Add(pack.DLCPackSettings?.ID?.ToString() ?? "");
					}
					catch
					{
					}
					try
					{
						text.Add(pack.DLCPackSettings?.m_titleTerm?.TableEntryReference.Key ?? "");
					}
					catch
					{
					}
					try
					{
						text.Add(pack.ContentPack?.name ?? "");
					}
					catch
					{
					}
				}
			}
		}
		catch
		{
		}
		string joined = string.Join(" | ", text);
		string campaignJoined = string.Join(" | ", campaignText);
		bool caldera = (joined + campaignJoined).Replace(" ", "").Replace("_", "").Replace("-", "")
			.Contains("calderachronicles", StringComparison.OrdinalIgnoreCase) || campaignText.Any((string part) => part.EndsWith("XCC", StringComparison.OrdinalIgnoreCase) || part.Contains("_XCC", StringComparison.OrdinalIgnoreCase) || string.Equals(part, "XCC", StringComparison.OrdinalIgnoreCase));
		joined = "campaign " + campaignJoined + "; job " + joined;
		calderaJob[key] = caldera;
		log?.Msg($"caldera fix: bonus job {jobId} ({joined}) {(caldera ? "is" : "is not")} Caldera Chronicles");
		return caldera;
	}
}
