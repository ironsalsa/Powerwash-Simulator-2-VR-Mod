using UnityEngine;

namespace PowerWashVR.Game;

internal static class MathUtil
{
	internal static Quaternion Mirror(Quaternion q, Vector3 n)
	{
		Vector3 v = new Vector3(q.x, q.y, q.z);
		Vector3 m = 2f * Vector3.Dot(v, n) * n - v;
		return new Quaternion(m.x, m.y, m.z, q.w);
	}

	internal static Vector3 MirrorX(Vector3 p)
	{
		return new Vector3(0f - p.x, p.y, p.z);
	}

	internal static float Damp(float smoothing, float deltaTime)
	{
		if (!(smoothing <= 0f))
		{
			return 1f - Mathf.Exp((0f - deltaTime) / smoothing);
		}
		return 1f;
	}

	internal static Vector2 Deadzone(Vector2 stick, float deadzone)
	{
		float magnitude = stick.magnitude;
		if (magnitude < deadzone)
		{
			return Vector2.zero;
		}
		float scaled = Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
		return stick / magnitude * scaled;
	}
}
