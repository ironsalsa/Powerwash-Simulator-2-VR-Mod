using PowerWashVR.OpenXR;
using UnityEngine;

namespace PowerWashVR;

internal sealed class Haptics
{
	private const float Refresh = 0.05f;

	private const float BuzzLength = 0.1f;

	private float washerSent = -1f;

	private float nextWasherSend;

	private float buzzSince = -1f;

	private bool fadedOut;

	internal Settings? Settings;

	internal static float UserScale = 1f;

	internal void Update(Settings settings, bool washing)
	{
		Settings = settings;
		float amplitude = ((settings.Haptics & washing) ? (settings.SprayHaptics * settings.HapticStrength * UserScale) : 0f);
		float now = Time.unscaledTime;
		if (amplitude < 0.02f)
		{
			buzzSince = -1f;
			fadedOut = false;
		}
		else
		{
			if (buzzSince < 0f)
			{
				buzzSince = now;
			}
			if (now - buzzSince > settings.RumbleFadeSeconds)
			{
				fadedOut = true;
			}
			if (fadedOut)
			{
				amplitude = 0f;
			}
		}
		Drive(settings.LeftHanded ? Bindings.LeftDevices : Bindings.RightDevices, amplitude, ref washerSent, ref nextWasherSend);
	}

	internal void Pulse(bool rightHand, float amplitude, float duration)
	{
		Settings settings = Settings;
		if (settings == null || !settings.Haptics)
		{
			return;
		}
		uint[] devices = (rightHand ? Bindings.RightDevices : Bindings.LeftDevices);
		if (UserScale <= 0f)
		{
			return;
		}
		float strength = Mathf.Clamp01(amplitude * settings.HapticStrength * UserScale);
		try
		{
			for (int index = 0; index < devices.Length; index++)
			{
				Native.SendHapticImpulse(devices[index], strength, 0f, duration);
			}
		}
		catch
		{
		}
		if (rightHand != settings.LeftHanded)
		{
			nextWasherSend = Time.unscaledTime + duration;
		}
	}

	internal void Stop()
	{
		StopAll(Bindings.LeftDevices);
		StopAll(Bindings.RightDevices);
		washerSent = -1f;
	}

	private static void Drive(uint[] devices, float amplitude, ref float sent, ref float nextSend)
	{
		float now = Time.unscaledTime;
		if (amplitude < 0.02f)
		{
			if (sent != 0f)
			{
				StopAll(devices);
				sent = 0f;
			}
		}
		else
		{
			if (Mathf.Abs(amplitude - sent) < 0.03f && now < nextSend)
			{
				return;
			}
			try
			{
				for (int index = 0; index < devices.Length; index++)
				{
					Native.SendHapticImpulse(devices[index], amplitude, 0f, 0.1f);
				}
			}
			catch
			{
			}
			sent = amplitude;
			nextSend = now + 0.05f;
		}
	}

	private static void StopAll(uint[] devices)
	{
		try
		{
			for (int index = 0; index < devices.Length; index++)
			{
				Native.StopHaptics(devices[index]);
			}
		}
		catch
		{
		}
	}
}
