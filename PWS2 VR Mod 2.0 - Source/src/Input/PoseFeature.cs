using UnityEngine;

namespace PowerWashVR.Input;

internal sealed class PoseFeature
{
	private readonly string[] positionNames;

	private readonly string[] rotationNames;

	private int positionIndex = -1;

	private int rotationIndex = -1;

	internal PoseFeature(string[] positionNames, string[] rotationNames)
	{
		this.positionNames = positionNames;
		this.rotationNames = rotationNames;
	}

	internal string Describe()
	{
		return ((positionIndex < 0) ? "?" : positionNames[positionIndex]) + "/" + ((rotationIndex < 0) ? "?" : rotationNames[rotationIndex]);
	}

	internal void Forget()
	{
		positionIndex = -1;
		rotationIndex = -1;
	}

	internal bool Read(ulong device, out Vector3 position, out Quaternion rotation)
	{
		position = default;
		rotation = Quaternion.identity;
		if (device == 0L)
		{
			return false;
		}
		if (!ReadPosition(device, out position))
		{
			return false;
		}
		return ReadRotation(device, out rotation);
	}

	private bool ReadPosition(ulong device, out Vector3 position)
	{
		if (positionIndex >= 0 && XrDevices.Read(device, positionNames[positionIndex], out position))
		{
			return true;
		}
		for (int index = 0; index < positionNames.Length; index++)
		{
			if (XrDevices.Read(device, positionNames[index], out position))
			{
				positionIndex = index;
				return true;
			}
		}
		position = default;
		return false;
	}

	private bool ReadRotation(ulong device, out Quaternion rotation)
	{
		if (rotationIndex >= 0 && XrDevices.Read(device, rotationNames[rotationIndex], out rotation))
		{
			return Valid(ref rotation);
		}
		for (int index = 0; index < rotationNames.Length; index++)
		{
			if (XrDevices.Read(device, rotationNames[index], out rotation))
			{
				rotationIndex = index;
				return Valid(ref rotation);
			}
		}
		rotation = Quaternion.identity;
		return false;
	}

	private static bool Valid(ref Quaternion rotation)
	{
		if (rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w < 0.5f)
		{
			rotation = Quaternion.identity;
			return false;
		}
		return true;
	}
}
