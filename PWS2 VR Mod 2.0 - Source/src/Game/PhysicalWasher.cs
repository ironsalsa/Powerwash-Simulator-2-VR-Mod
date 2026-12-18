using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class PhysicalWasher
{
	private enum State
	{
		Held,
		Docked,
		Free
	}

	private const float ReturnAfter = 1.5f;

	private const float GrabReach = 0.24f;

	private const float CatchReach = 0.3f;

	private const float DockReach = 0.22f;

	private readonly MelonLogger.Instance log;

	private readonly BodyFrame body;

	private State state;

	private bool heldLeft;

	private float freeSince;

	private Edge leftGrip;

	private Edge rightGrip;

	private readonly Vector3[] lastHand = new Vector3[2];

	private readonly Vector3[] handVelocity = new Vector3[2];

	private readonly bool[] lastKnown = new bool[2];

	private GameObject? bodyObject;

	private Rigidbody? rigidbody;

	private bool enabledLast;

	private int logs;

	internal static readonly bool[] HandBusy = new bool[2];

	private bool wasSuspended;

	private bool docked;

	private float nextGroundCheck;

	private int missLogs;

	private readonly bool[] wasNear = new bool[2];

	private const float PressGrace = 0.3f;

	private static readonly float[] pressedAt = new float[2] { -10f, -10f };

	internal static Transform? PlayerRoot;

	internal static bool Active { get; private set; }

	internal static bool Holding
	{
		get
		{
			if (Active)
			{
				PhysicalWasher? instance = Instance;
				if (instance == null)
				{
					return false;
				}
				return instance.state == State.Held;
			}
			return true;
		}
	}

	internal static bool Away
	{
		get
		{
			if (Active)
			{
				PhysicalWasher? instance = Instance;
				if (instance == null)
				{
					return true;
				}
				return instance.state != State.Held;
			}
			return false;
		}
	}

	internal static bool ClaimsFree { get; private set; }

	internal static PhysicalWasher? Instance { get; private set; }

	internal Vector3 Position { get; private set; }

	internal Quaternion Rotation { get; private set; } = Quaternion.identity;

	internal PhysicalWasher(MelonLogger.Instance log, BodyFrame body)
	{
		this.log = log;
		this.body = body;
		Instance = this;
	}

	internal void Update(PlayerRig rig, GameState game, Controllers controllers, Settings settings, Haptics haptics, float deltaTime, bool suspended)
	{
		bool enabled = settings.PhysicalWasher;
		if (enabled != enabledLast)
		{
			enabledLast = enabled;
			state = (enabled ? State.Docked : State.Held);
			heldLeft = settings.PhysicalLeft;
			DestroyBody();
			log.Msg("physical washer: " + (enabled ? "on" : "off"));
		}
		Active = enabled && rig.IsPlayer;
		ClaimsFree = false;
		if (!Active)
		{
			return;
		}
		if (state == State.Docked && !docked)
		{
			docked = true;
			Dock(rig, settings);
		}
		leftGrip.Update(controllers.Left.Grip, 0.5f, 0.3f);
		rightGrip.Update(controllers.Right.Grip, 0.5f, 0.3f);
		if (leftGrip.Pressed)
		{
			pressedAt[0] = Time.unscaledTime;
		}
		if (rightGrip.Pressed)
		{
			pressedAt[1] = Time.unscaledTime;
		}
		Track(0, in controllers.Left, deltaTime);
		Track(1, in controllers.Right, deltaTime);
		UiMode mode = game.Mode;
		bool flag = (uint)mode <= 1u;
		bool playing = flag;
		Quaternion toWorld = rig.TrackingToWorldRotation;
		switch (state)
		{
		case State.Held:
		{
			ref HandInput holder = ref heldLeft ? ref controllers.Left : ref controllers.Right;
			Edge grip = (heldLeft ? leftGrip : rightGrip);
			if (!suspended)
			{
				if (wasSuspended && !grip.Down)
				{
					state = State.Docked;
					Dock(rig, settings);
				}
				else if ((!grip.Down & playing) && holder.Tracked)
				{
					LetGo(rig, settings, haptics);
				}
			}
			break;
		}
		case State.Docked:
			Dock(rig, settings);
			DrawZone(settings, 0.24f);
			TryTake(rig, controllers, settings, haptics, 0.24f, playing);
			break;
		case State.Free:
		{
			if ((object)rigidbody == null || rigidbody == null)
			{
				state = State.Docked;
				Dock(rig, settings);
				break;
			}
			FollowBody(settings);
			Vector3 headWorld = rig.TrackingToWorldPosition + toWorld * rig.HeadPosition;
			bool far = (Position - headWorld).sqrMagnitude > 3600f || Underground();
			if (((Time.unscaledTime - freeSince > 1.5f) | far) || Position.y < -500f)
			{
				DestroyBody();
				state = State.Docked;
				Dock(rig, settings);
			}
			else
			{
				DrawZone(settings, 0.3f);
				TryTake(rig, controllers, settings, haptics, 0.3f, playing);
			}
			break;
		}
		}
		settings.PhysicalLeft = heldLeft;
		wasSuspended = suspended;
	}

	internal void Reapply(PlayerRig rig, Settings settings)
	{
		if (Active)
		{
			if (state == State.Docked)
			{
				Dock(rig, settings);
			}
			else if (state == State.Free)
			{
				FollowBody(settings);
			}
		}
	}

	private bool Underground()
	{
		if (Time.unscaledTime < nextGroundCheck)
		{
			return false;
		}
		nextGroundCheck = Time.unscaledTime + 0.2f;
		return !Physics.Raycast(((object)bodyObject != null && bodyObject != null) ? bodyObject.transform.position : Position, Vector3.down, 300f, -5, QueryTriggerInteraction.Ignore);
	}

	private void Track(int index, in HandInput hand, float deltaTime)
	{
		if (lastKnown[index] && deltaTime > 0.0001f)
		{
			handVelocity[index] = Vector3.Lerp(handVelocity[index], (hand.GripPosition - lastHand[index]) / deltaTime, 0.5f);
		}
		lastHand[index] = hand.GripPosition;
		lastKnown[index] = hand.Tracked;
	}

	private static Vector3? Handle(PlayerRig rig, Settings settings)
	{
		if (!rig.HasWasher)
		{
			return null;
		}
		return rig.WasherPosition - rig.WasherRotation * settings.WasherOffset;
	}

	private void DrawZone(Settings settings, float reach)
	{
	}

	private void TryTake(PlayerRig rig, Controllers controllers, Settings settings, Haptics haptics, float reach, bool playing)
	{
		if (!playing)
		{
			return;
		}
		Vector3 handle = Position - Rotation * settings.WasherOffset;
		Quaternion toWorld = rig.TrackingToWorldRotation;
		bool[] array = new bool[2] { true, false };
		foreach (bool left in array)
		{
			ref HandInput hand = ref left ? ref controllers.Left : ref controllers.Right;
			int index = ((!left) ? 1 : 0);
			Edge grip = (left ? leftGrip : rightGrip);
			if (!hand.Tracked || HandBusy[index] || !MayHold(left, settings))
			{
				if (grip.Pressed && missLogs++ < 30)
				{
					log.Msg($"physical washer: {(left ? "left" : "right")} grip not used for the washer ({((!hand.Tracked) ? "hand not tracked" : (HandBusy[index] ? "hand holds a nozzle or item" : "not allowed"))})");
				}
				wasNear[index] = false;
				continue;
			}
			float distance = AlongWasher(rig.TrackingToWorldPosition + toWorld * hand.GripPosition, handle, Rotation);
			bool near = distance <= reach;
			bool arrived = near && !wasNear[index];
			wasNear[index] = near;
			if (!near)
			{
				if (grip.Pressed && distance < reach * 2.5f && missLogs++ < 30)
				{
					log.Msg($"physical washer: {(left ? "left" : "right")} grip {distance:0.00} m from the washer ({state}), reach {reach:0.00} m");
				}
			}
			else
			{
				if (left != settings.LeftHanded)
				{
					ClaimsFree = true;
				}
				if (PressedRecently(left) || (arrived && grip.Down))
				{
					UsePress(left);
					Take(left, settings, haptics, (state == State.Free) ? "caught" : "taken from the belt");
					break;
				}
			}
		}
	}

	internal void TakeInto(bool left, Settings settings, Haptics haptics)
	{
		Take(left, settings, haptics, "taken off the case");
	}

	internal bool HeldIn(bool left)
	{
		if (state == State.Held)
		{
			return heldLeft == left;
		}
		return false;
	}

	internal static bool MayHold(bool left, Settings settings)
	{
		return true;
	}

	internal static bool PressedRecently(bool left)
	{
		if (Time.unscaledTime - pressedAt[(!left) ? 1u : 0u] < 0.3f)
		{
			return ((!left) ? Instance?.rightGrip.Down : Instance?.leftGrip.Down) == true;
		}
		return false;
	}

	internal static void UsePress(bool left)
	{
		pressedAt[(!left) ? 1u : 0u] = -10f;
	}

	internal static float AlongWasher(Vector3 point, Vector3 handle, Quaternion rotation)
	{
		Vector3 forward = rotation * Vector3.forward;
		Vector3 start = handle - forward * 0.05f;
		float along = Mathf.Clamp(Vector3.Dot(point - start, forward), 0f, 0.35f);
		return (point - (start + forward * along)).magnitude;
	}

	internal void SetWasherHand(bool left, Settings settings)
	{
		if (state != State.Held)
		{
			heldLeft = left;
			settings.PhysicalLeft = left;
		}
	}

	private void Take(bool left, Settings settings, Haptics haptics, string how)
	{
		DestroyBody();
		state = State.Held;
		heldLeft = left;
		settings.PhysicalLeft = left;
		haptics.Pulse(!left, 0.6f, 0.05f);
		if (logs++ < 60)
		{
			log.Msg($"physical washer: {how} ({(left ? "left" : "right")} hand)");
		}
	}

	private void LetGo(PlayerRig rig, Settings settings, Haptics haptics)
	{
		Vector3? handle = Handle(rig, settings);
		Position = rig.WasherPosition;
		Rotation = rig.WasherRotation;
		haptics.Pulse(!heldLeft, 0.25f, 0.03f);
		Vector3 dock = DockHandle(rig, settings);
		if (handle.HasValue && (handle.Value - dock).magnitude < 0.22f)
		{
			state = State.Docked;
			Dock(rig, settings);
			if (logs++ < 20)
			{
				log.Msg("physical washer: put on the belt");
			}
			return;
		}
		Vector3 velocity = rig.TrackingToWorldRotation * handVelocity[(!heldLeft) ? 1u : 0u];
		if (velocity.sqrMagnitude > 225f)
		{
			velocity = velocity.normalized * 15f;
		}
		Launch(handle ?? Position, velocity);
		state = State.Free;
		freeSince = Time.unscaledTime;
		if (logs++ < 20)
		{
			log.Msg($"physical washer: {((velocity.magnitude > 1.5f) ? "thrown" : "dropped")} ({velocity.magnitude:0.0} m/s)");
		}
	}

	private Vector3 DockHandle(PlayerRig rig, Settings settings)
	{
		Quaternion facing = body.Rotation;
		float side = ((settings.CaseWasher ? settings.LeftHandedSetting : heldLeft) ? (-1f) : 1f);
		Vector3 hip = rig.HeadPosition + new Vector3(0f, 0f - settings.BeltDrop, 0f) + facing * new Vector3(0f, 0f, 0.04f) + facing * new Vector3(0.3f * side, 0.02f, -0.02f);
		return rig.TrackingToWorldPosition + rig.TrackingToWorldRotation * hip;
	}

	private void Dock(PlayerRig rig, Settings settings)
	{
		Quaternion rotation = (Rotation = rig.TrackingToWorldRotation * body.Rotation * Quaternion.Euler(80f, 0f, 0f));
		Position = DockHandle(rig, settings) + rotation * settings.WasherOffset;
	}

	private void Launch(Vector3 handle, Vector3 velocity)
	{
		DestroyBody();
		bodyObject = new GameObject("PowerWashVR Washer Body");
		Object.DontDestroyOnLoad(bodyObject);
		bodyObject.transform.SetPositionAndRotation(handle, Rotation);
		SphereCollider sphereCollider = bodyObject.AddComponent<SphereCollider>();
		sphereCollider.radius = 0.12f;
		rigidbody = bodyObject.AddComponent<Rigidbody>();
		rigidbody.mass = 2f;
		rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		rigidbody.linearVelocity = velocity;
		rigidbody.angularVelocity = Vector3.Cross(Vector3.up, velocity) * 0.4f;
		IgnorePlayer(sphereCollider);
	}

	private void FollowBody(Settings settings)
	{
		if ((object)bodyObject != null && !(bodyObject == null))
		{
			bodyObject.transform.GetPositionAndRotation(out var handle, out var rotation);
			Rotation = rotation;
			Position = handle + rotation * settings.WasherOffset;
		}
	}

	private void DestroyBody()
	{
		if ((object)bodyObject != null && bodyObject != null)
		{
			Object.Destroy(bodyObject);
		}
		bodyObject = null;
		rigidbody = null;
	}

	private static void IgnorePlayer(Collider collider)
	{
		try
		{
			PlayerCameraController character = Object.FindObjectOfType<PlayerCameraController>();
			Il2CppArrayBase<Collider> own = (((Instance != null) ? PlayerRoot : null) ?? character?.transform.root)?.GetComponentsInChildren<Collider>(includeInactive: true);
			int index = 0;
			while (own != null && index < own.Length)
			{
				Collider other = own[index];
				if ((object)other != null && other != null)
				{
					Physics.IgnoreCollision(collider, other, ignore: true);
				}
				index++;
			}
		}
		catch
		{
		}
	}
}
