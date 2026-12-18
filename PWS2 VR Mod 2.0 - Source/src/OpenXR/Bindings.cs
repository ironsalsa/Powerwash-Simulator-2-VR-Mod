using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.OpenXR;

internal static class Bindings
{
	private enum ActionType : uint
	{
		Binary,
		Axis1D,
		Axis2D,
		Pose,
		Vibrate
	}

	private sealed record Action(string Name, ActionType Type, string Usage, string? LeftPath, string? RightPath);

	private sealed record Profile(string Path, string SetName, string DeviceName, string Manufacturer, string? RequiredExtension, Action[] Actions);

	internal const string LeftHand = "/user/hand/left";

	internal const string RightHand = "/user/hand/right";

	private const uint HeldInHand = 4u;

	private const uint TrackedDevice = 32u;

	private const uint Controller = 64u;

	private const uint Left = 256u;

	private const uint Right = 512u;

	private static readonly Action[] TouchActions = new Action[15]
	{
		Both("devicepose", ActionType.Pose, "Device", "/input/grip/pose"),
		Both("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
		Both("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
		Both("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
		Both("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
		Both("thumbstickclicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
		new Action("primarybutton", ActionType.Binary, "PrimaryButton", "/input/x/click", "/input/a/click"),
		new Action("secondarybutton", ActionType.Binary, "SecondaryButton", "/input/y/click", "/input/b/click"),
		new Action("menu", ActionType.Binary, "MenuButton", "/input/menu/click", null),
		Both("triggertouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
		Both("thumbsticktouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
		new Action("primarytouched", ActionType.Binary, "PrimaryTouch", "/input/x/touch", "/input/a/touch"),
		new Action("secondarytouched", ActionType.Binary, "SecondaryTouch", "/input/y/touch", "/input/b/touch"),
		Both("thumbresttouched", ActionType.Binary, "ThumbrestTouch", "/input/thumbrest/touch"),
		Both("haptic", ActionType.Vibrate, "Haptic", "/output/haptic")
	};

	private static readonly Action[] IndexActions = new Action[13]
	{
		Both("devicepose", ActionType.Pose, "Device", "/input/grip/pose"),
		Both("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
		Both("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
		Both("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
		Both("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
		Both("thumbstickclicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
		Both("primarybutton", ActionType.Binary, "PrimaryButton", "/input/a/click"),
		Both("secondarybutton", ActionType.Binary, "SecondaryButton", "/input/b/click"),
		Both("triggertouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
		Both("thumbsticktouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
		Both("primarytouched", ActionType.Binary, "PrimaryTouch", "/input/a/touch"),
		Both("secondarytouched", ActionType.Binary, "SecondaryTouch", "/input/b/touch"),
		Both("haptic", ActionType.Vibrate, "Haptic", "/output/haptic")
	};

	private static readonly Action[] FrameActions = new Action[21]
	{
		Both("devicepose", ActionType.Pose, "Device", "/input/grip/pose"),
		Both("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
		Both("trigger", ActionType.Axis1D, "Trigger", "/input/trigger/value"),
		Both("grip", ActionType.Axis1D, "Grip", "/input/squeeze/value"),
		Both("thumbstick", ActionType.Axis2D, "Primary2DAxis", "/input/thumbstick"),
		Both("thumbstickclicked", ActionType.Binary, "Primary2DAxisClick", "/input/thumbstick/click"),
		new Action("primarybutton", ActionType.Binary, "PrimaryButton", null, "/input/a/click"),
		new Action("secondarybutton", ActionType.Binary, "SecondaryButton", null, "/input/b/click"),
		new Action("framex", ActionType.Binary, "FrameX", null, "/input/x/click"),
		new Action("framey", ActionType.Binary, "FrameY", null, "/input/y/click"),
		new Action("menu", ActionType.Binary, "MenuButton", "/input/view/click", "/input/menu/click"),
		Both("bumper", ActionType.Binary, "Bumper", "/input/bumper/click"),
		new Action("dpadup", ActionType.Binary, "DpadUp", "/input/dpad_up/click", null),
		new Action("dpaddown", ActionType.Binary, "DpadDown", "/input/dpad_down/click", null),
		new Action("dpadleft", ActionType.Binary, "DpadLeft", "/input/dpad_left/click", null),
		new Action("dpadright", ActionType.Binary, "DpadRight", "/input/dpad_right/click", null),
		Both("triggertouched", ActionType.Binary, "TriggerTouch", "/input/trigger/touch"),
		Both("thumbsticktouched", ActionType.Binary, "Primary2DAxisTouch", "/input/thumbstick/touch"),
		new Action("primarytouched", ActionType.Binary, "PrimaryTouch", null, "/input/a/touch"),
		new Action("secondarytouched", ActionType.Binary, "SecondaryTouch", null, "/input/b/touch"),
		Both("haptic", ActionType.Vibrate, "Haptic", "/output/haptic")
	};

	internal const string FrameProfile = "/interaction_profiles/valve/frame_controller_valve";

	internal const string IndexProfile = "/interaction_profiles/valve/index_controller";

	private static readonly Action[] SimpleActions = new Action[5]
	{
		Both("devicepose", ActionType.Pose, "Device", "/input/grip/pose"),
		Both("pointer", ActionType.Pose, "Pointer", "/input/aim/pose"),
		Both("triggerpressed", ActionType.Binary, "TriggerButton", "/input/select/click"),
		Both("menu", ActionType.Binary, "MenuButton", "/input/menu/click"),
		Both("haptic", ActionType.Vibrate, "Haptic", "/output/haptic")
	};

	private static readonly Profile[] Profiles = new Profile[4]
	{
		new Profile("/interaction_profiles/oculus/touch_controller", "pwvrtouch", "Oculus Touch Controller OpenXR", "Oculus", null, TouchActions),
		new Profile("/interaction_profiles/valve/index_controller", "pwvrindex", "Index Controller OpenXR", "Valve", null, IndexActions),
		new Profile("/interaction_profiles/valve/frame_controller_valve", "pwvrframe", "Steam Frame Controller OpenXR", "Valve", "XR_VALVE_frame_controller_interaction", FrameActions),
		new Profile("/interaction_profiles/khr/simple_controller", "pwvrsimple", "KHR Simple Controller OpenXR", "Khronos", null, SimpleActions)
	};

	internal static readonly string[] Extensions = new string[4] { "XR_VALVE_frame_controller_interaction", "XR_EXT_hand_tracking", "XR_EXT_hand_tracking_data_source", "XR_KHR_win32_convert_performance_counter_time" };

	private static string currentProfile = "";

	private static float nextProfileCheck;

	internal static uint[] LeftDevices = Array.Empty<uint>();

	internal static uint[] RightDevices = Array.Empty<uint>();

	private static bool attached;

	internal static string Current
	{
		get
		{
			if (Time.unscaledTime >= nextProfileCheck)
			{
				nextProfileCheck = Time.unscaledTime + 2f;
				string left = CurrentProfile("/user/hand/left");
				currentProfile = (left.StartsWith("/", StringComparison.Ordinal) ? left : CurrentProfile("/user/hand/right"));
			}
			return currentProfile;
		}
	}

	internal static bool IsFrame => Current == "/interaction_profiles/valve/frame_controller_valve";

	internal static bool HasFingerTracking
	{
		get
		{
			string current = Current;
			if (current == "/interaction_profiles/valve/frame_controller_valve" || current == "/interaction_profiles/valve/index_controller")
			{
				return true;
			}
			return false;
		}
	}

	private static Action Both(string name, ActionType type, string usage, string path)
	{
		return new Action(name, type, usage, path, path);
	}

	internal static string ProfileNames()
	{
		string[] names = new string[Profiles.Length];
		for (int index = 0; index < Profiles.Length; index++)
		{
			names[index] = Profiles[index].Path;
		}
		return string.Join(", ", names);
	}

	internal static bool Attach(MelonLogger.Instance log)
	{
		if (attached)
		{
			return true;
		}
		List<uint> left = new List<uint>();
		List<uint> right = new List<uint>();
		string[] userPaths = new string[2] { "/user/hand/left", "/user/hand/right" };
		bool anyProfile = false;
		Profile[] profiles = Profiles;
		foreach (Profile profile in profiles)
		{
			if (profile.RequiredExtension != null && !Native.IsExtensionEnabled(profile.RequiredExtension))
			{
				log.Msg($"  input: skipping {profile.Path} ({profile.RequiredExtension} not enabled by the runtime)");
				continue;
			}
			ulong leftId = Native.RegisterDeviceDefinition("/user/hand/left", profile.Path, isAdditive: false, 356u, profile.DeviceName, profile.Manufacturer, "");
			ulong rightId = Native.RegisterDeviceDefinition("/user/hand/right", profile.Path, isAdditive: false, 612u, profile.DeviceName, profile.Manufacturer, "");
			if (leftId == 0L || rightId == 0L)
			{
				log.Warning("  input: device definitions refused for " + profile.Path);
				continue;
			}
			left.Add((uint)leftId);
			right.Add((uint)rightId);
			ulong set = Native.CreateActionSet(profile.SetName, profile.DeviceName, default);
			if (set == 0L)
			{
				log.Warning("  input: action set refused for " + profile.Path);
				continue;
			}
			List<Native.SerializedBinding> bindings = new List<Native.SerializedBinding>();
			List<Native.SerializedBinding> optional = new List<Native.SerializedBinding>();
			Action[] actions = profile.Actions;
			foreach (Action action in actions)
			{
				ulong id = Native.CreateAction(set, action.Name, action.Name, (uint)action.Type, default, userPaths, (uint)userPaths.Length, isAdditive: false, new string[1] { action.Usage }, 1u);
				if (id == 0L)
				{
					log.Warning("  input: action " + action.Name + " refused for " + profile.Path);
					continue;
				}
				List<Native.SerializedBinding> into = (action.Usage.EndsWith("Touch", StringComparison.Ordinal) ? optional : bindings);
				if (action.LeftPath != null)
				{
					into.Add(new Native.SerializedBinding
					{
						ActionId = id,
						Path = "/user/hand/left" + action.LeftPath
					});
				}
				if (action.RightPath != null)
				{
					into.Add(new Native.SerializedBinding
					{
						ActionId = id,
						Path = "/user/hand/right" + action.RightPath
					});
				}
			}
			List<Native.SerializedBinding> all = new List<Native.SerializedBinding>(bindings);
			all.AddRange(optional);
			bool accepted = Native.SuggestBindings(profile.Path, all.ToArray(), (uint)all.Count);
			if (!accepted && optional.Count > 0)
			{
				log.Msg("  input: " + profile.Path + " refused the touch sensors; suggesting it without them");
				accepted = Native.SuggestBindings(profile.Path, bindings.ToArray(), (uint)bindings.Count);
			}
			else
			{
				bindings = all;
			}
			anyProfile |= accepted;
			log.Msg($"  input: {(accepted ? "suggested" : "REFUSED  ")} {bindings.Count,2} bindings for {profile.Path}");
		}
		LeftDevices = left.ToArray();
		RightDevices = right.ToArray();
		if (!anyProfile)
		{
			log.Error("  input: every interaction profile was refused; controllers will not work.");
			return false;
		}
		attached = Native.AttachActionSets();
		log.Msg(attached ? "  input: action sets attached" : "  input: AttachActionSets FAILED");
		return attached;
	}

	internal static string CurrentProfile(string hand)
	{
		try
		{
			if (!Native.StringToPath(hand, out var handPath) || !Native.GetCurrentInteractionProfile(handPath, out var current) || current == 0L)
			{
				return "none";
			}
			Profile[] profiles = Profiles;
			foreach (Profile profile in profiles)
			{
				if (Native.StringToPath(profile.Path, out var id) && id == current)
				{
					return profile.Path;
				}
			}
			return $"unknown (0x{current:x})";
		}
		catch (Exception ex)
		{
			return "unreadable (" + ex.GetType().Name + ")";
		}
	}
}
