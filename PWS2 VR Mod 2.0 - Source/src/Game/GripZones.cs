using System.Collections.Generic;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class GripZones
{
	private sealed class Zone
	{
		internal GameObject? Shape;

		internal int Frame = -1;
	}

	internal const bool Enabled = false;

	private static readonly Dictionary<string, Zone> zones = new Dictionary<string, Zone>();

	private static int swept = -1;

	internal static readonly Color Case = new Color(1f, 0.55f, 0.1f, 0.22f);

	internal static readonly Color Item = new Color(0.2f, 1f, 0.35f, 0.22f);

	internal static readonly Color Washer = new Color(0.25f, 0.6f, 1f, 0.22f);

	internal static void Sphere(string key, Vector3 centre, float radius, Color colour)
	{
		Draw(key, PrimitiveType.Sphere, centre, Quaternion.identity, Vector3.one * (radius * 2f), colour);
	}

	internal static void Box(string key, Vector3 centre, Quaternion rotation, Vector3 size, Color colour)
	{
		Draw(key, PrimitiveType.Cube, centre, rotation, size, colour);
	}

	internal static void Capsule(string key, Vector3 a, Vector3 b, float radius, Color colour)
	{
		Vector3 axis = b - a;
		float length = axis.magnitude;
		Quaternion rotation = ((length > 0.0001f) ? Quaternion.FromToRotation(Vector3.up, axis / length) : Quaternion.identity);
		Draw(key, PrimitiveType.Capsule, (a + b) * 0.5f, rotation, new Vector3(radius * 2f, (length + radius * 2f) * 0.5f, radius * 2f), colour);
	}

	private static void Draw(string key, PrimitiveType type, Vector3 centre, Quaternion rotation, Vector3 scale, Color colour)
	{
	}

	internal static void Sweep()
	{
	}
}
