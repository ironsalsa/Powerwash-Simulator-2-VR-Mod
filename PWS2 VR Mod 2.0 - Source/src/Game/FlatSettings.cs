using System;
using Il2CppFuturLab;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.Settings;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class FlatSettings
{
	private sealed class FlatToggle
	{
		internal string Label = "";

		internal Func<Settings, bool> Get = (Settings _) => false;

		internal Action<Settings, bool> Set = (Settings _, bool _) =>
		{
		};

		internal string Note = "";

		internal GameObject? Row;

		internal Toggle? Toggle;

		internal TextMeshProUGUI? Text;

		internal float LastFlip = -1f;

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

	private readonly FlatToggle[] toggles = new FlatToggle[2]
	{
		new FlatToggle
		{
			Label = "VR Mod Auto-Updates",
			Get = (Settings s) => s.AutoUpdate,
			Set = (Settings s, bool v) =>
			{
				s.SetAutoUpdate(v);
			},
			Note = "checked at the next start"
		},
		new FlatToggle
		{
			Label = "Auto Detect SteamVR",
			Get = (Settings s) => s.AutoDetectSteamVR,
			Set = (Settings s, bool v) =>
			{
				s.SetAutoDetectSteamVR(v);
			},
			Note = "takes effect next start"
		}
	};

	private readonly MelonLogger.Instance log;

	private float nextCheck;

	private bool built;

	private const string FsrLabel = "FSR 1";

	private static readonly string[] FsrOptions = new string[5] { "Off", "Ultra Quality", "Quality", "Balanced", "Performance" };

	private GameObject? fsrRow;

	private TMP_Dropdown? fsrDropdown;

	private TextMeshProUGUI? fsrText;

	private float nextFsrCheck;

	private bool fsrApplied;

	private bool fsrFailed;

	private const string SplitLabel = "Splitscreen Orientation";

	private static readonly string[] SplitOptions = new string[2] { "Vertical", "Horizontal" };

	private GameObject? splitRow;

	private TMP_Dropdown? splitDropdown;

	private TextMeshProUGUI? splitText;

	private bool splitFailed;

	private static readonly SettingType[] GeneralRows = new SettingType[6]
	{
		SettingType.Language,
		SettingType.HudPrompts,
		SettingType.ReticleVisibility,
		SettingType.TaskMarkers,
		SettingType.AutoSave,
		SettingType.Crossplay
	};

	internal FlatSettings(MelonLogger.Instance log)
	{
		this.log = log;
	}

	private void UpdateFsr(Settings settings, float now)
	{
		if (now >= nextFsrCheck)
		{
			nextFsrCheck = now + 2f;
			float want = Settings.FsrScale(settings.FlatFsr);
			UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline?.TryCast<UniversalRenderPipelineAsset>();
			bool onNow = (object)urp != null && urp != null && urp.upscalingFilter == UpscalingFilterSelection.FSR && Mathf.Abs(urp.renderScale - want) < 0.001f;
			if (want > 0f && !onNow)
			{
				RenderTweaks.ApplyFsr(want, log);
			}
			else if (want <= 0f && fsrApplied)
			{
				RenderTweaks.ApplyFsr(0f, log);
			}
			fsrApplied = want > 0f;
		}
		if ((object)fsrRow != null && fsrRow != null)
		{
			if ((object)fsrText != null && fsrText != null && fsrText.text != "FSR 1")
			{
				fsrText.text = "FSR 1";
			}
			if ((object)fsrDropdown != null && fsrDropdown != null)
			{
				int index = fsrDropdown.value;
				if (index != settings.FlatFsr && index >= 0 && index < FsrOptions.Length)
				{
					settings.SetFlatFsr(index);
					log.Msg("settings: FSR 1 -> " + FsrOptions[index]);
					nextFsrCheck = 0f;
				}
			}
			FirstIn(fsrRow);
		}
		else
		{
			if (fsrFailed)
			{
				return;
			}
			SettingUIElement anchor = Row(SettingType.RenderScale);
			if ((object)anchor != null && anchor.gameObject.activeInHierarchy)
			{
				if ((!BuildDropdown(anchor, "FSR 1", FsrOptions, settings.FlatFsr, "Video", out fsrRow, out fsrDropdown, out fsrText)) ?? false)
				{
					fsrFailed = true;
				}
				else if ((object)fsrRow != null)
				{
					FirstIn(fsrRow);
				}
			}
		}
	}

	private void UpdateSplit(Settings settings, SettingUIElement? anchor)
	{
		if ((object)splitRow != null && splitRow != null)
		{
			if ((object)splitText != null && splitText != null && splitText.text != "Splitscreen Orientation")
			{
				splitText.text = "Splitscreen Orientation";
			}
			if ((object)splitDropdown != null && splitDropdown != null)
			{
				int index = splitDropdown.value;
				if (index != settings.Splitscreen && index >= 0 && index < SplitOptions.Length)
				{
					settings.SetSplitscreen(index);
					log.Msg("settings: Splitscreen Orientation -> " + SplitOptions[index]);
					Splitscreen.Changed();
				}
			}
		}
		else if (!splitFailed && (object)anchor != null && ((!BuildDropdown(anchor, "Splitscreen Orientation", SplitOptions, settings.Splitscreen, "General", out splitRow, out splitDropdown, out splitText)) ?? false))
		{
			splitFailed = true;
		}
	}

	private bool? BuildDropdown(SettingUIElement anchor, string label, string[] options, int value, string page, out GameObject? row, out TMP_Dropdown? dropdown, out TextMeshProUGUI? text)
	{
		row = null;
		dropdown = null;
		text = null;
		SettingDropdown template = null;
		Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingDropdown>());
		int index = 0;
		while (all != null && index < all.Length)
		{
			SettingDropdown candidate = all[index]?.TryCast<SettingDropdown>();
			if ((object)candidate != null && candidate != null && candidate.gameObject.scene.IsValid())
			{
				FuturDropdown d = candidate.m_dropdown;
				if ((object)d != null && d != null && (object)candidate.TryCast<SettingLanguageDropdown>() == null && !candidate.gameObject.name.StartsWith("PowerWashVR", StringComparison.Ordinal))
				{
					template = candidate;
					break;
				}
			}
			index++;
		}
		if ((object)template == null)
		{
			return null;
		}
		GameObject holder = new GameObject("PowerWashVR Holder");
		holder.SetActive(value: false);
		try
		{
			GameObject copy = UnityEngine.Object.Instantiate(template.gameObject, holder.transform, worldPositionStays: false);
			copy.name = "PowerWashVR " + label;
			SettingUIElement element = copy.GetComponent<SettingUIElement>();
			text = element?.m_option?.GetComponent<TextMeshProUGUI>();
			dropdown = element?.TryCast<SettingDropdown>()?.m_dropdown;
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
			copy.transform.SetParent(anchor.transform.parent, worldPositionStays: false);
			copy.SetActive(value: true);
			if ((object)text != null && text != null)
			{
				text.text = label;
			}
			if ((object)dropdown != null && dropdown != null)
			{
				dropdown.ClearOptions();
				List<string> list = new List<string>();
				foreach (string option in options)
				{
					list.Add(option);
				}
				dropdown.AddOptions(list);
				dropdown.interactable = true;
				dropdown.SetValueWithoutNotify(value);
			}
			row = copy;
			log.Msg($"settings: \"{label}\" added to the game's {page} settings (copied from \"{template.name}\")");
			return true;
		}
		catch (Exception ex)
		{
			log.Msg($"settings: {label} row not added ({ex.GetType().Name}: {ex.Message})");
			return false;
		}
		finally
		{
			UnityEngine.Object.Destroy(holder);
		}
	}

	private static void FirstIn(GameObject node)
	{
		Transform parent = node.transform.parent;
		if ((object)parent == null)
		{
			return;
		}
		for (int index = 0; index < parent.childCount; index++)
		{
			Transform child = parent.GetChild(index);
			if ((object)child != null && !(child == null) && !(child.Pointer == node.transform.Pointer) && (object)child.GetComponent<SettingUIElement>() != null)
			{
				if (node.transform.GetSiblingIndex() > index)
				{
					node.transform.SetSiblingIndex(index);
				}
				break;
			}
		}
	}

	internal void Update(Settings settings)
	{
		FlatToggle[] array = toggles;
		foreach (FlatToggle flat in array)
		{
			if (!flat.Alive || !flat.Row.activeInHierarchy)
			{
				continue;
			}
			try
			{
				if (UnityEngine.Input.GetMouseButtonDown(0) && Over(flat.Row, UnityEngine.Input.mousePosition))
				{
					Flip(flat, settings);
				}
			}
			catch
			{
			}
		}
		float now = Time.unscaledTime;
		if (now < nextCheck)
		{
			return;
		}
		nextCheck = now + 0.5f;
		try
		{
			UpdateFsr(settings, now);
		}
		catch (Exception ex)
		{
			if (!fsrFailed)
			{
				fsrFailed = true;
				log.Msg($"settings: {"FSR 1"} failed ({ex.GetType().Name}: {ex.Message})");
			}
		}
		try
		{
			SettingUIElement anchor = null;
			bool looked = false;
			for (int index = 0; index < toggles.Length; index++)
			{
				FlatToggle flat2 = toggles[index];
				if (flat2.Alive)
				{
					Sync(flat2, settings);
					continue;
				}
				if (!looked)
				{
					looked = true;
					anchor = GeneralRow();
				}
				if ((object)anchor != null)
				{
					Build(flat2, anchor, settings);
				}
			}
			if (((object)splitRow == null || splitRow == null) && (object)anchor == null)
			{
				anchor = (looked ? null : GeneralRow());
			}
			UpdateSplit(settings, anchor);
			Order();
		}
		catch (Exception ex2)
		{
			if (!built)
			{
				built = true;
				log.Msg($"settings: General page rows not added ({ex2.GetType().Name}: {ex2.Message})");
			}
		}
	}

	private void Sync(FlatToggle flat, Settings settings)
	{
		if ((object)flat.Text != null && flat.Text != null && flat.Text.text != flat.Label)
		{
			flat.Text.text = flat.Label;
		}
		Toggle toggle = flat.Toggle;
		if ((object)toggle == null || toggle == null)
		{
			return;
		}
		bool value = flat.Get(settings);
		if (Time.unscaledTime - flat.LastFlip < 0.6f)
		{
			if (toggle.isOn != value)
			{
				toggle.SetIsOnWithoutNotify(value);
			}
		}
		else if (toggle.isOn != value)
		{
			flat.Set(settings, toggle.isOn);
			log.Msg($"settings: {flat.Label} -> {(toggle.isOn ? "On" : "Off")} ({flat.Note})");
		}
	}

	private void Flip(FlatToggle flat, Settings settings)
	{
		if (!(Time.unscaledTime - flat.LastFlip < 0.2f))
		{
			flat.LastFlip = Time.unscaledTime;
			bool value = !flat.Get(settings);
			flat.Set(settings, value);
			if ((object)flat.Toggle != null && flat.Toggle != null)
			{
				flat.Toggle.SetIsOnWithoutNotify(value);
			}
			log.Msg($"settings: {flat.Label} -> {(value ? "On" : "Off")} ({flat.Note})");
		}
	}

	private static bool Over(GameObject row, Vector3 screen)
	{
		RectTransform rect = row.transform.TryCast<RectTransform>();
		if ((object)rect == null)
		{
			return false;
		}
		Canvas canvas = row.GetComponentInParent<Canvas>();
		Canvas root = (((object)canvas != null && canvas != null) ? canvas.rootCanvas : null);
		Camera camera = (((object)root != null && root.renderMode != RenderMode.ScreenSpaceOverlay) ? root.worldCamera : null);
		return RectTransformUtility.RectangleContainsScreenPoint(rect, new Vector2(screen.x, screen.y), camera);
	}

	private void Order()
	{
		Transform parent = null;
		FlatToggle[] array = toggles;
		foreach (FlatToggle flat in array)
		{
			if (flat.Alive)
			{
				parent = flat.Row.transform.parent;
				break;
			}
		}
		if ((object)parent == null)
		{
			return;
		}
		int first = -1;
		for (int index = 0; index < parent.childCount; index++)
		{
			Transform child = parent.GetChild(index);
			if ((object)child != null && !(child == null) && !child.name.StartsWith("PowerWashVR", StringComparison.Ordinal) && (object)child.GetComponent<SettingUIElement>() != null)
			{
				first = index;
				break;
			}
		}
		if (first < 0)
		{
			return;
		}
		int wanted = 0;
		for (int j = 0; j < parent.childCount; j++)
		{
			Transform child2 = parent.GetChild(j);
			if ((object)child2 != null && !(child2 == null) && ((object)child2.GetComponent<SettingUIElement>() != null || child2.name.StartsWith("PowerWashVR", StringComparison.Ordinal)))
			{
				wanted = j;
				break;
			}
		}
		array = toggles;
		foreach (FlatToggle flat2 in array)
		{
			if (flat2.Alive && !(flat2.Row.transform.parent.Pointer != parent.Pointer))
			{
				if (flat2.Row.transform.GetSiblingIndex() != wanted)
				{
					flat2.Row.transform.SetSiblingIndex(wanted);
				}
				wanted++;
			}
		}
		if ((object)splitRow != null && splitRow != null && splitRow.transform.parent.Pointer == parent.Pointer && splitRow.transform.GetSiblingIndex() != wanted)
		{
			splitRow.transform.SetSiblingIndex(wanted);
		}
	}

	private void Build(FlatToggle flat, SettingUIElement anchor, Settings settings)
	{
		SettingToggle template = null;
		Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingToggle>());
		int index = 0;
		while (all != null && index < all.Length)
		{
			SettingToggle candidate = all[index]?.TryCast<SettingToggle>();
			if ((object)candidate != null && candidate != null && candidate.gameObject.scene.IsValid())
			{
				Toggle t = candidate.m_toggle;
				if ((object)t != null && t != null && !candidate.gameObject.name.StartsWith("PowerWashVR", StringComparison.Ordinal))
				{
					template = candidate;
					break;
				}
			}
			index++;
		}
		if ((object)template == null)
		{
			return;
		}
		GameObject holder = new GameObject("PowerWashVR Holder");
		holder.SetActive(value: false);
		try
		{
			GameObject copy = UnityEngine.Object.Instantiate(template.gameObject, holder.transform, worldPositionStays: false);
			copy.name = "PowerWashVR " + flat.Label;
			SettingUIElement element = copy.GetComponent<SettingUIElement>();
			flat.Text = element?.m_option?.GetComponent<TextMeshProUGUI>();
			flat.Toggle = element?.TryCast<SettingToggle>()?.m_toggle;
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
			copy.transform.SetParent(anchor.transform.parent, worldPositionStays: false);
			copy.SetActive(value: true);
			if ((object)flat.Text != null && flat.Text != null)
			{
				flat.Text.text = flat.Label;
			}
			if ((object)flat.Toggle != null && flat.Toggle != null)
			{
				flat.Toggle.interactable = true;
				flat.Toggle.SetIsOnWithoutNotify(flat.Get(settings));
			}
			flat.Row = copy;
			built = true;
			log.Msg($"settings: \"{flat.Label}\" added to the game's General settings (copied from \"{template.name}\")");
		}
		finally
		{
			UnityEngine.Object.Destroy(holder);
		}
	}

	private static SettingUIElement? GeneralRow()
	{
		Il2CppReferenceArray<UnityEngine.Object> rows = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SettingUIElement>());
		int index = 0;
		while (rows != null && index < rows.Length)
		{
			SettingUIElement row = rows[index]?.TryCast<SettingUIElement>();
			if ((object)row != null && row != null && Array.IndexOf(GeneralRows, row.m_type) >= 0 && row.gameObject.activeInHierarchy)
			{
				return row;
			}
			index++;
		}
		return null;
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
}
