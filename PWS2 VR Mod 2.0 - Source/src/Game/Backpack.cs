using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFuturLab.Addressables;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace PowerWashVR.Game;

internal sealed class Backpack
{
	private sealed class PropSlot
	{
		internal GameInput.Prop Kind;

		internal Vector3 Local;

		internal BaseEquipmentData? Data;

		internal int ShownId = -1;

		internal bool HasModel;

		internal Transform? Holder;

		internal float GrowAt;
	}

	private sealed class Hinge
	{
		internal Vector3 Surface;

		internal Vector3 Normal;

		internal Quaternion Rotation;

		internal float Angle;

		internal float Speed;

		internal Vector3 LastPivot;

		internal Vector3 LastVelocity;

		internal bool Started;

		internal float HalfThick = 0.02f;

		internal float Tip = 0.1f;

		internal int Measured = -1;

		internal Vector3 RestLocal => Surface + Normal * (HalfThick + 0.01f);

		internal void Reset()
		{
			Started = false;
		}
	}

	private sealed class HeldItem
	{
		internal Transform? Holder;

		internal BaseEquipmentData? Data;

		internal GameInput.Prop Kind;
	}

	private sealed class Discarded
	{
		internal GameObject? Object;

		internal int Id;

		internal float Until;

		internal BaseEquipmentData? Data;

		internal GameInput.Prop Kind;

		internal Rigidbody? Body;

		internal Collider? Shape;
	}

	private const float ShoulderReach = 0.2f;

	private const float PropReach = 0.12f;

	internal const float CaseScale = 0.55f;

	private readonly MelonLogger.Instance log;

	private readonly BodyFrame body;

	private readonly NozzleModels models;

	private GameObject? root;

	private Transform? rootTransform;

	private GameObject? model;

	private IntPtr modelMesh;

	private float nextRefresh;

	private float nextWasherCheck;

	private long washerKey;

	private bool atShoulder;

	private bool held;

	private GameInput.Prop prop;

	private readonly PropSlot extension = new PropSlot
	{
		Kind = GameInput.Prop.Extension,
		Local = new Vector3(0.24f, 0f, 0f)
	};

	private readonly PropSlot soap = new PropSlot
	{
		Kind = GameInput.Prop.Soap,
		Local = new Vector3(-0.24f, 0f, 0f)
	};

	private PropSlot[]? bothSlots;

	private readonly System.Collections.Generic.List<(Renderer? Renderer, bool Third)> washerRenderers = new System.Collections.Generic.List<(Renderer, bool)>();

	private bool washerHidden;

	internal static readonly Vector3 ExtensionLocal = new Vector3(0.24f, 0f, 0f);

	internal static readonly Vector3 SoapLocal = new Vector3(-0.24f, 0f, 0f);

	internal static readonly Quaternion PropLocalRotation = Quaternion.Euler(-90f, 0f, 0f);

	private readonly Hinge extensionHinge = new Hinge
	{
		Normal = Vector3.right,
		Rotation = Quaternion.Euler(-90f, 0f, 0f)
	};

	private readonly Hinge soapHinge = new Hinge
	{
		Normal = Vector3.left,
		Rotation = Quaternion.Euler(-90f, 0f, 0f)
	};

	private readonly Hinge nextHinge = new Hinge
	{
		Normal = Vector3.back,
		Rotation = Quaternion.Euler(0f, 90f, 0f)
	};

	private const float HingeStiffness = 160f;

	private const float HingeDamping = 14f;

	private const float MaxSwing = 10f;

	private const float Drive = 0.2f;

	private Vector3 caseHalf = new Vector3(0.15f, 0.11f, 0.05f);

	private readonly NozzleModels washerModels;

	private Transform? nextHolder;

	private PowerWasherData? nextWasher;

	private int nextShownId = -1;

	private bool nextHasModel;

	private float nextWasherAt;

	private long nextForKey;

	private int switchLogs;

	private const float NextReach = 0.16f;

	private Vector3 NextLocal = new Vector3(0f, -0.02f, -0.09f);

	private static readonly Quaternion NextRotation = Quaternion.Euler(0f, 90f, 0f);

	private float nextGrowAt = -10f;

	private bool nextSkinned;

	private Edge nextGripLeft;

	private Edge nextGripRight;

	private int skinLogs;

	private readonly System.Collections.Generic.Dictionary<int, (int SkinId, AsyncOperationHandle<Material>? Handle, bool Failed)> skins = new System.Collections.Generic.Dictionary<int, (int, AsyncOperationHandle<Material>, bool)>();

	private readonly System.Collections.Generic.Dictionary<int, AsyncOperationHandle<Material>?> defaults = new System.Collections.Generic.Dictionary<int, AsyncOperationHandle<Material>>();

	private IntPtr preloadedFor;

	private float nextPreload;

	private int preloadLogs;

	private bool placed;

	private bool nearPlaced;

	private Vector3 placedPosition;

	private Quaternion placedRotation = Quaternion.identity;

	private const float CaseReach = 0.175f;

	private const float CaseMargin = 0.03f;

	private const float CaseGripRaise = 0.06f;

	private const float AttachReach = 0.1f;

	private const float GrowDelay = 0.12f;

	private const float GrowTime = 0.25f;

	private const float DiscardLife = 1.5f;

	private GameObject? line;

	private Transform? lineTransform;

	internal Belt? Belt;

	private int putLogs;

	private readonly HeldItem?[] inHand = new HeldItem[2];

	private readonly Vector3[] lastHand = new Vector3[2];

	private readonly Vector3[] handVelocity = new Vector3[2];

	private readonly bool[] lastKnown = new bool[2];

	private readonly GameObject?[] guides = new GameObject[2];

	private int freeIndex;

	private const float HandOverReach = 0.14f;

	private const float CatchItemReach = 0.3f;

	private int catchLogs;

	private int discardLogs;

	private readonly System.Collections.Generic.List<Discarded> discarded = new System.Collections.Generic.List<Discarded>();

	private static Backpack? current;

	private PlayerRig? lastRig;

	private Edge caseGripLeft;

	private Edge caseGripRight;

	private int washerHierarchy = -1;

	private readonly Transform?[] washerRoots = new Transform[2];

	private const float ThirdPersonGrace = 1.2f;

	private float thirdGraceUntil;

	private readonly System.Collections.Generic.List<(Transform? Part, Vector3 Scale, bool Third)> washerParts = new System.Collections.Generic.List<(Transform, Vector3, bool)>();

	private float nextVisibleCheck;

	private readonly System.Collections.Generic.HashSet<string> visibleLogged = new System.Collections.Generic.HashSet<string>();

	private MeshRenderer? caseRenderer;

	private PropSlot[] BothSlots
	{
		get
		{
			PropSlot[] array = bothSlots;
			if (array == null)
			{
				PropSlot[] array2 = new PropSlot[2] { extension, soap };
				PropSlot[] array3 = array2;
				bothSlots = array2;
				array = array3;
			}
			return array;
		}
	}

	internal bool Claims
	{
		get
		{
			if (!atShoulder && !held && (!placed || !nearPlaced) && inHand[freeIndex] == null)
			{
				return NearNextFree;
			}
			return true;
		}
	}

	internal bool Held => held;

	internal bool WasherHidden => washerHidden;

	internal int ExtensionId
	{
		get
		{
			if ((object)extension.Data != null && HeldKind != 1)
			{
				return extension.Data.UniqueId;
			}
			return -1;
		}
	}

	internal int SoapId
	{
		get
		{
			if ((object)soap.Data != null && HeldKind != 2)
			{
				return soap.Data.UniqueId;
			}
			return -1;
		}
	}

	internal int HeldKind
	{
		get
		{
			if (prop != GameInput.Prop.Extension)
			{
				if (prop != GameInput.Prop.Soap)
				{
					return 0;
				}
				return 2;
			}
			return 1;
		}
	}

	internal Transform? HeldProp
	{
		get
		{
			if (HeldKind != 0)
			{
				return ((HeldKind == 1) ? extension : soap).Holder;
			}
			return null;
		}
	}

	internal Transform? HeldCase
	{
		get
		{
			if ((!held && !placed) || (object)rootTransform == null || !(rootTransform != null) || (object)root == null || !root.activeSelf)
			{
				return null;
			}
			return rootTransform;
		}
	}

	internal bool ClaimsWasherGrip { get; private set; }

	internal bool NearNextFree { get; private set; }

	internal bool Placed => placed;

	internal Backpack(MelonLogger.Instance log, BodyFrame body)
	{
		this.log = log;
		this.body = body;
		models = new NozzleModels(log, 1.5f);
		washerModels = new NozzleModels(log, 0.45f);
	}

	internal bool Holds(bool left)
	{
		return inHand[(!left) ? 1u : 0u] != null;
	}

	internal void Update(PlayerRig rig, GameState state, Controllers controllers, GameInput input, Haptics haptics, Hands hands, Settings settings)
	{
		Backpack.current = this;
		lastRig = rig;
		WasherGrace(rig);
		UiMode mode = state.Mode;
		bool flag = (uint)mode <= 1u;
		bool playing = flag;
		if (!(settings.Backpack & playing) || !rig.IsPlayer || !rig.HasPose || Clipboard.Held)
		{
			bool listOpen = Clipboard.Held && rig.IsPlayer;
			if (placed && !Clipboard.Held)
			{
				Pick(input, hands, rig, carry: false);
			}
			Release(input, hands, rig, listOpen);
			hands.WasherFree = listOpen;
			hands.WasherHidden = listOpen;
			atShoulder = false;
			Props.SetActive(root, active: false);
			return;
		}
		EnsureRoot();
		PreloadWashers(state);
		if ((held || placed) && Time.unscaledTime >= nextWasherCheck)
		{
			nextWasherCheck = Time.unscaledTime + 0.1f;
			try
			{
				WasherConfiguration current = state.Configuration?.CurrentConfiguration;
				PowerWasherData gun = current?.PressureGun;
				long key = (current?.Pointer.ToInt64() ?? 0) ^ (((object)gun == null) ? 0 : (gun.Pointer.ToInt64() * 31));
				if (key != washerKey)
				{
					if (washerKey != 0L)
					{
						nextRefresh = 0f;
					}
					washerKey = key;
				}
				PropSlot[] array = BothSlots;
				foreach (PropSlot slot in array)
				{
					if ((object)slot.Data != null && !slot.HasModel)
					{
						Show(slot);
					}
				}
			}
			catch
			{
			}
		}
		if (Time.unscaledTime >= nextRefresh)
		{
			nextRefresh = Time.unscaledTime + 2f;
			RefreshModel(state);
			RefreshProps(state, settings.PhysicalAttachments);
		}
		ref HandInput free = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
		ref HandInput washer = ref settings.LeftHanded ? ref controllers.Left : ref controllers.Right;
		bool freeIsRight = settings.LeftHanded;
		Quaternion toWorld = rig.TrackingToWorldRotation;
		bool wasAtShoulder = atShoulder;
		Vector3 shoulder = Shoulder(rig, settings);
		caseGripLeft.Update(controllers.Left.Grip, 0.6f, 0.35f);
		caseGripRight.Update(controllers.Right.Grip, 0.6f, 0.35f);
		float reach = (wasAtShoulder ? 0.26f : 0.2f);
		int shoulderHand = -1;
		if (!held && state.Mode == UiMode.Gameplay)
		{
			for (int index = 0; index < 2; index++)
			{
				bool left = index == 0;
				bool isFreeHand = left == !settings.LeftHanded;
				if (!isFreeHand || PhysicalWasher.HandBusy[index] || inHand[index] != null)
				{
					continue;
				}
				if (!isFreeHand && PhysicalWasher.Active)
				{
					PhysicalWasher? instance = PhysicalWasher.Instance;
					if (instance != null && instance.HeldIn(left))
					{
						continue;
					}
				}
				if (isFreeHand || PhysicalWasher.Active || !settings.PhysicalWasherSetting)
				{
					ref HandInput candidate = ref left ? ref controllers.Left : ref controllers.Right;
					if (candidate.Tracked && (candidate.GripPosition - shoulder).magnitude < reach && ((shoulderHand < 0) | isFreeHand))
					{
						shoulderHand = index;
					}
				}
			}
		}
		atShoulder = shoulderHand >= 0;
		DrawZones(rig, settings, reach);
		if (atShoulder && !wasAtShoulder)
		{
			haptics.Pulse(shoulderHand == 1, 0.3f, 0.03f);
		}
		nearPlaced = false;
		bool takeGrip = shoulderHand >= 0 && ((shoulderHand == (settings.LeftHanded ? 1 : 0)) ? input.FreeGrip.Pressed : ((shoulderHand == 0) ? caseGripLeft : caseGripRight).Pressed);
		if (atShoulder & takeGrip)
		{
			bool takeLeft = shoulderHand == 0;
			if (placed)
			{
				Pick(input, hands, rig, carry: true);
			}
			held = true;
			atShoulder = false;
			haptics.Pulse(!takeLeft, 0.6f, 0.05f);
			free = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
			freeIsRight = settings.LeftHanded;
		}
		else if (held && !(settings.LeftHanded ? caseGripRight : caseGripLeft).Down && !input.FreeGrip.Down)
		{
			bool atBack = (settings.PhysicalAttachments ? (Mathf.Min((free.GripPosition - ShoulderOn(rig, left: true)).magnitude, (free.GripPosition - ShoulderOn(rig, left: false)).magnitude) < 0.3f) : ((free.GripPosition - shoulder).magnitude < 0.3f));
			if (settings.PhysicalAttachments && !atBack && free.Tracked)
			{
				Release(input, hands, rig);
				Put(rig);
				haptics.Pulse(freeIsRight, 0.4f, 0.04f);
			}
			else
			{
				Release(input, hands, rig);
				haptics.Pulse(freeIsRight, 0.25f, 0.03f);
			}
		}
		if (placed && !settings.PhysicalAttachments)
		{
			Pick(input, hands, rig, carry: false);
		}
		Props.SetActive(root, held || placed);
		models.Tick();
		Grow();
		UpdateDiscards();
		if (settings.PhysicalAttachments && (held || placed))
		{
			UpdateNextWasher(rig, state, controllers, input, haptics, settings);
		}
		else
		{
			HideNextWasher();
		}
		if (held || placed)
		{
			Wobble();
		}
		if (held)
		{
			if (!PhysicalWasher.Active && !settings.PhysicalAttachments)
			{
				HideWasher(rig, hide: true);
			}
			else if (washerHidden)
			{
				HideWasher(rig, hide: false);
			}
			Place(rig, settings, controllers);
			if (!settings.PhysicalAttachments)
			{
				Vector3 hand = rig.TrackingToWorldPosition + toWorld * washer.GripPosition;
				if (prop == GameInput.Prop.None && input.WasherGrip.Pressed)
				{
					PropSlot[] array = BothSlots;
					foreach (PropSlot slot2 in array)
					{
						if ((object)slot2.Data != null && (object)slot2.Holder != null && (slot2.Holder.position - hand).magnitude < 0.12f)
						{
							prop = slot2.Kind;
							haptics.Pulse(!freeIsRight, 0.5f, 0.04f);
							break;
						}
					}
				}
				else if (prop != GameInput.Prop.None && !input.WasherGrip.Down)
				{
					Return(prop);
					prop = GameInput.Prop.None;
					haptics.Pulse(!freeIsRight, 0.25f, 0.03f);
				}
				if (prop != GameInput.Prop.None)
				{
					HoldProp(rig, controllers, settings);
				}
			}
		}
		else if (placed)
		{
			if (washerHidden)
			{
				HideWasher(rig, hide: false);
			}
			PlacePut(rig);
		}
		else if (washerHidden)
		{
			HideWasher(rig, hide: false);
		}
		if (settings.PhysicalAttachments || inHand[0] != null || inHand[1] != null)
		{
			Items(rig, state, input, haptics, settings, controllers, settings.PhysicalAttachments && (held || placed), held);
		}
		bool freeItem = inHand[freeIndex] != null;
		bool washerItem = inHand[1 - freeIndex] != null;
		input.CaseHeld = held;
		input.CaseWheel = held && !settings.PhysicalAttachments;
		input.PropHeld = ((held && !settings.PhysicalAttachments) ? prop : GameInput.Prop.None);
		input.WasherHandBusy = held && !settings.PhysicalAttachments;
		if (freeItem)
		{
			input.FreeHandBusy = true;
		}
		hands.FreeHidden = held | freeItem;
		hands.WasherFree = held && !PhysicalWasher.Active && !settings.PhysicalAttachments;
		hands.WasherHidden = (held && prop != GameInput.Prop.None && !settings.PhysicalAttachments) | washerItem;
	}

	private void FitToCase(Vector3 half)
	{
		caseHalf = half;
		extensionHinge.Surface = new Vector3(half.x, 0f, 0f);
		soapHinge.Surface = new Vector3(0f - half.x, 0f, 0f);
		nextHinge.Surface = new Vector3(0f, -0.1f * half.y, 0f - half.z);
		Hinge[] array = new Hinge[3] { extensionHinge, soapHinge, nextHinge };
		foreach (Hinge obj in array)
		{
			obj.Measured = -1;
			obj.Reset();
		}
		extension.Local = extensionHinge.RestLocal;
		soap.Local = soapHinge.RestLocal;
		NextLocal = nextHinge.RestLocal;
		log.Msg($"backpack: hinged on the case ({half.x * 2f:0.00} x {half.y * 2f:0.00} x {half.z * 2f:0.00} m)");
	}

	private void Wobble()
	{
		if ((object)rootTransform != null && !(rootTransform == null))
		{
			float dt = Mathf.Min(Time.deltaTime, 0.05f);
			extension.Local = Swing(extension.Holder, extensionHinge, dt);
			soap.Local = Swing(soap.Holder, soapHinge, dt);
			NextLocal = Swing(nextHolder, nextHinge, dt, NextGrow());
		}
	}

	private static void Measure(Transform holder, Hinge hinge)
	{
		Il2CppArrayBase<MeshFilter> filters = holder.GetComponentsInChildren<MeshFilter>(includeInactive: false);
		int count = filters?.Length ?? 0;
		int key = ((count != 0) ? (count * 7919 + filters[0].GetInstanceID()) : 0);
		if (key == hinge.Measured)
		{
			return;
		}
		hinge.Measured = key;
		if (count == 0)
		{
			return;
		}
		Vector3 across = Quaternion.Inverse(hinge.Rotation) * hinge.Normal;
		float tip = 0f;
		float thick = 0f;
		foreach (MeshFilter filter in filters)
		{
			Mesh mesh = filter.sharedMesh;
			if ((object)mesh != null && !(mesh == null))
			{
				Bounds b = mesh.bounds;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3(((corner & 1) != 0) ? 1 : (-1), ((corner & 2) != 0) ? 1 : (-1), ((corner & 4) != 0) ? 1 : (-1)));
					Vector3 p = holder.InverseTransformPoint(filter.transform.TransformPoint(c));
					tip = Mathf.Max(tip, p.z);
					thick = Mathf.Max(thick, Mathf.Abs(Vector3.Dot(p, across)));
				}
			}
		}
		if (tip > 0.01f)
		{
			hinge.Tip = tip;
		}
		if (thick > 0.002f)
		{
			hinge.HalfThick = Mathf.Min(thick, 0.15f);
		}
		hinge.Reset();
	}

	private Vector3 Swing(Transform? holder, Hinge hinge, float dt, float? grow = null)
	{
		if ((object)holder == null || holder == null || holder.parent != rootTransform || !holder.gameObject.activeInHierarchy)
		{
			hinge.Reset();
			return hinge.RestLocal;
		}
		Transform? transform = rootTransform;
		float scale = grow ?? 1f;
		Measure(holder, hinge);
		Vector3 rest = hinge.RestLocal;
		Vector3 restWorld = transform.TransformPoint(rest);
		Quaternion restRotation = transform.rotation * hinge.Rotation;
		Vector3 normal = transform.TransformDirection(hinge.Normal);
		Vector3 pivot = restWorld + restRotation * new Vector3(0f, 0f, hinge.Tip * scale);
		if (!hinge.Started)
		{
			hinge.Started = true;
			hinge.Angle = (hinge.Speed = 0f);
			hinge.LastPivot = pivot;
			hinge.LastVelocity = Vector3.zero;
		}
		else if (dt > 0.0001f)
		{
			Vector3 velocity = (pivot - hinge.LastPivot) / dt;
			Vector3 lhs = (velocity - hinge.LastVelocity) / dt;
			hinge.LastPivot = pivot;
			hinge.LastVelocity = velocity;
			Vector3 arm = (restWorld - pivot).normalized;
			Vector3 sideways = Vector3.Cross(normal, arm);
			float push = 0f - Vector3.Dot(lhs, sideways);
			push = Mathf.Clamp(push, -40f, 40f);
			for (int step = 0; step < 2; step++)
			{
				float h = dt * 0.5f;
				float pull = (0f - hinge.Angle) * 160f - hinge.Speed * 14f + push / Mathf.Max(hinge.Tip, 0.08f) * Mathf.Rad2Deg * 0.2f;
				hinge.Speed += pull * h;
				hinge.Angle += hinge.Speed * h;
			}
			if (Mathf.Abs(hinge.Angle) > 10f)
			{
				hinge.Angle = Mathf.Sign(hinge.Angle) * 10f;
				hinge.Speed *= -0.3f;
			}
		}
		Quaternion turn = Quaternion.AngleAxis(hinge.Angle, normal);
		holder.SetPositionAndRotation(pivot + turn * (restWorld - pivot), turn * restRotation);
		if (grow.HasValue)
		{
			holder.localScale = Vector3.one * scale;
		}
		return rest;
	}

	private float NextGrow()
	{
		return Mathf.SmoothStep(0.05f, 1f, Mathf.Clamp01((Time.unscaledTime - nextGrowAt) / 0.35f));
	}

	private void HideNextWasher()
	{
		ClaimsWasherGrip = false;
		NearNextFree = false;
		if ((object)nextHolder != null && nextHolder != null && nextHolder.gameObject.activeSelf)
		{
			nextHolder.gameObject.SetActive(value: false);
		}
	}

	private void UpdateNextWasher(PlayerRig rig, GameState state, Controllers controllers, GameInput input, Haptics haptics, Settings settings)
	{
		ClaimsWasherGrip = false;
		ConfigurationManager configuration = state.Configuration;
		if (configuration == null || (object)rootTransform == null)
		{
			HideNextWasher();
			return;
		}
		washerModels.Tick();
		if (Time.unscaledTime >= nextWasherAt || washerKey != nextForKey)
		{
			nextWasherAt = Time.unscaledTime + 1f;
			nextForKey = washerKey;
			nextWasher = NextWasher(configuration, out System.Collections.Generic.List<PowerWasherData> all);
			foreach (PowerWasherData washer in all)
			{
				washerModels.Preload(washer);
			}
		}
		if ((object)nextHolder == null || nextHolder == null)
		{
			nextHolder = new GameObject("Next Washer").transform;
			nextHolder.SetParent(rootTransform, worldPositionStays: false);
			nextHolder.SetLocalPositionAndRotation(NextLocal, NextRotation);
			nextHinge.Reset();
			nextShownId = -1;
		}
		int id = (((object)nextWasher == null) ? (-1) : nextWasher.UniqueId);
		if (id != nextShownId)
		{
			nextShownId = id;
			nextGrowAt = Time.unscaledTime;
			nextHasModel = false;
			for (int child = nextHolder.childCount - 1; child >= 0; child--)
			{
				UnityEngine.Object.Destroy(nextHolder.GetChild(child).gameObject);
			}
		}
		if ((object)nextWasher != null && !nextHasModel)
		{
			GameObject template = washerModels.Get(nextWasher);
			if ((object)template != null)
			{
				GameObject gameObject = UnityEngine.Object.Instantiate(template, nextHolder, worldPositionStays: false);
				gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
				gameObject.SetActive(value: true);
				nextHasModel = true;
				nextSkinned = false;
			}
		}
		if ((object)nextWasher != null && nextHasModel && !nextSkinned)
		{
			Material skin = SkinMaterial(nextWasher.UniqueId, out var settled);
			Material standard = DefaultMaterial(nextWasher.UniqueId, out var standardSettled);
			if (((object)skin != null) & standardSettled)
			{
				ApplySkin(nextHolder, skin, standard, nextWasher.name);
				nextSkinned = true;
			}
			else if (settled)
			{
				nextSkinned = true;
			}
		}
		bool show = (object)nextWasher != null;
		if (nextHolder.gameObject.activeSelf != show)
		{
			nextHolder.gameObject.SetActive(show);
		}
		if (!show)
		{
			return;
		}
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Vector3 target = nextHolder.position;
		bool freeIsLeft = !settings.LeftHanded;
		bool caseWasher = settings.PhysicalWasher;
		nextGripLeft.Update(controllers.Left.Grip, 0.6f, 0.35f);
		nextGripRight.Update(controllers.Right.Grip, 0.6f, 0.35f);
		NearNextFree = false;
		for (int index = 0; index < 2; index++)
		{
			bool left = index == 0;
			bool isFree = left == freeIsLeft;
			if (caseWasher)
			{
				if (inHand[index] != null || PhysicalWasher.HandBusy[index] || (held & isFree))
				{
					continue;
				}
				PhysicalWasher? instance = PhysicalWasher.Instance;
				if ((instance != null && instance.HeldIn(left)) || !PhysicalWasher.MayHold(left, settings))
				{
					continue;
				}
			}
			else if (isFree || inHand[index] != null)
			{
				continue;
			}
			ref HandInput hand = ref left ? ref controllers.Left : ref controllers.Right;
			if (!hand.Tracked)
			{
				continue;
			}
			Vector3 position = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
			float above = Vector3.Dot(position - target, rootTransform.up);
			Vector3 axis = nextHolder.forward * Mathf.Max(nextHinge.Tip, 0.05f);
			Vector3 onLine = target + axis * Mathf.Clamp(Vector3.Dot(position - target, axis) / axis.sqrMagnitude, -1f, 1f);
			int num;
			if ((position - onLine).magnitude < 0.128f)
			{
				num = ((above < 0.02f) ? 1 : 0);
				if (num != 0)
				{
					if (isFree)
					{
						NearNextFree = true;
					}
					else
					{
						ClaimsWasherGrip = true;
					}
				}
			}
			else
			{
				num = 0;
			}
			bool pressed = (caseWasher ? PhysicalWasher.PressedRecently(left) : input.WasherGrip.Pressed);
			if (num == 0 || !pressed)
			{
				continue;
			}
			try
			{
				configuration.SwitchConfiguration(nextWasher.UniqueId);
				if (caseWasher)
				{
					bool num2 = PhysicalWasher.Instance?.HeldIn(!left) ?? false;
					PhysicalWasher.UsePress(left);
					PhysicalWasher.Instance?.TakeInto(left, settings, haptics);
					if (num2 && switchLogs < 10)
					{
						log.Msg("backpack: the washer in the " + (left ? "right" : "left") + " hand put away for the one taken");
					}
				}
				haptics.Pulse(!left, 0.6f, 0.05f);
				if (switchLogs++ < 10)
				{
					log.Msg("backpack: switched to the next washer (" + nextWasher.name + ")");
				}
			}
			catch (Exception ex)
			{
				log.Msg($"backpack: washer not switched ({ex.GetType().Name}: {ex.Message})");
			}
			nextWasherAt = 0f;
			nextRefresh = 0f;
			break;
		}
	}

	private void ApplySkin(Transform holder, Material skin, Material? standard, string washerName)
	{
		Material plainSkin = washerModels.PlainOf(skin);
		int replaced = 0;
		System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
		Il2CppArrayBase<MeshRenderer> renderers = holder.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
		int index = 0;
		while (renderers != null && index < renderers.Length)
		{
			MeshRenderer renderer = renderers[index];
			if ((object)renderer != null && !(renderer == null))
			{
				Il2CppReferenceArray<Material> materials = renderer.sharedMaterials;
				bool changed = false;
				int slot = 0;
				while (materials != null && slot < materials.Length)
				{
					Material material = materials[slot];
					string name = (((object)material != null && material != null) ? material.name : "");
					parts.Add($"{renderer.name}[{slot}]={name}");
					if ((object)standard != null && name.StartsWith(standard.name, StringComparison.Ordinal))
					{
						materials[slot] = plainSkin;
						changed = true;
						replaced++;
					}
					slot++;
				}
				if (changed)
				{
					renderer.sharedMaterials = materials;
				}
			}
			index++;
		}
		if (replaced == 0)
		{
			Renderer gun = GunRenderer(holder);
			if ((object)gun != null)
			{
				gun.sharedMaterial = plainSkin;
			}
		}
		if (skinLogs++ < 6)
		{
			log.Msg($"backpack: skin {skin.name} on {washerName}: {((replaced > 0) ? $"{replaced} slot(s) wearing {standard.name}" : ("biggest part (default " + (((object)standard == null) ? "unknown" : standard.name) + ")"))}; parts {string.Join(", ", parts.Take(8))}");
		}
	}

	private Material? DefaultMaterial(int washerId, out bool settled)
	{
		settled = true;
		if (!defaults.TryGetValue(washerId, out AsyncOperationHandle<Material> handle) || handle == null)
		{
			return null;
		}
		try
		{
			if (!handle.IsDone)
			{
				settled = false;
				return null;
			}
			Material material = handle.Result;
			return ((object)material != null && material != null) ? material : null;
		}
		catch
		{
			return null;
		}
	}

	private static Renderer? GunRenderer(Transform holder)
	{
		Il2CppArrayBase<MeshRenderer> renderers = holder.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
		Renderer best = null;
		float size = -1f;
		int index = 0;
		while (renderers != null && index < renderers.Length)
		{
			MeshRenderer renderer = renderers[index];
			if ((object)renderer != null && !(renderer == null))
			{
				float extent = renderer.bounds.size.sqrMagnitude;
				if (extent > size)
				{
					size = extent;
					best = renderer;
				}
			}
			index++;
		}
		return best;
	}

	private void PreloadWashers(GameState state)
	{
		ConfigurationManager configuration = state.Configuration;
		if (configuration == null || !configuration.Initialized || (configuration.Pointer == preloadedFor && Time.unscaledTime < nextPreload))
		{
			return;
		}
		bool first = configuration.Pointer != preloadedFor;
		preloadedFor = configuration.Pointer;
		nextPreload = Time.unscaledTime + 5f;
		try
		{
			NextWasher(configuration, out System.Collections.Generic.List<PowerWasherData> all);
			CosmeticsManager cosmetics = Player2Save.Local;
			int started = 0;
			foreach (PowerWasherData washer in all)
			{
				washerModels.Preload(washer);
				if ((object)cosmetics == null || cosmetics == null)
				{
					continue;
				}
				if (!defaults.ContainsKey(washer.UniqueId))
				{
					AsyncOperationHandle<Material> handle = null;
					try
					{
						AssetReferenceMaterial key = (cosmetics.m_gameDataManifest?.EquipmentManifest?.GetDefaultWasherSkinForGun(washer.UniqueId))?.GunMaterial;
						if (key != null && key.RuntimeKeyIsValid())
						{
							handle = Addressables.LoadAssetAsync<Material>(key.RuntimeKey);
						}
					}
					catch
					{
					}
					defaults[washer.UniqueId] = handle;
				}
				WasherSkinData skin = ChosenSkin(cosmetics, washer);
				if ((object)skin == null)
				{
					continue;
				}
				PowerWasherData forGun = skin.CompatiblePressureGun;
				(int, AsyncOperationHandle<Material>, bool) known;
				if ((object)forGun != null && forGun != null && forGun.UniqueId != washer.UniqueId)
				{
					if (preloadLogs++ < 10)
					{
						log.Msg($"backpack: skin {skin.name} is for {forGun.name}, not {washer.name}");
					}
				}
				else if (!skins.TryGetValue(washer.UniqueId, out known) || known.Item1 != skin.UniqueId)
				{
					AssetReferenceMaterial reference = skin.GunMaterial;
					if (reference == null || !reference.RuntimeKeyIsValid())
					{
						skins[washer.UniqueId] = (skin.UniqueId, null, true);
						continue;
					}
					skins[washer.UniqueId] = (skin.UniqueId, Addressables.LoadAssetAsync<Material>(reference.RuntimeKey), false);
					started++;
				}
			}
			if ((first || started > 0) && preloadLogs++ < 10)
			{
				log.Msg($"backpack: {all.Count} washer(s) and {started} skin(s) loading ahead");
			}
		}
		catch (Exception ex)
		{
			if (preloadLogs++ < 10)
			{
				log.Msg($"backpack: washers not loaded ahead ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	private static WasherSkinData? ChosenSkin(CosmeticsManager cosmetics, PowerWasherData washer)
	{
		EquipmentManifest manifest = cosmetics.m_gameDataManifest?.EquipmentManifest;
		try
		{
			Il2CppSystem.Collections.Generic.Dictionary<int, int> table = cosmetics.GetSaveData()?.m_washerSkinIds;
			Il2CppSystem.Collections.Generic.List<WasherSkinData> all = manifest?.m_washerSkins;
			if (table != null && all != null)
			{
				if (table.TryGetValue(washer.UniqueId, out var chosenId))
				{
					WasherSkinData chosen = Find(chosenId);
					if ((object)chosen != null && ForThis(chosen))
					{
						return chosen;
					}
				}
				foreach (Il2CppSystem.Collections.Generic.KeyValuePair<int, int> item in table)
				{
					WasherSkinData byValue = Find(item.Value);
					if ((object)byValue != null)
					{
						PowerWasherData gun = byValue.CompatiblePressureGun;
						if ((object)gun != null && gun != null && gun.UniqueId == washer.UniqueId)
						{
							return byValue;
						}
					}
				}
			}
			WasherSkinData? Find(int id)
			{
				for (int index = 0; index < all.Count; index++)
				{
					WasherSkinData candidate = all[index];
					if ((object)candidate != null && candidate != null && candidate.UniqueId == id)
					{
						return candidate;
					}
				}
				return null;
			}
		}
		catch
		{
		}
		try
		{
			return manifest?.GetDefaultWasherSkinForGun(washer.UniqueId);
		}
		catch
		{
			return null;
		}
		bool ForThis(WasherSkinData? skin)
		{
			if ((object)skin != null)
			{
				PowerWasherData gun2 = skin.CompatiblePressureGun;
				if ((object)gun2 != null && !(gun2 == null))
				{
					return gun2.UniqueId == washer.UniqueId;
				}
				return true;
			}
			return false;
		}
	}

	private Material? SkinMaterial(int washerId, out bool settled)
	{
		settled = true;
		if (!skins.TryGetValue(washerId, out (int, AsyncOperationHandle<Material>, bool) entry) || entry.Item3 || entry.Item2 == null)
		{
			return null;
		}
		try
		{
			AsyncOperationHandle<Material> handle = entry.Item2;
			if (!handle.IsDone)
			{
				settled = false;
				return null;
			}
			Material material = handle.Result;
			return ((object)material != null && material != null) ? material : null;
		}
		catch
		{
			return null;
		}
	}

	private static PowerWasherData? NextWasher(ConfigurationManager configuration, out System.Collections.Generic.List<PowerWasherData> all)
	{
		all = new System.Collections.Generic.List<PowerWasherData>();
		try
		{
			Il2CppSystem.Collections.Generic.List<int> groups = configuration.PowerWasherGroupIds;
			Il2CppSystem.Collections.Generic.Dictionary<int, Il2CppSystem.Collections.Generic.List<PowerWasherData>> brands = configuration.PowerWasherBrandGroups;
			int group = 0;
			while (groups != null && brands != null && group < groups.Count)
			{
				if (brands.TryGetValue(groups[group], out var list) && list != null)
				{
					for (int index = 0; index < list.Count; index++)
					{
						PowerWasherData washer = list[index];
						if ((object)washer != null && washer != null && Owned(configuration, washer) && all.All((PowerWasherData other) => other.UniqueId != washer.UniqueId))
						{
							all.Add(washer);
						}
					}
				}
				group++;
			}
			if (all.Count < 2)
			{
				return null;
			}
			int current = configuration.CurrentConfiguration?.PressureGun?.UniqueId ?? (-1);
			int at = all.FindIndex((PowerWasherData powerWasherData) => powerWasherData.UniqueId == current);
			return all[(at + 1) % all.Count];
		}
		catch
		{
			return null;
		}
	}

	private bool OnCase(Vector3 world)
	{
		if ((object)rootTransform == null || rootTransform == null)
		{
			return false;
		}
		Vector3 local = rootTransform.InverseTransformPoint(world);
		if (Mathf.Abs(local.x) <= caseHalf.x + 0.03f && Mathf.Abs(local.y) <= caseHalf.y + 0.03f)
		{
			return Mathf.Abs(local.z) <= caseHalf.z + 0.03f;
		}
		return false;
	}

	private void DrawZones(PlayerRig rig, Settings settings, float shoulderReach)
	{
	}

	private static float Reach(PropSlot slot)
	{
		string name = slot.Data?.name ?? "";
		if (slot.Kind != GameInput.Prop.Extension || (!name.Contains("Long", StringComparison.OrdinalIgnoreCase) && !name.Contains("Extra", StringComparison.OrdinalIgnoreCase)))
		{
			return 0.12f;
		}
		return 0.14999999f;
	}

	private void Put(PlayerRig rig)
	{
		if ((object)rootTransform != null)
		{
			Quaternion inverse = Quaternion.Inverse(rig.TrackingToWorldRotation);
			placedPosition = inverse * (rootTransform.position - rig.TrackingToWorldPosition);
			placedRotation = inverse * rootTransform.rotation;
			placed = true;
			if (putLogs++ < 10)
			{
				log.Msg("backpack: put down");
			}
		}
	}

	private void Pick(GameInput input, Hands? hands, PlayerRig rig, bool carry)
	{
		if (prop != GameInput.Prop.None)
		{
			Return(prop);
		}
		prop = GameInput.Prop.None;
		if (placed && !carry && !washerHidden)
		{
			thirdGraceUntil = Time.unscaledTime + 1.2f;
		}
		placed = false;
		Props.SetActive(line, active: false);
		if (hands != null)
		{
			hands.FreeHidden = false;
		}
		if (carry)
		{
			held = true;
		}
		if (putLogs++ < 10)
		{
			log.Msg(carry ? "backpack: picked up" : "backpack: back on the shoulder");
		}
	}

	private void PlacePut(PlayerRig rig)
	{
		if ((object)rootTransform != null)
		{
			Quaternion toWorld = rig.TrackingToWorldRotation;
			rootTransform.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * placedPosition, toWorld * placedRotation);
		}
	}

	private void Items(PlayerRig rig, GameState state, GameInput input, Haptics haptics, Settings settings, Controllers controllers, bool canTake, bool carrying)
	{
		float deltaTime = Time.unscaledDeltaTime;
		TrackHand(0, in controllers.Left, deltaTime);
		TrackHand(1, in controllers.Right, deltaTime);
		Quaternion toWorld = rig.TrackingToWorldRotation;
		freeIndex = (settings.LeftHanded ? 1 : 0);
		for (int index = 0; index < 2; index++)
		{
			bool left = index == 0;
			bool isFree = index == freeIndex;
			Edge grip = (isFree ? input.FreeGrip : input.WasherGrip);
			ref HandInput hand = ref left ? ref controllers.Left : ref controllers.Right;
			HeldItem item = inHand[index];
			if (item != null)
			{
				if ((object)item.Holder == null || item.Holder == null)
				{
					inHand[index] = null;
					Guide(index, null, null);
					continue;
				}
				HoldAt(rig, item.Holder, in hand);
				Vector3? tip = (washerHidden ? ((Vector3?)null) : NozzleTip(rig));
				Guide(index, item.Holder.position, tip);
				if (Fits(item.Holder.position, tip))
				{
					Attach(state, item.Data, item.Kind, haptics);
					UnityEngine.Object.Destroy(item.Holder.gameObject);
					inHand[index] = null;
					Guide(index, null, null);
				}
				else if (!grip.Down)
				{
					Vector3 velocity = toWorld * handVelocity[index];
					if (velocity.sqrMagnitude > 225f)
					{
						velocity = velocity.normalized * 15f;
					}
					inHand[index] = null;
					Discard(item.Holder, item.Data, item.Kind, velocity);
					Guide(index, null, null);
					haptics.Pulse(!left, 0.25f, 0.03f);
				}
				continue;
			}
			Guide(index, null, null);
			if (!hand.Tracked || (carrying & isFree) || (!isFree && !PhysicalWasher.Away) || (grip.Pressed && !PhysicalWasher.HandBusy[index] && TakeOrCatch(rig, index, controllers, haptics)) || !canTake || (object)rootTransform == null)
			{
				continue;
			}
			Vector3 world = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
			PropSlot nearest = null;
			float best = float.MaxValue;
			PropSlot[] array = BothSlots;
			foreach (PropSlot slot in array)
			{
				if ((object)slot.Data != null && (object)slot.Holder != null && !(slot.Holder.localScale.x < 0.5f))
				{
					float distance = (slot.Holder.position - world).magnitude;
					if (distance < Reach(slot) && distance < best)
					{
						best = distance;
						nearest = slot;
					}
				}
			}
			bool nearCase = placed && (isFree || PhysicalWasher.Active) && OnCase(world);
			if (isFree && ((nearest != null) | nearCase))
			{
				nearPlaced = true;
			}
			if (!grip.Pressed || PhysicalWasher.HandBusy[index])
			{
				continue;
			}
			if (nearest != null)
			{
				Transform holder = nearest.Holder;
				holder.SetParent(null, worldPositionStays: true);
				UnityEngine.Object.DontDestroyOnLoad(holder.gameObject);
				inHand[index] = new HeldItem
				{
					Holder = holder,
					Data = nearest.Data,
					Kind = nearest.Kind
				};
				nearest.Holder = null;
				Next(state, nearest);
				Show(nearest);
				nearest.GrowAt = Time.unscaledTime;
				if ((object)nearest.Holder != null)
				{
					nearest.Holder.localScale = Vector3.zero;
				}
				haptics.Pulse(!left, 0.5f, 0.04f);
			}
			else if (nearCase)
			{
				if (!isFree)
				{
					CaseToHand(left, settings);
				}
				Pick(input, null, rig, carry: true);
				haptics.Pulse(!left, 0.6f, 0.05f);
			}
		}
	}

	private bool TakeOrCatch(PlayerRig rig, int index, Controllers controllers, Haptics haptics)
	{
		Quaternion toWorld = rig.TrackingToWorldRotation;
		ref HandInput hand = ref index == 0 ? ref controllers.Left : ref controllers.Right;
		Vector3 world = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
		bool left = index == 0;
		Discarded nearest = null;
		float best = 0.3f;
		foreach (Discarded item in discarded)
		{
			if ((object)item.Object != null && !(item.Object == null) && (object)item.Data != null)
			{
				float distance = (item.Object.transform.position - world).magnitude;
				if (distance < best)
				{
					best = distance;
					nearest = item;
				}
			}
		}
		if (nearest == null)
		{
			return false;
		}
		discarded.Remove(nearest);
		GameObject caught = nearest.Object;
		try
		{
			if ((object)nearest.Body != null && nearest.Body != null)
			{
				nearest.Body.isKinematic = true;
				nearest.Body.detectCollisions = false;
				UnityEngine.Object.Destroy(nearest.Body);
			}
			if ((object)nearest.Shape != null && nearest.Shape != null)
			{
				nearest.Shape.enabled = false;
				UnityEngine.Object.Destroy(nearest.Shape);
			}
		}
		catch
		{
		}
		inHand[index] = new HeldItem
		{
			Holder = caught.transform,
			Data = nearest.Data,
			Kind = nearest.Kind
		};
		HoldAt(rig, caught.transform, in hand);
		haptics.Pulse(!left, 0.6f, 0.05f);
		if (catchLogs++ < 20)
		{
			log.Msg($"backpack: \"{nearest.Data.name}\" caught ({(left ? "left" : "right")} hand)");
		}
		return true;
	}

	internal void HeldItems(System.Collections.Generic.List<(int Id, Transform Item)> into)
	{
		into.Clear();
		HeldItem[] array = inHand;
		foreach (HeldItem item in array)
		{
			Transform holder = item?.Holder;
			if ((object)holder != null && holder != null && (object)item.Data != null)
			{
				into.Add((item.Data.UniqueId, holder));
			}
		}
		if (HeldKind == 0)
		{
			return;
		}
		PropSlot propSlot = ((HeldKind == 1) ? extension : soap);
		if (propSlot == null)
		{
			return;
		}
		BaseEquipmentData data = propSlot.Data;
		if ((object)data != null)
		{
			Transform propHolder = propSlot.Holder;
			if ((object)propHolder != null && propHolder != null && into.Count < 2)
			{
				into.Add((data.UniqueId, propHolder));
			}
		}
	}

	private void TrackHand(int index, in HandInput hand, float deltaTime)
	{
		if (lastKnown[index] && deltaTime > 0.0001f)
		{
			handVelocity[index] = Vector3.Lerp(handVelocity[index], (hand.GripPosition - lastHand[index]) / deltaTime, 0.5f);
		}
		lastHand[index] = hand.GripPosition;
		lastKnown[index] = hand.Tracked;
	}

	private static void HoldAt(PlayerRig rig, Transform holder, in HandInput hand)
	{
		if ((object)holder != null && !(holder == null))
		{
			Quaternion toWorld = rig.TrackingToWorldRotation;
			Quaternion rotation = toWorld * hand.GripRotation;
			holder.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * hand.GripPosition + rotation * new Vector3(0f, 0f, 0.04f), rotation);
		}
	}

	private void Guide(int index, Vector3? from, Vector3? to)
	{
		GameObject guide = guides[index];
		if (!from.HasValue || !to.HasValue || Props.HideHints)
		{
			Props.SetActive(guide, active: false);
			return;
		}
		if ((object)guide == null || guide == null)
		{
			guide = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Attachment Guide", null, Props.Transparent(new Color(0.3f, 0.65f, 1f, 0.35f)));
			UnityEngine.Object.DontDestroyOnLoad(guide);
			guides[index] = guide;
		}
		Props.SetActive(guide, active: true);
		Vector3 span = to.Value - from.Value;
		float length = span.magnitude;
		if (!(length < 0.001f))
		{
			guide.transform.SetPositionAndRotation(from.Value + span * 0.5f, Quaternion.LookRotation(span / length));
			guide.transform.localScale = new Vector3(0.004f, 0.004f, length);
		}
	}

	private void Attach(GameState state, BaseEquipmentData? data, GameInput.Prop kind, Haptics haptics)
	{
		ConfigurationManager configuration = state.Configuration;
		if (configuration == null || (object)data == null)
		{
			return;
		}
		try
		{
			if (kind == GameInput.Prop.Extension)
			{
				ExtensionData extensionData = data.TryCast<ExtensionData>();
				if ((object)extensionData != null)
				{
					configuration.UpdateExtension(extensionData);
					goto IL_0037;
				}
			}
			NozzleData nozzleData = data.TryCast<NozzleData>();
			if ((object)nozzleData != null)
			{
				configuration.UpdateNozzle(nozzleData);
			}
			goto IL_0037;
			IL_0037:
			haptics.Pulse(rightHand: true, 0.8f, 0.06f);
			haptics.Pulse(rightHand: false, 0.8f, 0.06f);
			log.Msg("backpack: fitted \"" + data.name + "\"");
		}
		catch (Exception ex)
		{
			log.Warning($"backpack: fitting failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	internal void Thrown(System.Collections.Generic.List<(int Id, Transform Token)> into)
	{
		foreach (Discarded item in discarded)
		{
			if ((object)item.Object != null && item.Object != null && into.Count < 8)
			{
				into.Add((item.Id, item.Object.transform));
			}
		}
	}

	private void Discard(Transform holder, BaseEquipmentData? data, GameInput.Prop kind, Vector3 velocity)
	{
		int id = data?.UniqueId ?? (-1);
		GameObject copy = holder.gameObject;
		holder.SetParent(null, worldPositionStays: true);
		copy.SetActive(value: true);
		float scale = Mathf.Max(0.01f, holder.lossyScale.x);
		float length = 0f;
		Il2CppArrayBase<Renderer> renderers = copy.GetComponentsInChildren<Renderer>(includeInactive: true);
		int index = 0;
		while (renderers != null && index < renderers.Length)
		{
			Renderer renderer = renderers[index];
			if ((object)renderer != null && !(renderer == null))
			{
				renderer.enabled = true;
				renderer.forceRenderingOff = false;
				length = Mathf.Max(length, renderer.bounds.size.magnitude);
			}
			index++;
		}
		Collider shape;
		if (length > 0.2f)
		{
			CapsuleCollider capsuleCollider = copy.AddComponent<CapsuleCollider>();
			capsuleCollider.direction = 2;
			capsuleCollider.radius = 0.035f / scale;
			capsuleCollider.height = Mathf.Min(length, 1.5f) * 0.8f / scale;
			shape = capsuleCollider;
		}
		else
		{
			SphereCollider sphereCollider = copy.AddComponent<SphereCollider>();
			sphereCollider.radius = 0.04f / scale;
			shape = sphereCollider;
		}
		if (discardLogs++ < 20)
		{
			log.Msg($"backpack: dropped \"{copy.name}\" ({renderers?.Length ?? 0} part(s), {length:0.00} m, scale {scale:0.00}, {velocity.magnitude:0.0} m/s)");
		}
		Rigidbody body = copy.AddComponent<Rigidbody>();
		body.mass = 0.4f;
		body.interpolation = RigidbodyInterpolation.Interpolate;
		body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		body.linearVelocity = velocity;
		IgnorePlayer(shape);
		discarded.Add(new Discarded
		{
			Object = copy,
			Id = id,
			Data = data,
			Kind = kind,
			Body = body,
			Shape = shape,
			Until = Time.unscaledTime + 1.5f
		});
	}

	private void UpdateDiscards()
	{
		for (int index = discarded.Count - 1; index >= 0; index--)
		{
			Discarded item = discarded[index];
			if ((object)item.Object == null || item.Object == null || Time.unscaledTime > item.Until)
			{
				if (discardLogs < 24)
				{
					discardLogs++;
					log.Msg(((object)item.Object == null || item.Object == null) ? "backpack: a dropped item was destroyed early" : $"backpack: dropped item gone at {item.Object.transform.position} (active {item.Object.activeInHierarchy})");
				}
				if ((object)item.Object != null && item.Object != null)
				{
					UnityEngine.Object.Destroy(item.Object);
				}
				discarded.RemoveAt(index);
			}
		}
	}

	private void Grow()
	{
		PropSlot[] array = BothSlots;
		foreach (PropSlot slot in array)
		{
			if ((object)slot.Holder != null && !(slot.GrowAt <= 0f))
			{
				float t = Mathf.Clamp01((Time.unscaledTime - slot.GrowAt) / 0.25f);
				float eased = t * t * (3f - 2f * t);
				slot.Holder.localScale = Vector3.one * eased;
				if (t >= 1f)
				{
					slot.GrowAt = 0f;
				}
			}
		}
	}

	private void Next(GameState state, PropSlot slot)
	{
		System.Collections.Generic.List<BaseEquipmentData> options = Options(state, slot.Kind);
		if (options.Count != 0)
		{
			int at = (((object)slot.Data == null) ? (-1) : options.FindIndex((BaseEquipmentData item) => item.UniqueId == slot.Data.UniqueId));
			slot.Data = options[(at + 1) % options.Count];
			if (putLogs++ < 30)
			{
				log.Msg($"backpack: next {((slot.Kind == GameInput.Prop.Extension) ? "extension" : "nozzle")} \"{slot.Data.name}\"");
			}
		}
	}

	private System.Collections.Generic.List<BaseEquipmentData> Options(GameState state, GameInput.Prop kind)
	{
		System.Collections.Generic.List<BaseEquipmentData> result = new System.Collections.Generic.List<BaseEquipmentData>();
		ConfigurationManager configuration = state.Configuration;
		WasherConfiguration current = configuration?.CurrentConfiguration;
		if (configuration == null || current == null)
		{
			return result;
		}
		try
		{
			System.Collections.Generic.HashSet<int> belt = new System.Collections.Generic.HashSet<int>();
			Belt?.NozzleIds(belt);
			if (kind == GameInput.Prop.Extension)
			{
				Il2CppSystem.Collections.Generic.List<ExtensionData> list = current.CompatibleExtensions;
				int index = 0;
				while (list != null && index < list.Count)
				{
					ExtensionData item = list[index];
					if ((object)item != null && item != null && Owned(configuration, item))
					{
						result.Add(item);
					}
					index++;
				}
			}
			else
			{
				Il2CppSystem.Collections.Generic.List<NozzleData> list2 = current.CompatibleNozzles;
				int index2 = 0;
				while (list2 != null && index2 < list2.Count)
				{
					NozzleData item2 = list2[index2];
					if ((object)item2 != null && item2 != null && Owned(configuration, item2) && !belt.Contains(item2.UniqueId))
					{
						result.Add(item2);
					}
					index2++;
				}
			}
		}
		catch
		{
		}
		return result;
	}

	private static bool Owned(ConfigurationManager configuration, BaseEquipmentData item)
	{
		try
		{
			return configuration.IsOwned(item);
		}
		catch
		{
			return true;
		}
	}

	private static bool Fits(Vector3 at, Vector3? tip)
	{
		if (tip.HasValue)
		{
			if (!((at - tip.Value).magnitude < 0.1f))
			{
				if (WasherFixes.GunEndValid)
				{
					return (at - WasherFixes.GunEnd).magnitude < 0.1f;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private static Vector3? NozzleTip(PlayerRig rig)
	{
		if (WasherFixes.JetCount > 0)
		{
			return WasherFixes.JetOrigin[0];
		}
		if (rig.HasWasher)
		{
			return rig.WasherPosition + rig.WasherRotation * new Vector3(0f, 0f, 0.6f);
		}
		return null;
	}

	private void DrawLine(Vector3 from, Vector3? to)
	{
		if (!to.HasValue)
		{
			Props.SetActive(line, active: false);
			return;
		}
		if ((object)line == null || line == null)
		{
			line = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Attachment Guide", null, Props.Transparent(new Color(0.3f, 0.65f, 1f, 0.35f)));
			UnityEngine.Object.DontDestroyOnLoad(line);
			lineTransform = line.transform;
		}
		Props.SetActive(line, active: true);
		Vector3 span = to.Value - from;
		float length = span.magnitude;
		if (!(length < 0.001f))
		{
			lineTransform.SetPositionAndRotation(from + span * 0.5f, Quaternion.LookRotation(span / length));
			lineTransform.localScale = new Vector3(0.004f, 0.004f, length);
		}
	}

	private static void IgnorePlayer(Collider collider)
	{
		try
		{
			Il2CppArrayBase<Collider> own = PhysicalWasher.PlayerRoot?.GetComponentsInChildren<Collider>(includeInactive: true);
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

	internal static void BeforeCamera()
	{
		Backpack self = current;
		if (self != null && self.lastRig != null)
		{
			if (self.washerHidden)
			{
				self.HideWasher(self.lastRig, hide: true);
			}
			else
			{
				self.WasherGrace(self.lastRig);
			}
		}
	}

	internal void Reapply(PlayerRig rig, Settings settings, Controllers controllers)
	{
		if (washerHidden)
		{
			HideWasher(rig, hide: true);
		}
		else
		{
			WasherGrace(rig);
		}
		for (int index = 0; index < 2; index++)
		{
			if (!rig.HasPose)
			{
				break;
			}
			HeldItem item = inHand[index];
			if ((object)item?.Holder != null && !(item.Holder == null))
			{
				HoldAt(rig, item.Holder, (index == 0) ? controllers.Left : controllers.Right);
				Guide(index, item.Holder.position, washerHidden ? ((Vector3?)null) : NozzleTip(rig));
			}
		}
		if (placed && (object)root != null && root != null && rig.HasPose)
		{
			PlacePut(rig);
		}
		else if (held && (object)root != null && !(root == null) && rig.HasPose)
		{
			Place(rig, settings, controllers);
			if (prop != GameInput.Prop.None && !settings.PhysicalAttachments)
			{
				HoldProp(rig, controllers, settings);
			}
		}
	}

	private void Release(GameInput input, Hands hands, PlayerRig rig, bool keepWasherHidden = false)
	{
		if (prop != GameInput.Prop.None)
		{
			Return(prop);
		}
		if (held && !washerHidden && !keepWasherHidden)
		{
			thirdGraceUntil = Time.unscaledTime + 1.2f;
		}
		held = false;
		prop = GameInput.Prop.None;
		input.CaseHeld = false;
		input.CaseWheel = false;
		input.PropHeld = GameInput.Prop.None;
		input.WasherHandBusy = false;
		hands.FreeHidden = false;
		hands.WasherFree = false;
		hands.WasherHidden = false;
		HideWasher(rig, keepWasherHidden);
	}

	private void CaseToHand(bool left, Settings settings)
	{
		if (PhysicalWasher.Active)
		{
			PhysicalWasher.Instance?.SetWasherHand(!left, settings);
		}
		log.Msg("backpack: taken with the " + (left ? "left" : "right") + " hand");
	}

	private Vector3 ShoulderOn(PlayerRig rig, bool left)
	{
		return rig.HeadPosition + body.Rotation * new Vector3(0.15f * (left ? (-1f) : 1f), -0.04f, -0.05f);
	}

	private Vector3 Shoulder(PlayerRig rig, Settings settings)
	{
		float side = (settings.LeftHanded ? 1f : (-1f));
		return rig.HeadPosition + body.Rotation * new Vector3(0.15f * side, -0.04f, -0.05f);
	}

	private void Place(PlayerRig rig, Settings settings, Controllers controllers)
	{
		ref HandInput free = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Vector3 grip = rig.TrackingToWorldPosition + toWorld * free.GripPosition;
		Vector3 vector = rig.TrackingToWorldPosition + toWorld * rig.HeadPosition;
		Vector3 up = toWorld * Vector3.up;
		Vector3 position = grip - up * 0.12f;
		Vector3 toHead = vector - position;
		toHead -= up * Vector3.Dot(toHead, up);
		Quaternion facing = ((toHead.sqrMagnitude > 1E-06f) ? Quaternion.LookRotation(-toHead.normalized, up) : toWorld);
		rootTransform.SetPositionAndRotation(position, facing);
	}

	private void HoldProp(PlayerRig rig, Controllers controllers, Settings settings)
	{
		PropSlot slot = ((prop == GameInput.Prop.Extension) ? extension : soap);
		if ((object)slot.Holder != null)
		{
			ref HandInput washer = ref settings.LeftHanded ? ref controllers.Left : ref controllers.Right;
			Quaternion toWorld = rig.TrackingToWorldRotation;
			Quaternion rotation = toWorld * washer.GripRotation;
			slot.Holder.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * washer.GripPosition + rotation * new Vector3(0f, 0f, 0.04f), rotation);
		}
	}

	private void Return(GameInput.Prop kind)
	{
		PropSlot slot = ((kind == GameInput.Prop.Extension) ? extension : soap);
		if ((object)slot.Holder != null && !(slot.Holder == null))
		{
			if ((object)rootTransform != null && rootTransform != null && slot.Holder.parent != rootTransform)
			{
				slot.Holder.SetParent(rootTransform, worldPositionStays: false);
			}
			slot.Holder.SetLocalPositionAndRotation(slot.Local, Quaternion.Euler(-90f, 0f, 0f));
		}
	}

	private void HideWasher(PlayerRig rig, bool hide)
	{
		if (!hide)
		{
			if (washerHidden)
			{
				washerHidden = false;
				RestoreWasher(thirdToo: false);
				thirdGraceUntil = Time.unscaledTime + 1.2f;
			}
			return;
		}
		if (!washerHidden)
		{
			nextVisibleCheck = Time.unscaledTime + 0.5f;
		}
		washerHidden = true;
		thirdGraceUntil = 0f;
		HoldWasher(rig, first: true);
		if (Time.unscaledTime >= nextVisibleCheck)
		{
			nextVisibleCheck = Time.unscaledTime + 1f;
			ReportVisible(rig);
		}
	}

	private void WasherGrace(PlayerRig rig)
	{
		if (!washerHidden && !(thirdGraceUntil <= 0f))
		{
			if (Time.unscaledTime < thirdGraceUntil)
			{
				HoldWasher(rig, first: false);
				return;
			}
			thirdGraceUntil = 0f;
			RestoreWasher(thirdToo: true);
		}
	}

	private void RestoreWasher(bool thirdToo)
	{
		for (int index = washerRenderers.Count - 1; index >= 0; index--)
		{
			(Renderer? Renderer, bool Third) tuple = washerRenderers[index];
			var (renderer, _) = tuple;
			if (!tuple.Third || thirdToo)
			{
				if ((object)renderer != null && renderer != null)
				{
					renderer.forceRenderingOff = false;
				}
				washerRenderers.RemoveAt(index);
			}
		}
		for (int index2 = washerParts.Count - 1; index2 >= 0; index2--)
		{
			(Transform? Part, Vector3 Scale, bool Third) tuple3 = washerParts[index2];
			var (part, scale, _) = tuple3;
			if (!tuple3.Third || thirdToo)
			{
				if ((object)part != null && part != null)
				{
					part.localScale = scale;
				}
				washerParts.RemoveAt(index2);
			}
		}
		washerHierarchy = -1;
	}

	private void HoldWasher(PlayerRig rig, bool first)
	{
		washerRoots[0] = null;
		washerRoots[1] = null;
		Transform cam = rig.CameraTransform;
		if ((object)cam != null && cam != null)
		{
			if (first)
			{
				washerRoots[0] = cam.Find("EquipmentAnchor");
			}
			washerRoots[1] = cam.root.Find("Third Person Visuals/EquipmentAnchor");
		}
		if (first && ((object)washerRoots[0] == null || washerRoots[0] == null))
		{
			Transform?[] array = washerRoots;
			Transform anchor = rig.Anchor;
			array[0] = (((object)anchor != null && anchor != null) ? anchor : rig.Assembly);
		}
		int signature = (first ? 17 : 19);
		Transform[] array2 = washerRoots;
		foreach (Transform root in array2)
		{
			signature = signature * 31 + (((object)root != null && root != null) ? (root.hierarchyCount * 7 + (int)(root.Pointer.ToInt64() & 0xFFFF)) : 0);
		}
		if (signature != washerHierarchy)
		{
			washerHierarchy = signature;
			washerRenderers.RemoveAll(((Renderer? Renderer, bool Third) entry) => (object)entry.Renderer == null || entry.Renderer == null);
			washerParts.RemoveAll(((Transform? Part, Vector3 Scale, bool Third) entry) => (object)entry.Part == null || entry.Part == null);
			for (int slot = 0; slot < washerRoots.Length; slot++)
			{
				Transform root2 = washerRoots[slot];
				if ((object)root2 == null || root2 == null)
				{
					continue;
				}
				bool third = slot == 1;
				for (int child = 0; child < root2.childCount; child++)
				{
					Transform part = root2.GetChild(child);
					if ((object)part != null && !(part == null) && !washerParts.Any(((Transform Part, Vector3 Scale, bool Third) entry) => entry.Part.Pointer == part.Pointer))
					{
						washerParts.Add((part, part.localScale, third));
					}
				}
				Il2CppArrayBase<Renderer> found = root2.GetComponentsInChildren<Renderer>(includeInactive: true);
				int index = 0;
				while (found != null && index < found.Length)
				{
					Renderer renderer = found[index];
					if ((object)renderer != null && !(renderer == null) && !renderer.forceRenderingOff)
					{
						washerRenderers.Add((renderer, third));
					}
					index++;
				}
			}
		}
		for (int index2 = 0; index2 < washerRenderers.Count; index2++)
		{
			Renderer renderer2 = washerRenderers[index2].Renderer;
			if ((object)renderer2 != null && renderer2 != null && !renderer2.forceRenderingOff)
			{
				renderer2.forceRenderingOff = true;
			}
		}
		for (int index3 = 0; index3 < washerParts.Count; index3++)
		{
			Transform part2 = washerParts[index3].Part;
			if ((object)part2 != null && part2 != null && part2.localScale != Vector3.zero)
			{
				part2.localScale = Vector3.zero;
			}
		}
	}

	private void ReportVisible(PlayerRig rig)
	{
		if (visibleLogged.Count > 20)
		{
			return;
		}
		try
		{
			Transform cam = rig.CameraTransform;
			if ((object)cam == null)
			{
				return;
			}
			Il2CppArrayBase<Renderer> renderers = cam.root.GetComponentsInChildren<Renderer>(includeInactive: false);
			Vector3 head = cam.position;
			int index = 0;
			while (renderers != null && index < renderers.Length)
			{
				Renderer renderer = renderers[index];
				if ((object)renderer != null && !(renderer == null) && renderer.enabled && !renderer.forceRenderingOff && renderer.isVisible && !renderer.transform.IsChildOf(rootTransform) && !((renderer.bounds.center - head).magnitude > 1.2f))
				{
					string path = renderer.name;
					Transform node = renderer.transform.parent;
					while ((object)node != null && node != null && node != cam.root)
					{
						path = node.name + "/" + path;
						node = node.parent;
					}
					if (visibleLogged.Add(path))
					{
						log.Msg($"backpack: still drawn while the washer is away: \"{path}\" ({renderer.GetIl2CppType().Name}, layer {renderer.gameObject.layer})");
					}
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private void RefreshProps(GameState state, bool cycling)
	{
		ConfigurationManager configuration = state.Configuration;
		WasherConfiguration current = configuration?.CurrentConfiguration;
		if (configuration == null || current == null)
		{
			return;
		}
		try
		{
			if (!cycling || !Keeps(configuration, current.CompatibleExtensions, extension.Data))
			{
				extension.Data = Pick(configuration, current.CompatibleExtensions, "SHORT");
			}
			if (!cycling || !Keeps(configuration, current.CompatibleNozzles, soap.Data))
			{
				soap.Data = Pick(configuration, current.CompatibleNozzles, "SOAP", required: true);
			}
		}
		catch
		{
		}
		PropSlot[] array = BothSlots;
		foreach (PropSlot slot in array)
		{
			Show(slot);
		}
		GameInput.Prop[] array2 = new GameInput.Prop[2]
		{
			GameInput.Prop.Extension,
			GameInput.Prop.Soap
		};
		foreach (GameInput.Prop kind in array2)
		{
			foreach (BaseEquipmentData item in Options(state, kind))
			{
				models.Preload(item);
			}
		}
	}

	private static bool Keeps<T>(ConfigurationManager configuration, Il2CppSystem.Collections.Generic.List<T>? list, BaseEquipmentData? chosen) where T : BaseEquipmentData
	{
		if (list == null || (object)chosen == null)
		{
			return false;
		}
		for (int index = 0; index < list.Count; index++)
		{
			T item = list[index];
			if ((object)item != null && item != null && item.UniqueId == chosen.UniqueId)
			{
				return true;
			}
		}
		return false;
	}

	private static BaseEquipmentData? Pick<T>(ConfigurationManager configuration, Il2CppSystem.Collections.Generic.List<T>? list, string word, bool required = false) where T : BaseEquipmentData
	{
		if (list == null)
		{
			return null;
		}
		BaseEquipmentData first = null;
		for (int index = 0; index < list.Count; index++)
		{
			T item = list[index];
			if ((object)item == null || item == null)
			{
				continue;
			}
			bool owned;
			try
			{
				owned = configuration.IsOwned(item);
			}
			catch
			{
				owned = true;
			}
			if (owned)
			{
				string name;
				try
				{
					name = item.UniqueName + " " + item.name;
				}
				catch
				{
					name = item.name;
				}
				if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
				{
					return item;
				}
				if ((object)first == null)
				{
					first = item;
				}
			}
		}
		if (!required)
		{
			return first;
		}
		return null;
	}

	private void Show(PropSlot slot)
	{
		if ((object)rootTransform == null)
		{
			return;
		}
		if ((object)slot.Holder == null || slot.Holder == null)
		{
			slot.Holder = new GameObject($"Prop {slot.Kind}").transform;
			slot.Holder.SetParent(rootTransform, worldPositionStays: false);
			slot.ShownId = -1;
			Return(slot.Kind);
		}
		int id = (((object)slot.Data == null) ? (-1) : slot.Data.UniqueId);
		if (id != slot.ShownId)
		{
			slot.ShownId = id;
			slot.HasModel = false;
			for (int child = slot.Holder.childCount - 1; child >= 0; child--)
			{
				UnityEngine.Object.Destroy(slot.Holder.GetChild(child).gameObject);
			}
			_ = slot.Data;
		}
		if ((object)slot.Data == null || slot.HasModel)
		{
			return;
		}
		GameObject template = models.Get(slot.Data);
		if ((object)template != null)
		{
			for (int child2 = slot.Holder.childCount - 1; child2 >= 0; child2--)
			{
				UnityEngine.Object.Destroy(slot.Holder.GetChild(child2).gameObject);
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(template, slot.Holder, worldPositionStays: false);
			gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
			gameObject.SetActive(value: true);
			slot.HasModel = true;
		}
	}

	private void EnsureRoot()
	{
		if ((object)root == null || !(root != null))
		{
			root = new GameObject("PowerWashVR Washer Case");
			UnityEngine.Object.DontDestroyOnLoad(root);
			rootTransform = root.transform;
			root.SetActive(value: false);
		}
	}

	private void CopyColours(GameState state)
	{
		if ((object)caseRenderer == null || caseRenderer == null)
		{
			return;
		}
		try
		{
			Renderer source = state.Character?.ThirdPersonVisuals?.m_backpackOutfitRenderer;
			if ((object)source != null && !(source == null))
			{
				CopyLook(source, caseRenderer);
			}
		}
		catch
		{
		}
	}

	internal static void CopyLook(Renderer source, Renderer target)
	{
		target.sharedMaterials = source.sharedMaterials;
		MaterialPropertyBlock block = new MaterialPropertyBlock();
		source.GetPropertyBlock(block);
		target.SetPropertyBlock(block);
		int count = source.sharedMaterials?.Length ?? 0;
		for (int index = 0; index < count; index++)
		{
			if (!source.HasPropertyBlock())
			{
				break;
			}
			MaterialPropertyBlock slot = new MaterialPropertyBlock();
			source.GetPropertyBlock(slot, index);
			if (!slot.isEmpty)
			{
				target.SetPropertyBlock(slot, index);
			}
		}
	}

	private void RefreshModel(GameState state)
	{
		Mesh mesh = null;
		Il2CppReferenceArray<Material> materials = null;
		try
		{
			Renderer renderer = (state.Character?.ThirdPersonVisuals)?.m_backpackOutfitRenderer;
			if ((object)renderer != null && renderer != null)
			{
				SkinnedMeshRenderer skinned = renderer.TryCast<SkinnedMeshRenderer>();
				mesh = (((object)skinned == null) ? renderer.GetComponent<MeshFilter>()?.sharedMesh : skinned.sharedMesh);
				materials = renderer.sharedMaterials;
			}
		}
		catch
		{
			mesh = null;
		}
		IntPtr pointer = (((object)mesh == null || mesh == null) ? new IntPtr(-1) : mesh.Pointer);
		if (pointer == modelMesh && (object)model != null && model != null)
		{
			CopyColours(state);
			return;
		}
		modelMesh = pointer;
		if ((object)model != null && model != null)
		{
			UnityEngine.Object.Destroy(model);
		}
		float size = (((object)mesh == null || mesh == null) ? 0f : mesh.bounds.size.magnitude);
		if ((object)mesh != null && mesh != null && materials != null && size > 0.05f && size < 1.2f)
		{
			model = new GameObject("Case");
			model.transform.SetParent(rootTransform, worldPositionStays: false);
			model.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer2 = model.AddComponent<MeshRenderer>();
			renderer2.sharedMaterials = materials;
			caseRenderer = renderer2;
			renderer2.shadowCastingMode = ShadowCastingMode.Off;
			Bounds bounds = mesh.bounds;
			model.transform.localScale = Vector3.one * 0.55f;
			model.transform.localPosition = -bounds.center * 0.55f;
			FitToCase(bounds.extents * 0.55f);
			CopyColours(state);
			log.Msg($"backpack: using the character's backpack \"{mesh.name}\" ({bounds.size.x:0.00}x{bounds.size.y:0.00}x{bounds.size.z:0.00})");
		}
		else
		{
			model = Props.Primitive(PrimitiveType.Cube, "Case", rootTransform, Props.Lit(new Color(0.75f, 0.45f, 0.1f)));
			model.transform.localScale = new Vector3(0.3f, 0.22f, 0.1f);
			FitToCase(new Vector3(0.15f, 0.11f, 0.05f));
		}
	}
}
