using UnityEngine;

namespace PowerWashVR.Input;

internal sealed class FeatureName
{
	private readonly string[] names;

	private int index = -1;

	private int retryFrame;

	internal FeatureName(params string[] names)
	{
		this.names = names;
	}

	internal void Forget()
	{
		index = -1;
		retryFrame = 0;
	}

	private bool Skip()
	{
		if (index < 0)
		{
			return Time.frameCount < retryFrame;
		}
		return false;
	}

	private void Missed()
	{
		retryFrame = Time.frameCount + 120;
	}

	internal bool Read(ulong device, out float value)
	{
		if (index >= 0 && XrDevices.Read(device, names[index], out value))
		{
			return true;
		}
		if (!Skip())
		{
			for (int candidate = 0; candidate < names.Length; candidate++)
			{
				if (XrDevices.Read(device, names[candidate], out value))
				{
					index = candidate;
					return true;
				}
			}
			index = -1;
			Missed();
		}
		value = 0f;
		return false;
	}

	internal bool Read(ulong device, out Vector2 value)
	{
		if (index >= 0 && XrDevices.Read(device, names[index], out value))
		{
			return true;
		}
		if (!Skip())
		{
			for (int candidate = 0; candidate < names.Length; candidate++)
			{
				if (XrDevices.Read(device, names[candidate], out value))
				{
					index = candidate;
					return true;
				}
			}
			index = -1;
			Missed();
		}
		value = Vector2.zero;
		return false;
	}

	internal bool Read(ulong device, out bool value)
	{
		if (index >= 0 && XrDevices.ReadButton(device, names[index], out value))
		{
			return true;
		}
		if (!Skip())
		{
			for (int candidate = 0; candidate < names.Length; candidate++)
			{
				if (XrDevices.ReadButton(device, names[candidate], out value))
				{
					index = candidate;
					return true;
				}
			}
			index = -1;
			Missed();
		}
		value = false;
		return false;
	}
}
