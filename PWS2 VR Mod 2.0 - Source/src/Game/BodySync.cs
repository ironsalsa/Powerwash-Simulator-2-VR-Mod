using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using MelonLoader;
using PowerWashVR.Input;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerWashVR.Game;

internal sealed class BodySync
{
	private sealed class Rig
	{
		internal IntPtr Visuals;

		internal readonly Transform?[] Bones = new Transform[Slots.Length];

		internal Transform? Head;

		internal Transform? Anchor;

		internal Transform? LeftAttachment;

		internal Transform? RightAttachment;

		internal Transform? BackpackBone;

		internal bool Complete;

		internal bool BindRead;

		internal bool HasMirrorFix;

		internal Quaternion MirrorFix = Quaternion.identity;

		internal Vector3 MirrorNormal = Vector3.right;

		internal Transform? Assembly;
	}

	private sealed class ItemView
	{
		internal int Id = int.MinValue;

		internal readonly PoseTrack Track = new PoseTrack();

		internal Transform? Holder;

		internal bool Seen;

		internal bool Model;
	}

	private sealed class ThrownNozzle
	{
		internal readonly PoseTrack Track = new PoseTrack();

		internal Transform? Holder;

		internal bool Seen;

		internal bool Model;

		internal bool Logged;
	}

	private sealed class Remote
	{
		internal readonly System.Collections.Generic.Dictionary<int, ThrownNozzle> Thrown = new System.Collections.Generic.Dictionary<int, ThrownNozzle>();

		internal readonly ItemView[] Items = new ItemView[2]
		{
			new ItemView(),
			new ItemView()
		};

		internal bool Grabbing;

		internal bool GrabRight;

		internal ulong GrabId;

		internal Transform? GrabItem;

		internal float NextGrabLook;

		internal readonly PoseTrack GrabTrack = new PoseTrack();

		// The held object while it is drawn on the hand: where the game had
		// it (put back after drawing) and where this mod put it.
		internal Transform GrabMoved;

		internal Vector3 GrabHomePosition;

		internal Vector3 GrabSetPosition;

		internal Quaternion GrabHomeRotation = Quaternion.identity;

		internal Quaternion GrabSetRotation = Quaternion.identity;

		internal bool WasherAway;

		internal readonly PoseTrack AwayTrack = new PoseTrack();

		internal PlayerCharacter? Character;

		internal Rig? Rig;

		internal ulong Mask;

		internal readonly Quaternion[] Target = new Quaternion[Slots.Length];

		internal readonly Quaternion[] Current = new Quaternion[Slots.Length];

		internal Vector3 HipsTarget;

		internal Vector3 HipsCurrent;

		internal bool HasCurrent;

		internal bool WasherLeft;

		internal int Stance;

		internal int AppliedStance = -1;

		internal float StanceAt;

		internal bool CaseOut;

		internal bool ClipOut;

		internal readonly PoseTrack CaseTrack = new PoseTrack();

		internal readonly PoseTrack ClipTrack = new PoseTrack();

		internal readonly PoseTrack HeldTrack = new PoseTrack();

		internal readonly PoseTrack NozzleTrack = new PoseTrack();

		internal int NozzleId = -1;

		internal int NozzleShown = -2;

		internal bool NozzleModel;

		internal bool NozzleLogged;

		internal bool NozzleOut;

		internal bool WasherHidden;

		internal bool WasherOff;

		internal readonly System.Collections.Generic.List<Renderer> HiddenWasher = new System.Collections.Generic.List<Renderer>();

		internal readonly System.Collections.Generic.List<(Transform Part, Vector3 Scale)> HiddenParts = new System.Collections.Generic.List<(Transform, Vector3)>();

		internal int HiddenHierarchy = -1;

		internal Transform? NozzleHolder;

		internal int ExtensionId = -1;

		internal int SoapId = -1;

		internal int HeldKind;

		internal Transform? ExtensionHolder;

		internal Transform? SoapHolder;

		internal int ExtensionShown = -2;

		internal int SoapShown = -2;

		internal bool ExtensionModel;

		internal bool SoapModel;

		internal Vector3 CasePosition;

		internal Vector3 ClipPosition;

		internal Quaternion CaseRotation = Quaternion.identity;

		internal Quaternion ClipRotation = Quaternion.identity;

		internal GameObject? CaseProp;

		internal GameObject? ClipProp;

		internal IntPtr CaseMesh;

		internal float LastPacket = -10f;

		internal bool HoldKnown;

		internal Vector3 HoldRightPosition;

		internal Quaternion HoldRight = Quaternion.identity;

		internal Vector3 SetPosition;

		internal Quaternion SetRotation = Quaternion.identity;

		internal bool HasSet;

		internal bool HoldLogged;
	}

	private sealed class PoseTrack
	{
		private Vector3 fromPosition;

		private Vector3 toPosition;

		private Quaternion fromRotation = Quaternion.identity;

		private Quaternion toRotation = Quaternion.identity;

		private float fromTime;

		private float toTime;

		private int count;

		internal int Side = -1;

		internal void Reset()
		{
			count = 0;
		}

		internal void Push(Vector3 position, Quaternion rotation, float time)
		{
			if (count == 0)
			{
				fromPosition = (toPosition = position);
				fromRotation = (toRotation = rotation);
				fromTime = time - 1f / 15f;
				toTime = time;
				count = 1;
			}
			else
			{
				fromPosition = toPosition;
				fromRotation = toRotation;
				fromTime = toTime;
				toPosition = position;
				toRotation = rotation;
				toTime = time;
				count = 2;
			}
		}

		internal void Sample(float now, out Vector3 position, out Quaternion rotation)
		{
			float span = Mathf.Max(0.01f, toTime - fromTime);
			float t = Mathf.Clamp((now - span - fromTime) / span, 0f, 1.3f);
			position = Vector3.LerpUnclamped(fromPosition, toPosition, t);
			rotation = Quaternion.SlerpUnclamped(fromRotation, toRotation, t);
		}
	}

	private const string Channel = "PowerWashVR.Body.8";

	private const float SendInterval = 1f / 15f;

	private const float Timeout = 1f;

	private const byte Version = 8;

	private readonly MelonLogger.Instance log;

	private static readonly string[] Slots = BuildSlots();

	private static readonly System.Collections.Generic.Dictionary<string, string[]> Aliases = BuildAliases();

	private static readonly int RightHandSlot = Array.IndexOf(Slots, "R_Hand");

	private static readonly int LeftHandSlot = Array.IndexOf(Slots, "L_Hand");

	private NozzleModels? models;

	private readonly System.Collections.Generic.Dictionary<int, BaseEquipmentData> equipment = new System.Collections.Generic.Dictionary<int, BaseEquipmentData>();

	private float nextEquipmentScan;

	private int preloadedScene = int.MinValue;

	private readonly System.Collections.Generic.Dictionary<ulong, Remote> remotes = new System.Collections.Generic.Dictionary<ulong, Remote>();

	private Rig? own;

	private float nextSend;

	private float nextScan;

	private IntPtr registeredFor;

	private static BodySync? instance;

	private static CustomMessagingManager.HandleNamedMessageDelegate? handler;

	private int sent;

	private int received;

	private int relayed;

	private float nextStats;

	private bool ownLogged;

	private bool firstSendLogged;

	private readonly System.Collections.Generic.HashSet<ulong> announced = new System.Collections.Generic.HashSet<ulong>();

	private readonly System.Collections.Generic.List<(string Name, Quaternion Local)> fingerBuffer = new System.Collections.Generic.List<(string, Quaternion)>();

	private readonly byte[] buffer = new byte[30 + Slots.Length * 8 + 512];

	private float standingEye = 1.5f;

	private int recentersSeen = -1;

	private int ownStance = -1;

	private float ownStanceAt;

	private Backpack? backpack;

	private Belt? belt;

	private Controllers? controllers;

	private int stanceLogs;

	internal bool WasherLeft;

	internal bool WasherHidden;

	internal bool WasherAway;

	private readonly System.Collections.Generic.List<ulong> peers = new System.Collections.Generic.List<ulong>();

	private float nextPeerScan;

	private float nextOthersCheck;

	private bool othersPresent;

	internal int Stance;

	private readonly Vector3[] vrHandPosition = new Vector3[2];

	private readonly Quaternion[] vrHandRotation = new Quaternion[2]
	{
		Quaternion.identity,
		Quaternion.identity
	};

	private readonly bool[] vrHandValid = new bool[2];

	private const float MaxHandOffset = 0.45f;

	private NozzleModels? nozzleModels;

	private static readonly int[,] ArmSlots = new int[2, 3]
	{
		{
			Index("L_UpperArm"),
			Index("L_LowerArm"),
			Index("L_Hand")
		},
		{
			Index("R_UpperArm"),
			Index("R_LowerArm"),
			Index("R_Hand")
		}
	};

	private bool nozzleSentLogged;

	private bool grabLogged;

	private readonly System.Collections.Generic.List<(int Id, Transform Token)> thrownOut = new System.Collections.Generic.List<(int, Transform)>();

	private readonly System.Collections.Generic.List<(int Id, Transform Item)> itemsOut = new System.Collections.Generic.List<(int, Transform)>();

	private int grabShownLogs;

	private static string[] BuildSlots()
	{
		System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string> { "Hips" };
		string[] array = new string[2] { "L", "R" };
		foreach (string s in array)
		{
			list.Add(s + "_UpperArm");
			list.Add(s + "_LowerArm");
			list.Add(s + "_Hand");
			string[] array2 = new string[5] { "Thumb", "Index", "Middle", "Ring", "Pinky" };
			foreach (string finger in array2)
			{
				for (int joint = 1; joint <= 3; joint++)
				{
					list.Add($"{s}_{finger}0{joint}");
				}
			}
			list.Add(s + "_UpperLeg");
			list.Add(s + "_LowerLeg");
			list.Add(s + "_Foot");
		}
		return list.ToArray();
	}

	private static System.Collections.Generic.Dictionary<string, string[]> BuildAliases()
	{
		System.Collections.Generic.Dictionary<string, string[]> dictionary = new System.Collections.Generic.Dictionary<string, string[]>();
		dictionary["Hips"] = new string[4] { "Hips", "Pelvis", "Hip", "Root_Hips" };
		System.Collections.Generic.Dictionary<string, string[]> aliases = dictionary;
		(string, string)[] array = new (string, string)[2]
		{
			("L", "Left"),
			("R", "Right")
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (s, word) = array[i];
			aliases[s + "_UpperArm"] = new string[5]
			{
				s + "_UpperArm",
				s + "_UpArm",
				s + "_Arm",
				word + "UpperArm",
				word + "Arm"
			};
			aliases[s + "_LowerArm"] = new string[5]
			{
				s + "_LowerArm",
				s + "_Forearm",
				s + "_ForeArm",
				word + "LowerArm",
				word + "ForeArm"
			};
			aliases[s + "_Hand"] = new string[2]
			{
				s + "_Hand",
				word + "Hand"
			};
			aliases[s + "_UpperLeg"] = new string[5]
			{
				s + "_UpperLeg",
				s + "_Thigh",
				s + "_UpLeg",
				word + "UpperLeg",
				word + "UpLeg"
			};
			aliases[s + "_LowerLeg"] = new string[6]
			{
				s + "_LowerLeg",
				s + "_Calf",
				s + "_Shin",
				s + "_Leg",
				word + "LowerLeg",
				word + "Leg"
			};
			aliases[s + "_Foot"] = new string[3]
			{
				s + "_Foot",
				s + "_Ankle",
				word + "Foot"
			};
		}
		return aliases;
	}

	internal void BeforeRender()
	{
		foreach (var (_, remote2) in remotes)
		{
			Rig rig = remote2.Rig;
			if (rig == null || Time.unscaledTime - remote2.LastPacket > 1f)
			{
				continue;
			}
			try
			{
				HideWasher(remote2, rig);
				PlaceWasher(remote2, rig);
				PlaceGrabbed(remote2, rig);
				if ((object)remote2.Character != null && remote2.Character != null)
				{
					ShowProps(remote2, rig);
				}
			}
			catch
			{
			}
		}
	}

	private void PlaceWasher(Remote remote, Rig rig)
	{
		Transform anchor = rig.Anchor;
		Transform rightHand = rig.Bones[RightHandSlot];
		Transform leftHand = rig.Bones[LeftHandSlot];
		if ((object)anchor == null || anchor == null || (object)rightHand == null || rightHand == null)
		{
			return;
		}
		Vector3 position = anchor.position;
		Quaternion rotation = anchor.rotation;
		if (!remote.HasSet || (position - remote.SetPosition).sqrMagnitude > 1E-08f || Mathf.Abs(Quaternion.Dot(rotation, remote.SetRotation)) < 0.999999f)
		{
			Quaternion inverse = Quaternion.Inverse(rightHand.rotation);
			remote.HoldRight = inverse * rotation;
			remote.HoldRightPosition = inverse * (position - rightHand.position);
			remote.HoldKnown = true;
			remote.HasSet = false;
			if (!remote.HoldLogged)
			{
				remote.HoldLogged = true;
				log.Msg($"body sync: washer grip read from the game ({remote.HoldRightPosition.magnitude:0.000} m from the right hand)");
			}
		}
		if (remote.WasherAway)
		{
			if ((object)rig.Assembly == null)
			{
				rig.Assembly = anchor.Find("PowerWasher_Assembly");
			}
			Transform assembly = rig.Assembly;
			remote.AwayTrack.Sample(Time.unscaledTime, out var target, out var targetRotation);
			if ((object)assembly != null && assembly != null && (object)assembly.parent != null && assembly.parent.Pointer == anchor.Pointer)
			{
				assembly.GetLocalPositionAndRotation(out var local, out var localRotation);
				Quaternion anchorRotation = targetRotation * Quaternion.Inverse(localRotation);
				anchor.SetPositionAndRotation(target - anchorRotation * Vector3.Scale(local, anchor.lossyScale), anchorRotation);
			}
			else
			{
				anchor.SetPositionAndRotation(target, targetRotation);
			}
			remote.SetPosition = anchor.position;
			remote.SetRotation = anchor.rotation;
			remote.HasSet = true;
		}
		else if (remote.WasherLeft && remote.HoldKnown && (object)leftHand != null && !(leftHand == null))
		{
			EnsureMirror(rig);
			Quaternion turn;
			Vector3 offset;
			if (rig.HasMirrorFix)
			{
				Quaternion quaternion = leftHand.rotation * Quaternion.Inverse(rig.MirrorFix);
				turn = quaternion * MathUtil.Mirror(remote.HoldRight, rig.MirrorNormal);
				offset = quaternion * Reflect(remote.HoldRightPosition, rig.MirrorNormal);
			}
			else
			{
				turn = leftHand.rotation * MathUtil.Mirror(remote.HoldRight, Vector3.right);
				offset = leftHand.rotation * MathUtil.MirrorX(remote.HoldRightPosition);
			}
			Vector3 placed = leftHand.position + offset;
			anchor.SetPositionAndRotation(placed, turn);
			remote.SetPosition = anchor.position;
			remote.SetRotation = anchor.rotation;
			remote.HasSet = true;
		}
	}

	private static Vector3 Reflect(Vector3 v, Vector3 n)
	{
		return v - 2f * Vector3.Dot(v, n) * n;
	}

	private static void EnsureMirror(Rig rig)
	{
		if (rig.BindRead)
		{
			return;
		}
		rig.BindRead = true;
		Transform right = rig.Bones[RightHandSlot];
		Transform left = rig.Bones[LeftHandSlot];
		if ((object)right == null || (object)left == null)
		{
			return;
		}
		try
		{
			Il2CppArrayBase<SkinnedMeshRenderer> meshes = right.root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			int index = 0;
			while (meshes != null && index < meshes.Length)
			{
				SkinnedMeshRenderer mesh = meshes[index];
				Il2CppReferenceArray<Transform> bones = (((object)mesh == null || mesh == null) ? null : mesh.bones);
				Mesh shared = (((object)mesh == null || mesh == null) ? null : mesh.sharedMesh);
				if (bones != null && (object)shared != null && !(shared == null))
				{
					int r = -1;
					int l = -1;
					for (int bone = 0; bone < bones.Length; bone++)
					{
						Transform node = bones[bone];
						if ((object)node != null && !(node == null))
						{
							if (node.Pointer == right.Pointer)
							{
								r = bone;
							}
							else if (node.Pointer == left.Pointer)
							{
								l = bone;
							}
						}
					}
					Il2CppStructArray<Matrix4x4> poses = shared.bindposes;
					if (r >= 0 && l >= 0 && poses != null && r < poses.Length && l < poses.Length)
					{
						Matrix4x4 rightBind = poses[r].inverse;
						Matrix4x4 leftBind = poses[l].inverse;
						Vector3 normal = rightBind.MultiplyPoint3x4(Vector3.zero) - leftBind.MultiplyPoint3x4(Vector3.zero);
						if (!(normal.sqrMagnitude < 1E-06f))
						{
							normal.Normalize();
							rig.MirrorNormal = normal;
							rig.MirrorFix = Quaternion.Inverse(MathUtil.Mirror(rightBind.rotation, normal)) * leftBind.rotation;
							rig.HasMirrorFix = true;
							break;
						}
					}
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private static void HideWasher(Remote remote, Rig rig)
	{
		Transform anchor = rig.Anchor;
		if ((object)anchor == null || anchor == null)
		{
			return;
		}
		if (remote.WasherHidden)
		{
			int size = anchor.hierarchyCount;
			if (!remote.WasherOff || size != remote.HiddenHierarchy)
			{
				remote.HiddenHierarchy = size;
				remote.WasherOff = true;
				remote.HiddenWasher.RemoveAll((Renderer renderer3) => (object)renderer3 == null || renderer3 == null);
				remote.HiddenParts.RemoveAll(((Transform Part, Vector3 Scale) entry) => (object)entry.Part == null || entry.Part == null);
				for (int child = 0; child < anchor.childCount; child++)
				{
					Transform part = anchor.GetChild(child);
					if ((object)part != null && !(part == null) && !remote.HiddenParts.Any(((Transform Part, Vector3 Scale) entry) => entry.Part.Pointer == part.Pointer))
					{
						remote.HiddenParts.Add((part, part.localScale));
					}
				}
				Il2CppArrayBase<Renderer> renderers = anchor.GetComponentsInChildren<Renderer>(includeInactive: true);
				int index = 0;
				while (renderers != null && index < renderers.Length)
				{
					Renderer renderer = renderers[index];
					if ((object)renderer != null && !(renderer == null) && !renderer.forceRenderingOff)
					{
						remote.HiddenWasher.Add(renderer);
					}
					index++;
				}
			}
			for (int index2 = 0; index2 < remote.HiddenWasher.Count; index2++)
			{
				Renderer renderer2 = remote.HiddenWasher[index2];
				if ((object)renderer2 != null && renderer2 != null && !renderer2.forceRenderingOff)
				{
					renderer2.forceRenderingOff = true;
				}
			}
			{
				foreach (var hiddenPart in remote.HiddenParts)
				{
					Transform part2 = hiddenPart.Part;
					if ((object)part2 != null && part2 != null && part2.localScale != Vector3.zero)
					{
						part2.localScale = Vector3.zero;
					}
				}
				return;
			}
		}
		if (remote.WasherOff)
		{
			ShowWasher(remote);
		}
	}

	private static void ShowWasher(Remote remote)
	{
		foreach (Renderer renderer in remote.HiddenWasher)
		{
			if ((object)renderer != null && renderer != null)
			{
				renderer.forceRenderingOff = false;
			}
		}
		remote.HiddenWasher.Clear();
		foreach (var (part, scale) in remote.HiddenParts)
		{
			if ((object)part != null && part != null)
			{
				part.localScale = scale;
			}
		}
		remote.HiddenParts.Clear();
		remote.WasherOff = false;
		remote.HiddenHierarchy = -1;
	}

	private void ShowCaseItems(Remote remote, Transform caseRoot, Transform root)
	{
		remote.ExtensionHolder = Item(remote.ExtensionHolder, caseRoot, "Extension");
		remote.SoapHolder = Item(remote.SoapHolder, caseRoot, "Soap");
		Model(remote.ExtensionHolder, remote.ExtensionId, ref remote.ExtensionShown, ref remote.ExtensionModel, soap: false);
		Model(remote.SoapHolder, remote.SoapId, ref remote.SoapShown, ref remote.SoapModel, soap: true);
		(Transform, Vector3)[] array = new (Transform, Vector3)[2]
		{
			(remote.ExtensionHolder, Backpack.ExtensionLocal),
			(remote.SoapHolder, Backpack.SoapLocal)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (holder, local) = array[i];
			holder?.SetLocalPositionAndRotation(local, Backpack.PropLocalRotation);
		}
	}

	private static Transform Item(Transform? holder, Transform parent, string name)
	{
		if ((object)holder != null && holder != null)
		{
			return holder;
		}
		Transform transform = new GameObject("PowerWashVR Remote " + name).transform;
		transform.SetParent(parent, worldPositionStays: false);
		return transform;
	}

	private void Model(Transform holder, int id, ref int shown, ref bool hasModel, bool soap)
	{
		if (id != shown)
		{
			shown = id;
			hasModel = false;
			for (int child = holder.childCount - 1; child >= 0; child--)
			{
				UnityEngine.Object.Destroy(holder.GetChild(child).gameObject);
			}
			if (id == -1)
			{
				return;
			}
		}
		if (hasModel || id == -1)
		{
			return;
		}
		BaseEquipmentData data = Equipment(id);
		if ((object)data == null)
		{
			return;
		}
		if (models == null)
		{
			models = new NozzleModels(log, 1.5f);
		}
		GameObject template = models.Get(data);
		if ((object)template != null)
		{
			for (int child2 = holder.childCount - 1; child2 >= 0; child2--)
			{
				UnityEngine.Object.Destroy(holder.GetChild(child2).gameObject);
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(template, holder, worldPositionStays: false);
			gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
			gameObject.SetActive(value: true);
			hasModel = true;
		}
	}

	private void PreloadModels()
	{
		if (models == null)
		{
			models = new NozzleModels(log, 1.5f);
		}
		if (nozzleModels == null)
		{
			nozzleModels = new NozzleModels(log);
		}
		int scene = SceneManager.GetActiveScene().handle;
		if (scene != preloadedScene)
		{
			preloadedScene = scene;
			nextEquipmentScan = 0f;
			Equipment(int.MinValue);
			int count = 0;
			foreach (var (_, data) in equipment)
			{
				if ((object)data != null && !(data == null))
				{
					if ((object)data.TryCast<NozzleData>() != null)
					{
						nozzleModels.Preload(data);
						models.Preload(data);
						count++;
					}
					else if ((object)data.TryCast<ExtensionData>() != null)
					{
						models.Preload(data);
						count++;
					}
				}
			}
			log.Msg($"body sync: {count} nozzle/extension model(s) queued to load for other players");
		}
		models.Tick();
		nozzleModels.Tick();
	}

	private BaseEquipmentData? Equipment(int id)
	{
		if (equipment.TryGetValue(id, out BaseEquipmentData known) && known != null)
		{
			return known;
		}
		if (Time.unscaledTime < nextEquipmentScan)
		{
			return null;
		}
		nextEquipmentScan = Time.unscaledTime + 5f;
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<BaseEquipmentData>());
			int index = 0;
			while (all != null && index < all.Length)
			{
				BaseEquipmentData data = all[index]?.TryCast<BaseEquipmentData>();
				if ((object)data != null && data != null)
				{
					equipment[data.UniqueId] = data;
				}
				index++;
			}
		}
		catch
		{
		}
		if (!equipment.TryGetValue(id, out BaseEquipmentData found))
		{
			return null;
		}
		return found;
	}

	internal BodySync(MelonLogger.Instance log)
	{
		this.log = log;
		instance = this;
	}

	internal void ApplyRemotes()
	{
		float now = Time.unscaledTime;
		NetworkManager manager = Manager();
		if ((object)manager == null)
		{
			if (remotes.Count > 0)
			{
				ClearRemotes();
			}
			registeredFor = IntPtr.Zero;
			return;
		}
		Register(manager);
		if (remotes.Count == 0)
		{
			return;
		}
		PreloadModels();
		if (now >= nextScan)
		{
			nextScan = now + 2f;
			FindCharacters();
		}
		float dt = Time.unscaledDeltaTime;
		float t = 1f - Mathf.Exp((0f - dt) * 18f);
		foreach (var (_, remote2) in remotes)
		{
			if ((object)remote2.Character == null || remote2.Character == null)
			{
				continue;
			}
			if (now - remote2.LastPacket > 1f)
			{
				if (remote2.AppliedStance > 0)
				{
					SetStance(remote2.Character, 0);
				}
				remote2.AppliedStance = -1;
				Props.SetActive(remote2.CaseProp, active: false);
				Props.SetActive(remote2.ClipProp, active: false);
				if ((object)remote2.NozzleHolder != null && remote2.NozzleHolder != null)
				{
					remote2.NozzleHolder.gameObject.SetActive(value: false);
				}
				Transform back = remote2.Rig?.BackpackBone;
				if ((object)back != null && back != null)
				{
					back.localScale = Vector3.one;
				}
				if (remote2.WasherOff)
				{
					ShowWasher(remote2);
				}
				HideThrown(remote2);
				HideItems(remote2);
				continue;
			}
			Rig rig = remote2.Rig;
			if (rig == null || !Fresh(rig, remote2.Character))
			{
				if (remote2.WasherOff)
				{
					ShowWasher(remote2);
				}
				remote2.HasSet = false;
				rig = (remote2.Rig = Resolve(remote2.Character));
				if (rig == null)
				{
					continue;
				}
			}
			for (int slot = 0; slot < Slots.Length; slot++)
			{
				if ((remote2.Mask & (ulong)(1L << slot)) != 0L)
				{
					Transform bone = rig.Bones[slot];
					if ((object)bone != null && !(bone == null))
					{
						remote2.Current[slot] = (remote2.HasCurrent ? Quaternion.Slerp(remote2.Current[slot], remote2.Target[slot], t) : remote2.Target[slot]);
						bone.localRotation = remote2.Current[slot];
					}
				}
			}
			if (remote2.Stance != remote2.AppliedStance || now - remote2.StanceAt > 2f)
			{
				if (remote2.Stance != remote2.AppliedStance && remote2.AppliedStance >= 0 && stanceLogs++ < 20)
				{
					log.Msg($"body sync: player {remote2.Character.OwnerClientId} shown {(CharacterStance)(byte)remote2.Stance}");
				}
				SetStance(remote2.Character, remote2.Stance);
				remote2.AppliedStance = remote2.Stance;
				remote2.StanceAt = now;
			}
			ShowProps(remote2, rig);
			remote2.HasCurrent = true;
		}
	}

	internal void SendOwn(PlayerRig rig, GameState state, Hands hands, Backpack pack, Belt beltIn, Controllers controllers)
	{
		backpack = pack;
		belt = beltIn;
		this.controllers = controllers;
		NetworkManager manager = Manager();
		PlayerCharacter character = state.Character;
		if ((object)manager == null || (object)character == null || character == null || state.Mode == UiMode.Menu || !rig.HasPose || (!manager.IsServer && !manager.IsConnectedClient))
		{
			return;
		}
		float now = Time.unscaledTime;
		if (now < nextSend)
		{
			return;
		}
		nextSend = now + 1f / 15f;
		System.Collections.Generic.List<ulong> targets = Targets(manager);
		if ((targets != null && targets.Count == 0) || (targets == null && !OthersPresent()))
		{
			return;
		}
		if (own == null || !Fresh(own, character))
		{
			own = Resolve(character);
			if (own == null)
			{
				return;
			}
			AlwaysAnimate(character);
			if (!ownLogged)
			{
				ownLogged = true;
				LogSkeleton(character);
			}
		}
		try
		{
			Pose(own, character, rig, hands);
			int length = Write(own, manager.LocalClientId, character);
			Send(manager, targets, length);
			sent++;
			if (!firstSendLogged)
			{
				firstSendLogged = true;
				log.Msg($"body sync: sending this player's arms, fingers and crouch ({length} bytes, {14.999999f:0}/s) to " + ((targets == null) ? "the host" : ("client(s) " + string.Join(", ", targets))));
			}
		}
		catch (Exception ex)
		{
			if (sent < 3)
			{
				log.Warning($"body sync: send failed ({ex.GetType().Name}: {ex.Message})");
			}
			sent++;
		}
		if (now >= nextStats)
		{
			nextStats = now + 60f;
			if (sent + received > 0)
			{
				log.Msg($"body sync: {sent} sent, {received} received, {relayed} relayed, {remotes.Count} modded player(s) seen");
			}
		}
	}

	private static NetworkManager? Manager()
	{
		try
		{
			NetworkManager manager = NetworkManager.Singleton;
			return ((object)manager != null && manager != null && manager.IsListening) ? manager : null;
		}
		catch
		{
			return null;
		}
	}

	private void ClearRemotes()
	{
		foreach (var (_, remote2) in remotes)
		{
			try
			{
				if (remote2.WasherOff)
				{
					ShowWasher(remote2);
				}
				HideThrown(remote2);
				HideItems(remote2);
				Props.SetActive(remote2.CaseProp, active: false);
				Props.SetActive(remote2.ClipProp, active: false);
				if ((object)remote2.NozzleHolder != null && remote2.NozzleHolder != null)
				{
					remote2.NozzleHolder.gameObject.SetActive(value: false);
				}
			}
			catch
			{
			}
		}
		remotes.Clear();
	}

	private void Register(NetworkManager manager)
	{
		CustomMessagingManager messaging;
		try
		{
			messaging = manager.CustomMessagingManager;
		}
		catch
		{
			return;
		}
		if (messaging == null || registeredFor == messaging.Pointer)
		{
			return;
		}
		try
		{
			if ((object)handler == null)
			{
				handler = DelegateSupport.ConvertDelegate<CustomMessagingManager.HandleNamedMessageDelegate>(new Action<ulong, FastBufferReader>(OnMessage));
			}
			messaging.RegisterNamedMessageHandler("PowerWashVR.Body.8", handler);
			registeredFor = messaging.Pointer;
			ClearRemotes();
			announced.Clear();
			own = null;
			nextPeerScan = 0f;
			log.Msg("body sync: listening for other modded players (" + (manager.IsServer ? "host, relaying" : "client") + ")");
		}
		catch (Exception ex)
		{
			registeredFor = messaging.Pointer;
			log.Warning($"body sync: not available ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private System.Collections.Generic.List<ulong>? Targets(NetworkManager manager)
	{
		if (!manager.IsServer)
		{
			return null;
		}
		if (Time.unscaledTime >= nextPeerScan)
		{
			nextPeerScan = Time.unscaledTime + 2f;
			peers.Clear();
			try
			{
				Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<PlayerCharacter>());
				int index = 0;
				while (all != null && index < all.Length)
				{
					PlayerCharacter character = all[index]?.TryCast<PlayerCharacter>();
					if ((object)character != null && !(character == null) && !character.IsOwner && character.IsSpawned && character.gameObject.activeInHierarchy)
					{
						ulong id = character.OwnerClientId;
						if (id != manager.LocalClientId && !peers.Contains(id))
						{
							peers.Add(id);
						}
					}
					index++;
				}
			}
			catch
			{
			}
		}
		return peers;
	}

	private bool OthersPresent()
	{
		if (Time.unscaledTime < nextOthersCheck)
		{
			return othersPresent;
		}
		nextOthersCheck = Time.unscaledTime + 2f;
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<PlayerCharacter>());
			int others = 0;
			int index = 0;
			while (all != null && index < all.Length)
			{
				PlayerCharacter character = all[index]?.TryCast<PlayerCharacter>();
				if ((object)character != null && character != null && !character.IsOwner && character.IsSpawned && character.gameObject.activeInHierarchy)
				{
					others++;
				}
				index++;
			}
			othersPresent = others > 0;
		}
		catch
		{
			othersPresent = false;
		}
		return othersPresent;
	}

	private void Send(NetworkManager manager, System.Collections.Generic.List<ulong>? targets, int length)
	{
		CustomMessagingManager messaging = manager.CustomMessagingManager;
		if (messaging == null)
		{
			return;
		}
		Il2CppStructArray<byte> data = new Il2CppStructArray<byte>(length);
		for (int index = 0; index < length; index++)
		{
			data[index] = buffer[index];
		}
		if (targets == null)
		{
			SendTo(messaging, 0uL, data, length);
			return;
		}
		foreach (ulong id in targets)
		{
			SendTo(messaging, id, data, length);
		}
	}

	private static void SendTo(CustomMessagingManager messaging, ulong client, Il2CppStructArray<byte> data, int length)
	{
		FastBufferWriter writer = new FastBufferWriter(length + 16, Allocator.Temp);
		try
		{
			writer.WriteBytesSafe(data, length);
			messaging.SendNamedMessage("PowerWashVR.Body.8", client, writer, NetworkDelivery.UnreliableSequenced);
		}
		finally
		{
			writer.Dispose();
		}
	}

	private static void OnMessage(ulong sender, FastBufferReader reader)
	{
		try
		{
			instance?.Receive(sender, reader);
		}
		catch
		{
		}
	}

	private void Receive(ulong sender, FastBufferReader reader)
	{
		Il2CppStructArray<byte> all = reader.ToArray();
		int start = reader.Position;
		if (all == null || all.Length - start < 24)
		{
			return;
		}
		byte[] bytes = new byte[all.Length - start];
		for (int index = 0; index < bytes.Length; index++)
		{
			bytes[index] = all[start + index];
		}
		if (bytes[0] != 80 || bytes[1] != 87 || bytes[2] != 8)
		{
			return;
		}
		NetworkManager manager = Manager();
		if ((object)manager == null)
		{
			return;
		}
		ulong origin = BitConverter.ToUInt64(bytes, 8);
		if (manager.IsServer && sender != manager.LocalClientId)
		{
			origin = sender;
			Array.Copy(BitConverter.GetBytes(origin), 0, bytes, 8, 8);
			CustomMessagingManager messaging = manager.CustomMessagingManager;
			System.Collections.Generic.List<ulong> targets = Targets(manager);
			if (messaging != null && targets != null)
			{
				Il2CppStructArray<byte> data = new Il2CppStructArray<byte>(bytes.Length);
				for (int i = 0; i < bytes.Length; i++)
				{
					data[i] = bytes[i];
				}
				foreach (ulong id in targets)
				{
					if (id != sender)
					{
						SendTo(messaging, id, data, bytes.Length);
						relayed++;
					}
				}
			}
		}
		if (origin != manager.LocalClientId)
		{
			if (!remotes.TryGetValue(origin, out Remote remote))
			{
				remote = new Remote();
				remotes[origin] = remote;
				nextScan = 0f;
			}
			if (announced.Add(origin))
			{
				log.Msg($"body sync: player {origin} has the mod - showing their arms, fingers and crouch");
			}
			Read(bytes, remote);
			remote.LastPacket = Time.unscaledTime;
			received++;
		}
	}

	private void FindCharacters()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<PlayerCharacter>());
			int index = 0;
			while (all != null && index < all.Length)
			{
				PlayerCharacter character = all[index]?.TryCast<PlayerCharacter>();
				if ((object)character != null && !(character == null) && !character.IsOwner && remotes.TryGetValue(character.OwnerClientId, out Remote remote) && ((object)remote.Character == null || remote.Character == null || remote.Character.Pointer != character.Pointer))
				{
					remote.Character = character;
					remote.Rig = null;
					remote.HoldKnown = false;
					remote.HasSet = false;
					remote.HiddenWasher.Clear();
					remote.HiddenParts.Clear();
					remote.WasherOff = false;
					remote.HasCurrent = false;
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private static bool Fresh(Rig rig, PlayerCharacter character)
	{
		BaseCharacterVisuals visuals = character.ThirdPersonVisuals;
		if ((object)visuals != null && visuals != null && visuals.Pointer == rig.Visuals)
		{
			return rig.Bones.All((Transform bone) => (object)bone == null || bone != null);
		}
		return false;
	}

	private static Rig? Resolve(PlayerCharacter character)
	{
		BaseCharacterVisuals visuals = character.ThirdPersonVisuals;
		if ((object)visuals == null || visuals == null)
		{
			return null;
		}
		Il2CppArrayBase<Transform> all = visuals.GetComponentsInChildren<Transform>(includeInactive: true);
		Transform skeleton = null;
		Transform anchor = null;
		int index = 0;
		while (all != null && index < all.Length)
		{
			Transform node = all[index];
			if ((object)node != null && !(node == null))
			{
				if ((object)skeleton == null && node.name == "Rig")
				{
					skeleton = node;
				}
				else if ((object)anchor == null && node.name == "EquipmentAnchor")
				{
					anchor = node;
				}
			}
			index++;
		}
		Il2CppArrayBase<Transform> transforms = (skeleton ?? visuals.transform).GetComponentsInChildren<Transform>(includeInactive: true);
		System.Collections.Generic.Dictionary<string, Transform> byName = new System.Collections.Generic.Dictionary<string, Transform>(StringComparer.Ordinal);
		int index2 = 0;
		while (transforms != null && index2 < transforms.Length)
		{
			Transform node2 = transforms[index2];
			if ((object)node2 != null && node2 != null && !byName.ContainsKey(node2.name))
			{
				byName[node2.name] = node2;
			}
			index2++;
		}
		Rig rig = new Rig
		{
			Visuals = visuals.Pointer,
			Anchor = anchor
		};
		for (int slot = 0; slot < Slots.Length; slot++)
		{
			string[] array = (Aliases.TryGetValue(Slots[slot], out string[] list) ? list : new string[1] { Slots[slot] });
			foreach (string name in array)
			{
				if (byName.TryGetValue(name, out var bone))
				{
					rig.Bones[slot] = bone;
					break;
				}
			}
		}
		rig.Head = (byName.TryGetValue("Head", out var head) ? head : null);
		rig.LeftAttachment = (byName.TryGetValue("L_HandAttachment", out var leftAttach) ? leftAttach : null);
		rig.RightAttachment = (byName.TryGetValue("R_HandAttachment", out var rightAttach) ? rightAttach : null);
		rig.BackpackBone = (byName.TryGetValue("Backpack", out var pack) ? pack : null);
		rig.Complete = (object)rig.Bones[0] != null && (object)rig.Head != null;
		if (!rig.Bones.Any((Transform transform) => (object)transform != null))
		{
			return null;
		}
		return rig;
	}

	private void LogSkeleton(PlayerCharacter character)
	{
		try
		{
			Il2CppArrayBase<Transform> transforms = character.ThirdPersonVisuals.GetComponentsInChildren<Transform>(includeInactive: true);
			System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
			int index = 0;
			while (transforms != null && index < transforms.Length && names.Count < 160)
			{
				Transform node = transforms[index];
				if ((object)node != null && node != null)
				{
					names.Add(node.name);
				}
				index++;
			}
			string[] missing = Slots.Where((string _, int slot) => (object)own.Bones[slot] == null).ToArray();
			log.Msg("body sync: third-person skeleton: " + string.Join(", ", names));
			log.Msg($"body sync: {Slots.Length - missing.Length} of {Slots.Length} joints found, head {(((object)own.Head == null) ? "missing" : "found")}" + ((missing.Length != 0) ? ("; missing " + string.Join(", ", missing)) : ""));
		}
		catch
		{
		}
	}

	private void Pose(Rig rig, PlayerCharacter character, PlayerRig vr, Hands hands)
	{
		Transform camera = vr.CameraTransform;
		if ((object)camera == null)
		{
			return;
		}
		Transform root = character.transform;
		Vector3 up = root.up;
		Quaternion facing = Quaternion.LookRotation((Vector3.ProjectOnPlane(camera.forward, up).sqrMagnitude > 0.0001f) ? Vector3.ProjectOnPlane(camera.forward, up) : root.forward, up);
		Vector3 right = facing * Vector3.right;
		Vector3 eye = camera.position;
		Transform head = rig.Head;
		if (vr.TryFootY(out var footY))
		{
			float eyeNow = eye.y - footY;
			float standingNow = eyeNow + vr.CrouchDrop;
			if (PlayerRig.Recenters != recentersSeen)
			{
				recentersSeen = PlayerRig.Recenters;
				standingEye = Mathf.Clamp(standingNow, 1.1f, 2.2f);
				log.Msg($"body sync: standing height reset by the recenter ({standingEye:0.00} m)");
			}
			standingEye = Mathf.Max(standingEye - 0.00013333335f, Mathf.Clamp(standingNow, 1.1f, 2.2f));
			float ratio = eyeNow / standingEye;
			int stance = ((ratio < 0.42f) ? 2 : ((ratio < 0.78f) ? 1 : 0));
			if (ownStance == 1 && stance == 0 && ratio < 0.83f)
			{
				stance = 1;
			}
			if (ownStance == 2 && stance == 1 && ratio < 0.47f)
			{
				stance = 2;
			}
			if (stance != ownStance && stanceLogs++ < 20)
			{
				log.Msg($"body sync: stance {(CharacterStance)(byte)stance} (eye {eyeNow:0.00} m of {standingEye:0.00} m, ratio {ratio:0.00})");
			}
			Stance = stance;
			float now = Time.unscaledTime;
			if (stance != ownStance || now - ownStanceAt > 2f)
			{
				SetStance(character, stance);
				ownStance = stance;
				ownStanceAt = now;
			}
		}
		for (int side = 0; side < 2; side++)
		{
			bool left = side == 0;
			if (!hands.TryGetHand(left, out Transform hand, fingerBuffer) || (object)hand == null)
			{
				vrHandValid[(!left) ? 1u : 0u] = false;
				continue;
			}
			vrHandPosition[(!left) ? 1u : 0u] = hand.position;
			vrHandRotation[(!left) ? 1u : 0u] = hand.rotation;
			vrHandValid[(!left) ? 1u : 0u] = true;
			Transform upper = rig.Bones[ArmSlots[side, 0]];
			Transform lower = rig.Bones[ArmSlots[side, 1]];
			Transform end = rig.Bones[ArmSlots[side, 2]];
			if ((object)upper == null || (object)lower == null || (object)end == null)
			{
				continue;
			}
			Vector3 target = (((object)head != null) ? (head.position + up * 0.1f) : (upper.position + up * 0.25f)) + (hand.position - eye);
			Vector3 outward = (left ? (-right) : right);
			Vector3 forearm = Forearm(vr, left);
			Vector3 hint = ((forearm.sqrMagnitude > 0.5f) ? (target - forearm * 0.3f - up * 0.12f + outward * 0.12f) : ((upper.position + target) * 0.5f - up * 0.35f + outward * 0.2f - facing * Vector3.forward * 0.2f));
			TwoBone(upper, lower, end, target, hint);
			end.rotation = hand.rotation;
			foreach (var item in fingerBuffer)
			{
				string name = item.Name;
				Quaternion local = item.Local;
				int slot = Array.IndexOf(Slots, name);
				if (slot >= 0)
				{
					Transform finger = rig.Bones[slot];
					if ((object)finger != null && finger != null)
					{
						finger.localRotation = local;
					}
				}
			}
		}
	}

	private int WriteHand(int at, Vector3 position, Quaternion rotation, Transform root)
	{
		int side = ((vrHandValid[1] && (!vrHandValid[0] || (position - vrHandPosition[1]).sqrMagnitude < (position - vrHandPosition[0]).sqrMagnitude)) ? 1 : 0);
		if (!vrHandValid[side])
		{
			buffer[at++] = 2;
			return WritePose(at, root.InverseTransformPoint(position), Quaternion.Inverse(root.rotation) * rotation);
		}
		buffer[at++] = (byte)side;
		Quaternion inverse = Quaternion.Inverse(vrHandRotation[side]);
		Vector3 offset = inverse * (position - vrHandPosition[side]);
		if (offset.magnitude > 0.45f)
		{
			offset = offset.normalized * 0.45f;
		}
		return WritePose(at, offset, inverse * rotation);
	}

	private int WriteHandWorld(int at, Vector3 position, Quaternion rotation)
	{
		buffer[at++] = 3;
		return WriteWorld(at, position, rotation);
	}

	private int WriteWorld(int at, Vector3 position, Quaternion rotation)
	{
		BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 4), position.x);
		BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 4, 4), position.y);
		BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 8, 4), position.z);
		at += 12;
		at = Short(at, rotation.x * 32767f);
		at = Short(at, rotation.y * 32767f);
		at = Short(at, rotation.z * 32767f);
		return Short(at, rotation.w * 32767f);
	}

	private static int ReadWorld(byte[] bytes, int at, out Vector3 position, out Quaternion rotation)
	{
		position = new Vector3(BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8));
		rotation = Normalised(new Quaternion(ReadShort(bytes, at + 12) / 32767f, ReadShort(bytes, at + 14) / 32767f, ReadShort(bytes, at + 16) / 32767f, ReadShort(bytes, at + 18) / 32767f));
		return at + 20;
	}

	private static int ReadHand(byte[] bytes, int at, PoseTrack track, float now)
	{
		byte side = bytes[at];
		Vector3 position;
		Quaternion rotation;
		if (side == 3)
		{
			if (bytes.Length < at + 21)
			{
				return bytes.Length;
			}
			at = ReadWorld(bytes, at + 1, out position, out rotation);
		}
		else
		{
			if (bytes.Length < at + 15)
			{
				return bytes.Length;
			}
			at = ReadPose(bytes, at + 1, out position, out rotation);
		}
		if (side != track.Side)
		{
			track.Reset();
			track.Side = side;
		}
		track.Push(position, rotation, now);
		return at;
	}

	private static void OnHand(Rig rig, Transform root, PoseTrack track, Transform target)
	{
		track.Sample(Time.unscaledTime, out var position, out var rotation);
		if (track.Side == 3)
		{
			target.SetPositionAndRotation(position, rotation);
			return;
		}
		Transform hand = track.Side switch
		{
			0 => rig.Bones[LeftHandSlot], 
			1 => rig.Bones[RightHandSlot], 
			_ => null, 
		};
		if ((object)hand == null || hand == null)
		{
			target.SetPositionAndRotation(root.TransformPoint(position), root.rotation * rotation);
		}
		else
		{
			target.SetPositionAndRotation(hand.position + hand.rotation * position, hand.rotation * rotation);
		}
	}

	private Vector3 Forearm(PlayerRig vr, bool left)
	{
		Controllers c = controllers;
		if (c == null)
		{
			return Vector3.zero;
		}
		HandInput hand = (left ? c.Left : c.Right);
		if (!hand.Tracked)
		{
			return Vector3.zero;
		}
		return vr.TrackingToWorldRotation * (hand.AimTracked ? hand.AimRotation : hand.GripRotation) * Vector3.forward;
	}

	private static void SetStance(PlayerCharacter character, int stance)
	{
		try
		{
			BaseCharacterVisuals visuals = character.ThirdPersonVisuals;
			if ((object)visuals != null && !(visuals == null))
			{
				visuals.OnCharacterStanceChanged(character.CharacterController, (CharacterStance)stance);
			}
		}
		catch
		{
		}
	}

	private static void AlwaysAnimate(PlayerCharacter character)
	{
		try
		{
			Il2CppArrayBase<Animator> animators = character.ThirdPersonVisuals.GetComponentsInChildren<Animator>(includeInactive: true);
			int index = 0;
			while (animators != null && index < animators.Length)
			{
				Animator animator = animators[index];
				if ((object)animator != null && animator != null)
				{
					animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private static void ShowProps(Remote remote, Rig rig)
	{
		Transform root = remote.Character.transform;
		Transform back = rig.BackpackBone;
		if ((object)back != null && back != null)
		{
			Vector3 scale = (remote.CaseOut ? Vector3.zero : Vector3.one);
			if (back.localScale != scale)
			{
				back.localScale = scale;
			}
		}
		if (remote.CaseOut)
		{
			EnsureCase(remote);
			GameObject prop = remote.CaseProp;
			if ((object)prop != null && prop != null)
			{
				Props.SetActive(prop, active: true);
				OnHand(rig, root, remote.CaseTrack, prop.transform);
				instance?.ShowCaseItems(remote, prop.transform, root);
			}
		}
		else
		{
			Props.SetActive(remote.CaseProp, active: false);
		}
		if (remote.ClipOut)
		{
			if ((object)remote.ClipProp == null || remote.ClipProp == null)
			{
				remote.ClipProp = new GameObject("PowerWashVR Remote Clipboard");
				Props.Primitive(PrimitiveType.Cube, "Board", remote.ClipProp.transform, Props.Lit(new Color(0.55f, 0.38f, 0.2f))).transform.localScale = new Vector3(0.3f, 0.4f, 0.008f);
				GameObject gameObject = Props.Primitive(PrimitiveType.Cube, "Paper", remote.ClipProp.transform, Props.Lit(new Color(0.95f, 0.95f, 0.92f)));
				gameObject.transform.localScale = new Vector3(0.25800002f, 0.32000002f, 0.002f);
				gameObject.transform.localPosition = new Vector3(0f, -0.01f, -0.005f);
				GameObject gameObject2 = Props.Primitive(PrimitiveType.Cube, "Clip", remote.ClipProp.transform, Props.Lit(new Color(0.75f, 0.76f, 0.8f)));
				gameObject2.transform.localScale = new Vector3(0.120000005f, 0.035f, 0.02f);
				gameObject2.transform.localPosition = new Vector3(0f, 0.19f, -0.006f);
			}
			Props.SetActive(remote.ClipProp, active: true);
			OnHand(rig, root, remote.ClipTrack, remote.ClipProp.transform);
		}
		else
		{
			Props.SetActive(remote.ClipProp, active: false);
		}
		instance?.ShowNozzle(remote, root);
		instance?.ShowThrown(remote);
		instance?.ShowItems(remote, rig, root);
	}

	private void ShowItems(Remote remote, Rig rig, Transform root)
	{
		ItemView[] items = remote.Items;
		foreach (ItemView view in items)
		{
			if (!view.Seen)
			{
				if ((object)view.Holder != null && view.Holder != null && view.Holder.gameObject.activeSelf)
				{
					view.Holder.gameObject.SetActive(value: false);
				}
				continue;
			}
			if ((object)view.Holder == null || view.Holder == null)
			{
				view.Holder = new GameObject("PowerWashVR Remote Held Item").transform;
				view.Model = false;
			}
			if (!view.Holder.gameObject.activeSelf)
			{
				view.Holder.gameObject.SetActive(value: true);
			}
			if (!view.Model)
			{
				for (int child = view.Holder.childCount - 1; child >= 0; child--)
				{
					UnityEngine.Object.Destroy(view.Holder.GetChild(child).gameObject);
				}
				BaseEquipmentData data = Equipment(view.Id);
				if ((object)data != null)
				{
					if (models == null)
					{
						models = new NozzleModels(log, 1.5f);
					}
					GameObject template = models.Get(data);
					if ((object)template != null)
					{
						GameObject gameObject = UnityEngine.Object.Instantiate(template, view.Holder, worldPositionStays: false);
						gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
						gameObject.SetActive(value: true);
						view.Model = true;
					}
				}
			}
			OnHand(rig, root, view.Track, view.Holder);
		}
	}

	private static void HideItems(Remote remote)
	{
		ItemView[] items = remote.Items;
		foreach (ItemView view in items)
		{
			view.Seen = false;
			if ((object)view.Holder != null && view.Holder != null)
			{
				view.Holder.gameObject.SetActive(value: false);
			}
		}
	}

	private void ShowThrown(Remote remote)
	{
		foreach (var (id, thrown) in remote.Thrown)
		{
			if (!thrown.Seen)
			{
				if ((object)thrown.Holder != null && thrown.Holder != null && thrown.Holder.gameObject.activeSelf)
				{
					thrown.Holder.gameObject.SetActive(value: false);
				}
				continue;
			}
			if ((object)thrown.Holder == null || thrown.Holder == null)
			{
				thrown.Holder = new GameObject("PowerWashVR Remote Thrown Nozzle").transform;
				thrown.Model = false;
			}
			if (!thrown.Holder.gameObject.activeSelf)
			{
				thrown.Holder.gameObject.SetActive(value: true);
			}
			if (!thrown.Model)
			{
				BaseEquipmentData data = Equipment(id);
				if ((object)data != null)
				{
					if (nozzleModels == null)
					{
						nozzleModels = new NozzleModels(log);
					}
					if (models == null)
					{
						models = new NozzleModels(log, 1.5f);
					}
					GameObject template = (((object)data.TryCast<NozzleData>() != null) ? nozzleModels.Get(data) : models.Get(data));
					if ((object)template != null)
					{
						for (int child = thrown.Holder.childCount - 1; child >= 0; child--)
						{
							UnityEngine.Object.Destroy(thrown.Holder.GetChild(child).gameObject);
						}
						GameObject gameObject = UnityEngine.Object.Instantiate(template, thrown.Holder, worldPositionStays: false);
						gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
						gameObject.SetActive(value: true);
						thrown.Model = true;
					}
				}
			}
			if (!thrown.Logged)
			{
				thrown.Logged = true;
				log.Msg($"body sync: showing a thrown nozzle (nozzle {id})");
			}
			thrown.Track.Sample(Time.unscaledTime, out var position, out var rotation);
			thrown.Holder.SetPositionAndRotation(position, rotation);
		}
	}

	private static void HideThrown(Remote remote)
	{
		foreach (ThrownNozzle thrown in remote.Thrown.Values)
		{
			thrown.Seen = false;
			if ((object)thrown.Holder != null && thrown.Holder != null && thrown.Holder.gameObject.activeSelf)
			{
				thrown.Holder.gameObject.SetActive(value: false);
			}
		}
	}

	private void ShowNozzle(Remote remote, Transform root)
	{
		if (!remote.NozzleOut)
		{
			if ((object)remote.NozzleHolder != null && remote.NozzleHolder != null && remote.NozzleHolder.gameObject.activeSelf)
			{
				remote.NozzleHolder.gameObject.SetActive(value: false);
			}
			return;
		}
		if ((object)remote.NozzleHolder == null || remote.NozzleHolder == null)
		{
			remote.NozzleHolder = new GameObject("PowerWashVR Remote Nozzle").transform;
			remote.NozzleShown = -2;
		}
		if (!remote.NozzleHolder.gameObject.activeSelf)
		{
			remote.NozzleHolder.gameObject.SetActive(value: true);
		}
		if (remote.NozzleId != remote.NozzleShown)
		{
			remote.NozzleShown = remote.NozzleId;
			remote.NozzleModel = false;
			for (int child = remote.NozzleHolder.childCount - 1; child >= 0; child--)
			{
				UnityEngine.Object.Destroy(remote.NozzleHolder.GetChild(child).gameObject);
			}
		}
		if (!remote.NozzleModel)
		{
			BaseEquipmentData data = Equipment(remote.NozzleId);
			if ((object)data != null)
			{
				if (nozzleModels == null)
				{
					nozzleModels = new NozzleModels(log);
				}
				GameObject template = nozzleModels.Get(data);
				if ((object)template != null)
				{
					for (int child2 = remote.NozzleHolder.childCount - 1; child2 >= 0; child2--)
					{
						UnityEngine.Object.Destroy(remote.NozzleHolder.GetChild(child2).gameObject);
					}
					GameObject gameObject = UnityEngine.Object.Instantiate(template, remote.NozzleHolder, worldPositionStays: false);
					gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
					gameObject.SetActive(value: true);
					remote.NozzleModel = true;
				}
			}
		}
		if (!remote.NozzleLogged)
		{
			remote.NozzleLogged = true;
			log.Msg($"body sync: showing a player's belt nozzle in their hand (nozzle {remote.NozzleId}, {(remote.NozzleModel ? "game model" : (((object)Equipment(remote.NozzleId) == null) ? "equipment unknown, token" : "token while the model loads"))})");
		}
		OnHand(remote.Rig, root, remote.NozzleTrack, remote.NozzleHolder);
	}

	private static void EnsureCase(Remote remote)
	{
		try
		{
			Renderer source = remote.Character.ThirdPersonVisuals?.m_backpackOutfitRenderer;
			Mesh mesh = null;
			if ((object)source != null && source != null)
			{
				mesh = source.TryCast<SkinnedMeshRenderer>()?.sharedMesh ?? source.GetComponent<MeshFilter>()?.sharedMesh;
			}
			IntPtr pointer = (((object)mesh == null || mesh == null) ? new IntPtr(-1) : mesh.Pointer);
			if ((object)remote.CaseProp == null || !(remote.CaseProp != null) || !(remote.CaseMesh == pointer))
			{
				if ((object)remote.CaseProp != null && remote.CaseProp != null)
				{
					UnityEngine.Object.Destroy(remote.CaseProp);
				}
				remote.CaseMesh = pointer;
				remote.CaseProp = new GameObject("PowerWashVR Remote Case");
				if ((object)mesh != null && mesh != null && (object)source != null)
				{
					GameObject gameObject = new GameObject("Case");
					gameObject.transform.SetParent(remote.CaseProp.transform, worldPositionStays: false);
					gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
					MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
					Backpack.CopyLook(source, renderer);
					gameObject.transform.localScale = Vector3.one * 0.55f;
					gameObject.transform.localPosition = -mesh.bounds.center * 0.55f;
				}
				else
				{
					Props.Primitive(PrimitiveType.Cube, "Case", remote.CaseProp.transform, Props.Lit(new Color(0.75f, 0.45f, 0.1f))).transform.localScale = new Vector3(0.3f, 0.22f, 0.1f);
				}
			}
		}
		catch
		{
		}
	}

	private static int Index(string slot)
	{
		return Array.IndexOf(Slots, slot);
	}

	private static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
	{
		Vector3 aPos = a.position;
		Vector3 bPos = b.position;
		Vector3 cPos = c.position;
		float lab = (bPos - aPos).magnitude;
		float lcb = (cPos - bPos).magnitude;
		if (lab < 0.0001f || lcb < 0.0001f)
		{
			return;
		}
		Vector3 toTarget = target - aPos;
		float lat = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(lab - lcb) + 0.001f, (lab + lcb) * 0.999f);
		Vector3 lhs = (aPos - bPos) / lab;
		Vector3 bc = (cPos - bPos) / lcb;
		float current = Mathf.Acos(Mathf.Clamp(Vector3.Dot(lhs, bc), -1f, 1f));
		float wanted = Mathf.Acos(Mathf.Clamp((lab * lab + lcb * lcb - lat * lat) / (2f * lab * lcb), -1f, 1f));
		Vector3 axis = Vector3.Cross(lhs, bc);
		if (axis.sqrMagnitude < 1E-08f)
		{
			axis = Vector3.Cross(toTarget, hint - aPos);
		}
		if (!(axis.sqrMagnitude < 1E-08f))
		{
			b.rotation = Quaternion.AngleAxis((wanted - current) * Mathf.Rad2Deg, axis.normalized) * b.rotation;
			Vector3 reach = c.position - aPos;
			if (reach.sqrMagnitude > 1E-08f && toTarget.sqrMagnitude > 1E-08f)
			{
				a.rotation = Quaternion.FromToRotation(reach, toTarget) * a.rotation;
			}
			Vector3 line = toTarget.normalized;
			Vector3 elbow = Vector3.ProjectOnPlane(b.position - aPos, line);
			Vector3 towards = Vector3.ProjectOnPlane(hint - aPos, line);
			if (elbow.sqrMagnitude > 1E-08f && towards.sqrMagnitude > 1E-08f)
			{
				a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, towards, line), line) * a.rotation;
			}
		}
	}

	private static Transform? HeldItem(PlayerCharacter character, Rig rig, out ulong id, out bool right)
	{
		id = 0uL;
		right = false;
		try
		{
			PlayerInteractionManager manager = character.InteractionManager;
			MovableItemBase item = (((object)manager == null || manager == null) ? null : manager.GetHeldItem());
			if ((object)item == null || item == null)
			{
				return null;
			}
			NetworkObject network = item.NetworkObject;
			if ((object)network == null || network == null)
			{
				return null;
			}
			id = network.NetworkObjectId;
			Transform left = rig.Bones[LeftHandSlot];
			Transform rightHand = rig.Bones[RightHandSlot];
			if ((object)left == null || left == null || (object)rightHand == null || rightHand == null)
			{
				return null;
			}
			Vector3 place = item.transform.position;
			right = (place - rightHand.position).sqrMagnitude < (place - left.position).sqrMagnitude;
			return item.transform;
		}
		catch
		{
			return null;
		}
	}

	private int Write(Rig rig, ulong origin, PlayerCharacter character)
	{
		Transform root = character.transform;
		Transform held = backpack?.HeldCase;
		bool clip = Clipboard.Held;
		int at = 0;
		buffer[at++] = 80;
		buffer[at++] = 87;
		buffer[at++] = 8;
		int nozzleId = belt?.HeldId ?? (-1);
		Transform nozzle = belt?.HeldToken;
		if ((object)nozzle == null || nozzle == null)
		{
			nozzle = null;
		}
		if ((object)nozzle != null && !nozzleSentLogged)
		{
			nozzleSentLogged = true;
			log.Msg($"body sync: sending the belt nozzle in hand (id {nozzleId})");
		}
		belt?.Thrown(thrownOut);
		if (belt == null)
		{
			thrownOut.Clear();
		}
		backpack?.Thrown(thrownOut);
		Transform grabbed = HeldItem(character, rig, out var grabbedId, out var grabbedRight);
		buffer[at++] = (byte)((WasherLeft ? 1u : 0u) | (uint)(((object)held != null) ? 2 : 0) | (uint)(clip ? 4 : 0) | (uint)(((object)nozzle != null) ? 8 : 0) | (uint)(WasherHidden ? 16 : 0) | (uint)((thrownOut.Count > 0) ? 32 : 0) | (uint)(((object)grabbed != null) ? 64 : 0) | (uint)((WasherAway && PhysicalWasher.Instance != null) ? 128 : 0));
		buffer[at++] = (byte)Stance;
		backpack?.HeldItems(itemsOut);
		if (backpack == null)
		{
			itemsOut.Clear();
		}
		Transform second = belt?.SecondToken;
		if ((object)second != null && second != null && itemsOut.Count < 2)
		{
			itemsOut.Add((belt.SecondId, second));
		}
		buffer[at++] = ((itemsOut.Count > 0) ? ((byte)1) : ((byte)0));
		at = 8;
		BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 8), origin);
		at += 8;
		ulong mask = 0uL;
		for (int slot = 0; slot < Slots.Length; slot++)
		{
			if (Synced(slot))
			{
				Transform bone = rig.Bones[slot];
				if ((object)bone != null && bone != null)
				{
					mask |= (ulong)(1L << slot);
				}
			}
		}
		BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 8), mask);
		at += 8;
		Transform hips = rig.Bones[0];
		Vector3 hipsPosition = (((object)hips != null && hips != null) ? hips.localPosition : Vector3.zero);
		at = Short(at, hipsPosition.x * 1000f);
		at = Short(at, hipsPosition.y * 1000f);
		at = Short(at, hipsPosition.z * 1000f);
		for (int i = 0; i < Slots.Length; i++)
		{
			if ((mask & (ulong)(1L << i)) != 0L)
			{
				Quaternion q = rig.Bones[i].localRotation;
				at = Short(at, q.x * 32767f);
				at = Short(at, q.y * 32767f);
				at = Short(at, q.z * 32767f);
				at = Short(at, q.w * 32767f);
			}
		}
		if ((object)held != null)
		{
			at = (backpack.Placed ? WriteHandWorld(at, held.position, held.rotation) : WriteHand(at, held.position, held.rotation, root));
			BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 4), backpack.ExtensionId);
			BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 4, 4), backpack.SoapId);
			at += 8;
		}
		if (clip)
		{
			at = WriteHand(at, Clipboard.BoardPosition, Clipboard.BoardRotation, root);
		}
		if ((object)nozzle != null)
		{
			BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 4), nozzleId);
			at += 4;
			at = WriteHand(at, nozzle.position, nozzle.rotation, root);
		}
		if (thrownOut.Count > 0)
		{
			buffer[at++] = (byte)thrownOut.Count;
			foreach (var (id, transform) in thrownOut)
			{
				BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 4), id);
				Vector3 p = transform.position;
				BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 4, 4), p.x);
				BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 8, 4), p.y);
				BitConverter.TryWriteBytes(new Span<byte>(buffer, at + 12, 4), p.z);
				at += 16;
				Quaternion q2 = transform.rotation;
				at = Short(at, q2.x * 32767f);
				at = Short(at, q2.y * 32767f);
				at = Short(at, q2.z * 32767f);
				at = Short(at, q2.w * 32767f);
			}
		}
		if ((object)grabbed != null)
		{
			BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 8), grabbedId);
			at += 8;
			at = WriteHand(at, grabbed.position, grabbed.rotation, root);
			grabbedRight = buffer[at - 15] == 1;
			if (!grabLogged)
			{
				grabLogged = true;
				log.Msg($"body sync: sending a held object (\"{grabbed.name}\", {(grabbedRight ? "right" : "left")} hand)");
			}
		}
		if (WasherAway)
		{
			PhysicalWasher physical = PhysicalWasher.Instance;
			if (physical != null)
			{
				at = WriteWorld(at, physical.Position, physical.Rotation);
			}
		}
		if (itemsOut.Count > 0)
		{
			buffer[at++] = (byte)itemsOut.Count;
			foreach (var (id2, item) in itemsOut)
			{
				BitConverter.TryWriteBytes(new Span<byte>(buffer, at, 4), id2);
				at = WriteHand(at + 4, item.position, item.rotation, root);
			}
		}
		return at;
	}

	private static bool Synced(int slot)
	{
		string name = Slots[slot];
		if (slot != 0 && !name.EndsWith("Leg", StringComparison.Ordinal))
		{
			return !name.EndsWith("Foot", StringComparison.Ordinal);
		}
		return false;
	}

	private int WritePose(int at, Vector3 position, Quaternion rotation)
	{
		at = Short(at, position.x * 1000f);
		at = Short(at, position.y * 1000f);
		at = Short(at, position.z * 1000f);
		at = Short(at, rotation.x * 32767f);
		at = Short(at, rotation.y * 32767f);
		at = Short(at, rotation.z * 32767f);
		return Short(at, rotation.w * 32767f);
	}

	private static int ReadPose(byte[] bytes, int at, out Vector3 position, out Quaternion rotation)
	{
		position = new Vector3(ReadShort(bytes, at), ReadShort(bytes, at + 2), ReadShort(bytes, at + 4)) / 1000f;
		rotation = Normalised(new Quaternion(ReadShort(bytes, at + 6) / 32767f, ReadShort(bytes, at + 8) / 32767f, ReadShort(bytes, at + 10) / 32767f, ReadShort(bytes, at + 12) / 32767f));
		return at + 14;
	}

	private static Quaternion Normalised(Quaternion q)
	{
		float length = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
		if (!(length > 0.0001f))
		{
			return Quaternion.identity;
		}
		return new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length);
	}

	private int Short(int at, float value)
	{
		short v = (short)Mathf.Clamp(Mathf.Round(value), -32768f, 32767f);
		buffer[at] = (byte)(v & 0xFF);
		buffer[at + 1] = (byte)((v >> 8) & 0xFF);
		return at + 2;
	}

	private static float ReadShort(byte[] bytes, int at)
	{
		return (short)(bytes[at] | (bytes[at + 1] << 8));
	}

	private static void Read(byte[] bytes, Remote remote)
	{
		remote.WasherLeft = (bytes[3] & 1) != 0;
		remote.WasherHidden = (bytes[3] & 0x10) != 0;
		bool caseOut = (bytes[3] & 2) != 0;
		bool clipOut = (bytes[3] & 4) != 0;
		remote.Stance = Mathf.Clamp(bytes[4], 0, 2);
		ulong mask = BitConverter.ToUInt64(bytes, 16);
		int at = 24;
		if (bytes.Length < at + 6)
		{
			return;
		}
		remote.HipsTarget = new Vector3(ReadShort(bytes, at), ReadShort(bytes, at + 2), ReadShort(bytes, at + 4)) / 1000f;
		at += 6;
		for (int slot = 0; slot < Slots.Length; slot++)
		{
			if ((mask & (ulong)(1L << slot)) != 0L)
			{
				if (bytes.Length < at + 8)
				{
					mask &= (ulong)(~(1L << slot));
					continue;
				}
				Quaternion q = new Quaternion(ReadShort(bytes, at) / 32767f, ReadShort(bytes, at + 2) / 32767f, ReadShort(bytes, at + 4) / 32767f, ReadShort(bytes, at + 6) / 32767f);
				at += 8;
				float length = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
				remote.Target[slot] = ((length > 0.0001f) ? new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length) : Quaternion.identity);
			}
		}
		remote.Mask = mask;
		float now = Time.unscaledTime;
		remote.CaseOut = caseOut && bytes.Length > at && bytes.Length >= at + ((bytes[at] == 3) ? 21 : 15) + 8;
		if (remote.CaseOut)
		{
			at = ReadHand(bytes, at, remote.CaseTrack, now);
			remote.ExtensionId = BitConverter.ToInt32(bytes, at);
			remote.SoapId = BitConverter.ToInt32(bytes, at + 4);
			at += 8;
		}
		else
		{
			remote.CaseTrack.Reset();
		}
		remote.ClipOut = clipOut && bytes.Length >= at + 15;
		if (remote.ClipOut)
		{
			at = ReadHand(bytes, at, remote.ClipTrack, now);
		}
		else
		{
			remote.ClipTrack.Reset();
		}
		if ((bytes[3] & 8) != 0 && bytes.Length >= at + 4 + 15)
		{
			int id = BitConverter.ToInt32(bytes, at);
			if (id != remote.NozzleId)
			{
				remote.NozzleTrack.Reset();
			}
			at = ReadHand(bytes, at + 4, remote.NozzleTrack, now);
			remote.NozzleId = id;
			remote.NozzleOut = true;
		}
		else
		{
			remote.NozzleId = -1;
			remote.NozzleOut = false;
			remote.NozzleTrack.Reset();
		}
		foreach (ThrownNozzle value in remote.Thrown.Values)
		{
			value.Seen = false;
		}
		if ((bytes[3] & 0x20) != 0 && bytes.Length > at)
		{
			byte count = bytes[at++];
			for (int index = 0; index < count; index++)
			{
				if (bytes.Length < at + 24)
				{
					break;
				}
				int id2 = BitConverter.ToInt32(bytes, at);
				Vector3 position = new Vector3(BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8), BitConverter.ToSingle(bytes, at + 12));
				Quaternion rotation = Normalised(new Quaternion(ReadShort(bytes, at + 16) / 32767f, ReadShort(bytes, at + 18) / 32767f, ReadShort(bytes, at + 20) / 32767f, ReadShort(bytes, at + 22) / 32767f));
				at += 24;
				if (!remote.Thrown.TryGetValue(id2, out ThrownNozzle thrown))
				{
					thrown = new ThrownNozzle();
					remote.Thrown[id2] = thrown;
				}
				thrown.Seen = true;
				thrown.Track.Push(position, rotation, now);
			}
		}
		foreach (ThrownNozzle thrown2 in remote.Thrown.Values)
		{
			if (!thrown2.Seen)
			{
				thrown2.Track.Reset();
			}
		}
		if ((bytes[3] & 0x40) != 0 && bytes.Length >= at + 8 + 15)
		{
			ulong id3 = BitConverter.ToUInt64(bytes, at);
			if (id3 != remote.GrabId || !remote.Grabbing)
			{
				remote.GrabTrack.Reset();
				remote.GrabItem = null;
			}
			at = ReadHand(bytes, at + 8, remote.GrabTrack, now);
			remote.GrabRight = remote.GrabTrack.Side == 1;
			remote.GrabId = id3;
			remote.Grabbing = true;
		}
		else
		{
			remote.Grabbing = false;
			remote.GrabItem = null;
			remote.GrabTrack.Reset();
		}
		if ((bytes[3] & 0x80) != 0 && bytes.Length >= at + 20)
		{
			at = ReadWorld(bytes, at, out var awayPosition, out var awayRotation);
			if (!remote.WasherAway)
			{
				remote.AwayTrack.Reset();
			}
			remote.WasherAway = true;
			remote.AwayTrack.Push(awayPosition, awayRotation, now);
		}
		else
		{
			remote.WasherAway = false;
			remote.AwayTrack.Reset();
		}
		ItemView[] items = remote.Items;
		for (int i = 0; i < items.Length; i++)
		{
			items[i].Seen = false;
		}
		if ((bytes[5] & 1) == 0 || bytes.Length <= at)
		{
			return;
		}
		int count2 = Math.Min(bytes[at++], remote.Items.Length);
		for (int j = 0; j < count2; j++)
		{
			if (bytes.Length < at + 4 + 15)
			{
				break;
			}
			int id4 = BitConverter.ToInt32(bytes, at);
			ItemView view = remote.Items[j];
			if (view.Id != id4)
			{
				view.Id = id4;
				view.Model = false;
				view.Track.Reset();
			}
			at = ReadHand(bytes, at + 4, view.Track, now);
			view.Seen = true;
		}
	}

	private void PlaceGrabbed(Remote remote, Rig rig)
	{
		if (!remote.Grabbing)
		{
			return;
		}
		Transform hand = rig.Bones[remote.GrabRight ? RightHandSlot : LeftHandSlot];
		if ((object)hand == null || hand == null)
		{
			return;
		}
		if ((object)remote.GrabItem == null || remote.GrabItem == null)
		{
			remote.GrabItem = null;
			if (Time.unscaledTime < remote.NextGrabLook)
			{
				return;
			}
			remote.NextGrabLook = Time.unscaledTime + 0.25f;
			Il2CppSystem.Collections.Generic.Dictionary<ulong, NetworkObject> spawned = Manager()?.SpawnManager?.SpawnedObjects;
			if (spawned == null || !spawned.TryGetValue(remote.GrabId, out var network) || (object)network == null || network == null)
			{
				return;
			}
			remote.GrabItem = network.transform;
			if (grabShownLogs++ < 5)
			{
				log.Msg($"body sync: holding \"{network.name}\" in a player's {(remote.GrabRight ? "right" : "left")} hand");
			}
		}
		// The object is the game's own networked one, and the game works
		// with its pose: a host checks a joining player's placement against
		// its own copy, and refused every one while that copy was left on the
		// hand (the joiner could pick up but never put down). So the move is
		// only for drawing: the game's pose is kept and put back afterwards.
		Transform item = remote.GrabItem;
		if (!restoreFailed && restoreRoutine == null)
		{
			try
			{
				restoreRoutine = MelonCoroutines.Start(AfterRender());
				log.Msg("body sync: held objects are put back after drawing (ladder fix test build)");
			}
			catch (Exception exception)
			{
				restoreFailed = true;
				log.Warning("body sync: no end-of-frame hook (" + exception.GetType().Name + "); held objects stay where the game has them");
			}
		}
		// Without a way to put it back, the object is not moved at all.
		if (restoreRoutine == null)
		{
			return;
		}
		item.GetPositionAndRotation(out var position, out var rotation);
		// Still where this mod left it (nothing put it back, and the game has
		// not moved it since): the pose kept earlier is still the game's.
		bool stale = (object)remote.GrabMoved != null && remote.GrabMoved == item && position == remote.GrabSetPosition && rotation == remote.GrabSetRotation;
		if (!stale)
		{
			remote.GrabHomePosition = position;
			remote.GrabHomeRotation = rotation;
		}
		OnHand(rig, remote.Character.transform, remote.GrabTrack, item);
		item.GetPositionAndRotation(out remote.GrabSetPosition, out remote.GrabSetRotation);
		remote.GrabMoved = item;
	}

	private object restoreRoutine;

	private bool restoreFailed;

	// After everything has been drawn: held objects go back to where the game
	// had them, before its next update or network message reads their pose.
	private System.Collections.IEnumerator AfterRender()
	{
		WaitForEndOfFrame wait = new WaitForEndOfFrame();
		while (true)
		{
			yield return wait;
			try
			{
				RestoreGrabbed();
			}
			catch
			{
				// Next frame.
			}
		}
	}

	private void RestoreGrabbed()
	{
		foreach (var (_, remote) in remotes)
		{
			Transform item = remote.GrabMoved;
			if ((object)item == null)
			{
				continue;
			}
			remote.GrabMoved = null;
			if (item == null)
			{
				continue;
			}
			// Only if it is still where this mod put it: anything that moved
			// it since knows better.
			item.GetPositionAndRotation(out var position, out var rotation);
			if (position == remote.GrabSetPosition && rotation == remote.GrabSetRotation)
			{
				item.SetPositionAndRotation(remote.GrabHomePosition, remote.GrabHomeRotation);
			}
		}
	}
}
