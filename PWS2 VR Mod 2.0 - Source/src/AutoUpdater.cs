using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using MelonLoader.Utils;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace PowerWashVR;

internal static class AutoUpdater
{
	private enum Step
	{
		Off,
		Ready,
		Release,
		Download,
		Done
	}

	private const string LatestRelease = "https://api.github.com/repos/Minibattle/Powerwash-Simulator-2-VR-Mod/releases/latest";

	private static readonly string Folder = Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR");

	private static readonly string FirstBootMarker = Path.Combine(Folder, "first-boot.done");

	private static Step step = Step.Off;

	private static MelonLogger.Instance? log;

	private static string? target;

	private static UnityWebRequest? request;

	private static string remoteVersion = "";

	private static string expectedHash = "";

	private static float startAt;

	internal static string? Installed { get; private set; }

	internal static void Start(Settings settings, MelonLogger.Instance logger)
	{
		log = logger;
		try
		{
			Directory.CreateDirectory(Folder);
			if (!File.Exists(FirstBootMarker))
			{
				File.WriteAllText(FirstBootMarker, DateTime.Now.ToString("s"));
				logger.Msg("updates: first start of the mod - no update check this time");
				return;
			}
		}
		catch
		{
			return;
		}
		if (!settings.AutoUpdate)
		{
			logger.Msg("updates: VR Mod Auto-Updates is off");
			return;
		}
		target = ModPath();
		if (target == null)
		{
			logger.Msg("updates: the mod's own file was not found; not updating");
			return;
		}
		startAt = Time.realtimeSinceStartup + 5f;
		step = Step.Ready;
	}

	internal static void Update()
	{
		Step step = AutoUpdater.step;
		if ((step == Step.Off || step == Step.Done) ? true : false)
		{
			return;
		}
		try
		{
			switch (AutoUpdater.step)
			{
			case Step.Ready:
				if (!(Time.realtimeSinceStartup < startAt))
				{
					request = Get("https://api.github.com/repos/Minibattle/Powerwash-Simulator-2-VR-Mod/releases/latest", api: true);
					AutoUpdater.step = Step.Release;
				}
				break;
			case Step.Release:
				if (request != null && request.isDone)
				{
					byte[] json = Finish(out var found);
					if (!found || json == null)
					{
						Stop("no release found on GitHub");
					}
					else
					{
						Release(Encoding.UTF8.GetString(json));
					}
				}
				break;
			case Step.Download:
				if (request != null && request.isDone)
				{
					byte[] zip = Finish(out var ok);
					if (!ok || zip == null)
					{
						Stop("the Update Files zip could not be downloaded");
					}
					else
					{
						Install(zip);
					}
				}
				break;
			}
		}
		catch (Exception ex)
		{
			Stop($"failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void Release(string json)
	{
		JObject root = JObject.Parse(json);
		string tag = ((string?)root["tag_name"]) ?? "";
		string title = ((string?)root["name"]) ?? "";
		int[] local = Parse("2.1");
		int[] tagged = Parse(tag) ?? Parse(title);
		if (tagged != null && Compare(tagged, local) <= 0)
		{
			log?.Msg($"updates: up to date ({"2.1"}; latest release {string.Join('.', tagged)})");
			step = Step.Done;
			return;
		}
		string url = null;
		JToken assets = root["assets"];
		if (assets != null)
		{
			foreach (JToken asset in assets.Children())
			{
				string name = ((string?)asset["name"]) ?? "";
				if (new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).StartsWith("updatefiles") && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
				{
					url = (string?)asset["browser_download_url"];
					break;
				}
			}
		}
		if (string.IsNullOrEmpty(url))
		{
			Stop("the latest release (\"" + tag + "\") has no Update Files zip");
			return;
		}
		log?.Msg($"updates: release \"{tag}\" may be newer than {"2.1"}; downloading its Update Files");
		request = Get(url, api: false);
		step = Step.Download;
	}

	private static void Install(byte[] zip)
	{
		Dictionary<string, byte[]> dictionary = FromZip(zip, "version.txt", "PowerWashVR.dll");
		dictionary.TryGetValue("version.txt", out byte[] versionBytes);
		dictionary.TryGetValue("PowerWashVR.dll", out byte[] dll);
		if (versionBytes == null || dll == null)
		{
			Stop("the Update Files zip has no Update Files/version.txt and PowerWashVR.dll");
			return;
		}
		string[] lines = Encoding.UTF8.GetString(versionBytes).Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
		int[] remote = ((lines.Length != 0) ? Parse(lines[0]) : null);
		if (remote == null)
		{
			Stop("version.txt is not readable");
			return;
		}
		remoteVersion = string.Join('.', remote);
		if (Compare(remote, Parse("2.1")) <= 0)
		{
			log?.Msg($"updates: up to date ({"2.1"}; Update Files has {remoteVersion})");
			step = Step.Done;
			return;
		}
		expectedHash = (from line in lines.Skip(1)
			select Regex.Match(line, "[0-9a-fA-F]{64}") into match
			where match.Success
			select match.Value.ToLowerInvariant()).FirstOrDefault() ?? "";
		if (dll.Length < 100000 || dll[0] != 77 || dll[1] != 90)
		{
			Stop("Update Files/PowerWashVR.dll is not a valid mod file");
			return;
		}
		string hash = Sha256.Hex(dll);
		if (expectedHash.Length > 0 && hash != expectedHash)
		{
			Stop("Update Files/PowerWashVR.dll does not match version.txt's hash");
			return;
		}
		Replace(target, dll);
		Installed = remoteVersion;
		step = Step.Done;
		log?.Msg($"updates: PWS2 VR Mod {remoteVersion} downloaded and put in place - it is used from the next start of the game (this run stays on {"2.1"}; the previous file is kept in UserData/PowerWashVR)");
	}

	private static Dictionary<string, byte[]> FromZip(byte[] zip, params string[] names)
	{
		Dictionary<string, byte[]> result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
		Type archiveType = Assembly.Load("System.IO.Compression").GetType("System.IO.Compression.ZipArchive", throwOnError: true);
		using MemoryStream stream = new MemoryStream(zip);
		IDisposable archive = (IDisposable)Activator.CreateInstance(archiveType, stream);
		using (archive)
		{
			foreach (object entry in (IEnumerable)archiveType.GetProperty("Entries").GetValue(archive))
			{
				Type entryType = entry.GetType();
				string path = ((string)entryType.GetProperty("FullName").GetValue(entry)).Replace('\\', '/');
				string file = path.Substring(path.LastIndexOf('/') + 1);
				if (!names.Contains(file, StringComparer.OrdinalIgnoreCase))
				{
					continue;
				}
				bool inFolder = path.Contains("Update Files/", StringComparison.OrdinalIgnoreCase);
				if (result.ContainsKey(file) && !inFolder)
				{
					continue;
				}
				using Stream open = (Stream)entryType.GetMethod("Open", Type.EmptyTypes).Invoke(entry, null);
				using MemoryStream copy = new MemoryStream();
				open.CopyTo(copy);
				result[file] = copy.ToArray();
			}
		}
		return result;
	}

	private static UnityWebRequest Get(string url, bool api)
	{
		UnityWebRequest web = UnityWebRequest.Get(url);
		try
		{
			web.SetRequestHeader("User-Agent", "PWS2-VR-Mod-Updater");
			if (api)
			{
				web.SetRequestHeader("Accept", "application/vnd.github+json");
			}
		}
		catch
		{
		}
		web.timeout = 60;
		web.SendWebRequest();
		return web;
	}

	private static byte[]? Finish(out bool ok)
	{
		UnityWebRequest web = request;
		request = null;
		try
		{
			long responseCode = web.responseCode;
			ok = responseCode >= 200 && responseCode < 300 && string.IsNullOrEmpty(web.error);
			Il2CppStructArray<byte> data = web.downloadHandler?.data;
			return (data == null) ? null : ((byte[]?)data);
		}
		finally
		{
			web.Dispose();
		}
	}

	private static void Stop(string why)
	{
		step = Step.Done;
		request?.Dispose();
		request = null;
		log?.Msg("updates: " + why + "; not updating");
	}

	private static string? ModPath()
	{
		string location = typeof(AutoUpdater).Assembly.Location;
		if (!string.IsNullOrEmpty(location) && File.Exists(location))
		{
			return location;
		}
		string standard = Path.Combine(MelonEnvironment.ModsDirectory, "PowerWashVR.dll");
		if (!File.Exists(standard))
		{
			return null;
		}
		return standard;
	}

	private static void Replace(string path, byte[] dll)
	{
		string fresh = path + ".download";
		File.WriteAllBytes(fresh, dll);
		string previous = Path.Combine(Folder, "PowerWashVR-previous.dll");
		try
		{
			if (File.Exists(previous))
			{
				File.Delete(previous);
			}
			File.Move(path, previous);
		}
		catch
		{
		}
		if (File.Exists(path))
		{
			File.Copy(fresh, path, overwrite: true);
		}
		else
		{
			File.Move(fresh, path);
		}
		if (File.Exists(fresh))
		{
			File.Delete(fresh);
		}
	}

	private static int[]? Parse(string text)
	{
		Match match = Regex.Match(text ?? "", "\\d+(\\.\\d+)+");
		if (!match.Success)
		{
			match = Regex.Match(text ?? "", "(?<![A-Za-z])\\d+");
		}
		if (!match.Success)
		{
			return null;
		}
		return (from part in match.Value.Split('.')
			select int.TryParse(part, out var result) ? result : 0).ToArray();
	}

	private static int Compare(int[] a, int[] b)
	{
		for (int index = 0; index < Math.Max(a.Length, b.Length); index++)
		{
			int x = ((index < a.Length) ? a[index] : 0);
			int y = ((index < b.Length) ? b[index] : 0);
			if (x != y)
			{
				return x.CompareTo(y);
			}
		}
		return 0;
	}
}
