using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class WasherFixes
{
	internal const int MaxJets = 8;

	private readonly MelonLogger.Instance log;

	private CharacterVisualsFirstPerson? visuals;

	private int lockId;

	private int minDistId;

	private int scaleId;

	private int toggleId;

	private bool keywordsLogged;

	private EquipmentManager? manager;

	private WashEquipment? equipment;

	private PositionToFOV? disabledFov;

	private float nextRefresh;

	private readonly Transform?[] anchors = new Transform[8];

	private readonly Vector3[] anchorRest = new Vector3[8];

	private readonly Vector3[] twinRest = new Vector3[8];

	private readonly bool[] twinHasRest = new bool[8];

	private readonly bool[] anchorHasRest = new bool[8];

	private readonly Transform?[] spawns = new Transform[8];

	private readonly Quaternion[] spawnRest = new Quaternion[8];

	private int jetCount;

	private int lastActiveJets = -1;

	private float nextJetCheck;

	private long multiLogged;

	private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();

	private IntPtr hiddenFor;

	private int hideRefreshes;

	internal static readonly Vector3[] JetOrigin = new Vector3[8];

	internal static readonly Vector3[] JetDirection = new Vector3[8];

	internal static int JetCount;

	internal static bool Active;

	internal static IntPtr EquipmentPointer;

	internal static Vector3 GunEnd;

	internal static bool GunEndValid;

	private Transform? gunEnd;

	private IntPtr gunEndFor;

	private static WasherFixes? instance;

	private Transform? lastAssembly;

	private float nextOtherCameraFix;

	private readonly System.Collections.Generic.HashSet<IntPtr> keywordsDone = new System.Collections.Generic.HashSet<IntPtr>();

	internal static int ToggleProperty;

	internal static int MinDistProperty;

	internal static int ScaleProperty;

	internal static readonly System.Collections.Generic.List<Material> ExtraMaterials = new System.Collections.Generic.List<Material>();

	private int projectionLogs;

	private readonly System.Collections.Generic.List<Material> washerMaterials = new System.Collections.Generic.List<Material>();

	private bool depthLogged;

	private float nextPrune;

	private readonly System.Collections.Generic.Dictionary<IntPtr, (bool MinDist, bool Scale)> hasDepth = new System.Collections.Generic.Dictionary<IntPtr, (bool, bool)>();

	internal WashEquipment? Equipment
	{
		get
		{
			if (!PlayerRig.Alive(equipment))
			{
				return null;
			}
			return equipment;
		}
	}

	internal WasherFixes(MelonLogger.Instance log)
	{
		this.log = log;
		instance = this;
	}

	internal void Reset()
	{
		visuals = null;
		manager = null;
		equipment = null;
		disabledFov = null;
		jetCount = 0;
		JetCount = 0;
		Active = false;
		EquipmentPointer = IntPtr.Zero;
		hidden.Clear();
		hiddenFor = IntPtr.Zero;
		nextRefresh = 0f;
		Array.Clear(anchors);
		Array.Clear(spawns);
	}

	internal void Update(PlayerRig rig)
	{
		if (!rig.IsPlayer || (object)rig.Assembly == null)
		{
			Active = false;
			return;
		}
		if (Time.unscaledTime >= nextJetCheck && (object)equipment != null && equipment != null)
		{
			nextJetCheck = Time.unscaledTime + 0.1f;
			try
			{
				int active = equipment.m_activeNozzleCount;
				if (active != lastActiveJets)
				{
					lastActiveJets = active;
					nextRefresh = 0f;
				}
			}
			catch
			{
			}
		}
		if (Time.unscaledTime >= nextRefresh)
		{
			nextRefresh = Time.unscaledTime + 1f;
			Refresh(rig);
		}
		ApplyGlobals();
		NeutralDepth();
		ApplyTransforms();
		Publish();
		EnforceHidden();
	}

	internal void Reapply()
	{
		if (Active)
		{
			ApplyGlobals();
			NeutralDepth();
			ApplyTransforms();
		}
	}

	private void ApplyGlobals()
	{
		if ((object)visuals != null)
		{
			Shader.SetGlobalFloat(lockId, 0f);
			Shader.SetGlobalFloat(minDistId, 0f);
			Shader.SetGlobalFloat(scaleId, 1f);
		}
	}

	private void ApplyTransforms()
	{
		for (int index = 0; index < jetCount; index++)
		{
			Transform anchor = anchors[index];
			if (anchorHasRest[index] && (object)anchor != null && anchor != null)
			{
				anchor.localPosition = anchorRest[index];
			}
			Transform spawn = spawns[index];
			if ((object)spawn != null && spawn != null)
			{
				spawn.localRotation = spawnRest[index];
			}
		}
	}

	private void PublishGunEnd()
	{
		try
		{
			Transform assembly = lastAssembly;
			if ((object)assembly == null || assembly == null)
			{
				GunEndValid = false;
				return;
			}
			if ((object)gunEnd == null || gunEnd == null || gunEndFor != assembly.Pointer)
			{
				gunEndFor = assembly.Pointer;
				PowerWasherAssembler assembler = assembly.GetComponentInChildren<PowerWasherAssembler>(includeInactive: true);
				gunEnd = (((object)assembler == null || assembler == null) ? null : assembler.m_gunEndLocator);
			}
			GunEndValid = (object)gunEnd != null && gunEnd != null;
			if (GunEndValid)
			{
				GunEnd = gunEnd.position;
			}
		}
		catch
		{
			GunEndValid = false;
		}
	}

	private void Publish()
	{
		PublishGunEnd();
		int count = 0;
		for (int index = 0; index < jetCount; index++)
		{
			Transform spawn = spawns[index];
			if ((object)spawn != null && !(spawn == null))
			{
				spawn.GetPositionAndRotation(out var position, out var rotation);
				JetOrigin[index] = position;
				JetDirection[index] = rotation * Vector3.forward;
				count = index + 1;
			}
		}
		JetCount = count;
		Active = count > 0;
	}

	internal static void BeforeOtherCamera()
	{
		WasherFixes self = instance;
		if (self == null || !Active)
		{
			return;
		}
		try
		{
			self.ApplyGlobals();
			float now = Time.unscaledTime;
			if (now >= self.nextOtherCameraFix && (object)self.lastAssembly != null && self.lastAssembly != null)
			{
				self.nextOtherCameraFix = now + 0.25f;
				self.PlainProjection(self.lastAssembly);
				self.EnforceHidden();
			}
			self.NeutralDepth();
		}
		catch
		{
		}
	}

	private void Refresh(PlayerRig rig)
	{
		Transform assembly = (lastAssembly = rig.Assembly);
		Transform root = rig.CameraTransform.root;
		if ((object)visuals == null || visuals == null)
		{
			visuals = FindUnder<CharacterVisualsFirstPerson>(root);
			if ((object)visuals != null)
			{
				lockId = visuals.m_fovLockPropID;
				toggleId = visuals.m_fovTogglePropID;
				minDistId = visuals.m_washerDepthMinDistPropID;
				scaleId = visuals.m_washerDepthScalePropID;
				hasDepth.Clear();
				ToggleProperty = toggleId;
				MinDistProperty = minDistId;
				ScaleProperty = scaleId;
				log.Msg("washer: first-person shader lock found and neutralised");
			}
		}
		if ((object)manager == null || manager == null)
		{
			manager = FindUnder<EquipmentManager>(root);
		}
		WashEquipment selected = (((object)manager == null) ? FindUnder<WashEquipment>(root) : manager.WashEquipment);
		if ((object)selected == null || selected == null)
		{
			equipment = null;
		}
		else if ((object)equipment == null || equipment == null || equipment.Pointer != selected.Pointer)
		{
			equipment = selected;
			Array.Clear(anchors);
			Array.Clear(spawns);
			log.Msg("washer: wash equipment found");
		}
		EquipmentPointer = (((object)equipment == null) ? IntPtr.Zero : equipment.Pointer);
		if ((object)equipment == null)
		{
			jetCount = 0;
			return;
		}
		DisablePositionToFov();
		RefreshJets(assembly, root);
		HideArms(rig);
		PlainProjection(assembly);
	}

	private void PlainProjection(Transform assembly)
	{
		if (toggleId == 0)
		{
			return;
		}
		Il2CppArrayBase<Renderer> renderers = assembly.GetComponentsInChildren<Renderer>(includeInactive: true);
		int changed = 0;
		System.Collections.Generic.HashSet<string> keywords = (keywordsLogged ? null : new System.Collections.Generic.HashSet<string>());
		int index = 0;
		while (renderers != null && index < renderers.Length)
		{
			Renderer renderer = renderers[index];
			if ((object)renderer != null && !(renderer == null))
			{
				Il2CppReferenceArray<Material> materials = renderer.sharedMaterials;
				int slot = 0;
				while (materials != null && slot < materials.Length)
				{
					Material material = materials[slot];
					if ((object)material != null && !(material == null))
					{
						if (material.HasProperty(toggleId) && material.GetFloat(toggleId) != 0f)
						{
							material.SetFloat(toggleId, 0f);
							changed++;
						}
						if (keywordsDone.Add(material.Pointer))
						{
							if (!washerMaterials.Contains(material))
							{
								washerMaterials.Add(material);
							}
							Il2CppStringArray enabled = material.shaderKeywords;
							int key = 0;
							while (enabled != null && key < enabled.Length)
							{
								string name = enabled[key];
								if (!string.IsNullOrEmpty(name))
								{
									keywords?.Add(name);
									if (name.Contains("FOV", StringComparison.OrdinalIgnoreCase))
									{
										material.DisableKeyword(name);
										changed++;
									}
								}
								key++;
							}
						}
					}
					slot++;
				}
			}
			index++;
		}
		if (!keywordsLogged && keywords != null && keywords.Count > 0)
		{
			keywordsLogged = true;
			log.Msg("washer: material keywords " + string.Join(", ", keywords));
		}
		if (changed > 0 && projectionLogs++ < 5)
		{
			log.Msg($"washer: first-person projection switched off on {changed} material setting(s)");
		}
	}

	private void NeutralDepth()
	{
		float now = Time.unscaledTime;
		if (now >= nextPrune)
		{
			nextPrune = now + 1f;
			washerMaterials.RemoveAll((Material material) => (object)material == null || material == null);
			ExtraMaterials.RemoveAll((Material material) => (object)material == null || material == null);
			if (hasDepth.Count > 512)
			{
				hasDepth.Clear();
			}
		}
		Neutral(washerMaterials);
		Neutral(ExtraMaterials);
	}

	private void Neutral(System.Collections.Generic.List<Material> materials)
	{
		for (int index = 0; index < materials.Count; index++)
		{
			Material material = materials[index];
			if ((object)material == null)
			{
				continue;
			}
			if (!hasDepth.TryGetValue(material.Pointer, out (bool, bool) has))
			{
				if (material == null)
				{
					continue;
				}
				has = (minDistId != 0 && material.HasProperty(minDistId), scaleId != 0 && material.HasProperty(scaleId));
				hasDepth[material.Pointer] = has;
			}
			try
			{
				if (has.Item1 && material.GetFloat(minDistId) != 0f)
				{
					material.SetFloat(minDistId, 0f);
				}
				if (has.Item2 && material.GetFloat(scaleId) != 1f)
				{
					material.SetFloat(scaleId, 1f);
					if (!depthLogged)
					{
						depthLogged = true;
						log.Msg("washer: per-material depth squeeze neutralised");
					}
				}
			}
			catch
			{
				nextPrune = 0f;
			}
		}
	}

	private void DisablePositionToFov()
	{
		PositionToFOV fov = equipment.m_positionToFOV;
		if ((object)fov != null && !(fov == null) && ((object)disabledFov == null || !(disabledFov.Pointer == fov.Pointer) || fov.enabled))
		{
			fov.enabled = false;
			try
			{
				fov.ResetTransform();
			}
			catch
			{
			}
			disabledFov = fov;
			log.Msg("washer: PositionToFOV disabled");
		}
	}

	private void RefreshJets(Transform assembly, Transform root)
	{
		WashEquipment equipment = this.equipment;
		Il2CppReferenceArray<WashEquipment.NozzleInstance> instances = equipment.m_nozzleInstances;
		if (instances == null)
		{
			jetCount = 0;
			return;
		}
		Transform twinAssembly = root.Find("Third Person Visuals/EquipmentAnchor/PowerWasher_Assembly");
		int count = Math.Min(instances.Length, 8);
		int active = 1;
		try
		{
			active = equipment.m_activeNozzleCount;
		}
		catch
		{
		}
		bool multi = active > 1;
		for (int index = 0; index < count; index++)
		{
			WashEquipment.NozzleInstance instance = instances[index];
			NozzleAnchor nozzle = instance?.NozzleAnchor;
			if ((object)nozzle == null || nozzle == null)
			{
				anchors[index] = null;
				spawns[index] = null;
				anchorHasRest[index] = false;
				continue;
			}
			Transform anchor = nozzle.transform;
			if ((object)anchors[index] == null || anchors[index].Pointer != anchor.Pointer)
			{
				anchors[index] = anchor;
				anchorHasRest[index] = TwinRest(anchor, assembly, twinAssembly, out anchorRest[index]);
				twinHasRest[index] = anchorHasRest[index];
				twinRest[index] = anchorRest[index];
			}
			spawns[index] = nozzle.RaySpawnPoint;
			spawnRest[index] = Quaternion.identity;
			try
			{
				WashEquipment.NozzleRaycaster raycaster = instance.Raycaster;
				if (raycaster == null)
				{
					continue;
				}
				spawnRest[index] = Quaternion.Euler(raycaster.RaySpawnPointRotation);
				if (multi)
				{
					Vector3 offset = raycaster.NozzleAnchorOffset;
					if (twinHasRest[index])
					{
						offset.z = Mathf.Max(offset.z, twinRest[index].z);
					}
					if (twinHasRest[0])
					{
						offset.z = Mathf.Max(offset.z, twinRest[0].z);
					}
					anchorRest[index] = offset;
					anchorHasRest[index] = true;
				}
				else
				{
					anchorRest[index] = twinRest[index];
					anchorHasRest[index] = twinHasRest[index];
				}
			}
			catch
			{
			}
		}
		long multiKey = equipment.Pointer.ToInt64() ^ ((long)active << 56);
		if (multi && multiLogged != multiKey)
		{
			multiLogged = multiKey;
			System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
			for (int i = 0; i < count; i++)
			{
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(26, 5);
				Transform a = anchors[i];
				defaultInterpolatedStringHandler.AppendFormatted(((object)a != null && a != null) ? a.name : "?");
				defaultInterpolatedStringHandler.AppendLiteral(" at ");
				defaultInterpolatedStringHandler.AppendFormatted(anchorRest[i]);
				defaultInterpolatedStringHandler.AppendLiteral(" (own ");
				defaultInterpolatedStringHandler.AppendFormatted(twinHasRest[i] ? twinRest[i].ToString() : "-");
				defaultInterpolatedStringHandler.AppendLiteral(") ");
				defaultInterpolatedStringHandler.AppendLiteral("spawn ");
				Transform sp = spawns[i];
				defaultInterpolatedStringHandler.AppendFormatted(((object)sp != null && sp != null) ? sp.localPosition.ToString() : "-");
				defaultInterpolatedStringHandler.AppendLiteral(" turned ");
				defaultInterpolatedStringHandler.AppendFormatted(spawnRest[i].eulerAngles);
				parts.Add(defaultInterpolatedStringHandler.ToStringAndClear());
			}
			log.Msg($"washer: {count} jets (active {SafeActive()}): {string.Join("; ", parts)}");
		}
		for (int j = count; j < 8; j++)
		{
			anchors[j] = null;
			spawns[j] = null;
			anchorHasRest[j] = false;
		}
		jetCount = count;
	}

	private string SafeActive()
	{
		try
		{
			return ((object)equipment == null) ? "?" : equipment.m_activeNozzleCount.ToString();
		}
		catch
		{
			return "?";
		}
	}

	private static bool TwinRest(Transform anchor, Transform assembly, Transform? twinAssembly, out Vector3 rest)
	{
		anchor.GetLocalPositionAndRotation(out var local, out var localRotation);
		rest = new Vector3(0f, 0f, local.z);
		if ((object)twinAssembly == null || twinAssembly == null)
		{
			return true;
		}
		string path = anchor.name;
		System.Collections.Generic.List<(int, string)> steps = new System.Collections.Generic.List<(int, string)> { (anchor.GetSiblingIndex(), anchor.name) };
		Transform node = anchor.parent;
		while ((object)node != null && node != null)
		{
			if (node.Pointer == assembly.Pointer)
			{
				Transform twin = twinAssembly;
				object obj;
				for (int step = steps.Count - 1; step >= 0 && (object)twin != null; twin = (Transform)obj, step--)
				{
					var (index, name) = steps[step];
					if (index < twin.childCount)
					{
						Transform child = twin.GetChild(index);
						if ((object)child != null && child != null && child.name == name)
						{
							obj = child;
							continue;
						}
					}
					obj = null;
				}
				if ((object)twin == null || twin == null)
				{
					twin = twinAssembly.Find(path);
				}
				if ((object)twin != null && twin != null)
				{
					twin.GetLocalPositionAndRotation(out rest, out localRotation);
				}
				return true;
			}
			path = node.name + "/" + path;
			steps.Add((node.GetSiblingIndex(), node.name));
			node = node.parent;
		}
		return true;
	}

	private void HideArms(PlayerRig rig)
	{
		Transform pivot = rig.ArmsPivot;
		Transform assembly = rig.Assembly;
		if (hiddenFor != assembly.Pointer || hidden.Count == 0 || ++hideRefreshes >= 10)
		{
			hideRefreshes = 0;
			int before = hidden.Count;
			hidden.Clear();
			hiddenFor = assembly.Pointer;
			if ((object)pivot != null && pivot != null)
			{
				Collect(pivot, hidden, null);
			}
			CollectBody(assembly, hidden);
			if (hidden.Count > 0 && hidden.Count != before)
			{
				log.Msg($"washer: hiding {hidden.Count} first-person arm/hand renderer(s)");
			}
		}
		EnforceHidden();
	}

	private void EnforceHidden()
	{
		for (int index = 0; index < hidden.Count; index++)
		{
			Renderer renderer = hidden[index];
			if ((object)renderer != null && !(renderer == null) && !renderer.forceRenderingOff)
			{
				renderer.forceRenderingOff = true;
			}
		}
	}

	private static void Collect(Transform root, System.Collections.Generic.List<Renderer> into, System.Collections.Generic.HashSet<int>? exclude)
	{
		Il2CppArrayBase<Renderer> all = root.GetComponentsInChildren<Renderer>(includeInactive: true);
		if (all == null)
		{
			return;
		}
		for (int index = 0; index < all.Length; index++)
		{
			Renderer renderer = all[index];
			if ((object)renderer != null && !(renderer == null) && (exclude == null || !exclude.Contains(renderer.GetInstanceID())))
			{
				into.Add(renderer);
			}
		}
	}

	private static void CollectBody(Transform assembly, System.Collections.Generic.List<Renderer> into)
	{
		PowerWasherAssembler assembler = assembly.GetComponentInChildren<PowerWasherAssembler>(includeInactive: true);
		if ((object)assembler == null || assembler == null)
		{
			return;
		}
		System.Collections.Generic.HashSet<int> gun = new System.Collections.Generic.HashSet<int>();
		Add(gun, assembler.m_pressureGunRenderer);
		Add(gun, assembler.m_extensionRenderer);
		Il2CppSystem.Collections.Generic.List<MeshRenderer> nozzles = assembler.m_nozzleRenderers;
		if (nozzles != null)
		{
			for (int index = 0; index < nozzles.Count; index++)
			{
				Add(gun, nozzles[index]);
			}
		}
		Il2CppArrayBase<Renderer> all = assembly.GetComponentsInChildren<Renderer>(includeInactive: true);
		if (all == null)
		{
			return;
		}
		for (int i = 0; i < all.Length; i++)
		{
			Renderer renderer = all[i];
			if ((object)renderer != null && !(renderer == null) && !gun.Contains(renderer.GetInstanceID()) && ((object)renderer.TryCast<SkinnedMeshRenderer>() != null || (object)renderer.TryCast<MeshRenderer>() != null) && !UnderNozzle(renderer.transform, assembly))
			{
				into.Add(renderer);
			}
		}
	}

	private static void Add(System.Collections.Generic.HashSet<int> set, Renderer? renderer)
	{
		if ((object)renderer != null && renderer != null)
		{
			set.Add(renderer.GetInstanceID());
		}
	}

	private static bool UnderNozzle(Transform node, Transform stop)
	{
		Transform current = node;
		while ((object)current != null && current != null && current.Pointer != stop.Pointer)
		{
			if ((object)current.GetComponent<NozzleAnchor>() != null)
			{
				return true;
			}
			current = current.parent;
		}
		return false;
	}

	private static T? FindUnder<T>(Transform root) where T : Component
	{
		Il2CppArrayBase<T> all = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
		if (all == null)
		{
			return null;
		}
		for (int index = 0; index < all.Length; index++)
		{
			T candidate = all[index];
			if ((object)candidate != null && candidate != null && candidate.transform.IsChildOf(root))
			{
				return candidate;
			}
		}
		return null;
	}
}
