using UnityEngine;

namespace PowerWashVR.Input;

internal struct HandInput
{
	public bool Tracked;

	public Vector3 GripPosition;

	public Quaternion GripRotation;

	public bool AimTracked;

	public Vector3 AimPosition;

	public Quaternion AimRotation;

	public float Trigger;

	public float Grip;

	public Vector2 Stick;

	public bool StickClick;

	public bool Primary;

	public bool Secondary;

	public bool Menu;

	public bool X;

	public bool Y;

	public bool Bumper;

	public bool DpadUp;

	public bool DpadDown;

	public bool DpadLeft;

	public bool DpadRight;

	public bool HasTouch;

	public bool TriggerTouch;

	public bool ThumbTouch;
}
