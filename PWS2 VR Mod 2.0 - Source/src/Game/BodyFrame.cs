using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class BodyFrame
{
	private float yaw;

	private bool known;

	internal float Yaw => yaw;

	internal Quaternion Rotation => Quaternion.Euler(0f, yaw, 0f);

	internal void Update(PlayerRig rig, float deltaTime)
	{
		if (!rig.HasPose)
		{
			return;
		}
		float headYaw = PlayerRig.Yaw(rig.HeadRotation);
		if (!known)
		{
			yaw = headYaw;
			known = true;
			return;
		}
		float difference = Mathf.DeltaAngle(yaw, headYaw);
		if (Mathf.Abs(difference) > 35f)
		{
			yaw += (difference - Mathf.Sign(difference) * 35f) * MathUtil.Damp(0.25f, deltaTime) + difference * MathUtil.Damp(2f, deltaTime);
		}
		else
		{
			yaw += difference * MathUtil.Damp(2f, deltaTime);
		}
	}
}
