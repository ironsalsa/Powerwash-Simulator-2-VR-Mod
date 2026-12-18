using UnityEngine;

namespace PowerWashVR.Input;

internal sealed class Controllers
{
	private sealed class ButtonNames
	{
		internal readonly FeatureName Trigger = new FeatureName("Trigger", "trigger");

		internal readonly FeatureName TriggerClick = new FeatureName("TriggerButton", "triggerpressed");

		internal readonly FeatureName Grip = new FeatureName("Grip", "grip");

		internal readonly FeatureName Stick = new FeatureName("Primary2DAxis", "thumbstick");

		internal readonly FeatureName StickClick = new FeatureName("Primary2DAxisClick", "thumbstickclicked");

		internal readonly FeatureName Primary = new FeatureName("PrimaryButton", "primarybutton");

		internal readonly FeatureName Secondary = new FeatureName("SecondaryButton", "secondarybutton");

		internal readonly FeatureName Menu = new FeatureName("MenuButton", "menu");

		internal readonly FeatureName X = new FeatureName("FrameX", "framex");

		internal readonly FeatureName Y = new FeatureName("FrameY", "framey");

		internal readonly FeatureName Bumper = new FeatureName("Bumper", "bumper");

		internal readonly FeatureName DpadUp = new FeatureName("DpadUp", "dpadup");

		internal readonly FeatureName DpadDown = new FeatureName("DpadDown", "dpaddown");

		internal readonly FeatureName DpadLeft = new FeatureName("DpadLeft", "dpadleft");

		internal readonly FeatureName DpadRight = new FeatureName("DpadRight", "dpadright");

		internal readonly FeatureName TriggerTouch = new FeatureName("TriggerTouch", "triggertouched");

		internal readonly FeatureName StickTouch = new FeatureName("Primary2DAxisTouch", "thumbsticktouched");

		internal readonly FeatureName PrimaryTouch = new FeatureName("PrimaryTouch", "primarytouched");

		internal readonly FeatureName SecondaryTouch = new FeatureName("SecondaryTouch", "secondarytouched");

		internal readonly FeatureName ThumbrestTouch = new FeatureName("ThumbrestTouch", "thumbresttouched");

		internal void Forget()
		{
			Trigger.Forget();
			TriggerClick.Forget();
			Grip.Forget();
			Stick.Forget();
			StickClick.Forget();
			Primary.Forget();
			Secondary.Forget();
			Menu.Forget();
			X.Forget();
			Y.Forget();
			Bumper.Forget();
			DpadUp.Forget();
			DpadDown.Forget();
			DpadLeft.Forget();
			DpadRight.Forget();
			TriggerTouch.Forget();
			StickTouch.Forget();
			PrimaryTouch.Forget();
			SecondaryTouch.Forget();
			ThumbrestTouch.Forget();
		}
	}

	internal Vector3 HeadPosition;

	internal Quaternion HeadRotation = Quaternion.identity;

	internal bool HeadTracked;

	internal HandInput Left;

	internal HandInput Right;

	private int nextDeviceRefresh;

	private readonly PoseFeature head = new PoseFeature(new string[4] { "CenterEyePosition", "Center Eye Position", "DevicePosition", "Device Position" }, new string[4] { "CenterEyeRotation", "Center Eye Rotation", "DeviceRotation", "Device Rotation" });

	private readonly PoseFeature leftGrip = GripFeature();

	private readonly PoseFeature rightGrip = GripFeature();

	private readonly PoseFeature leftAim = AimFeature();

	private readonly PoseFeature rightAim = AimFeature();

	private readonly ButtonNames leftButtons = new ButtonNames();

	private readonly ButtonNames rightButtons = new ButtonNames();

	private ulong leftButtonsDevice;

	private ulong rightButtonsDevice;

	internal ulong HeadDevice { get; private set; }

	internal ulong LeftDevice { get; private set; }

	internal ulong RightDevice { get; private set; }

	private static PoseFeature GripFeature()
	{
		return new PoseFeature(new string[3] { "DevicePosition", "devicepose/position", "devicePose/position" }, new string[3] { "DeviceRotation", "devicepose/rotation", "devicePose/rotation" });
	}

	private static PoseFeature AimFeature()
	{
		return new PoseFeature(new string[2] { "PointerPosition", "pointer/position" }, new string[2] { "PointerRotation", "pointer/rotation" });
	}

	internal string Describe()
	{
		return $"head {((HeadDevice == 0L) ? "none" : head.Describe())}   left {((LeftDevice == 0L) ? "none" : (leftGrip.Describe() + " " + leftAim.Describe()))}   right {((RightDevice == 0L) ? "none" : (rightGrip.Describe() + " " + rightAim.Describe()))}";
	}

	internal string DescribeButtons()
	{
		return "left " + Buttons(in Left) + "   right " + Buttons(in Right);
	}

	private static string Buttons(in HandInput hand)
	{
		return $"trigger {hand.Trigger:0.00} grip {hand.Grip:0.00} stick ({hand.Stick.x:0.00},{hand.Stick.y:0.00}){(hand.Primary ? " primary" : "")}{(hand.Secondary ? " secondary" : "")}{(hand.StickClick ? " stickclick" : "")}{(hand.Menu ? " menu" : "")}{(hand.HasTouch ? (" touch[" + (hand.TriggerTouch ? "T" : "-") + (hand.ThumbTouch ? "t" : "-") + "]") : " no-touch")}";
	}

	private void RefreshDevices(bool force)
	{
		int frame = Time.frameCount;
		if (force || frame >= nextDeviceRefresh)
		{
			nextDeviceRefresh = frame + 45;
			ulong headId = XrDevices.Head();
			ulong leftId = XrDevices.Hand(right: false);
			ulong rightId = XrDevices.Hand(right: true);
			if (headId != HeadDevice)
			{
				head.Forget();
			}
			if (leftId != LeftDevice)
			{
				leftGrip.Forget();
				leftAim.Forget();
			}
			if (rightId != RightDevice)
			{
				rightGrip.Forget();
				rightAim.Forget();
			}
			HeadDevice = headId;
			LeftDevice = leftId;
			RightDevice = rightId;
		}
	}

	internal void ReadPoses()
	{
		RefreshDevices(force: false);
		if (head.Read(HeadDevice, out var headPosition, out var headRotation))
		{
			HeadPosition = headPosition;
			HeadRotation = headRotation;
			HeadTracked = true;
		}
		else
		{
			HeadTracked = false;
			if (HeadDevice == 0L)
			{
				RefreshDevices(force: true);
			}
		}
		ReadHandPose(ref Left, LeftDevice, leftGrip, leftAim);
		ReadHandPose(ref Right, RightDevice, rightGrip, rightAim);
	}

	private static void ReadHandPose(ref HandInput hand, ulong device, PoseFeature grip, PoseFeature aim)
	{
		if (grip.Read(device, out var position, out var rotation))
		{
			hand.GripPosition = position;
			hand.GripRotation = rotation;
			hand.Tracked = true;
		}
		else
		{
			hand.Tracked = false;
		}
		if (aim.Read(device, out var aimPosition, out var aimRotation))
		{
			hand.AimPosition = aimPosition;
			hand.AimRotation = aimRotation;
			hand.AimTracked = true;
		}
		else
		{
			hand.AimTracked = false;
		}
	}

	internal void ReadButtons()
	{
		if (leftButtonsDevice != LeftDevice)
		{
			leftButtonsDevice = LeftDevice;
			leftButtons.Forget();
		}
		if (rightButtonsDevice != RightDevice)
		{
			rightButtonsDevice = RightDevice;
			rightButtons.Forget();
		}
		ReadHandButtons(ref Left, LeftDevice, leftButtons);
		ReadHandButtons(ref Right, RightDevice, rightButtons);
	}

	private static void ReadHandButtons(ref HandInput hand, ulong device, ButtonNames names)
	{
		if (device == 0L)
		{
			hand.Trigger = 0f;
			hand.Grip = 0f;
			hand.Stick = Vector2.zero;
			hand.StickClick = (hand.Primary = (hand.Secondary = (hand.Menu = false)));
			hand.X = (hand.Y = (hand.Bumper = false));
			hand.DpadUp = (hand.DpadDown = (hand.DpadLeft = (hand.DpadRight = false)));
			hand.HasTouch = (hand.TriggerTouch = (hand.ThumbTouch = false));
			return;
		}
		if (!names.Trigger.Read(device, out hand.Trigger))
		{
			names.TriggerClick.Read(device, out bool pressed);
			hand.Trigger = (pressed ? 1f : 0f);
		}
		names.Grip.Read(device, out hand.Grip);
		names.Stick.Read(device, out hand.Stick);
		names.StickClick.Read(device, out hand.StickClick);
		names.Primary.Read(device, out hand.Primary);
		names.Secondary.Read(device, out hand.Secondary);
		names.Menu.Read(device, out hand.Menu);
		names.X.Read(device, out hand.X);
		names.Y.Read(device, out hand.Y);
		names.Bumper.Read(device, out hand.Bumper);
		names.DpadUp.Read(device, out hand.DpadUp);
		names.DpadDown.Read(device, out hand.DpadDown);
		names.DpadLeft.Read(device, out hand.DpadLeft);
		names.DpadRight.Read(device, out hand.DpadRight);
		hand.HasTouch = names.TriggerTouch.Read(device, out hand.TriggerTouch);
		bool thumb = false;
		if (names.StickTouch.Read(device, out bool touched))
		{
			thumb |= touched;
		}
		if (names.PrimaryTouch.Read(device, out touched))
		{
			thumb |= touched;
		}
		if (names.SecondaryTouch.Read(device, out touched))
		{
			thumb |= touched;
		}
		if (names.ThumbrestTouch.Read(device, out touched))
		{
			thumb |= touched;
		}
		hand.ThumbTouch = thumb || hand.Primary || hand.Secondary || hand.StickClick;
		hand.TriggerTouch |= hand.Trigger > 0.05f;
	}
}
