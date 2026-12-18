using System;
using System.Collections.Generic;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using PowerWashVR.Input;
using PowerWashVR.OpenXR;
using UnityEngine;
using UnityEngine.Rendering;

namespace PowerWashVR.Game;

internal sealed class Hands
{
	private enum Phase
	{
		Searching,
		Capturing,
		Frozen,
		Failed
	}

	private sealed class Bone
	{
		internal Transform Source;

		internal Transform Proxy;

		internal Quaternion Closed;

		internal Quaternion Open;

		internal int Group;

		internal Vector3 Axis;

		internal int Depth;

		internal Quaternion BindMesh = Quaternion.identity;

		internal bool HasBindMesh;
	}

	private sealed class Side
	{
		internal string Name = "";

		internal Transform Hand;

		internal bool HasBind;

		internal Vector3 BindPosition;

		internal Quaternion BindRotation = Quaternion.identity;

		internal Vector3 HandScale = Vector3.one;

		internal GameObject Root;

		internal Transform ProxyHand;

		internal Transform Collapsed;

		internal readonly Dictionary<IntPtr, Transform> Proxies = new Dictionary<IntPtr, Transform>();

		internal readonly List<Bone> Fingers = new List<Bone>();

		internal readonly List<SkinnedMeshRenderer> Copies = new List<SkinnedMeshRenderer>();

		internal float Visible = 1f;

		internal readonly List<IntPtr> CopiedMesh = new List<IntPtr>();
	}

	private sealed class BindPose
	{
		internal Vector3[] Position = Array.Empty<Vector3>();

		internal Quaternion[] Rotation = Array.Empty<Quaternion>();
	}

	private const float CollapsedScale = 0.0001f;

	private readonly MelonLogger.Instance log;

	private Phase phase;

	private float nextSearch;

	private float nextCheck;

	private IntPtr pivotPointer;

	private int failures;

	private readonly List<SkinnedMeshRenderer> sources = new List<SkinnedMeshRenderer>();

	private readonly List<Animator> animators = new List<Animator>();

	private Side? washer;

	private Side? free;

	private Quaternion mirrorFix = Quaternion.identity;

	private bool mirrorFromBind;

	private float captureStart;

	private int stableFrames;

	private Vector3 lastRelPosition;

	private Quaternion lastRelRotation = Quaternion.identity;

	private Side? holder;

	private Side? other;

	private bool capturedLeftHanded;

	private Vector3 washerRelPosition;

	private Quaternion washerRelRotation = Quaternion.identity;

	private Vector3 washerGripRelPosition;

	private Quaternion washerGripRelRotation = Quaternion.identity;

	private bool gripRelKnown;

	private readonly float[] curl = new float[5];

	private readonly float[] curlTarget = new float[5];

	internal bool FreeHolding;

	internal bool FreeHidden;

	internal bool WasherFree;

	internal bool WasherHidden;

	internal bool WasherHandHolding;

	private bool washerWasFree;

	private readonly float[] washerCurl = new float[5];

	private const float FadeTime = 0.15f;

	private Transform? thumbTip;

	private Transform? indexTip;

	private bool builtLeftHanded;

	private int emptySearches;

	private int noPivotLogs;

	private int searchLogs;

	private int phaseLogs;

	private float nextNoPivotLog;

	private float nextPhaseLog;

	private Transform? savePivot;

	private Vector3 rawRelPosition;

	private Quaternion rawRelRotation = Quaternion.identity;

	private bool rawRelKnown;

	private int swapLogs;

	private static readonly float[] tracked = new float[5];

	private bool skeletonLogged;

	internal bool HasPinch { get; private set; }

	internal Vector3 PinchPosition { get; private set; }

	internal Quaternion PinchRotation { get; private set; } = Quaternion.identity;

	internal Vector3 FreePalmPosition { get; private set; }

	internal Quaternion FreePalmRotation { get; private set; } = Quaternion.identity;

	internal bool Ready => phase == Phase.Frozen;

	internal bool Settled
	{
		get
		{
			Phase phase = this.phase;
			if ((uint)(phase - 2) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	internal Hands(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Reset()
	{
		foreach (Animator animator in animators)
		{
			if ((object)animator != null && animator != null)
			{
				animator.enabled = true;
			}
		}
		Destroy(washer);
		Destroy(free);
		washer = (free = null);
		sources.Clear();
		animators.Clear();
		phase = Phase.Searching;
		pivotPointer = IntPtr.Zero;
		gripRelKnown = false;
		rawRelKnown = false;
		nextSearch = 0f;
	}

	internal void Update(PlayerRig rig, Settings settings)
	{
		Transform pivot = rig.ArmsPivot;
		float now = Time.unscaledTime;
		if ((object)pivot == null || !PlayerRig.Alive(pivot))
		{
			if (phase != Phase.Searching && phase != Phase.Failed)
			{
				Reset();
			}
			if (rig.IsPlayer && now >= nextNoPivotLog && noPivotLogs < 3)
			{
				nextNoPivotLog = now + 5f;
				noPivotLogs++;
				log.Msg("hands: waiting - no first-person arms (" + (((object)pivot == null) ? "none found" : "destroyed") + ")");
			}
			return;
		}
		if (phase != Phase.Searching && pivot.Pointer != pivotPointer)
		{
			Reset();
		}
		if (builtLeftHanded != settings.LeftHanded)
		{
			if (phase == Phase.Frozen && washer != null && free != null && rawRelKnown)
			{
				SwapRoles(settings.LeftHanded);
			}
			else if (phase != Phase.Searching)
			{
				Reset();
			}
			builtLeftHanded = settings.LeftHanded;
		}
		if (phase == Phase.Searching && now >= nextSearch)
		{
			nextSearch = now + 2f;
			Discover(rig, pivot, settings);
			if (phase == Phase.Searching && searchLogs < 4)
			{
				searchLogs++;
				LogSearch(pivot);
			}
		}
		else if (phase != Phase.Frozen && phase != Phase.Searching && now >= nextPhaseLog && phaseLogs < 3)
		{
			nextPhaseLog = now + 5f;
			phaseLogs++;
			log.Msg($"hands: {phase}");
		}
		if (phase == Phase.Frozen && now >= nextCheck)
		{
			nextCheck = now + 0.5f;
			Maintain(settings);
		}
	}

	internal void Apply(PlayerRig rig, Controllers controllers, Settings settings, float deltaTime, bool lateUpdate)
	{
		if ((phase == Phase.Capturing) & lateUpdate)
		{
			Capture(rig, settings);
		}
		else
		{
			if (phase != Phase.Frozen || washer == null || free == null || !rig.HasPose)
			{
				return;
			}
			if (!settings.Hands)
			{
				Show(washer, show: false);
				Show(free, show: false);
				return;
			}
			ref HandInput washerHand = ref settings.LeftHanded ? ref controllers.Left : ref controllers.Right;
			ref HandInput freeHand = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
			Quaternion toWorld = rig.TrackingToWorldRotation;
			Vector3 origin = rig.TrackingToWorldPosition;
			bool away = PhysicalWasher.Away;
			Quaternion washerRotation;
			Vector3 washerPosition;
			if (rig.HasWasher && !away)
			{
				washerRotation = rig.WasherRotation * washerRelRotation;
				washerPosition = rig.WasherPosition + rig.WasherRotation * washerRelPosition;
			}
			else if (away && washerHand.Tracked)
			{
				Quaternion handRotation = (washerHand.AimTracked ? washerHand.AimRotation : washerHand.GripRotation);
				Quaternion virtualRotation = toWorld * handRotation * settings.WasherRotation;
				Vector3 vector = origin + toWorld * washerHand.GripPosition + virtualRotation * settings.WasherOffset;
				washerRotation = virtualRotation * washerRelRotation;
				washerPosition = vector + virtualRotation * washerRelPosition;
				if (!gripRelKnown)
				{
					Quaternion inverse = Quaternion.Inverse(toWorld * washerHand.GripRotation);
					washerGripRelRotation = inverse * washerRotation;
					washerGripRelPosition = inverse * (washerPosition - (origin + toWorld * washerHand.GripPosition));
					gripRelKnown = true;
				}
			}
			else
			{
				if (!gripRelKnown || !washerHand.Tracked)
				{
					Show(washer, show: false);
					Show(free, show: false);
					return;
				}
				Quaternion grip = toWorld * washerHand.GripRotation;
				washerRotation = grip * washerGripRelRotation;
				washerPosition = origin + toWorld * washerHand.GripPosition + grip * washerGripRelPosition;
			}
			if (washerHand.Tracked && rig.HasWasher && !away)
			{
				Quaternion rotation = toWorld * washerHand.GripRotation;
				Vector3 gripPosition = origin + toWorld * washerHand.GripPosition;
				Quaternion inverse2 = Quaternion.Inverse(rotation);
				washerGripRelRotation = inverse2 * washerRotation;
				washerGripRelPosition = inverse2 * (washerPosition - gripPosition);
				gripRelKnown = true;
			}
			Pose(washer, washerPosition, washerRotation);
			if (WasherFree)
			{
				if (lateUpdate)
				{
					Curl(in washerHand, settings.LeftHanded, deltaTime, washerCurl, holding: false);
				}
				ApplyCurl(washer, washerCurl);
				washerWasFree = true;
			}
			else if (washerWasFree)
			{
				foreach (Bone bone in washer.Fingers)
				{
					bone.Proxy.localRotation = bone.Closed;
				}
				washerWasFree = false;
			}
			Fade(washer, washerHand.Tracked && !WasherHidden && !WasherHandHolding, lateUpdate ? deltaTime : 0f);
			if (freeHand.Tracked && gripRelKnown)
			{
				Quaternion grip2 = toWorld * freeHand.GripRotation;
				Vector3 gripPosition2 = origin + toWorld * freeHand.GripPosition;
				Quaternion relRotation = MathUtil.Mirror(washerGripRelRotation, Vector3.right) * mirrorFix * settings.FreeHandRotation;
				Vector3 relPosition = MathUtil.MirrorX(washerGripRelPosition);
				Quaternion rotation2 = grip2 * relRotation;
				Vector3 position = gripPosition2 + grip2 * relPosition;
				Pose(free, position, rotation2);
				FreePalmPosition = gripPosition2;
				FreePalmRotation = grip2;
				if (lateUpdate)
				{
					Curl(in freeHand, !settings.LeftHanded, deltaTime, curl, FreeHolding);
				}
				ApplyCurl(free, curl);
				Fade(free, !FreeHidden && !FreeHolding, lateUpdate ? deltaTime : 0f);
				HasPinch = (object)thumbTip != null && (object)indexTip != null;
				if (HasPinch)
				{
					PinchPosition = (thumbTip.position + indexTip.position) * 0.5f;
					PinchRotation = grip2;
				}
			}
			else
			{
				Fade(free, visible: false, lateUpdate ? deltaTime : 0f);
			}
		}
	}

	private static void Fade(Side side, bool visible, float deltaTime)
	{
		float target = (visible ? 1f : 0f);
		if (deltaTime > 0f)
		{
			side.Visible = Mathf.MoveTowards(side.Visible, target, deltaTime / 0.15f);
		}
		else if (!visible && side.Visible <= 0f)
		{
			side.Visible = 0f;
		}
		float eased = side.Visible * side.Visible * (3f - 2f * side.Visible);
		side.ProxyHand.localScale = side.HandScale * Mathf.Max(0.001f, eased);
		Show(side, side.Visible > 0.001f);
	}

	private void LogSearch(Transform pivot)
	{
		try
		{
			StringBuilder text = new StringBuilder();
			Il2CppArrayBase<SkinnedMeshRenderer> skins = pivot.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			StringBuilder stringBuilder = text;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(52, 3, stringBuilder);
			handler.AppendLiteral("hands: not built yet - \"");
			handler.AppendFormatted(GamePath(pivot));
			handler.AppendLiteral("\" active ");
			handler.AppendFormatted(pivot.gameObject.activeInHierarchy);
			handler.AppendLiteral(", ");
			handler.AppendFormatted(skins?.Length ?? 0);
			handler.AppendLiteral(" skinned mesh(es)");
			stringBuilder2.Append(ref handler);
			if (skins != null)
			{
				for (int index = 0; index < skins.Length && index < 6; index++)
				{
					SkinnedMeshRenderer skin = skins[index];
					if ((object)skin != null && !(skin == null))
					{
						Il2CppReferenceArray<Transform> bones = skin.bones;
						Mesh mesh = skin.sharedMesh;
						stringBuilder = text;
						StringBuilder stringBuilder3 = stringBuilder;
						handler = new StringBuilder.AppendInterpolatedStringHandler(26, 6, stringBuilder);
						handler.AppendLiteral("; ");
						handler.AppendFormatted(skin.name);
						handler.AppendLiteral(" on ");
						handler.AppendFormatted(skin.enabled);
						handler.AppendLiteral("/");
						handler.AppendFormatted(skin.gameObject.activeInHierarchy);
						handler.AppendLiteral(" bones ");
						handler.AppendFormatted(bones?.Length ?? (-1));
						handler.AppendLiteral(" mesh ");
						handler.AppendFormatted(((object)mesh == null || mesh == null) ? "none" : mesh.name);
						handler.AppendLiteral(" root ");
						handler.AppendFormatted(((object)skin.rootBone == null || skin.rootBone == null) ? "none" : skin.rootBone.name);
						stringBuilder3.Append(ref handler);
					}
				}
			}
			Transform hand = FindDeep(pivot, "R_Hand");
			stringBuilder = text;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(36, 2, stringBuilder);
			handler.AppendLiteral("; skeleton under it: R_Hand ");
			handler.AppendFormatted(((object)hand == null) ? "missing" : "present");
			handler.AppendLiteral(", Chest ");
			handler.AppendFormatted(((object)FindDeep(pivot, "Chest") == null) ? "missing" : "present");
			stringBuilder4.Append(ref handler);
			Transform top = pivot.root;
			List<string> found = new List<string>();
			FindAll(top, "R_Hand", found);
			FindAll(top, "Chest", found);
			stringBuilder = text;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(12, 2, stringBuilder);
			handler.AppendLiteral("; under \"");
			handler.AppendFormatted(top.name);
			handler.AppendLiteral("\": ");
			handler.AppendFormatted((found.Count == 0) ? "none" : string.Join(" | ", found));
			stringBuilder5.Append(ref handler);
			List<string> pivotChildren = new List<string>();
			for (int i = 0; i < pivot.childCount && i < 12; i++)
			{
				pivotChildren.Add(pivot.GetChild(i).name);
			}
			stringBuilder = text;
			StringBuilder stringBuilder6 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder);
			handler.AppendLiteral("; pivot children: ");
			handler.AppendFormatted(string.Join(", ", pivotChildren));
			stringBuilder6.Append(ref handler);
			log.Msg(text.ToString());
		}
		catch (Exception ex)
		{
			log.Msg($"hands: search log failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void FindAll(Transform root, string name, List<string> into)
	{
		if (into.Count < 8)
		{
			if (root.name == name)
			{
				into.Add(GamePath(root) + (root.gameObject.activeInHierarchy ? "" : " (inactive)"));
			}
			for (int index = 0; index < root.childCount; index++)
			{
				FindAll(root.GetChild(index), name, into);
			}
		}
	}

	internal static Transform? FindDeep(Transform root, string name)
	{
		if (root.name == name)
		{
			return root;
		}
		for (int index = 0; index < root.childCount; index++)
		{
			Transform found = FindDeep(root.GetChild(index), name);
			if ((object)found != null)
			{
				return found;
			}
		}
		return null;
	}

	private static string GamePath(Transform node)
	{
		string path = node.name;
		Transform parent = node.parent;
		while ((object)parent != null && parent != null)
		{
			path = parent.name + "/" + path;
			parent = parent.parent;
		}
		return path;
	}

	private void Discover(PlayerRig rig, Transform pivot, Settings settings)
	{
		savePivot = pivot;
		sources.Clear();
		Il2CppArrayBase<SkinnedMeshRenderer> skins = pivot.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
		if (skins != null)
		{
			for (int index = 0; index < skins.Length; index++)
			{
				ArmBones.Restore(skins[index], pivot, log);
			}
		}
		if (skins == null || skins.Length == 0)
		{
			if (++emptySearches == 3)
			{
				log.Msg($"hands: still waiting - \"{pivot.name}\" has no skinned meshes (active {pivot.gameObject.activeInHierarchy}, {pivot.childCount} child(ren))");
			}
			return;
		}
		SkinnedMeshRenderer primary = null;
		Dictionary<IntPtr, Transform> bones = new Dictionary<IntPtr, Transform>();
		Dictionary<IntPtr, int> primaryIndex = new Dictionary<IntPtr, int>();
		for (int i = 0; i < skins.Length; i++)
		{
			SkinnedMeshRenderer skin = skins[i];
			if ((object)skin == null || skin == null)
			{
				continue;
			}
			Il2CppReferenceArray<Transform> array = skin.bones;
			if (array == null || array.Length == 0)
			{
				continue;
			}
			sources.Add(skin);
			if ((object)primary == null || array.Length > primary.bones.Length)
			{
				primary = skin;
			}
			for (int bone = 0; bone < array.Length; bone++)
			{
				Transform transform = array[bone];
				if ((object)transform != null && transform != null)
				{
					bones[transform.Pointer] = transform;
				}
			}
		}
		if ((object)primary == null || bones.Count == 0)
		{
			return;
		}
		Il2CppReferenceArray<Transform> primaryBones = primary.bones;
		for (int j = 0; j < primaryBones.Length; j++)
		{
			Transform transform2 = primaryBones[j];
			if ((object)transform2 != null && transform2 != null)
			{
				primaryIndex[transform2.Pointer] = j;
			}
		}
		List<Transform> candidates = new List<Transform>();
		foreach (Transform bone2 in bones.Values)
		{
			string name = bone2.name.ToLowerInvariant();
			if ((name.Contains("hand") || name.Contains("wrist")) && !IsFingerName(name) && ChildBones(bone2, bones) >= 3)
			{
				candidates.Add(bone2);
			}
		}
		if (candidates.Count < 2)
		{
			candidates.Clear();
			foreach (Transform bone3 in bones.Values)
			{
				if (ChildBones(bone3, bones) >= 4)
				{
					candidates.Add(bone3);
				}
			}
		}
		Transform camera = rig.CameraTransform;
		Transform right = null;
		Transform left = null;
		foreach (Transform candidate in candidates)
		{
			int side = SideOf(candidate, camera);
			if (side > 0 && ((object)right == null || Better(candidate, right, bones)))
			{
				right = candidate;
			}
			else if (side < 0 && ((object)left == null || Better(candidate, left, bones)))
			{
				left = candidate;
			}
		}
		LogSkeleton(pivot, bones, right, left);
		if ((object)right == null || (object)left == null)
		{
			if (++failures >= 3)
			{
				phase = Phase.Failed;
				log.Warning("hands: no two hand bones found in the first-person arms; hands are off. The bone list above tells what this game version calls them.");
			}
			return;
		}
		for (int k = 0; k < skins.Length; k++)
		{
			ArmBones.Remember(skins[k], log);
		}
		BindPose bind = ReadBind(primary);
		Side rightSide = BuildSide("R", right, bones, bind, primaryIndex);
		Side leftSide = BuildSide("L", left, bones, bind, primaryIndex);
		washer = (settings.LeftHanded ? leftSide : rightSide);
		free = (settings.LeftHanded ? rightSide : leftSide);
		holder = rightSide;
		other = leftSide;
		capturedLeftHanded = settings.LeftHanded;
		if (washer.HasBind && free.HasBind)
		{
			Vector3 normal = (washer.BindPosition - free.BindPosition).normalized;
			mirrorFix = Quaternion.Inverse(MathUtil.Mirror(washer.BindRotation, normal)) * free.BindRotation;
			mirrorFromBind = true;
		}
		else
		{
			mirrorFix = Quaternion.identity;
			mirrorFromBind = false;
		}
		animators.Clear();
		Il2CppArrayBase<Animator> found = pivot.GetComponentsInChildren<Animator>(includeInactive: true);
		if (found != null)
		{
			for (int l = 0; l < found.Length; l++)
			{
				if ((object)found[l] != null && found[l] != null)
				{
					animators.Add(found[l]);
				}
			}
		}
		pivotPointer = pivot.Pointer;
		phase = Phase.Capturing;
		captureStart = Time.unscaledTime;
		stableFrames = 0;
		log.Msg($"hands: washer hand \"{washer.Hand.name}\", free hand \"{free.Hand.name}\", {free.Fingers.Count} free finger bone(s), {sources.Count} mesh(es), {animators.Count} animator(s), mirror from {(mirrorFromBind ? "bind pose" : "nothing (no bind pose)")}");
	}

	private static bool IsFingerName(string name)
	{
		if (!name.Contains("finger") && !name.Contains("thumb") && !name.Contains("index") && !name.Contains("middle") && !name.Contains("ring") && !name.Contains("pinky") && !name.Contains("little"))
		{
			return name.Contains("palm");
		}
		return true;
	}

	private static int ChildBones(Transform bone, Dictionary<IntPtr, Transform> bones)
	{
		int count = 0;
		for (int index = 0; index < bone.childCount; index++)
		{
			Transform child = bone.GetChild(index);
			if ((object)child != null && bones.ContainsKey(child.Pointer))
			{
				count++;
			}
		}
		return count;
	}

	private static bool Better(Transform candidate, Transform current, Dictionary<IntPtr, Transform> bones)
	{
		return ChildBones(candidate, bones) > ChildBones(current, bones);
	}

	private static int SideOf(Transform bone, Transform? camera)
	{
		string name = bone.name;
		string lower = name.ToLowerInvariant();
		if (lower.Contains("right") || lower.StartsWith("r_") || lower.StartsWith("r.") || lower.EndsWith("_r") || lower.EndsWith(".r") || lower.Contains("_r_") || (name.EndsWith("R", StringComparison.Ordinal) && !name.EndsWith("RR")))
		{
			return 1;
		}
		if (lower.Contains("left") || lower.StartsWith("l_") || lower.StartsWith("l.") || lower.EndsWith("_l") || lower.EndsWith(".l") || lower.Contains("_l_") || name.EndsWith("L", StringComparison.Ordinal))
		{
			return -1;
		}
		if ((object)camera == null)
		{
			return 0;
		}
		if (!(camera.InverseTransformPoint(bone.position).x >= 0f))
		{
			return -1;
		}
		return 1;
	}

	private BindPose? ReadBind(SkinnedMeshRenderer primary)
	{
		try
		{
			Il2CppStructArray<Matrix4x4> poses = primary.sharedMesh?.bindposes;
			if (poses == null || poses.Length == 0)
			{
				return null;
			}
			BindPose bind = new BindPose
			{
				Position = new Vector3[poses.Length],
				Rotation = new Quaternion[poses.Length]
			};
			for (int index = 0; index < poses.Length; index++)
			{
				Matrix4x4 inverse = poses[index].inverse;
				bind.Position[index] = inverse.MultiplyPoint3x4(Vector3.zero);
				bind.Rotation[index] = inverse.rotation;
			}
			return bind;
		}
		catch (Exception ex)
		{
			log.Msg("hands: bind pose not readable (" + ex.GetType().Name + "); fingers will not open");
			return null;
		}
	}

	private Side BuildSide(string label, Transform hand, Dictionary<IntPtr, Transform> bones, BindPose? bind, Dictionary<IntPtr, int> index)
	{
		Side side = new Side
		{
			Name = label,
			Hand = hand
		};
		if (bind != null && index.TryGetValue(hand.Pointer, out var handIndex) && handIndex < bind.Rotation.Length)
		{
			side.HasBind = true;
			side.BindPosition = bind.Position[handIndex];
			side.BindRotation = bind.Rotation[handIndex];
		}
		side.Root = new GameObject("PowerWashVR Hand " + label);
		UnityEngine.Object.DontDestroyOnLoad(side.Root);
		side.ProxyHand = new GameObject(hand.name).transform;
		side.ProxyHand.SetParent(side.Root.transform, worldPositionStays: false);
		side.Proxies[hand.Pointer] = side.ProxyHand;
		side.Collapsed = new GameObject("Collapsed").transform;
		side.Collapsed.SetParent(side.ProxyHand, worldPositionStays: false);
		side.Collapsed.localScale = Vector3.one * 0.0001f;
		CopyChildren(side, hand, side.ProxyHand, bones, bind, index, -1);
		return side;
	}

	private void CopyChildren(Side side, Transform source, Transform proxyParent, Dictionary<IntPtr, Transform> bones, BindPose? bind, Dictionary<IntPtr, int> index, int group)
	{
		for (int child = 0; child < source.childCount; child++)
		{
			Transform original = source.GetChild(child);
			if ((object)original != null && !(original == null))
			{
				Transform proxy = new GameObject(original.name).transform;
				proxy.SetParent(proxyParent, worldPositionStays: false);
				side.Proxies[original.Pointer] = proxy;
				string lower = original.name.ToLowerInvariant();
				int fingerGroup = group;
				if (fingerGroup < 0)
				{
					fingerGroup = ((!lower.Contains("thumb")) ? (lower.Contains("index") ? 1 : (lower.Contains("middle") ? 2 : (lower.Contains("ring") ? 3 : ((lower.Contains("pinky") || lower.Contains("little")) ? 4 : 2)))) : 0);
				}
				Bone bone = new Bone
				{
					Source = original,
					Proxy = proxy,
					Group = fingerGroup,
					Depth = Depth(original, side.Hand)
				};
				bone.Open = Quaternion.identity;
				bool hasOpen = false;
				if (bind != null && index.TryGetValue(original.Pointer, out var own) && index.TryGetValue(source.Pointer, out var parent) && own < bind.Rotation.Length && parent < bind.Rotation.Length)
				{
					bone.Open = Quaternion.Inverse(bind.Rotation[parent]) * bind.Rotation[own];
					bone.BindMesh = bind.Rotation[own];
					bone.HasBindMesh = true;
					hasOpen = true;
				}
				if (bones.ContainsKey(original.Pointer))
				{
					side.Fingers.Add(bone);
				}
				if (!hasOpen)
				{
					bone.Group = -2;
				}
				CopyChildren(side, original, proxy, bones, bind, index, fingerGroup);
			}
		}
	}

	private void Capture(PlayerRig rig, Settings settings)
	{
		if (washer == null || free == null)
		{
			return;
		}
		Transform pivot = rig.ArmsPivot;
		if ((object)pivot != null && PlayerRig.Alive(pivot) && ArmBones.RebuiltFor == pivot.Pointer && ArmBones.HoldKnown)
		{
			Freeze(ArmBones.HoldPosition, ArmBones.HoldRotation, fromAnimation: true);
			return;
		}
		Transform anchor = rig.Anchor;
		if ((object)anchor == null || !PlayerRig.Alive(anchor) || !rig.HasAssemblyRest)
		{
			if (Time.unscaledTime - captureStart > 15f)
			{
				Freeze(Vector3.zero, Quaternion.identity, fromAnimation: false);
			}
			return;
		}
		Transform attach = rig.AttachPoint;
		Vector3 anchorPosition;
		Quaternion anchorRotation;
		if ((object)attach != null && PlayerRig.Alive(attach))
		{
			attach.GetPositionAndRotation(out anchorPosition, out anchorRotation);
		}
		else
		{
			anchor.GetPositionAndRotation(out anchorPosition, out anchorRotation);
		}
		Quaternion rotation = anchorRotation * rig.AssemblyRestRotation;
		Vector3 assemblyPosition = anchorPosition + anchorRotation * rig.AssemblyRestPosition;
		(holder ?? washer).Hand.GetPositionAndRotation(out var handPosition, out var handRotation);
		Quaternion quaternion = Quaternion.Inverse(rotation);
		Vector3 relPosition = quaternion * (handPosition - assemblyPosition);
		Quaternion relRotation = quaternion * handRotation;
		float moved = (relPosition - lastRelPosition).magnitude;
		float turned = Quaternion.Angle(relRotation, lastRelRotation);
		stableFrames = ((moved < 0.002f && turned < 1.5f) ? (stableFrames + 1) : 0);
		lastRelPosition = relPosition;
		lastRelRotation = relRotation;
		float elapsed = Time.unscaledTime - captureStart;
		if ((stableFrames >= 20 && elapsed > 1f) || elapsed > 6f)
		{
			Freeze(relPosition, relRotation, fromAnimation: true);
		}
	}

	private (Vector3, Quaternion) HoldFor(bool leftHanded, Vector3 relPosition, Quaternion relRotation)
	{
		if (leftHanded && holder != null && other != null && holder.HasBind && other.HasBind)
		{
			Vector3 normal = (holder.BindPosition - other.BindPosition).normalized;
			Quaternion fix = Quaternion.Inverse(MathUtil.Mirror(holder.BindRotation, normal)) * other.BindRotation;
			return (MathUtil.MirrorX(relPosition), MathUtil.Mirror(relRotation, Vector3.right) * fix);
		}
		return (relPosition, relRotation);
	}

	private void SwapRoles(bool leftHanded)
	{
		Side side = free;
		Side side2 = washer;
		washer = side;
		free = side2;
		capturedLeftHanded = leftHanded;
		(washerRelPosition, washerRelRotation) = HoldFor(leftHanded, rawRelPosition, rawRelRotation);
		if (washer.HasBind && free.HasBind)
		{
			Vector3 normal = (washer.BindPosition - free.BindPosition).normalized;
			mirrorFix = Quaternion.Inverse(MathUtil.Mirror(washer.BindRotation, normal)) * free.BindRotation;
		}
		foreach (Bone bone in washer.Fingers)
		{
			if (bone.Group >= 0)
			{
				bone.Proxy.localRotation = bone.Closed;
			}
		}
		Axes(free);
		thumbTip = Tip(free, 0);
		indexTip = Tip(free, 1);
		gripRelKnown = false;
		washerWasFree = false;
		if (swapLogs++ < 5)
		{
			log.Msg("hands: washer hand now \"" + washer.Hand.name + "\" (swapped, not rebuilt)");
		}
	}

	private (float, int) Axes(Side side)
	{
		float openAngle = 0f;
		int counted = 0;
		Vector3 average = Vector3.zero;
		foreach (Bone bone in side.Fingers)
		{
			if (bone.Group >= 0)
			{
				(Quaternion.Inverse(bone.Open) * bone.Closed).ToAngleAxis(out var angle, out var axis);
				if (angle > 180f)
				{
					angle = 360f - angle;
					axis = -axis;
				}
				openAngle += angle;
				counted++;
				if (angle > 4f && bone.Group != 0)
				{
					bone.Axis = axis.normalized;
					average += bone.Axis;
				}
			}
		}
		average = ((average.sqrMagnitude > 1E-06f) ? average.normalized : Vector3.forward);
		foreach (Bone bone2 in side.Fingers)
		{
			if (bone2.Group >= 0 && bone2.Axis == Vector3.zero)
			{
				bone2.Axis = ((bone2.Group == 0) ? Vector3.Cross(average, Vector3.up).normalized : average);
			}
			if (bone2.Axis == Vector3.zero)
			{
				bone2.Axis = average;
			}
		}
		return (openAngle, counted);
	}

	private void Freeze(Vector3 relPosition, Quaternion relRotation, bool fromAnimation)
	{
		if (fromAnimation && (object)savePivot != null && PlayerRig.Alive(savePivot))
		{
			SkinnedMeshRenderer most = null;
			foreach (SkinnedMeshRenderer skin in sources)
			{
				if ((object)skin != null && skin != null && ((object)most == null || skin.bones.Length > most.bones.Length))
				{
					most = skin;
				}
			}
			ArmBones.SaveSkeleton(savePivot, most, relPosition, relRotation, log);
		}
		rawRelPosition = relPosition;
		rawRelRotation = relRotation;
		rawRelKnown = true;
		(Vector3, Quaternion) tuple = HoldFor(capturedLeftHanded, relPosition, relRotation);
		relPosition = tuple.Item1;
		relRotation = tuple.Item2;
		washerRelPosition = relPosition;
		washerRelRotation = relRotation;
		Side[] array = new Side[2] { washer, free };
		foreach (Side side in array)
		{
			side.HandScale = side.Hand.lossyScale;
			foreach (Bone bone in side.Fingers)
			{
				bone.Source.GetLocalPositionAndRotation(out var position, out var rotation);
				bone.Proxy.SetLocalPositionAndRotation(position, rotation);
				bone.Proxy.localScale = bone.Source.localScale;
				bone.Closed = rotation;
			}
			CopyLocals(side.Hand, side.ProxyHand, side);
		}
		int mirrored = MirrorGrip();
		foreach (Bone bone2 in washer.Fingers)
		{
			if (bone2.Group >= 0)
			{
				bone2.Proxy.localRotation = bone2.Closed;
			}
		}
		var (openAngle, counted) = Axes(free);
		Axes(washer);
		thumbTip = Tip(free, 0);
		indexTip = Tip(free, 1);
		array = new Side[2] { washer, free };
		foreach (Side side2 in array)
		{
			BuildCopies(side2);
		}
		for (int index = 0; index < animators.Count; index++)
		{
			Animator animator = animators[index];
			if ((object)animator != null && animator != null)
			{
				animator.enabled = false;
			}
		}
		phase = Phase.Frozen;
		log.Msg($"hands: pose {(fromAnimation ? "captured from the game's animation" : "NOT captured (no washer anchor)")}, washer grip offset {relPosition.magnitude:0.000} m, free-hand curl range {((counted == 0) ? 0f : (openAngle / (float)counted)):0} deg over {counted} bone(s), {mirrored} bone(s) closed from the washer hand's grip");
	}

	private int MirrorGrip()
	{
		Side washer = holder ?? this.washer;
		Side free = other ?? this.free;
		if (washer == null || free == null || !washer.HasBind || !free.HasBind)
		{
			return 0;
		}
		Vector3 normal = (washer.BindPosition - free.BindPosition).normalized;
		if (normal.sqrMagnitude < 0.5f)
		{
			return 0;
		}
		Dictionary<string, Bone> byName = new Dictionary<string, Bone>();
		foreach (Bone bone in washer.Fingers)
		{
			if (bone.Group >= 0 && bone.HasBindMesh)
			{
				byName[Unsided(bone.Source.name)] = bone;
			}
		}
		int done = 0;
		foreach (Bone bone2 in free.Fingers)
		{
			if (bone2.Group < 0 || !bone2.HasBindMesh || !byName.TryGetValue(Unsided(bone2.Source.name), out var match))
			{
				continue;
			}
			(Quaternion.Inverse(match.Open) * match.Closed).ToAngleAxis(out var angle, out var axis);
			if (!float.IsNaN(axis.x) && !(axis.sqrMagnitude < 1E-06f))
			{
				if (angle > 180f)
				{
					angle = 360f - angle;
					axis = -axis;
				}
				Vector3 meshAxis = match.BindMesh * axis.normalized;
				Vector3 reflected = -(meshAxis - 2f * Vector3.Dot(meshAxis, normal) * normal);
				Vector3 local = Quaternion.Inverse(bone2.BindMesh) * reflected;
				bone2.Closed = bone2.Open * Quaternion.AngleAxis(angle, local);
				done++;
			}
		}
		return done;
	}

	private static string Unsided(string name)
	{
		string lower = name.ToLowerInvariant().Replace("right", "#").Replace("left", "#");
		if (lower.StartsWith("r_") || lower.StartsWith("l_") || lower.StartsWith("r.") || lower.StartsWith("l."))
		{
			lower = "#" + lower.Substring(1);
		}
		if (lower.EndsWith("_r") || lower.EndsWith("_l") || lower.EndsWith(".r") || lower.EndsWith(".l"))
		{
			lower = lower.Substring(0, lower.Length - 1) + "#";
		}
		return lower.Replace("_r_", "_#_").Replace("_l_", "_#_");
	}

	private static Transform? Tip(Side side, int group)
	{
		Bone best = null;
		foreach (Bone bone in side.Fingers)
		{
			if (bone.Group == group && (best == null || bone.Depth > best.Depth))
			{
				best = bone;
			}
		}
		return best?.Proxy;
	}

	private static int Depth(Transform bone, Transform hand)
	{
		int depth = 0;
		Transform node = bone;
		while ((object)node != null && node != null && node.Pointer != hand.Pointer && depth < 8)
		{
			depth++;
			node = node.parent;
		}
		return depth;
	}

	private static void CopyLocals(Transform source, Transform proxy, Side side)
	{
		for (int child = 0; child < source.childCount; child++)
		{
			Transform original = source.GetChild(child);
			if ((object)original != null && !(original == null) && side.Proxies.TryGetValue(original.Pointer, out Transform copy))
			{
				original.GetLocalPositionAndRotation(out var position, out var rotation);
				copy.SetLocalPositionAndRotation(position, rotation);
				copy.localScale = original.localScale;
				CopyLocals(original, copy, side);
			}
		}
	}

	private void BuildCopies(Side side)
	{
		foreach (SkinnedMeshRenderer copy in side.Copies)
		{
			if ((object)copy != null && copy != null)
			{
				UnityEngine.Object.Destroy(copy.gameObject);
			}
		}
		side.Copies.Clear();
		side.CopiedMesh.Clear();
		foreach (SkinnedMeshRenderer source in sources)
		{
			if ((object)source != null && !(source == null))
			{
				GameObject gameObject = new GameObject("Mesh " + source.name);
				gameObject.layer = source.gameObject.layer;
				gameObject.transform.SetParent(side.Root.transform, worldPositionStays: false);
				SkinnedMeshRenderer copy2 = gameObject.AddComponent<SkinnedMeshRenderer>();
				side.Copies.Add(copy2);
				side.CopiedMesh.Add(IntPtr.Zero);
				Sync(side, side.Copies.Count - 1, source);
			}
		}
	}

	private void Sync(Side side, int index, SkinnedMeshRenderer source)
	{
		SkinnedMeshRenderer copy = side.Copies[index];
		Mesh mesh = source.sharedMesh;
		IntPtr meshPointer = mesh?.Pointer ?? IntPtr.Zero;
		copy.sharedMaterials = source.sharedMaterials;
		if (!(meshPointer == side.CopiedMesh[index]))
		{
			side.CopiedMesh[index] = meshPointer;
			copy.sharedMesh = mesh;
			Il2CppReferenceArray<Transform> original = source.bones;
			Transform[] mapped = new Transform[original.Length];
			for (int bone = 0; bone < original.Length; bone++)
			{
				Transform transform = original[bone];
				mapped[bone] = (((object)transform != null && side.Proxies.TryGetValue(transform.Pointer, out Transform proxy)) ? proxy : side.Collapsed);
			}
			copy.bones = mapped;
			copy.rootBone = side.ProxyHand;
			copy.updateWhenOffscreen = false;
			float size = 0.6f / Mathf.Max(0.0001f, side.HandScale.x);
			copy.localBounds = new Bounds(Vector3.zero, new Vector3(size, size, size));
			copy.shadowCastingMode = ShadowCastingMode.Off;
			copy.receiveShadows = source.receiveShadows;
			copy.quality = SkinQuality.Bone4;
		}
	}

	private void Maintain(Settings settings)
	{
		for (int index = 0; index < animators.Count; index++)
		{
			Animator animator = animators[index];
			if ((object)animator != null && animator != null && animator.enabled)
			{
				animator.enabled = false;
			}
		}
		Side[] array = new Side[2] { washer, free };
		foreach (Side side in array)
		{
			if (side == null)
			{
				continue;
			}
			for (int j = 0; j < side.Copies.Count && j < sources.Count; j++)
			{
				SkinnedMeshRenderer source = sources[j];
				if ((object)source != null && source != null && (object)side.Copies[j] != null && side.Copies[j] != null)
				{
					Sync(side, j, source);
				}
			}
		}
	}

	internal bool TryGetHand(bool left, out Transform? hand, List<(string Name, Quaternion Local)> fingers)
	{
		fingers.Clear();
		hand = null;
		if (phase != Phase.Frozen || washer == null || free == null)
		{
			return false;
		}
		Side side;
		if (Matches(washer, left))
		{
			side = washer;
		}
		else
		{
			side = (Matches(free, left) ? free : null);
		}
		if (side == null || (object)side.ProxyHand == null || side.ProxyHand == null)
		{
			return false;
		}
		hand = side.ProxyHand;
		foreach (Bone bone in side.Fingers)
		{
			if ((object)bone.Proxy != null && bone.Proxy != null)
			{
				fingers.Add((bone.Proxy.name, bone.Proxy.localRotation));
			}
		}
		return true;
	}

	private static bool Matches(Side side, bool left)
	{
		string name;
		if (side.Name.Length > 0)
		{
			name = side.Name;
		}
		else
		{
			name = (((object)side.ProxyHand != null && side.ProxyHand != null) ? side.ProxyHand.name : "");
		}
		if (!left)
		{
			return name.StartsWith("R", StringComparison.OrdinalIgnoreCase);
		}
		return name.StartsWith("L", StringComparison.OrdinalIgnoreCase);
	}

	private static void Pose(Side side, Vector3 position, Quaternion rotation)
	{
		side.ProxyHand.SetPositionAndRotation(position, rotation);
	}

	private static void Show(Side? side, bool show)
	{
		if ((object)side?.Root != null && side.Root != null && side.Root.activeSelf != show)
		{
			side.Root.SetActive(show);
		}
	}

	private static void Curl(in HandInput hand, bool left, float deltaTime, float[] into, bool holding)
	{
		if (!holding && Bindings.HasFingerTracking && HandTracking.TryGetCurls(left, tracked))
		{
			float fast = MathUtil.Damp(0.015f, deltaTime);
			for (int finger = 0; finger < into.Length && finger < tracked.Length; finger++)
			{
				into[finger] = Mathf.Lerp(into[finger], tracked[finger], fast);
			}
			return;
		}
		float thumb;
		if (holding)
		{
			thumb = 0.9f;
		}
		else if (hand.ThumbTouch)
		{
			thumb = 0.85f;
		}
		else
		{
			thumb = (hand.HasTouch ? 0.1f : (0.5f * hand.Grip));
		}
		float index = (holding ? 0.9f : Mathf.Max(hand.Trigger, (!hand.TriggerTouch) ? 0f : ((hand.Grip > 0.95f) ? 1f : 0.3f)));
		float rest = (holding ? 0.9f : hand.Grip);
		float blend = MathUtil.Damp(0.04f, deltaTime);
		into[0] = Mathf.Lerp(into[0], thumb, blend);
		into[1] = Mathf.Lerp(into[1], index, blend);
		for (int i = 2; i < into.Length; i++)
		{
			into[i] = Mathf.Lerp(into[i], rest, blend);
		}
	}

	private static void ApplyCurl(Side side, float[] values)
	{
		foreach (Bone bone in side.Fingers)
		{
			if (bone.Group >= 0 && bone.Group < values.Length)
			{
				bone.Proxy.localRotation = Quaternion.Slerp(bone.Open, bone.Closed, values[bone.Group]);
			}
		}
	}

	private static void Destroy(Side? side)
	{
		if ((object)side?.Root != null && side.Root != null)
		{
			UnityEngine.Object.Destroy(side.Root);
		}
	}

	private void LogSkeleton(Transform pivot, Dictionary<IntPtr, Transform> bones, Transform? right, Transform? left)
	{
		if (skeletonLogged)
		{
			return;
		}
		skeletonLogged = true;
		List<string> names = new List<string>();
		foreach (Transform bone in bones.Values)
		{
			names.Add(bone.name);
		}
		names.Sort(StringComparer.Ordinal);
		log.Msg($"hands: {bones.Count} arm bone(s) under \"{pivot.name}\": {string.Join(", ", names)}");
		log.Msg($"hands: right hand {(((object)right == null) ? "not found" : ("\"" + right.name + "\""))}, left hand {(((object)left == null) ? "not found" : ("\"" + left.name + "\""))}");
		foreach (SkinnedMeshRenderer source in sources)
		{
			log.Msg($"hands: mesh \"{source.name}\" with {source.bones.Length} bone(s), root \"{(((object)source.rootBone == null) ? "none" : source.rootBone.name)}\"");
		}
	}
}
