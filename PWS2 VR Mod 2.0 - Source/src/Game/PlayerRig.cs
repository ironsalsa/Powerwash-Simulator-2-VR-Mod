using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class PlayerRig
{
	private readonly MelonLogger.Instance log;

	private Camera? camera;

	private Transform? cameraTransform;

	private Transform? headTurn;

	private PlayerCameraController? controller;

	private float nextResolve;

	private float bodyYaw;

	private Vector3 headBase;

	private bool baseCaptured;

	private bool recenterPending = true;

	private Quaternion gameYaw = Quaternion.identity;

	private Quaternion wroteHeadTurn = new Quaternion(0f, 0f, 0f, 0f);

	private Vector3 cameraRest;

	private Vector3 wroteCameraPosition = new Vector3(float.NaN, 0f, 0f);

	private Vector3 gamePosition;

	private Vector3 wroteFreePosition = new Vector3(float.NaN, 0f, 0f);

	private Quaternion wroteFreeRotation = new Quaternion(0f, 0f, 0f, 0f);

	internal static int Recenters;

	internal static int FirstRecenterMark = -1;

	private Vector3 lastHead;

	private float climbParentYaw;

	private bool climbParentKnown;

	private bool lastHeadValid;

	private float nextWasherSearch;

	private float nextArmsCheck;

	private Camera? fallback;

	private float nextFallback;

	internal Transform? AttachPoint;

	internal bool DriveAnchor;

	private float standingRestY;

	private int crouchStage;

	private float crouchTarget;

	private float crouchDrop;

	private float crouchTime;

	private CapsuleCollider? proxy;

	private CapsuleCollider? proxyFor;

	private bool proxyOn;

	private readonly List<(Collider Collider, bool WasTrigger)> tall = new List<(Collider, bool)>();

	private int hitboxLogs;

	private const float HeadClearance = 0.24f;

	private const float HeadRadius = 0.2f;

	private SphereCollider? headSphere;

	private Transform? heldItem;

	private readonly List<Collider> heldColliders = new List<Collider>();

	private readonly List<Collider> bodyColliders = new List<Collider>();

	private float nextHeldIgnore;

	private bool standingKnown;

	private Quaternion lastBasis = Quaternion.identity;

	private PhysicalCharacterController? physical;

	private Rigidbody? body;

	internal Camera? Camera
	{
		get
		{
			if (!Alive(camera))
			{
				return null;
			}
			return camera;
		}
	}

	internal Transform? CameraTransform
	{
		get
		{
			if (!Alive(cameraTransform))
			{
				return null;
			}
			return cameraTransform;
		}
	}

	internal PlayerCameraController? Controller
	{
		get
		{
			if (!Alive(controller))
			{
				return null;
			}
			return controller;
		}
	}

	internal Transform? Anchor { get; private set; }

	internal Transform? Assembly { get; private set; }

	internal Transform? ArmsPivot { get; private set; }

	internal bool IsPlayer
	{
		get
		{
			if ((object)Controller != null)
			{
				return Alive(headTurn);
			}
			return false;
		}
	}

	internal Quaternion TrackingToWorldRotation { get; private set; } = Quaternion.identity;

	internal Vector3 TrackingToWorldPosition { get; private set; }

	internal bool HasPose { get; private set; }

	internal Vector3 HeadPosition => lastHead;

	internal Quaternion HeadRotation { get; private set; } = Quaternion.identity;

	internal Vector3 WasherPosition { get; private set; }

	internal Quaternion WasherRotation { get; private set; } = Quaternion.identity;

	internal bool HasWasher { get; private set; }

	internal static bool FirstRecenterApplied
	{
		get
		{
			if (FirstRecenterMark >= 0)
			{
				return Recenters > FirstRecenterMark;
			}
			return false;
		}
	}

	internal bool HasAssemblyRest { get; private set; }

	internal Vector3 AssemblyRestPosition { get; private set; }

	internal Quaternion AssemblyRestRotation { get; private set; } = Quaternion.identity;

	internal int CrouchStage => crouchStage;

	internal bool Crouched => crouchStage != 0;

	internal float CrouchDrop => crouchDrop;

	internal PlayerRig(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal static bool Alive(UnityEngine.Object? value)
	{
		if ((object)value != null)
		{
			return value != null;
		}
		return false;
	}

	internal void RequestRecenter()
	{
		recenterPending = true;
	}

	internal void Turn(float degrees)
	{
		if (degrees != 0f)
		{
			if (baseCaptured && lastHeadValid)
			{
				Vector3 offset = lastHead - headBase;
				offset = Quaternion.Euler(0f, 0f - degrees, 0f) * offset;
				headBase = lastHead - offset;
			}
			bodyYaw += degrees;
		}
	}

	internal void Reset()
	{
		camera = null;
		cameraTransform = null;
		headTurn = null;
		controller = null;
		Transform transform = (ArmsPivot = null);
		Transform anchor = (Assembly = transform);
		Anchor = anchor;
		bool hasPose = (HasWasher = false);
		HasPose = hasPose;
		wroteHeadTurn = new Quaternion(0f, 0f, 0f, 0f);
		wroteCameraPosition = new Vector3(float.NaN, 0f, 0f);
		wroteFreePosition = new Vector3(float.NaN, 0f, 0f);
		wroteFreeRotation = new Quaternion(0f, 0f, 0f, 0f);
		gameYaw = Quaternion.identity;
		nextResolve = 0f;
	}

	internal void Resolve()
	{
		float now = Time.unscaledTime;
		Camera main = UnityEngine.Camera.main;
		if ((object)main == null || main == null)
		{
			main = Fallback(now);
		}
		if ((object)main == null || main == null)
		{
			if (!Alive(camera))
			{
				HasPose = false;
			}
			return;
		}
		if (!Alive(camera) || main.Pointer != camera.Pointer)
		{
			Reset();
			camera = main;
			cameraTransform = main.transform;
			cameraTransform.GetLocalPositionAndRotation(out cameraRest, out var _);
			gamePosition = cameraRest;
			nextResolve = 0f;
			log.Msg("rig: camera \"" + main.name + "\"");
		}
		if (!Alive(controller) && now >= nextResolve)
		{
			nextResolve = now + 1f;
			controller = FindController(main);
			if ((object)controller != null)
			{
				headTurn = controller.m_horizontalLook;
				if (!Alive(headTurn))
				{
					headTurn = cameraTransform.parent;
				}
				wroteHeadTurn = new Quaternion(0f, 0f, 0f, 0f);
				wroteCameraPosition = new Vector3(float.NaN, 0f, 0f);
				log.Msg("rig: player found, look pivot \"" + (Alive(headTurn) ? headTurn.name : "none") + "\"");
			}
		}
		if (Alive(controller) && ((object)Assembly == null || !Alive(Assembly)) && now >= nextWasherSearch)
		{
			nextWasherSearch = now + 0.1f;
			ResolveWasher();
			if ((object)Assembly != null)
			{
				log.Msg("rig: washer found   arms " + (((object)ArmsPivot == null) ? "not found" : "found"));
			}
		}
		if (Alive(controller) && (object)Assembly != null)
		{
			CheckArms();
		}
	}

	internal void CheckArms()
	{
		float now = Time.unscaledTime;
		if (now < nextArmsCheck || (object)CameraTransform == null)
		{
			return;
		}
		nextArmsCheck = now + 1f;
		if (!Alive(ArmsPivot) || !ArmsPivot.gameObject.activeInHierarchy || !HasSkins(ArmsPivot))
		{
			Transform found = FindArms(CameraTransform);
			if ((object)found != null && (!Alive(ArmsPivot) || found.Pointer != ArmsPivot.Pointer))
			{
				ArmsPivot = found;
				log.Msg($"rig: first-person arms found again ({(found.gameObject.activeInHierarchy ? "active" : "inactive")}, {(HasSkins(found) ? "with" : "without")} meshes)");
			}
		}
	}

	private static bool HasSkins(Transform pivot)
	{
		Il2CppArrayBase<SkinnedMeshRenderer> skins = pivot.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
		if (skins != null)
		{
			return skins.Length > 0;
		}
		return false;
	}

	private static Transform? FindArms(Transform cam)
	{
		Transform best = null;
		int bestScore = -1;
		for (int index = 0; index < cam.childCount; index++)
		{
			Transform child = cam.GetChild(index);
			if ((object)child != null && !(child.name != "Rig_PlayerArmsPivot"))
			{
				int score = (child.gameObject.activeInHierarchy ? 2 : 0) + (HasSkins(child) ? 1 : 0);
				if (score > bestScore)
				{
					best = child;
					bestScore = score;
				}
			}
		}
		return best ?? cam.Find("Rig_PlayerArmsPivot");
	}

	private Camera? Fallback(float now)
	{
		if (Alive(fallback) && fallback.isActiveAndEnabled)
		{
			return fallback;
		}
		if (now < nextFallback)
		{
			return null;
		}
		nextFallback = now + 0.5f;
		fallback = null;
		Il2CppReferenceArray<Camera> all = UnityEngine.Camera.allCameras;
		if (all == null)
		{
			return null;
		}
		for (int index = 0; index < all.Length; index++)
		{
			Camera candidate = all[index];
			if ((object)candidate != null && !(candidate == null) && (object)candidate.targetTexture == null && candidate.stereoTargetEye != StereoTargetEyeMask.None && ((object)fallback == null || candidate.depth > fallback.depth))
			{
				fallback = candidate;
			}
		}
		return fallback;
	}

	private void ResolveWasher()
	{
		Transform cam = CameraTransform;
		if ((object)cam != null)
		{
			Anchor = cam.Find("EquipmentAnchor");
			Assembly = (((object)Anchor == null) ? null : Anchor.Find("PowerWasher_Assembly"));
			ArmsPivot = FindArms(cam);
			HasAssemblyRest = false;
			if ((object)Assembly != null && Assembly != null)
			{
				Assembly.GetLocalPositionAndRotation(out var position, out var rotation);
				AssemblyRestPosition = position;
				AssemblyRestRotation = rotation;
				HasAssemblyRest = true;
			}
		}
	}

	private static PlayerCameraController? FindController(Camera main)
	{
		Il2CppArrayBase<PlayerCameraController> all = UnityEngine.Object.FindObjectsByType<PlayerCameraController>(FindObjectsSortMode.None);
		if (all == null)
		{
			return null;
		}
		for (int index = 0; index < all.Length; index++)
		{
			PlayerCameraController candidate = all[index];
			if ((object)candidate != null && !(candidate == null))
			{
				Camera own = candidate.m_camera;
				if ((object)own != null && own != null && own.Pointer == main.Pointer)
				{
					return candidate;
				}
			}
		}
		return null;
	}

	internal void ApplyHead(Controllers controllers)
	{
		Transform cam = CameraTransform;
		if ((object)cam == null)
		{
			HasPose = false;
		}
		else
		{
			if (!controllers.HeadTracked && !lastHeadValid)
			{
				return;
			}
			Vector3 hmdPosition = controllers.HeadPosition;
			Quaternion hmdRotation = controllers.HeadRotation;
			lastHead = hmdPosition;
			lastHeadValid = true;
			HeadRotation = hmdRotation;
			float hmdYaw = Yaw(hmdRotation);
			if (recenterPending || !baseCaptured)
			{
				recenterPending = false;
				baseCaptured = true;
				headBase = hmdPosition;
				bodyYaw = 0f - hmdYaw;
				Recenters++;
				log.Msg("rig: view recentered");
			}
			if (Ladders.Climbing && IsPlayer)
			{
				headBase.x = hmdPosition.x;
				headBase.z = hmdPosition.z;
			}
			Vector3 offset = hmdPosition - headBase;
			if (IsPlayer)
			{
				Transform? transform = headTurn;
				transform.GetLocalPositionAndRotation(out var localPosition, out var foundTurn);
				if (Differs(foundTurn, wroteHeadTurn) && !Ladders.Climbing)
				{
					gameYaw = Quaternion.Euler(0f, Yaw(foundTurn), 0f);
				}
				Transform parentForYaw = transform.parent;
				if ((object)parentForYaw != null)
				{
					float parentYaw = Yaw(parentForYaw.rotation);
					if (Ladders.Climbing && climbParentKnown)
					{
						bodyYaw -= Mathf.DeltaAngle(climbParentYaw, parentYaw);
					}
					climbParentYaw = parentYaw;
					climbParentKnown = true;
				}
				Quaternion turnRotation = (transform.localRotation = gameYaw * Quaternion.Euler(0f, bodyYaw + hmdYaw, 0f));
				wroteHeadTurn = turnRotation;
				Transform pivotParent = transform.parent;
				Quaternion pivotParentRotation = Quaternion.identity;
				pivotParent?.GetPositionAndRotation(out localPosition, out pivotParentRotation);
				Quaternion basis = pivotParentRotation * gameYaw * Quaternion.Euler(0f, bodyYaw, 0f);
				Transform cameraParent = cam.parent;
				Quaternion cameraParentRotation = Quaternion.identity;
				Vector3 cameraParentPosition = Vector3.zero;
				cameraParent?.GetPositionAndRotation(out cameraParentPosition, out cameraParentRotation);
				Quaternion toParent = Quaternion.Inverse(cameraParentRotation);
				cam.GetLocalPositionAndRotation(out var foundPosition, out var _);
				if (Differs(foundPosition, wroteCameraPosition))
				{
					cameraRest = foundPosition;
				}
				if (cameraRest.y > standingRestY || !standingKnown)
				{
					standingRestY = cameraRest.y;
					standingKnown = true;
				}
				Vector3 position = new Vector3(cameraRest.x, standingRestY, cameraRest.z) + toParent * (basis * offset);
				float now = Time.unscaledTime;
				if (now != crouchTime)
				{
					crouchDrop = Mathf.Lerp(crouchDrop, crouchTarget, MathUtil.Damp(0.08f, now - crouchTime));
					crouchTime = now;
				}
				position.y -= crouchDrop;
				lastBasis = basis;
				cam.SetLocalPositionAndRotation(position, toParent * (basis * hmdRotation));
				wroteCameraPosition = position;
			}
			else
			{
				cam.GetLocalPositionAndRotation(out var foundPosition2, out var foundRotation);
				if (Differs(foundPosition2, wroteFreePosition) || Differs(foundRotation, wroteFreeRotation))
				{
					gamePosition = foundPosition2;
					gameYaw = Quaternion.Euler(0f, Yaw(foundRotation), 0f);
				}
				Quaternion basis2 = gameYaw * Quaternion.Euler(0f, bodyYaw, 0f);
				Vector3 position2 = gamePosition + basis2 * offset;
				Quaternion rotation = basis2 * hmdRotation;
				cam.SetLocalPositionAndRotation(position2, rotation);
				wroteFreePosition = position2;
				wroteFreeRotation = rotation;
			}
			cam.GetPositionAndRotation(out var worldPosition, out var worldRotation);
			Quaternion toWorld = (TrackingToWorldRotation = worldRotation * Quaternion.Inverse(hmdRotation));
			TrackingToWorldPosition = worldPosition - toWorld * hmdPosition;
			HasPose = true;
		}
	}

	internal void SyncLookAngles()
	{
		PlayerCameraController player = Controller;
		Transform cam = CameraTransform;
		if ((object)player == null || (object)cam == null)
		{
			return;
		}
		cam.GetPositionAndRotation(out var _, out var rotation);
		float pitch = rotation.eulerAngles.x;
		if (pitch > 180f)
		{
			pitch -= 360f;
		}
		player.VerticalLookRotation = pitch;
		try
		{
			if (!Alive(physical))
			{
				physical = player.m_controller;
			}
			Transform pivot = headTurn;
			if (Alive(physical))
			{
				Transform parent = (((object)pivot != null && Alive(pivot)) ? pivot.parent : null);
				float yaw = (((object)parent != null && Alive(parent)) ? (Quaternion.Inverse(parent.rotation) * rotation) : rotation).eulerAngles.y;
				if (yaw > 180f)
				{
					yaw -= 360f;
				}
				physical.VerticalLookRotation = pitch;
				physical.HorizontalLookRotation = yaw;
				player.HorizontalLookRotation = yaw;
			}
		}
		catch
		{
		}
	}

	internal void SetCrouchStage(int stage)
	{
		crouchStage = (stage % 3 + 3) % 3;
		float eye = EyeHeight();
		crouchTarget = crouchStage switch
		{
			1 => eye * 0.5f, 
			2 => Mathf.Max(0f, eye - 0.3f), 
			_ => 0f, 
		};
	}

	internal void ApplyWasher(in HandInput hand, Settings settings)
	{
		HasWasher = false;
		Transform assembly = Assembly;
		if ((object)assembly != null && Alive(assembly) && HasPose && hand.Tracked)
		{
			Quaternion toWorld = TrackingToWorldRotation;
			Quaternion handRotation = (hand.AimTracked ? hand.AimRotation : hand.GripRotation);
			Quaternion rotation = toWorld * handRotation * settings.WasherRotation;
			Vector3 position = TrackingToWorldPosition + toWorld * hand.GripPosition + rotation * settings.WasherOffset;
			WasherPosition = position;
			WasherRotation = rotation;
			HasWasher = true;
			Place(assembly);
		}
	}

	internal void ApplyWasherPose(Vector3 position, Quaternion rotation)
	{
		HasWasher = false;
		Transform assembly = Assembly;
		if ((object)assembly != null && Alive(assembly) && HasPose)
		{
			WasherPosition = position;
			WasherRotation = rotation;
			HasWasher = true;
			Place(assembly);
		}
	}

	private void Place(Transform assembly)
	{
		Transform anchor = Anchor;
		if (DriveAnchor && HasAssemblyRest && (object)anchor != null && Alive(anchor))
		{
			Vector3 scale = anchor.lossyScale;
			Quaternion anchorRotation = WasherRotation * Quaternion.Inverse(AssemblyRestRotation);
			Vector3 anchorPosition = WasherPosition - anchorRotation * Vector3.Scale(AssemblyRestPosition, scale);
			Transform attach = AttachPoint;
			if ((object)attach != null && Alive(attach))
			{
				attach.SetPositionAndRotation(anchorPosition, anchorRotation);
			}
			anchor.SetPositionAndRotation(anchorPosition, anchorRotation);
		}
		assembly.SetPositionAndRotation(WasherPosition, WasherRotation);
	}

	internal void ReapplyWasher()
	{
		if (HasWasher)
		{
			Transform assembly = Assembly;
			if ((object)assembly != null && Alive(assembly))
			{
				Place(assembly);
			}
		}
	}

	private static float Safe(float value)
	{
		if (!(Mathf.Abs(value) < 1E-05f))
		{
			return value;
		}
		return 1f;
	}

	internal void CycleCrouch()
	{
		crouchStage = (crouchStage + 1) % 3;
		float eye = EyeHeight();
		crouchTarget = crouchStage switch
		{
			1 => eye * 0.5f, 
			2 => Mathf.Max(0f, eye - 0.3f), 
			_ => 0f, 
		};
	}

	internal void Stand()
	{
		crouchStage = 0;
		crouchTarget = 0f;
	}

	internal void UpdateHitbox(bool playing)
	{
		try
		{
			if (!Alive(physical))
			{
				physical = Controller?.m_controller;
			}
			Transform cam = CameraTransform;
			if (!Alive(physical) || (object)cam == null)
			{
				StandUp(force: true);
			}
			else
			{
				if (!playing || !HasPose)
				{
					return;
				}
				PhysicalCharacterController controller = physical;
				CapsuleCollider capsule = controller.m_collision;
				if ((object)capsule == null || capsule == null || capsule.direction != 1)
				{
					return;
				}
				if ((object)proxyFor != null && (proxyFor == null || proxyFor.Pointer != capsule.Pointer))
				{
					StandUp(force: true);
					proxy = null;
					headSphere = null;
				}
				float scale = Mathf.Abs(capsule.transform.lossyScale.y);
				if (scale < 0.0001f)
				{
					return;
				}
				float foot = controller.FootPosition.y;
				float full = capsule.height * scale;
				float head = cam.position.y - foot;
				float wanted = Mathf.Max(capsule.radius * scale * 2f + 0.05f, head + 0.24f);
				if (wanted < full - 0.1f)
				{
					EnsureProxy(capsule);
					float bottom = capsule.center.y - capsule.height * 0.5f;
					float height = wanted / scale;
					proxy.height = height;
					proxy.radius = capsule.radius;
					proxy.center = new Vector3(capsule.center.x, bottom + height * 0.5f, capsule.center.z);
					if (!proxyOn)
					{
						proxyOn = true;
						proxy.enabled = true;
						TallOff(controller, foot + wanted);
						if (hitboxLogs++ < 6)
						{
							log.Msg($"rig: low collider on ({wanted:0.00} m of {full:0.00} m)");
						}
					}
					if (!capsule.isTrigger)
					{
						capsule.isTrigger = true;
					}
					PlaceHead(capsule, cam.position, scale);
				}
				else
				{
					if (!proxyOn)
					{
						return;
					}
					if (Room(capsule, foot, full))
					{
						StandUp(force: false);
						return;
					}
					float bottom2 = capsule.center.y - capsule.height * 0.5f;
					float height2 = Mathf.Min(wanted, full) / scale;
					if (FreeAbove(capsule, foot, height2 * scale))
					{
						proxy.height = height2;
						proxy.center = new Vector3(capsule.center.x, bottom2 + height2 * 0.5f, capsule.center.z);
					}
					if (!capsule.isTrigger)
					{
						capsule.isTrigger = true;
					}
					PlaceHead(capsule, cam.position, scale);
				}
			}
		}
		catch (Exception ex)
		{
			if (hitboxLogs++ < 6)
			{
				log.Msg($"rig: low collider not available ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	internal void HeldItem(Transform? item)
	{
		float now = Time.unscaledTime;
		bool changed = (object)item == null != ((object)heldItem == null) || ((object)item != null && (object)heldItem != null && item.Pointer != heldItem.Pointer);
		if (!changed && now < nextHeldIgnore)
		{
			return;
		}
		nextHeldIgnore = now + 0.5f;
		try
		{
			if (changed && (object)heldItem != null && (object)item != null)
			{
				Ignore(ignore: false, onlyIfClear: true);
			}
			if ((object)item != null)
			{
				if (changed)
				{
					heldColliders.Clear();
					Il2CppArrayBase<Collider> found = item.GetComponentsInChildren<Collider>(includeInactive: true);
					if (found != null)
					{
						foreach (Collider collider in found)
						{
							if ((object)collider != null && collider != null)
							{
								heldColliders.Add(collider);
							}
						}
					}
				}
				heldItem = item;
				Ignore(ignore: true, onlyIfClear: false);
			}
			else if ((object)heldItem != null || heldColliders.Count > 0)
			{
				heldItem = null;
				if (Ignore(ignore: false, onlyIfClear: true))
				{
					heldColliders.Clear();
					bodyColliders.Clear();
				}
			}
		}
		catch
		{
			heldItem = null;
			heldColliders.Clear();
			bodyColliders.Clear();
		}
	}

	private bool Ignore(bool ignore, bool onlyIfClear)
	{
		if (Alive(physical) && Alive(physical.m_collision))
		{
			Il2CppArrayBase<Collider> found = physical.m_collision.gameObject.GetComponents<Collider>();
			if (found != null)
			{
				foreach (Collider collider in found)
				{
					if ((object)collider != null && collider != null && !bodyColliders.Exists((Collider c) => c.Pointer == collider.Pointer))
					{
						bodyColliders.Add(collider);
					}
				}
			}
		}
		if (onlyIfClear)
		{
			foreach (Collider body in bodyColliders)
			{
				if ((object)body == null || body == null || !body.enabled)
				{
					continue;
				}
				Bounds bounds = body.bounds;
				foreach (Collider held in heldColliders)
				{
					if ((object)held != null && held != null && held.enabled && bounds.Intersects(held.bounds))
					{
						return false;
					}
				}
			}
		}
		foreach (Collider body2 in bodyColliders)
		{
			if ((object)body2 == null || body2 == null)
			{
				continue;
			}
			foreach (Collider held2 in heldColliders)
			{
				if ((object)held2 != null && held2 != null)
				{
					Physics.IgnoreCollision(body2, held2, ignore);
				}
			}
		}
		return true;
	}

	private void PlaceHead(CapsuleCollider capsule, Vector3 headWorld, float scale)
	{
		if ((object)headSphere == null || headSphere == null)
		{
			headSphere = capsule.gameObject.AddComponent<SphereCollider>();
			headSphere.sharedMaterial = capsule.sharedMaterial;
		}
		Transform body = capsule.transform;
		Vector3 axis = body.position;
		Vector3 offset = headWorld - axis;
		Vector3 flat = new Vector3(offset.x, 0f, offset.z);
		if (flat.magnitude > 0.5f)
		{
			headWorld = new Vector3(axis.x, headWorld.y, axis.z) + flat.normalized * 0.5f;
		}
		headWorld.y += 0.03999999f;
		headSphere.center = body.InverseTransformPoint(headWorld);
		headSphere.radius = 0.2f / scale;
		if (!headSphere.enabled)
		{
			headSphere.enabled = true;
		}
	}

	private void EnsureProxy(CapsuleCollider capsule)
	{
		if ((object)proxy == null || !(proxy != null))
		{
			proxy = capsule.gameObject.AddComponent<CapsuleCollider>();
			proxy.direction = 1;
			proxy.sharedMaterial = capsule.sharedMaterial;
			proxy.enabled = false;
			proxyFor = capsule;
			proxyOn = false;
		}
	}

	private void TallOff(PhysicalCharacterController controller, float topY)
	{
		tall.Clear();
		Il2CppArrayBase<Collider> all = controller.transform.root.GetComponentsInChildren<Collider>(includeInactive: false);
		int index = 0;
		while (all != null && index < all.Length)
		{
			Collider other = all[index];
			if ((object)other != null && !(other == null) && !other.isTrigger && other.enabled && ((object)proxy == null || !(other.Pointer == proxy.Pointer)) && ((object)headSphere == null || !(other.Pointer == headSphere.Pointer)) && ((object)proxyFor == null || !(other.Pointer == proxyFor.Pointer)) && !(other.bounds.max.y <= topY + 0.02f))
			{
				tall.Add((other, other.isTrigger));
				other.isTrigger = true;
			}
			index++;
		}
	}

	private void StandUp(bool force)
	{
		if (!proxyOn)
		{
			return;
		}
		if (!force && Alive(physical))
		{
			CapsuleCollider capsule = physical.m_collision;
			if ((object)capsule != null && capsule != null && !Room(capsule, physical.FootPosition.y, capsule.height * Mathf.Abs(capsule.transform.lossyScale.y)))
			{
				return;
			}
		}
		proxyOn = false;
		try
		{
			if ((object)proxyFor != null && proxyFor != null)
			{
				proxyFor.isTrigger = false;
			}
			foreach (var (other, wasTrigger) in tall)
			{
				if ((object)other != null && other != null)
				{
					other.isTrigger = wasTrigger;
				}
			}
			tall.Clear();
			if ((object)proxy != null && proxy != null)
			{
				proxy.enabled = false;
			}
			if ((object)headSphere != null && headSphere != null)
			{
				headSphere.enabled = false;
			}
			if (hitboxLogs++ < 6)
			{
				log.Msg("rig: full collider back");
			}
		}
		catch
		{
		}
	}

	private static bool Room(CapsuleCollider capsule, float foot, float full)
	{
		return FreeAbove(capsule, foot, full);
	}

	private static bool FreeAbove(CapsuleCollider capsule, float foot, float height)
	{
		float radius = capsule.radius * Mathf.Abs(capsule.transform.lossyScale.x) * 0.95f;
		Vector3 position = capsule.transform.position;
		Vector3 start = new Vector3(position.x, foot + radius + 0.08f, position.z);
		Vector3 high = new Vector3(position.x, foot + Mathf.Max(height - radius, radius + 0.08f), position.z);
		int mask = ~((1 << capsule.gameObject.layer) | 4);
		return !Physics.CheckCapsule(start, high, radius, mask, QueryTriggerInteraction.Ignore);
	}

	internal bool TryFootY(out float y)
	{
		y = 0f;
		try
		{
			if (!Alive(physical))
			{
				physical = Controller?.m_controller;
			}
			if (!Alive(physical))
			{
				return false;
			}
			y = physical.FootPosition.y;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private float EyeHeight()
	{
		try
		{
			if (!Alive(physical))
			{
				physical = Controller?.m_controller;
			}
			Transform cam = CameraTransform;
			if (Alive(physical) && (object)cam != null)
			{
				float height = cam.position.y + crouchDrop - physical.FootPosition.y;
				if (height > 0.5f && height < 2.5f)
				{
					return height;
				}
			}
		}
		catch
		{
		}
		return 1.65f;
	}

	internal void BodyToHead()
	{
		if (!IsPlayer || !lastHeadValid || !baseCaptured)
		{
			return;
		}
		try
		{
			if (!Alive(physical))
			{
				physical = Controller?.m_controller;
				body = (Alive(physical) ? physical.Rigidbody : null);
			}
			if (Alive(body))
			{
				Vector3 flat = lastHead - headBase;
				flat.y = 0f;
				Vector3 step = lastBasis * flat;
				step.y = 0f;
				if (!(step.sqrMagnitude < 0.0004f) && !(step.sqrMagnitude > 9f))
				{
					body.position += step;
					body.transform.position += step;
					headBase += flat;
				}
			}
		}
		catch
		{
		}
	}

	internal bool BodyToHeadIfRoom(float maxStep)
	{
		float moved;
		return BodyTowardHead(maxStep, out moved);
	}

	internal bool BodyTowardHead(float maxStep, out float moved)
	{
		moved = 0f;
		if (!IsPlayer || !lastHeadValid || !baseCaptured)
		{
			return false;
		}
		try
		{
			if (!Alive(physical))
			{
				physical = Controller?.m_controller;
				body = (Alive(physical) ? physical.Rigidbody : null);
			}
			if (!Alive(body) || !Alive(physical))
			{
				return false;
			}
			Vector3 flat = lastHead - headBase;
			flat.y = 0f;
			Vector3 step = lastBasis * flat;
			step.y = 0f;
			float length = step.magnitude;
			if (length < 0.05f)
			{
				return false;
			}
			float fraction = 1f;
			if (length > maxStep)
			{
				fraction = maxStep / length;
			}
			CapsuleCollider capsule = physical.m_collision;
			if ((object)capsule != null && capsule != null)
			{
				float scale = Mathf.Abs(capsule.transform.lossyScale.y);
				float radius = capsule.radius * Mathf.Abs(capsule.transform.lossyScale.x) * 0.9f;
				Vector3 at = capsule.transform.position;
				float foot = physical.FootPosition.y;
				Vector3 point = new Vector3(at.x, foot + radius + 0.1f, at.z);
				Vector3 high = new Vector3(at.x, foot + Mathf.Max(capsule.height * scale - radius, radius + 0.1f), at.z);
				int mask = ~((1 << capsule.gameObject.layer) | 4);
				Vector3 direction = step / length;
				if (Physics.CapsuleCast(point, high, radius, direction, out var hit, length * fraction, mask, QueryTriggerInteraction.Ignore))
				{
					fraction = Mathf.Max(0f, hit.distance - 0.02f) / length;
				}
			}
			if (fraction * length < 0.03f)
			{
				return false;
			}
			Vector3 go = step * fraction;
			body.position += go;
			body.transform.position += go;
			headBase += flat * fraction;
			moved = go.magnitude;
			return true;
		}
		catch
		{
			return false;
		}
	}

	internal void ViewToBody()
	{
		if (lastHeadValid && baseCaptured)
		{
			Vector3 flat = lastHead - headBase;
			flat.y = 0f;
			headBase += flat;
		}
	}

	internal bool TryHeadWorld(out Vector3 position)
	{
		position = default;
		Transform cam = CameraTransform;
		if ((object)cam == null || !HasPose)
		{
			return false;
		}
		position = cam.position;
		return true;
	}

	internal static float Yaw(Quaternion rotation)
	{
		Vector3 forward = rotation * Vector3.forward;
		if (forward.x * forward.x + forward.z * forward.z < 1E-06f)
		{
			forward = -(rotation * Vector3.up) * Mathf.Sign(forward.y);
		}
		return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
	}

	private static bool Differs(Quaternion a, Quaternion b)
	{
		return Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w) < 0.99999f;
	}

	private static bool Differs(Vector3 a, Vector3 b)
	{
		if (!float.IsNaN(b.x))
		{
			return (a - b).sqrMagnitude > 1E-08f;
		}
		return true;
	}
}
