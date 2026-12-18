using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Il2CppFuturLab;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.Settings;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Collections;
using Il2CppSystem.Collections.Generic;
using Il2CppTMPro;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class VrSettings
{
	private enum RowKind
	{
		Toggle,
		Dropdown,
		Slider
	}

	private sealed class ModRow
	{
		internal string Label = "";

		internal RowKind Kind;

		internal System.Func<Settings, bool>? On;

		internal System.Action<Settings>? Flip;

		internal string[] Options = System.Array.Empty<string>();

		internal System.Func<Settings, int>? GetIndex;

		internal System.Action<Settings, int>? SetIndex;

		internal float Min;

		internal float Max;

		internal System.Func<Settings, float>? GetValue;

		internal System.Action<Settings, float>? SetValue;

		internal System.Func<float, string> Format = (float value) => value.ToString("0");

		internal GameObject? Row;

		internal Toggle? Toggle;

		internal TMP_Dropdown? Dropdown;

		internal Slider? Slider;

		internal TextMeshProUGUI? Text;

		internal TMP_Text? ValueText;

		internal int LastIndex = -1;

		internal float LastValue = float.NaN;

		internal bool Alive
		{
			get
			{
				if ((object)Row != null)
				{
					return Row != null;
				}
				return false;
			}
		}
	}

	private readonly MelonLogger.Instance log;

	private static readonly string Folder = Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR");

	private readonly string path = Path.Combine(Folder, "VrVideoSettings.txt");

	private readonly string gameplayPath = Path.Combine(Folder, "VrGameplaySettings.txt");

	private readonly string flatPath = Path.Combine(Folder, "FlatSettings.txt");

	private readonly string markerPath = Path.Combine(Folder, "vr-settings-in-use.marker");

	private readonly System.Collections.Generic.HashSet<SettingType> videoTypes = new System.Collections.Generic.HashSet<SettingType>();

	private readonly System.Collections.Generic.HashSet<SettingType> gameplayTypes = new System.Collections.Generic.HashSet<SettingType>();

	private SettingsManager? manager;

	private SettingsSaveManager? saver;

	private readonly System.Collections.Generic.HashSet<SettingType> owned = new System.Collections.Generic.HashSet<SettingType>();

	private readonly System.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object?> flat = new System.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object>();

	private bool active;

	private float nextTry;

	private float nextPoll;

	private float nextLabels;

	private float valuesLogAt = -1f;

	private int failures;

	private int vsyncChecks;

	private string lastPipeline = "";

	internal static bool Applying;

	private float loggedRenderScale = -1f;

	private int loggedResolutionSkips;

	private static float endedAt = -100f;

	private const string FileHeader = "# PowerWash VR video settings v2";

	internal static bool UnfilteredOptions;

	private string lastVibration = "";

	private int fullscreenLogged;

	private int itemListsLogged;

	private string lastItems = "";

	private static readonly System.Collections.Generic.List<Il2CppSystem.Object> KeepAlive = new System.Collections.Generic.List<Il2CppSystem.Object>();

	private static readonly System.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> keys = new System.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object>();

	private static readonly System.Collections.Generic.HashSet<System.IntPtr> goodClasses = new System.Collections.Generic.HashSet<System.IntPtr>();

	private int repairs;

	private readonly System.Collections.Generic.List<(SettingType Type, Il2CppSystem.Object Value)> swapped = new System.Collections.Generic.List<(SettingType, Il2CppSystem.Object)>();

	private int savesLogged;

	private string lastWritten = "";

	private readonly System.Collections.Generic.Dictionary<SettingType, string> lastValues = new System.Collections.Generic.Dictionary<SettingType, string>();

	private int changeLogs;

	private bool flatRecovered;

	private int relabelWarnings;

	private Settings? settings;

	private static readonly float[] SnapAngles = new float[6] { 15f, 22.5f, 30f, 45f, 60f, 90f };

	private readonly ModRow[] controlRows = new ModRow[9]
	{
		new ModRow
		{
			Label = "Left Handed",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.LeftHandedSetting,
			Flip = (Settings s) =>
			{
				s.SetLeftHanded(!s.LeftHandedSetting);
			}
		},
		new ModRow
		{
			Label = "Physical Washer",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.PhysicalWasherSetting,
			Flip = (Settings s) =>
			{
				s.SetPhysicalWasher(!s.PhysicalWasherSetting);
			}
		},
		new ModRow
		{
			Label = "Physical Attachments",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.PhysicalAttachments,
			Flip = (Settings s) =>
			{
				s.SetPhysicalAttachments(!s.PhysicalAttachments);
			}
		},
		new ModRow
		{
			Label = "Physical Belt",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.BeltStrap,
			Flip = (Settings s) =>
			{
				s.SetBeltStrap(!s.BeltStrap);
			}
		},
		new ModRow
		{
			Label = "Swap Hand Buttons",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.SwapHandButtons,
			Flip = (Settings s) =>
			{
				s.SetSwapHandButtons(!s.SwapHandButtons);
			}
		},
		new ModRow
		{
			Label = "Control Preset",
			Kind = RowKind.Dropdown,
			Options = new string[3] { "Default", "Less Buttons", "R Stick Scan" },
			GetIndex = (Settings s) => s.ControlPreset,
			SetIndex = (Settings s, int index) =>
			{
				s.SetControlPreset(index);
			}
		},
		new ModRow
		{
			Label = "Turn Mode",
			Kind = RowKind.Dropdown,
			Options = new string[3] { "Smooth", "Snap", "Off" },
			GetIndex = (Settings s) => (!s.TurnOff) ? (s.SnapTurn ? 1 : 0) : 2,
			SetIndex = (Settings s, int index) =>
			{
				s.SetTurnMode(index);
			}
		},
		new ModRow
		{
			Label = "Smooth Turn Sensitivity",
			Kind = RowKind.Slider,
			Min = 30f,
			Max = 360f,
			GetValue = (Settings s) => s.SmoothTurnSpeed,
			SetValue = (Settings s, float value) =>
			{
				s.SetSmoothTurnSpeed(value);
			},
			Format = (float value) => $"{value:0}°/s"
		},
		new ModRow
		{
			Label = "Snap Turn Sensitivity",
			Kind = RowKind.Dropdown,
			Options = SnapAngles.Select((float angle) => $"{angle:0.#}°").ToArray(),
			GetIndex = (Settings s) => Nearest(SnapAngles, s.SnapAngle),
			SetIndex = (Settings s, int index) =>
			{
				s.SetSnapAngle(SnapAngles[index]);
			}
		}
	};

	private readonly ModRow[] generalRows = new ModRow[1]
	{
		new ModRow
		{
			Label = "VR Mod Auto-Updates",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.AutoUpdate,
			Flip = (Settings s) =>
			{
				s.SetAutoUpdate(!s.AutoUpdate);
			}
		}
	};

	private static readonly SettingType[] GeneralTypes = new SettingType[6]
	{
		SettingType.Language,
		SettingType.HudPrompts,
		SettingType.ReticleVisibility,
		SettingType.TaskMarkers,
		SettingType.AutoSave,
		SettingType.Crossplay
	};

	private readonly ModRow[] videoRows = new ModRow[1]
	{
		new ModRow
		{
			Label = "FSR 1 (Restart Required)",
			Kind = RowKind.Dropdown,
			Options = new string[5] { "Off", "Ultra Quality", "Quality", "Balanced", "Performance" },
			GetIndex = (Settings s) => s.Fsr,
			SetIndex = (Settings s, int index) =>
			{
				s.SetFsr(index);
			}
		}
	};

	private readonly ModRow[] settingRows = new ModRow[9]
	{
		new ModRow
		{
			Label = "Nozzle Names",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.NozzleNames,
			Flip = (Settings s) =>
			{
				s.SetNozzleNames(!s.NozzleNames);
			}
		},
		new ModRow
		{
			Label = "Disable Tutorials",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.DisableTutorials,
			Flip = (Settings s) =>
			{
				s.SetDisableTutorials(!s.DisableTutorials);
			}
		},
		new ModRow
		{
			Label = "Hide Interaction Hints",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.HideInteractionHints,
			Flip = (Settings s) =>
			{
				s.SetHideInteractionHints(!s.HideInteractionHints);
			}
		},
		new ModRow
		{
			Label = "Belt Height",
			Kind = RowKind.Dropdown,
			Options = new string[3] { "Default", "High", "Higher" },
			GetIndex = (Settings s) => s.BeltHeight,
			SetIndex = (Settings s, int index) =>
			{
				s.SetBeltHeight(index);
			}
		},
		new ModRow
		{
			Label = "Rumble Fade Out",
			Kind = RowKind.Dropdown,
			Options = new string[4] { "2 Seconds", "5 Seconds", "1 Minute", "Off" },
			GetIndex = (Settings s) => s.RumbleFadeOut,
			SetIndex = (Settings s, int index) =>
			{
				s.SetRumbleFadeOut(index);
			}
		},
		new ModRow
		{
			Label = "Sprint to Stand",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.SprintToStand,
			Flip = (Settings s) =>
			{
				s.SetSprintToStand(!s.SprintToStand);
			}
		},
		new ModRow
		{
			Label = "Auto Detect SteamVR",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.AutoDetectSteamVR,
			Flip = (Settings s) =>
			{
				s.SetAutoDetectSteamVR(!s.AutoDetectSteamVR);
			}
		},
		new ModRow
		{
			Label = "Spectator Camera",
			Kind = RowKind.Toggle,
			On = (Settings s) => s.SmoothCamera,
			Flip = (Settings s) =>
			{
				s.SetSmoothCamera(!s.SmoothCamera);
			}
		},
		new ModRow
		{
			Label = "Spectator Camera FOV",
			Kind = RowKind.Slider,
			Min = 50f,
			Max = 120f,
			GetValue = (Settings s) => s.SmoothCameraFov,
			SetValue = (Settings s, float value) =>
			{
				s.SetSmoothCameraFov(value);
			},
			Format = (float value) => $"{value:0}°"
		}
	};

	private readonly System.Collections.Generic.HashSet<string> templateMissingLogged = new System.Collections.Generic.HashSet<string>();

	private int pagesLogged;

	private bool controlsContainerLogged;

	private bool filledLogged;

	private int sliderLogs;

	private int relabelLogs;

	internal static VrSettings? Current { get; private set; }

	internal bool Active => active;

	internal static bool Quitting { get; private set; }

	internal static VrSettings? Last { get; private set; }

	internal static bool KeepsGameFileClosed
	{
		get
		{
			if (!Patches.VrActive && !Applying && (Current == null || !Current.active) && (!Quitting || Last == null))
			{
				return Time.unscaledTime - endedAt < 5f;
			}
			return true;
		}
	}

	internal VrSettings(MelonLogger.Instance log)
	{
		this.log = log;
		try
		{
			string done202 = Path.Combine(Folder, "flat-repair-2.0.2.done");
			if (!File.Exists(done202))
			{
				Directory.CreateDirectory(Folder);
				if (File.Exists(flatPath))
				{
					File.WriteAllText(markerPath, "2.0.2 repair");
					log.Msg("settings: your own (non-VR) settings will be put back once from FlatSettings.txt");
				}
				File.WriteAllText(done202, System.DateTime.Now.ToString("s"));
			}
			string done203 = Path.Combine(Folder, "flat-repair-1.0.17.done");
			if (!File.Exists(done203))
			{
				Directory.CreateDirectory(Folder);
				if (File.Exists(flatPath))
				{
					File.WriteAllText(markerPath, "1.0.17 repair");
					log.Msg("settings: your own (non-VR) settings will be put back once from FlatSettings.txt");
				}
				File.WriteAllText(done203, System.DateTime.Now.ToString("s"));
			}
		}
		catch
		{
		}
	}

	internal void Update(GameState state, Settings settings, bool vr)
	{
		if (!vr)
		{
			if (active)
			{
				End();
			}
			return;
		}
		float now = Time.unscaledTime;
		if (!active)
		{
			if (now >= nextTry && failures < 30)
			{
				nextTry = now + 1f;
				Begin(state, settings);
			}
			return;
		}
		if (valuesLogAt > 0f && now >= valuesLogAt)
		{
			valuesLogAt = -1f;
			LogValues("VR values in effect");
		}
		if (now >= nextPoll)
		{
			nextPoll = now + 0.25f;
			this.settings = settings;
			PollRows();
			GuardWindowMode();
			ReadVibration();
			if (Patches.DataLogKinds.Length > 0)
			{
				log.Msg("settings: the game saved its settings in VR (its settings log line skipped); value classes: " + Patches.DataLogKinds);
				Patches.DataLogKinds = "";
			}
			if (Patches.ResolutionSkips != loggedResolutionSkips)
			{
				loggedResolutionSkips = Patches.ResolutionSkips;
				if (loggedResolutionSkips <= 10)
				{
					log.Msg($"settings: the game set the window resolution; left alone in VR ({loggedResolutionSkips} so far)");
				}
			}
			if (Patches.DeferredRenderScale >= 0f && Patches.DeferredRenderScale != loggedRenderScale)
			{
				loggedRenderScale = Patches.DeferredRenderScale;
				log.Msg($"settings: render scale {loggedRenderScale:0.##} kept for the next start (changing it in VR crashes the game)");
			}
			if (Patches.PipelineApplied != lastPipeline)
			{
				lastPipeline = Patches.PipelineApplied;
				log.Msg("settings: graphics applied in place (no pipeline swap in VR): " + lastPipeline);
			}
			if (++vsyncChecks % 8 == 0)
			{
				VSyncOff();
			}
			if (vsyncChecks % 8 == 4 && state.InSettings && manager != null)
			{
				WriteVr(manager.m_settingData);
			}
			if (state.InSettings)
			{
				HideFullscreenItem();
			}
		}
		if (state.InSettings && now >= nextLabels)
		{
			nextLabels = now + 0.5f;
			Relabel(settings);
		}
	}

	internal void SaveVr()
	{
		if (active && manager != null)
		{
			WriteVr(manager.m_settingData);
		}
	}

	private void Begin(GameState state, Settings settings)
	{
		if (Quitting)
		{
			return;
		}
		SettingType key;
		Il2CppSystem.Object value3;
		try
		{
			string name = state.StateName;
			if (name.Length == 0 || name.Contains("Splash", System.StringComparison.Ordinal) || name.Contains("Loading", System.StringComparison.Ordinal))
			{
				return;
			}
			SettingsManager found = (state.Viewport?.CurrentState)?.SettingsManager;
			if (found == null || !found.Initialized)
			{
				return;
			}
			manager = found;
			saver = found.m_settingsSaveManager?.TryCast<SettingsSaveManager>();
			if (saver == null)
			{
				failures++;
				log.Warning("settings: the game's settings saver was not found; VR video settings are not separated");
				return;
			}
			owned.Clear();
			flat.Clear();
			videoTypes.Clear();
			gameplayTypes.Clear();
			SettingsManifest manifest = found.Manifest;
			if (manifest.TryGetSettingsCollectionForScreenType(SettingsCollectionType.Video, out var video) && (object)video != null)
			{
				foreach (Setting setting in video.Settings)
				{
					if ((object)setting != null && setting != null)
					{
						videoTypes.Add(setting.Type);
					}
				}
			}
			if (manifest.TryGetSettingsCollectionForScreenType(SettingsCollectionType.Gameplay, out var gameplay) && (object)gameplay != null)
			{
				System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
				foreach (Setting setting2 in gameplay.Settings)
				{
					if ((object)setting2 != null && !(setting2 == null))
					{
						gameplayTypes.Add(setting2.Type);
						key = setting2.Type;
						names.Add(key.ToString());
					}
				}
				log.Msg("settings: gameplay tab has " + string.Join(", ", names));
			}
			gameplayTypes.Add(SettingType.GamepadVibration);
			owned.UnionWith(videoTypes);
			owned.UnionWith(gameplayTypes);
			if (manifest.TryGetSettingsCollectionForScreenType(SettingsCollectionType.Controls, out var controls) && (object)controls != null)
			{
				System.Collections.Generic.List<string> names2 = new System.Collections.Generic.List<string>();
				foreach (Setting setting3 in controls.Settings)
				{
					if ((object)setting3 != null && setting3 != null)
					{
						names2.Add($"{setting3.Type}{(setting3.Exposed ? "" : " (hidden)")}");
					}
				}
				log.Msg("settings: controls tab has " + string.Join(", ", names2));
			}
			Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data = found.m_settingData;
			LearnClasses(data);
			foreach (SettingType type in owned)
			{
				flat[type] = (data.TryGetValue(type, out var value) ? value : null);
			}
			if (File.Exists(markerPath) && File.Exists(flatPath))
			{
				int recovered = 0;
				foreach (var (type2, text) in ReadLines(flatPath))
				{
					if (owned.Contains(type2))
					{
						Il2CppSystem.Object value2 = Parse(type2, text);
						if (value2 != null)
						{
							flat[type2] = value2;
							recovered++;
						}
					}
				}
				log.Msg($"settings: the last VR session did not finish; {recovered} flat value(s) taken from {Path.GetFileName(flatPath)}");
				try
				{
					foreach (System.Collections.Generic.KeyValuePair<SettingType, Il2CppSystem.Object> item in flat)
					{
						item.Deconstruct(out key, out value3);
						SettingType type3 = key;
						Il2CppSystem.Object value4 = value3;
						if (value4 != null)
						{
							Set(type3, value4);
						}
					}
					if (Patches.SaveToGameFile(saver, data))
					{
						File.Delete(markerPath);
						log.Msg("settings: your own settings written back to the game's settings file");
					}
				}
				catch (System.Exception ex)
				{
					log.Warning("settings: your own settings not written back (" + ex.GetType().Name + "); a flat start will try again");
				}
			}
			else
			{
				Directory.CreateDirectory(Folder);
				File.WriteAllLines(flatPath, Lines(from entry in flat
					where entry.Value != null
					select (Key: entry.Key, entry.Value), null));
			}
			LogValues("flat values kept for playing without VR");
			int loaded = 0;
			Applying = true;
			if (File.Exists(path) && File.ReadLines(path).FirstOrDefault() == "# PowerWash VR video settings v2")
			{
				foreach (var (type4, text2) in ReadLines(path))
				{
					if (videoTypes.Contains(type4) && SetText(type4, text2))
					{
						loaded++;
					}
				}
				log.Msg($"settings: {loaded} VR setting(s) loaded from {Path.GetFileName(path)}");
			}
			else
			{
				Defaults();
			}
			if (File.Exists(gameplayPath))
			{
				int gameplayLoaded = 0;
				foreach (var (type5, text3) in ReadLines(gameplayPath))
				{
					if (gameplayTypes.Contains(type5) && SetText(type5, text3))
					{
						gameplayLoaded++;
					}
				}
				log.Msg($"settings: {gameplayLoaded} VR gameplay setting(s) loaded from {Path.GetFileName(gameplayPath)}");
			}
			FixWindowMode();
			GrassOff();
			VSyncOff();
			ReadVibration();
			active = true;
			Current = this;
			Last = this;
			valuesLogAt = Time.unscaledTime + 3f;
			WriteVr(found.m_settingData);
			Applying = false;
			log.Msg($"settings: VR settings active ({owned.Count} setting(s) kept apart from the game's own)");
		}
		catch (System.Exception ex2)
		{
			failures++;
			log.Warning($"settings: VR settings not set up ({ex2.GetType().Name}: {ex2.Message})");
			try
			{
				foreach (System.Collections.Generic.KeyValuePair<SettingType, Il2CppSystem.Object> item2 in flat)
				{
					item2.Deconstruct(out key, out value3);
					SettingType type6 = key;
					Il2CppSystem.Object value5 = value3;
					if (value5 != null)
					{
						Set(type6, value5);
					}
				}
			}
			catch
			{
			}
			Applying = false;
		}
	}

	private void Defaults()
	{
		System.Collections.Generic.List<string> applied = new System.Collections.Generic.List<string>();
		foreach (SettingType type in owned)
		{
			if ((type != SettingType.Grass && type != SettingType.VideoQualityPreset && type != SettingType.WindowMode) || 1 == 0)
			{
				string[] options = Options(type);
				string medium = options.FirstOrDefault((string value) => value.Equals("Medium", System.StringComparison.OrdinalIgnoreCase)) ?? options.FirstOrDefault((string value) => value.Contains("Medium", System.StringComparison.OrdinalIgnoreCase));
				if (medium != null && SetNamed(type, medium))
				{
					applied.Add($"{type}={medium}");
				}
			}
		}
		(SettingType, string)[] array = new (SettingType, string)[2]
		{
			(SettingType.MSAA, "2x"),
			(SettingType.AntiAliasing, "2x")
		};
		for (int num = 0; num < array.Length; num++)
		{
			(SettingType, string) tuple = array[num];
			SettingType type2 = tuple.Item1;
			string wanted = tuple.Item2;
			string match = Options(type2).FirstOrDefault((string value) => value.Contains(wanted, System.StringComparison.OrdinalIgnoreCase)) ?? wanted;
			if (SetNamed(type2, match))
			{
				applied.Add($"{type2}={match}");
			}
		}
		try
		{
			manager.m_settingData.TryGetValue(SettingType.VideoQualityPreset, out var preset);
			log.Msg($"settings: first VR run, Medium defaults: {string.Join(", ", applied)} (quality preset holds a {preset?.GetIl2CppType().FullName ?? "nothing"}, options [{string.Join(", ", Options(SettingType.VideoQualityPreset))}])");
		}
		catch
		{
			log.Msg("settings: first VR run, Medium defaults: " + string.Join(", ", applied));
		}
		string presetMedium = Options(SettingType.VideoQualityPreset).FirstOrDefault((string value) => value.Contains("Medium", System.StringComparison.OrdinalIgnoreCase));
		if (presetMedium != null)
		{
			SetNamed(SettingType.VideoQualityPreset, presetMedium);
		}
	}

	private void FixWindowMode()
	{
		try
		{
			if (!manager.m_settingData.TryGetValue(SettingType.WindowMode, out var value) || value == null)
			{
				return;
			}
			string text = value.ToString();
			string[] options = Options(SettingType.WindowMode, unfiltered: true);
			log.Msg($"settings: window mode \"{text}\", modes [{string.Join(", ", options)}]");
			if (text.Contains("Exclusive", System.StringComparison.OrdinalIgnoreCase))
			{
				string borderless = options.FirstOrDefault((string option) => option.Contains("Borderless", System.StringComparison.OrdinalIgnoreCase) || option.Contains("FullScreenWindow", System.StringComparison.OrdinalIgnoreCase)) ?? options.FirstOrDefault((string option) => !option.Contains("Exclusive", System.StringComparison.OrdinalIgnoreCase));
				if (borderless != null && SetNamed(SettingType.WindowMode, borderless))
				{
					log.Msg("settings: window mode changed to \"" + borderless + "\"");
				}
			}
		}
		catch (System.Exception ex)
		{
			log.Msg("settings: window mode not checked (" + ex.GetType().Name + ")");
		}
	}

	private void GrassOff()
	{
		string[] options = Options(SettingType.Grass);
		string off = options.FirstOrDefault((string value) => value.Equals("Off", System.StringComparison.OrdinalIgnoreCase)) ?? options.FirstOrDefault((string value) => value.Contains("Off", System.StringComparison.OrdinalIgnoreCase));
		log.Msg("settings: grass options [" + string.Join(", ", options) + "]");
		if (off != null && SetNamed(SettingType.Grass, off))
		{
			log.Msg("settings: grass set to \"" + off + "\" for VR");
		}
	}

	private void VSyncOff()
	{
		string off = Options(SettingType.VSync).FirstOrDefault((string value) => value.Equals("Off", System.StringComparison.OrdinalIgnoreCase));
		if (off != null && manager.m_settingData.TryGetValue(SettingType.VSync, out var current) && current != null && current.ToString() != off && SetNamed(SettingType.VSync, off))
		{
			log.Msg("settings: VSync off for VR");
		}
	}

	private void ReadVibration()
	{
		try
		{
			if (!manager.m_settingData.TryGetValue(SettingType.GamepadVibration, out var value) || value == null)
			{
				return;
			}
			string text = value.ToString();
			if (!(text == lastVibration))
			{
				lastVibration = text;
				float userScale;
				if (text.Contains("Off", System.StringComparison.OrdinalIgnoreCase))
				{
					userScale = 0f;
				}
				else
				{
					userScale = ((text.Contains("Light", System.StringComparison.OrdinalIgnoreCase) || text.Contains("Low", System.StringComparison.OrdinalIgnoreCase)) ? 0.5f : 1f);
				}
				Haptics.UserScale = userScale;
				log.Msg($"settings: Vibration Intensity {text} (x{Haptics.UserScale:0.0})");
			}
		}
		catch
		{
		}
	}

	private void GuardWindowMode()
	{
		try
		{
			if (manager.m_settingData.TryGetValue(SettingType.WindowMode, out var value) && value != null)
			{
				string text = value.ToString();
				if ((text.Equals("Fullscreen", System.StringComparison.OrdinalIgnoreCase) || text.Contains("Exclusive", System.StringComparison.OrdinalIgnoreCase)) && SetNamed(SettingType.WindowMode, "Borderless"))
				{
					log.Msg("settings: window mode \"" + text + "\" is not used in VR; back to Borderless");
				}
			}
		}
		catch
		{
		}
	}

	private void HideFullscreenItem()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> items = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<Toggle>());
			System.Collections.Generic.List<string> seen = new System.Collections.Generic.List<string>();
			int index = 0;
			while (items != null && index < items.Length)
			{
				Toggle item = items[index]?.TryCast<Toggle>();
				if ((object)item != null && !(item == null) && item.name.StartsWith("Item ", System.StringComparison.Ordinal))
				{
					TextMeshProUGUI label = item.GetComponentInChildren<TextMeshProUGUI>(includeInactive: true);
					string text = (((object)label == null || label == null) ? "" : (label.text ?? "")).Trim();
					seen.Add(item.name + "/" + text);
					string name = item.name;
					if (text.Replace(" ", "").Equals("Fullscreen", System.StringComparison.OrdinalIgnoreCase) || name.Replace(" ", "").EndsWith(":Fullscreen", System.StringComparison.OrdinalIgnoreCase))
					{
						RectTransform rect = item.transform.TryCast<RectTransform>();
						if ((object)rect != null && rect.localScale != Vector3.zero)
						{
							rect.localScale = Vector3.zero;
							(item.GetComponent<LayoutElement>() ?? item.gameObject.AddComponent<LayoutElement>()).ignoreLayout = true;
							item.interactable = false;
							if (fullscreenLogged++ < 3)
							{
								log.Msg("settings: Fullscreen entry \"" + name + "\" hidden");
							}
						}
					}
				}
				index++;
			}
			if (seen.Count <= 0 || itemListsLogged >= 4)
			{
				return;
			}
			string joined = string.Join(", ", seen);
			if (joined != lastItems)
			{
				lastItems = joined;
				itemListsLogged++;
				if (Diag.Verbose)
				{
					log.Msg("settings: open list items: " + joined);
				}
			}
		}
		catch (System.Exception ex)
		{
			if (fullscreenLogged++ < 3)
			{
				log.Msg($"settings: Fullscreen entry not hidden ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	private string[] Options(SettingType type, bool unfiltered = false)
	{
		try
		{
			if (manager.m_settingData.TryGetValue(type, out var current) && current != null)
			{
				Il2CppSystem.Type valueType = current.GetIl2CppType();
				if (valueType.IsEnum)
				{
					Il2CppStringArray names = Il2CppSystem.Enum.GetNames(valueType);
					string[] enumNames = new string[names.Length];
					for (int index = 0; index < names.Length; index++)
					{
						enumNames[index] = names[index] ?? "";
					}
					return enumNames;
				}
			}
			UnfilteredOptions = unfiltered;
			if (!manager.Manifest.TryGetValueProvider(type, out var provider, out var _) || provider == null)
			{
				return System.Array.Empty<string>();
			}
			ISettingTypeStrategy data = provider.Data;
			Il2CppStringArray values = data?.TryCast<DropdownStrategy>()?.GetPresetDropdownValues() ?? data?.TryCast<WindowModeDropdownStrategy>()?.GetPresetDropdownValues();
			if (values == null)
			{
				return System.Array.Empty<string>();
			}
			string[] list = new string[values.Length];
			for (int i = 0; i < values.Length; i++)
			{
				list[i] = values[i] ?? "";
			}
			return list;
		}
		catch
		{
			return System.Array.Empty<string>();
		}
		finally
		{
			UnfilteredOptions = false;
		}
	}

	private bool SetNamed(SettingType type, string name)
	{
		try
		{
			if (!manager.m_settingData.TryGetValue(type, out var current) || current == null)
			{
				log.Msg($"settings: {type} has no value to match; left alone");
				return false;
			}
			Il2CppSystem.Type valueType = current.GetIl2CppType();
			Il2CppSystem.Object value;
			if (valueType.IsEnum)
			{
				value = Il2CppSystem.Enum.Parse(valueType, name);
			}
			else
			{
				if (!(valueType.FullName == "System.String"))
				{
					log.Msg($"settings: {type} holds a {valueType.FullName}; left alone");
					return false;
				}
				value = Box(name);
			}
			if (value == null || value.GetIl2CppType().FullName != valueType.FullName)
			{
				return false;
			}
			return Set(type, value);
		}
		catch (System.Exception ex)
		{
			log.Msg($"settings: {type} = {name} not set ({ex.GetType().Name}: {ex.Message})");
			return false;
		}
	}

	private bool Set(SettingType type, Il2CppSystem.Object value)
	{
		try
		{
			KeepAlive.Add(value);
			manager.SetValue(new UpdatedSettingValue(type, value));
			return true;
		}
		catch (System.Exception ex)
		{
			log.Msg($"settings: {type} not set ({ex.GetType().Name}: {ex.Message})");
			return false;
		}
	}

	private static bool Storable(Il2CppSystem.Object value)
	{
		Il2CppSystem.Type type = value.GetIl2CppType();
		bool flag = type.IsEnum;
		if (!flag)
		{
			bool flag2;
			switch (type.FullName)
			{
			case "System.String":
			case "System.Int32":
			case "System.Single":
			case "System.Boolean":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		return flag;
	}

	private static string Text(Il2CppSystem.Object value)
	{
		switch (value.GetIl2CppType().FullName)
		{
		case "System.Single":
			return value.Unbox<float>().ToString("R", CultureInfo.InvariantCulture);
		case "System.Int32":
			return value.Unbox<int>().ToString(CultureInfo.InvariantCulture);
		case "System.Boolean":
			if (!value.Unbox<bool>())
			{
				return "False";
			}
			return "True";
		default:
			return value.ToString();
		}
	}

	private Il2CppSystem.Object? Parse(SettingType type, string text)
	{
		try
		{
			if (!manager.m_settingData.TryGetValue(type, out var current) || current == null)
			{
				return null;
			}
			Il2CppSystem.Type valueType = current.GetIl2CppType();
			string name = valueType.FullName;
			if (valueType.IsEnum)
			{
				return Il2CppSystem.Enum.Parse(valueType, text);
			}
			if (name == "System.String")
			{
				return Box(text);
			}
			if (name == "System.Int32" && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
			{
				return Boxed(ClassOf(current), number);
			}
			if (name == "System.Single" && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var real))
			{
				return Boxed(ClassOf(current), System.BitConverter.SingleToInt32Bits(real));
			}
			if (name == "System.Boolean" && bool.TryParse(text, out var flag))
			{
				return Boxed(ClassOf(current), flag ? 1 : 0);
			}
		}
		catch
		{
		}
		return null;
	}

	private bool SetText(SettingType type, string text)
	{
		try
		{
			if (!manager.m_settingData.TryGetValue(type, out var current) || current == null)
			{
				return false;
			}
			Il2CppSystem.Type il2CppType = current.GetIl2CppType();
			string name = il2CppType.FullName;
			Il2CppSystem.Object value = null;
			if (il2CppType.IsEnum || name == "System.String")
			{
				return SetNamed(type, text);
			}
			float real;
			bool flag;
			if (name == "System.Int32" && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
			{
				value = Boxed(ClassOf(current), number);
			}
			else if (name == "System.Single" && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out real))
			{
				value = Boxed(ClassOf(current), System.BitConverter.SingleToInt32Bits(real));
			}
			else if (name == "System.Boolean" && bool.TryParse(text, out flag))
			{
				value = Boxed(ClassOf(current), flag ? 1 : 0);
			}
			return value != null && Set(type, value);
		}
		catch (System.Exception ex)
		{
			log.Msg($"settings: saved {type}={text} not applied ({ex.GetType().Name})");
			return false;
		}
	}

	private static Il2CppSystem.Object BoxValue(int value)
	{
		return Boxed(Il2CppClassPointerStore<Il2CppSystem.Int32>.NativeClassPtr, value);
	}

	private static System.IntPtr ClassOf(Il2CppSystem.Object current)
	{
		return IL2CPP.il2cpp_object_get_class(current.Pointer);
	}

	private static Il2CppSystem.Object Key(SettingType type)
	{
		if (!keys.TryGetValue(type, out Il2CppSystem.Object key))
		{
			key = Il2CppSystem.Enum.ToObject(Il2CppType.Of<SettingType>(), (int)type);
			keys[type] = key;
		}
		return key;
	}

	internal void Repair(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		System.Collections.Generic.List<SettingType> bad = new System.Collections.Generic.List<SettingType>();
		foreach (Il2CppSystem.Collections.Generic.KeyValuePair<SettingType, Il2CppSystem.Object> entry in data)
		{
			Il2CppSystem.Object value = entry.Value;
			System.IntPtr klass = ((value == null || value.Pointer == System.IntPtr.Zero) ? System.IntPtr.Zero : Marshal.ReadIntPtr(value.Pointer));
			if (goodClasses.Count < 64 && !active && klass != System.IntPtr.Zero)
			{
				goodClasses.Add(klass);
			}
			else if (goodClasses.Count > 0 && value != null && !goodClasses.Contains(klass))
			{
				bad.Add(entry.Key);
			}
		}
		foreach (SettingType type in bad)
		{
			Il2CppSystem.Object replacement = ((flat.TryGetValue(type, out Il2CppSystem.Object kept) && kept != null && goodClasses.Contains(Marshal.ReadIntPtr(kept.Pointer))) ? kept : null);
			if (repairs++ < 20)
			{
				log.Warning($"settings: {type}'s value was no longer a real object (class {Marshal.ReadIntPtr(data[type].Pointer):x}); " + ((replacement == null) ? "left as it was" : "your own value saved in its place"));
			}
			if (replacement != null)
			{
				data.Cast<IDictionary>()[Key(type)] = replacement;
			}
		}
	}

	internal void LearnClasses(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		foreach (Il2CppSystem.Collections.Generic.KeyValuePair<SettingType, Il2CppSystem.Object> datum in data)
		{
			Il2CppSystem.Object value = datum.Value;
			if (value != null && value.Pointer != System.IntPtr.Zero)
			{
				goodClasses.Add(Marshal.ReadIntPtr(value.Pointer));
			}
		}
	}

	private static Il2CppSystem.Object Boxed(System.IntPtr klass, int bits)
	{
		System.IntPtr memory = Marshal.AllocHGlobal(8);
		try
		{
			Marshal.WriteInt64(memory, 0L);
			Marshal.WriteInt32(memory, bits);
			return new Il2CppSystem.Object(IL2CPP.il2cpp_value_box(klass, memory));
		}
		finally
		{
			Marshal.FreeHGlobal(memory);
		}
	}

	private static Il2CppSystem.Object BoxValue(float value)
	{
		return Boxed(Il2CppClassPointerStore<Il2CppSystem.Single>.NativeClassPtr, System.BitConverter.SingleToInt32Bits(value));
	}

	private bool SameType(SettingType type, Il2CppSystem.Object value)
	{
		if (!manager.m_settingData.TryGetValue(type, out var current) || current == null)
		{
			return false;
		}
		bool flag = current.GetIl2CppType().FullName == value.GetIl2CppType().FullName;
		if (!flag)
		{
			log.Msg($"settings: saved {type} is a {value.GetIl2CppType().FullName}, the game holds a {current.GetIl2CppType().FullName}; skipped");
		}
		return flag;
	}

	private static Il2CppSystem.Object Box(string value)
	{
		return new Il2CppSystem.Object(IL2CPP.ManagedStringToIl2Cpp(value));
	}

	private static Il2CppSystem.Object Box(bool value)
	{
		return Boxed(Il2CppClassPointerStore<Il2CppSystem.Boolean>.NativeClassPtr, value ? 1 : 0);
	}

	internal void BeforeGameSave(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		swapped.Clear();
		if (!active || data == null)
		{
			return;
		}
		try
		{
			WriteVr(data);
			foreach (SettingType type in owned)
			{
				if (flat.TryGetValue(type, out Il2CppSystem.Object kept) && kept != null && data.TryGetValue(type, out Il2CppSystem.Object current) && current != null && !(current.GetIl2CppType().FullName != kept.GetIl2CppType().FullName))
				{
					swapped.Add((type, current));
					data[type] = kept;
				}
			}
			if (savesLogged++ < 5)
			{
				log.Msg($"settings: game saving its settings; {swapped.Count} VR setting(s) kept out of its save (in {Path.GetFileName(path)})");
			}
		}
		catch (System.Exception ex)
		{
			log.Warning($"settings: save split failed ({ex.GetType().Name}: {ex.Message})");
			AfterGameSave(data);
		}
	}

	internal void AfterGameSave(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		try
		{
			foreach (var item in swapped)
			{
				SettingType type = item.Type;
				Il2CppSystem.Object value = item.Value;
				data[type] = value;
			}
		}
		catch (System.Exception ex)
		{
			log.Warning("settings: VR values not put back after the save (" + ex.GetType().Name + ")");
		}
		swapped.Clear();
	}

	internal bool FlatJson(SettingsSaveManager save, string vrJson, out string json)
	{
		json = "";
		if (manager == null || string.IsNullOrEmpty(vrJson))
		{
			return false;
		}
		Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data = manager.m_settingData;
		if (data != null && active)
		{
			WriteVr(data);
		}
		string text = vrJson;
		int replaced = 0;
		int missing = 0;
		foreach (SettingType type in owned)
		{
			if (flat.TryGetValue(type, out Il2CppSystem.Object kept) && kept != null && Storable(kept))
			{
				string value = JsonValue(kept);
				Match match = new Regex("\"" + type.ToString() + "\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\"|[^,}\\]]+)").Match(text);
				if (!match.Success)
				{
					missing++;
					continue;
				}
				Group group = match.Groups[1];
				text = text.Substring(0, group.Index) + value + text.Substring(group.Index + group.Length);
				replaced++;
			}
		}
		json = text;
		if (savesLogged++ < 5)
		{
			log.Msg($"settings: the game saved its settings; {replaced} value(s) written as your own (non-VR) ones" + ((missing > 0) ? $", {missing} not in its save" : "") + ", VR values kept in " + Path.GetFileName(path));
		}
		if (replaced <= 0)
		{
			return missing == 0;
		}
		return true;
	}

	private static string JsonValue(Il2CppSystem.Object value)
	{
		switch (value.GetIl2CppType().FullName)
		{
		case "System.Boolean":
			if (!value.Unbox<bool>())
			{
				return "false";
			}
			return "true";
		case "System.Int32":
			return value.Unbox<int>().ToString(CultureInfo.InvariantCulture);
		case "System.Single":
		{
			string number = value.Unbox<float>().ToString("R", CultureInfo.InvariantCulture);
			if (!number.Contains('.') && !number.Contains('E'))
			{
				return number + ".0";
			}
			return number;
		}
		default:
		{
			string textValue = Text(value);
			return "\"" + textValue.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
		}
		}
	}

	private void WriteVr(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		try
		{
			System.Collections.Generic.List<(SettingType, Il2CppSystem.Object)> video = new System.Collections.Generic.List<(SettingType, Il2CppSystem.Object)>();
			System.Collections.Generic.List<(SettingType, Il2CppSystem.Object)> gameplay = new System.Collections.Generic.List<(SettingType, Il2CppSystem.Object)>();
			foreach (SettingType type in owned)
			{
				if (data.TryGetValue(type, out Il2CppSystem.Object value) && value != null)
				{
					(videoTypes.Contains(type) ? video : gameplay).Add((type, value));
				}
			}
			foreach (var (type2, value2) in video.Concat(gameplay))
			{
				string now;
				try
				{
					now = Text(value2);
				}
				catch
				{
					continue;
				}
				if (Diag.Verbose && lastValues.TryGetValue(type2, out string before) && before != now && changeLogs++ < 200)
				{
					log.Msg($"settings: VR {type2} {before} -> {now}");
				}
				lastValues[type2] = now;
			}
			System.Collections.Generic.List<string> videoLines = Lines(video, "# PowerWash VR video settings v2");
			System.Collections.Generic.List<string> gameplayLines = Lines(gameplay, "# PowerWash VR gameplay settings v1");
			string all = string.Join("\n", videoLines) + "\n" + string.Join("\n", gameplayLines);
			if (!(all == lastWritten))
			{
				lastWritten = all;
				Directory.CreateDirectory(Folder);
				File.WriteAllLines(path, videoLines);
				File.WriteAllLines(gameplayPath, gameplayLines);
			}
		}
		catch (System.Exception ex)
		{
			log.Msg($"settings: VR settings files not written ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static System.Collections.Generic.List<string> Lines(System.Collections.Generic.IEnumerable<(SettingType Type, Il2CppSystem.Object Value)> values, string? header)
	{
		System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
		if (header != null)
		{
			lines.Add(header);
		}
		foreach (var (type, value) in values)
		{
			if (Storable(value))
			{
				lines.Add($"{type}={Text(value)}");
			}
		}
		return lines;
	}

	private static System.Collections.Generic.IEnumerable<(SettingType Type, string Text)> ReadLines(string file)
	{
		string[] array = File.ReadAllLines(file);
		foreach (string line in array)
		{
			int split = line.IndexOf('=');
			if (split > 0 && !line.StartsWith('#') && System.Enum.TryParse<SettingType>(line.Substring(0, split).Trim(), out var type))
			{
				SettingType item = type;
				string text = line;
				int num = split + 1;
				yield return (Type: item, Text: text.Substring(num, text.Length - num).Trim());
			}
		}
	}

	internal bool RecoverFlat()
	{
		if (flatRecovered || active)
		{
			return true;
		}
		if (!File.Exists(markerPath) || !File.Exists(flatPath))
		{
			flatRecovered = true;
			return true;
		}
		try
		{
			SettingsManager found = PwsScreenManager.Instance?.MainViewport?.CurrentState?.SettingsManager;
			if (found == null || !found.Initialized)
			{
				return false;
			}
			SettingsSaveManager save = found.m_settingsSaveManager?.TryCast<SettingsSaveManager>();
			if (save == null)
			{
				return false;
			}
			manager = found;
			int restored = 0;
			foreach (var item in ReadLines(flatPath))
			{
				SettingType type = item.Type;
				string text = item.Text;
				Il2CppSystem.Object value = Parse(type, text);
				if (value != null && Set(type, value))
				{
					restored++;
				}
			}
			bool saved = save.TrySave(found.m_settingData);
			if (saved)
			{
				File.Delete(markerPath);
			}
			manager = null;
			flatRecovered = true;
			log.Msg($"settings: the last VR session did not finish; {restored} of your own setting(s) put back from {Path.GetFileName(flatPath)}{(saved ? " and saved" : " (not saved; tried again next start)")}");
		}
		catch (System.Exception ex)
		{
			flatRecovered = true;
			manager = null;
			log.Warning($"settings: your own settings not recovered ({ex.GetType().Name}: {ex.Message})");
		}
		return true;
	}

	internal void Shutdown()
	{
		Quitting = true;
		if (active)
		{
			End();
		}
	}

	private void End()
	{
		endedAt = Time.unscaledTime;
		active = false;
		Current = null;
		if (manager == null)
		{
			return;
		}
		try
		{
			WriteVr(manager.m_settingData);
			foreach (var (type, value) in flat)
			{
				if (value != null)
				{
					Set(type, value);
				}
			}
			endedAt = Time.unscaledTime;
			log.Msg("settings: VR stopped; the game's own settings are back in place (its settings file was not written in VR)");
		}
		catch (System.Exception ex)
		{
			log.Warning("settings: flat settings not restored (" + ex.GetType().Name + ")");
		}
	}

	private void LogValues(string title)
	{
		try
		{
			Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data = manager.m_settingData;
			System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
			foreach (SettingType type in owned)
			{
				parts.Add($"{type}={((data.TryGetValue(type, out var value) && value != null) ? value.ToString() : "-")}");
			}
			log.Msg("settings: " + title + ": " + string.Join(", ", parts));
		}
		catch
		{
		}
	}

	private void Relabel(Settings settings)
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> tabs = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<TabButton>());
			int index = 0;
			while (tabs != null && index < tabs.Length)
			{
				TabButton tab = tabs[index]?.TryCast<TabButton>();
				TextMeshProUGUI text = tab?.m_text;
				if ((object)tab != null && (object)text != null && !(text == null))
				{
					string current = text.text?.Trim() ?? "";
					string renamed = current.ToUpperInvariant() switch
					{
						"VIDEO" => "VR VIDEO", 
						"CONTROLS" => "VR CONTROLS", 
						"GAMEPLAY" => "VR SETTINGS", 
						_ => null, 
					};
					if (renamed != null)
					{
						LocalizeStringEvent localizer = tab.m_localizedText;
						if ((object)localizer != null && localizer != null && localizer.enabled)
						{
							localizer.enabled = false;
						}
						text.text = (char.IsLower(current.LastOrDefault()) ? Title(renamed) : renamed);
						if (Diag.Verbose)
						{
							log.Msg("settings: tab \"" + current + "\" renamed");
						}
					}
				}
				index++;
			}
			this.settings = settings;
			ControlsPage();
			SettingsPage();
			VideoPage();
			GeneralPage();
			HideRow(SettingType.VSync);
			HideRow(SettingType.SplitScreenStereo);
			RelabelRow(SettingType.RenderScale, "Render Scale (Restart Required)");
		}
		catch (System.Exception ex)
		{
			if (relabelWarnings++ < 3)
			{
				log.Msg($"settings: relabel failed ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	private void GeneralPage()
	{
		if (settings == null)
		{
			return;
		}
		SettingUIElement anchor = null;
		Il2CppReferenceArray<UnityEngine.Object> rows = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SettingUIElement>());
		int index = 0;
		while (rows != null && index < rows.Length)
		{
			SettingUIElement row = rows[index]?.TryCast<SettingUIElement>();
			if ((object)row != null && row != null && System.Array.IndexOf(GeneralTypes, row.m_type) >= 0 && !row.gameObject.name.StartsWith("PowerWashVR", System.StringComparison.Ordinal))
			{
				anchor = row;
				break;
			}
			index++;
		}
		Transform container = anchor?.transform.parent;
		if ((object)container != null)
		{
			BuildRows(generalRows, container, 0);
		}
	}

	private static int Nearest(float[] values, float current)
	{
		int best = 0;
		for (int index = 1; index < values.Length; index++)
		{
			if (Mathf.Abs(values[index] - current) < Mathf.Abs(values[best] - current))
			{
				best = index;
			}
		}
		return best;
	}

	private void ControlsPage()
	{
		SettingUIElement presets = Row(SettingType.ControlPresets);
		if ((object)presets == null || settings == null)
		{
			return;
		}
		Transform container = presets.transform.parent;
		if ((object)container != null)
		{
			BuildRows(controlRows, container, 0);
			System.Collections.Generic.List<Transform> kept = (from row in controlRows
				where row.Alive
				select row.Row.transform).ToList();
			int hidden = Isolate(kept);
			if (kept.Count > 0)
			{
				Fill(kept[0]);
			}
			if (Diag.Verbose && hidden > 0 && pagesLogged++ < 10)
			{
				log.Msg($"settings: VR CONTROLS page: {hidden} other item(s) hidden");
			}
		}
	}

	private void Fill(Transform row)
	{
		Il2CppSystem.Type pageType = Il2CppType.Of<TabPage>();
		ScrollRect scroll = null;
		Transform node = row.parent;
		while ((object)node != null && node != null)
		{
			Component found = node.GetComponent(pageType);
			if ((object)found != null && found != null)
			{
				break;
			}
			Transform up = node.parent;
			if ((object)up != null && up != null)
			{
				Component pageAbove = up.GetComponent(pageType);
				if ((object)pageAbove != null && pageAbove != null)
				{
					break;
				}
			}
			if ((object)scroll == null)
			{
				scroll = node.GetComponent<ScrollRect>();
			}
			if ((object)scroll != null)
			{
				RectTransform rect = node.TryCast<RectTransform>();
				if ((object)rect != null)
				{
					if (rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.one || rect.offsetMin != Vector2.zero || rect.offsetMax != Vector2.zero)
					{
						rect.anchorMin = Vector2.zero;
						rect.anchorMax = Vector2.one;
						rect.offsetMin = Vector2.zero;
						rect.offsetMax = Vector2.zero;
					}
					LayoutElement layout = node.GetComponent<LayoutElement>() ?? node.gameObject.AddComponent<LayoutElement>();
					if (layout.flexibleHeight < 1f)
					{
						layout.flexibleHeight = 1f;
						layout.preferredHeight = -1f;
						layout.minHeight = -1f;
					}
				}
			}
			node = node.parent;
		}
		if (!filledLogged && (object)scroll != null)
		{
			filledLogged = true;
			log.Msg("settings: VR CONTROLS list \"" + scroll.name + "\" stretched to the page");
		}
	}

	private Transform? MainList(Transform row)
	{
		Il2CppSystem.Type pageType = Il2CppType.Of<TabPage>();
		Transform page = null;
		Transform node = row;
		while ((object)node != null && node != null)
		{
			Component found = node.GetComponent(pageType);
			if ((object)found != null && found != null)
			{
				page = node;
				break;
			}
			node = node.parent;
		}
		if ((object)page == null || !page.gameObject.activeInHierarchy)
		{
			return null;
		}
		ScrollRect best = null;
		float bestHeight = 0f;
		Il2CppArrayBase<ScrollRect> lists = page.GetComponentsInChildren<ScrollRect>(includeInactive: false);
		if (!controlsContainerLogged)
		{
			System.Collections.Generic.List<string> chain = new System.Collections.Generic.List<string>();
			Transform node2 = row;
			while ((object)node2 != null && node2 != null && node2.Pointer != page.Pointer)
			{
				chain.Add($"{node2.name}{(node2.gameObject.activeSelf ? "" : " (off)")}[{node2.childCount}]");
				node2 = node2.parent;
			}
			log.Msg("settings: controls page \"" + page.name + "\": presets row path " + string.Join(" < ", chain));
			int index = 0;
			while (lists != null && index < lists.Length)
			{
				ScrollRect list = lists[index];
				if ((object)list != null && !(list == null))
				{
					RectTransform view = (((object)list.viewport != null && list.viewport != null) ? list.viewport : list.transform.TryCast<RectTransform>());
					log.Msg($"settings:   list \"{list.name}\" view {view?.rect.height ?? 0f:0} tall, content \"{list.content?.name}\" with {list.content?.childCount ?? 0} item(s), active {list.isActiveAndEnabled}");
				}
				index++;
			}
		}
		int index2 = 0;
		while (lists != null && index2 < lists.Length)
		{
			ScrollRect list2 = lists[index2];
			if ((object)list2 != null && !(list2 == null) && (object)list2.content != null && !(list2.content == null) && list2.vertical && list2.isActiveAndEnabled)
			{
				float height = (((object)list2.viewport != null && list2.viewport != null) ? list2.viewport : list2.transform.TryCast<RectTransform>())?.rect.height ?? 0f;
				if (height > bestHeight)
				{
					bestHeight = height;
					best = list2;
				}
			}
			index2++;
		}
		if (!controlsContainerLogged)
		{
			controlsContainerLogged = true;
			log.Msg($"settings: VR CONTROLS rows go into \"{(((object)best == null) ? row.parent.name : best.content.name)}\" ({(((object)best == null) ? "the presets box" : $"scroll list {bestHeight:0} tall")})");
		}
		return best?.content;
	}

	private void SettingsPage()
	{
		SettingUIElement vibration = Row(SettingType.GamepadVibration);
		if ((object)vibration == null || settings == null)
		{
			return;
		}
		SettingUIElement anchor = null;
		Il2CppReferenceArray<UnityEngine.Object> rows = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SettingUIElement>());
		int index = 0;
		while (rows != null && index < rows.Length)
		{
			SettingUIElement row = rows[index]?.TryCast<SettingUIElement>();
			if ((object)row != null && row != null && row.m_type != SettingType.GamepadVibration && gameplayTypes.Contains(row.m_type))
			{
				anchor = row;
				break;
			}
			index++;
		}
		Transform container = anchor?.transform.parent ?? vibration.transform.parent;
		if ((object)container != null)
		{
			if (vibration.transform.parent.Pointer != container.Pointer)
			{
				vibration.transform.SetParent(container, worldPositionStays: false);
				vibration.transform.SetAsFirstSibling();
				log.Msg("settings: Vibration Intensity moved onto the VR SETTINGS page");
			}
			if (!vibration.gameObject.activeSelf)
			{
				vibration.gameObject.SetActive(value: true);
			}
			LocalizeStringEvent option = vibration.m_option;
			TextMeshProUGUI label = (((object)option == null || option == null) ? null : option.GetComponent<TextMeshProUGUI>());
			if ((object)label != null && label != null && label.text != "Vibration Intensity")
			{
				option.enabled = false;
				label.text = "Vibration Intensity";
			}
			BuildRows(settingRows, container, vibration.transform.GetSiblingIndex() + 1);
			int hidden = Isolate((from modRow in settingRows
				where modRow.Alive
				select modRow.Row.transform).Append(vibration.transform));
			if (Diag.Verbose && hidden > 0 && pagesLogged++ < 10)
			{
				log.Msg($"settings: VR SETTINGS page: {hidden} other item(s) hidden");
			}
		}
	}

	private void VideoPage()
	{
		if (settings == null)
		{
			return;
		}
		SettingUIElement anchor = null;
		Il2CppReferenceArray<UnityEngine.Object> rows = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SettingUIElement>());
		int index = 0;
		while (rows != null && index < rows.Length)
		{
			SettingUIElement row = rows[index]?.TryCast<SettingUIElement>();
			if ((object)row != null && row != null && videoTypes.Contains(row.m_type) && !row.gameObject.name.StartsWith("PowerWashVR", System.StringComparison.Ordinal))
			{
				Transform parent = row.transform.parent;
				if ((object)parent != null && ((object)anchor == null || parent.childCount > anchor.transform.parent.childCount))
				{
					anchor = row;
				}
			}
			index++;
		}
		Transform container = anchor?.transform.parent;
		if ((object)container != null)
		{
			BuildRows(videoRows, container, 0);
		}
	}

	private void BuildRows(ModRow[] specs, Transform container, int start)
	{
		int wanted = start;
		foreach (ModRow spec in specs)
		{
			if (!spec.Alive)
			{
				Build(spec, container);
			}
			if (spec.Alive)
			{
				Transform row = spec.Row.transform;
				if (row.parent.Pointer != container.Pointer)
				{
					row.SetParent(container, worldPositionStays: false);
				}
				if (row.GetSiblingIndex() != wanted)
				{
					row.SetSiblingIndex(wanted);
				}
				if (!spec.Row.activeSelf)
				{
					spec.Row.SetActive(value: true);
				}
				Show(spec);
				wanted++;
			}
		}
	}

	private SettingUIElement? Template(RowKind kind)
	{
		Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(kind switch
		{
			RowKind.Dropdown => Il2CppType.Of<SettingDropdown>(), 
			RowKind.Slider => Il2CppType.Of<SettingSlider>(), 
			_ => Il2CppType.Of<SettingToggle>(), 
		});
		int index = 0;
		while (all != null && index < all.Length)
		{
			SettingUIElement candidate = all[index]?.TryCast<SettingUIElement>();
			if ((object)candidate != null && !(candidate == null) && candidate.gameObject.scene.IsValid() && !candidate.gameObject.name.StartsWith("PowerWashVR", System.StringComparison.Ordinal) && (object)candidate.TryCast<SettingLanguageDropdown>() == null)
			{
				bool flag;
				switch (kind)
				{
				case RowKind.Dropdown:
				{
					FuturDropdown dropdown = candidate.TryCast<SettingDropdown>()?.m_dropdown;
					flag = (object)dropdown != null && dropdown != null;
					break;
				}
				case RowKind.Slider:
				{
					Slider slider = candidate.TryCast<SettingSlider>()?.m_slider;
					flag = (object)slider != null && slider != null;
					break;
				}
				default:
				{
					Toggle toggle = candidate.TryCast<SettingToggle>()?.m_toggle;
					flag = (object)toggle != null && toggle != null;
					break;
				}
				}
				if (flag)
				{
					return candidate;
				}
			}
			index++;
		}
		return null;
	}

	private void Build(ModRow spec, Transform parent)
	{
		SettingUIElement template = Template(spec.Kind);
		if ((object)template == null)
		{
			if (templateMissingLogged.Add(spec.Kind.ToString()))
			{
				log.Msg($"settings: no {spec.Kind} row to copy for the mod's rows yet");
			}
			return;
		}
		GameObject holder = new GameObject("PowerWashVR Holder");
		holder.SetActive(value: false);
		try
		{
			GameObject copy = UnityEngine.Object.Instantiate(template.gameObject, holder.transform, worldPositionStays: false);
			copy.name = "PowerWashVR " + spec.Label;
			SettingUIElement component = copy.GetComponent<SettingUIElement>();
			TextMeshProUGUI label = component?.m_option?.GetComponent<TextMeshProUGUI>();
			Toggle toggle = component?.TryCast<SettingToggle>()?.m_toggle;
			FuturDropdown dropdown = component?.TryCast<SettingDropdown>()?.m_dropdown;
			Slider slider = component?.TryCast<SettingSlider>()?.m_slider;
			TMP_Text valueText = null;
			if (spec.Kind == RowKind.Slider)
			{
				Il2CppArrayBase<TMP_Text> texts = copy.GetComponentsInChildren<TMP_Text>(includeInactive: true);
				int index = 0;
				while (texts != null && index < texts.Length)
				{
					TMP_Text text = texts[index];
					if ((object)text != null && !(text == null) && ((object)label == null || !(text.Pointer == label.Pointer)) && (text.text ?? "").Any(char.IsDigit))
					{
						valueText = text;
						break;
					}
					index++;
				}
			}
			Il2CppArrayBase<SettingUIElement> bound = copy.GetComponentsInChildren<SettingUIElement>(includeInactive: true);
			int index2 = 0;
			while (bound != null && index2 < bound.Length)
			{
				UnityEngine.Object.DestroyImmediate(bound[index2]);
				index2++;
			}
			Il2CppArrayBase<LocalizeStringEvent> localizers = copy.GetComponentsInChildren<LocalizeStringEvent>(includeInactive: true);
			int index3 = 0;
			while (localizers != null && index3 < localizers.Length)
			{
				UnityEngine.Object.DestroyImmediate(localizers[index3]);
				index3++;
			}
			copy.transform.SetParent(parent, worldPositionStays: false);
			copy.SetActive(value: true);
			if ((object)label != null && label != null)
			{
				label.text = spec.Label;
			}
			if ((object)toggle != null && toggle != null)
			{
				toggle.interactable = true;
			}
			if ((object)dropdown != null && dropdown != null)
			{
				dropdown.ClearOptions();
				Il2CppSystem.Collections.Generic.List<string> options = new Il2CppSystem.Collections.Generic.List<string>();
				string[] options2 = spec.Options;
				foreach (string option in options2)
				{
					options.Add(option);
				}
				dropdown.AddOptions(options);
				dropdown.interactable = true;
			}
			if ((object)slider != null && slider != null)
			{
				slider.minValue = spec.Min;
				slider.maxValue = spec.Max;
				slider.wholeNumbers = true;
				slider.interactable = true;
			}
			spec.Row = copy;
			spec.Toggle = toggle;
			spec.Dropdown = dropdown;
			spec.Slider = slider;
			spec.Text = label;
			spec.ValueText = valueText;
			spec.LastIndex = -1;
			spec.LastValue = float.NaN;
			Show(spec);
			if (Diag.Verbose)
			{
				log.Msg($"settings: \"{spec.Label}\" {spec.Kind.ToString().ToLowerInvariant()} row added (copied from \"{template.name}\", label {(((object)label == null) ? "missing" : "found")}" + ((spec.Kind == RowKind.Slider) ? (", value text " + (((object)valueText == null) ? "missing" : "found")) : "") + ")");
			}
		}
		catch (System.Exception ex)
		{
			log.Msg($"settings: \"{spec.Label}\" row not added ({ex.GetType().Name}: {ex.Message})");
		}
		finally
		{
			UnityEngine.Object.Destroy(holder);
		}
	}

	private void Show(ModRow spec)
	{
		if (settings == null)
		{
			return;
		}
		if ((object)spec.Text != null && spec.Text != null && spec.Text.text != spec.Label)
		{
			spec.Text.text = spec.Label;
		}
		switch (spec.Kind)
		{
		case RowKind.Toggle:
			if ((object)spec.Toggle != null && spec.Toggle != null)
			{
				bool on = spec.On(settings);
				if (spec.Toggle.isOn != on)
				{
					spec.Toggle.SetIsOnWithoutNotify(on);
				}
			}
			break;
		case RowKind.Dropdown:
			if ((object)spec.Dropdown != null && spec.Dropdown != null)
			{
				int index = spec.GetIndex(settings);
				if (spec.Dropdown.value != index)
				{
					spec.Dropdown.SetValueWithoutNotify(index);
				}
				spec.LastIndex = index;
			}
			break;
		case RowKind.Slider:
			if ((object)spec.Slider != null && spec.Slider != null)
			{
				float value = Mathf.Clamp(spec.GetValue(settings), spec.Min, spec.Max);
				if (Mathf.Abs(spec.Slider.value - value) > 0.01f)
				{
					spec.Slider.SetValueWithoutNotify(value);
				}
				spec.LastValue = value;
				if ((object)spec.ValueText != null && spec.ValueText != null)
				{
					spec.ValueText.text = spec.Format(value);
				}
			}
			break;
		}
	}

	private void PollRows()
	{
		if (settings == null)
		{
			return;
		}
		foreach (ModRow spec in controlRows.Concat(settingRows).Concat(videoRows).Concat(generalRows))
		{
			if (!spec.Alive)
			{
				continue;
			}
			try
			{
				if (spec.Kind != RowKind.Dropdown)
				{
					goto IL_00db;
				}
				TMP_Dropdown dropdown = spec.Dropdown;
				if ((object)dropdown == null || !(dropdown != null))
				{
					goto IL_00db;
				}
				int index = dropdown.value;
				if (index != spec.LastIndex && index >= 0 && index < spec.Options.Length)
				{
					spec.SetIndex(settings, index);
					spec.LastIndex = index;
					log.Msg("settings: " + spec.Label + " -> " + spec.Options[index]);
				}
				continue;
				IL_00db:
				if (spec.Kind != RowKind.Slider)
				{
					continue;
				}
				Slider slider = spec.Slider;
				if ((object)slider == null || !(slider != null))
				{
					continue;
				}
				float value = Mathf.Round(slider.value);
				if (float.IsNaN(spec.LastValue) || Mathf.Abs(value - spec.LastValue) > 0.5f)
				{
					spec.SetValue(settings, value);
					spec.LastValue = value;
					if ((object)spec.ValueText != null && spec.ValueText != null)
					{
						spec.ValueText.text = spec.Format(value);
					}
					if (sliderLogs++ < 40)
					{
						log.Msg("settings: " + spec.Label + " -> " + spec.Format(value));
					}
				}
			}
			catch
			{
			}
		}
	}

	private static SettingUIElement? Row(SettingType type)
	{
		Il2CppReferenceArray<UnityEngine.Object> rows = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SettingUIElement>());
		int index = 0;
		while (rows != null && index < rows.Length)
		{
			SettingUIElement row = rows[index]?.TryCast<SettingUIElement>();
			if ((object)row != null && row != null && row.m_type == type)
			{
				return row;
			}
			index++;
		}
		return null;
	}

	private void RelabelRow(SettingType type, string label)
	{
		SettingUIElement row = Row(type);
		if ((object)row == null)
		{
			return;
		}
		LocalizeStringEvent option = row.m_option;
		TextMeshProUGUI text = (((object)option != null && option != null) ? option.GetComponent<TextMeshProUGUI>() : null);
		if ((object)text == null || text == null)
		{
			Il2CppArrayBase<TextMeshProUGUI> texts = row.GetComponentsInChildren<TextMeshProUGUI>(includeInactive: true);
			text = ((texts != null && texts.Length > 0) ? texts[0] : null);
		}
		if ((object)text != null && !(text == null) && !(text.text == label))
		{
			LocalizeStringEvent localizer = text.GetComponent<LocalizeStringEvent>();
			if ((object)localizer != null && localizer != null && localizer.enabled)
			{
				localizer.enabled = false;
			}
			string was = text.text;
			text.text = label;
			if (relabelLogs++ < 3)
			{
				log.Msg($"settings: \"{was}\" row renamed \"{label}\"");
			}
		}
	}

	private static void HideRow(SettingType type)
	{
		SettingUIElement row = Row(type);
		if ((object)row != null && row.gameObject.activeSelf)
		{
			row.gameObject.SetActive(value: false);
		}
	}

	private static int Isolate(System.Collections.Generic.IEnumerable<Transform> keepRows)
	{
		Il2CppSystem.Type pageType = Il2CppType.Of<TabPage>();
		System.Collections.Generic.HashSet<System.IntPtr> keep = new System.Collections.Generic.HashSet<System.IntPtr>();
		System.Collections.Generic.List<Transform> parents = new System.Collections.Generic.List<Transform>();
		Transform page = null;
		foreach (Transform keepRow in keepRows)
		{
			Transform node = keepRow;
			while ((object)node != null && node != null)
			{
				keep.Add(node.Pointer);
				Component found = node.GetComponent(pageType);
				if ((object)found != null && found != null)
				{
					page = node;
					break;
				}
				Transform parent = node.parent;
				if ((object)parent != null && parent != null && !parents.Any((Transform known) => known.Pointer == parent.Pointer))
				{
					parents.Add(parent);
				}
				node = node.parent;
			}
		}
		if ((object)page == null)
		{
			return 0;
		}
		int hidden = 0;
		foreach (Transform parent2 in parents)
		{
			for (int index = 0; index < parent2.childCount; index++)
			{
				Transform child = parent2.GetChild(index);
				if ((object)child != null && !(child == null) && !keep.Contains(child.Pointer) && child.gameObject.activeSelf)
				{
					child.gameObject.SetActive(value: false);
					hidden++;
				}
			}
		}
		return hidden;
	}

	internal bool Click(GameObject target)
	{
		if (settings == null)
		{
			return false;
		}
		foreach (ModRow spec in controlRows.Concat(settingRows).Concat(videoRows).Concat(generalRows))
		{
			if (!spec.Alive || spec.Kind != RowKind.Toggle)
			{
				continue;
			}
			Transform node = target.transform;
			while ((object)node != null && node != null)
			{
				if (!(node.Pointer != spec.Row.transform.Pointer))
				{
					spec.Flip(settings);
					Show(spec);
					log.Msg("settings: " + spec.Label + " -> " + (spec.On(settings) ? "On" : "Off"));
					return true;
				}
				node = node.parent;
			}
		}
		return false;
	}

	private static string Title(string text)
	{
		return string.Join(" ", from word in text.Split(' ')
			select (!(word == "VR")) ? (word[0] + word.Substring(1, word.Length - 1).ToLowerInvariant()) : word);
	}
}
