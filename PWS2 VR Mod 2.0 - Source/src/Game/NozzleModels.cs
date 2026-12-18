using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace PowerWashVR.Game;

internal sealed class NozzleModels
{
	private sealed class Request
	{
		internal AsyncOperationHandle<GameObject>? Handle;

		internal GameObject? Model;

		internal bool Failed;

		internal float Deadline;

		internal BaseEquipmentData? Data;
	}

	private readonly MelonLogger.Instance log;

	private GameObject? holder;

	private readonly Dictionary<int, Request> requests = new Dictionary<int, Request>();

	private readonly float maxLength;

	private readonly Queue<BaseEquipmentData> preload = new Queue<BaseEquipmentData>();

	private readonly System.Collections.Generic.HashSet<int> queued = new System.Collections.Generic.HashSet<int>();

	private readonly Dictionary<IntPtr, Material> plain = new Dictionary<IntPtr, Material>();

	private static int toggleId;

	internal NozzleModels(MelonLogger.Instance log, float maxLength = 0.25f)
	{
		this.log = log;
		this.maxLength = maxLength;
	}

	internal void Preload(BaseEquipmentData item)
	{
		if ((object)item != null && !(item == null) && !requests.ContainsKey(item.UniqueId) && queued.Add(item.UniqueId))
		{
			preload.Enqueue(item);
		}
	}

	internal void Tick()
	{
		while (preload.Count > 0)
		{
			BaseEquipmentData item = preload.Dequeue();
			queued.Remove(item.UniqueId);
			if ((object)item != null && !(item == null) && !requests.ContainsKey(item.UniqueId))
			{
				Get(item);
				return;
			}
		}
		if (Time.frameCount % 10 != 0)
		{
			return;
		}
		foreach (var (_, request2) in requests)
		{
			if ((object)request2.Model == null && !request2.Failed && request2.Handle != null && (object)request2.Data != null)
			{
				Poll(request2.Data, request2);
			}
		}
	}

	internal GameObject? Get(BaseEquipmentData nozzle)
	{
		int id = nozzle.UniqueId;
		if (!requests.TryGetValue(id, out Request request))
		{
			request = new Request
			{
				Data = nozzle
			};
			requests[id] = request;
			Start(nozzle, request);
		}
		if ((object)request.Model != null || request.Failed)
		{
			return request.Model;
		}
		Poll(nozzle, request);
		return request.Model;
	}

	private void Start(BaseEquipmentData nozzle, Request request)
	{
		try
		{
			EnsureHolder();
			AssetReferenceGameObject reference = nozzle.Prefab;
			if (reference == null || !reference.RuntimeKeyIsValid())
			{
				request.Failed = true;
				return;
			}
			request.Handle = Addressables.InstantiateAsync(reference.RuntimeKey, holder.transform);
			request.Deadline = Time.unscaledTime + 15f;
		}
		catch (Exception ex)
		{
			request.Failed = true;
			log.Msg("belt: nozzle model not loadable (" + ex.GetType().Name + "); using a plain token");
		}
	}

	private void Poll(BaseEquipmentData nozzle, Request request)
	{
		AsyncOperationHandle<GameObject> handle = request.Handle;
		if (handle == null)
		{
			request.Failed = true;
			return;
		}
		try
		{
			if (!handle.IsDone)
			{
				if (Time.unscaledTime > request.Deadline)
				{
					request.Failed = true;
				}
				return;
			}
			if (handle.Status != AsyncOperationStatus.Succeeded || (object)handle.Result == null || handle.Result == null)
			{
				request.Failed = true;
				return;
			}
			request.Model = Copy(handle.Result, nozzle.name);
			UnityEngine.Object.Destroy(handle.Result);
			request.Handle = null;
			if ((object)request.Model == null)
			{
				request.Failed = true;
			}
		}
		catch (Exception ex)
		{
			request.Failed = true;
			log.Msg("belt: nozzle model failed (" + ex.GetType().Name + ")");
		}
	}

	private GameObject? Copy(GameObject source, string name)
	{
		Il2CppArrayBase<MeshFilter> filters = source.GetComponentsInChildren<MeshFilter>(includeInactive: true);
		if (filters == null || filters.Length == 0)
		{
			return null;
		}
		GameObject model = new GameObject("Nozzle model " + name);
		model.SetActive(value: false);
		model.transform.SetParent(holder.transform, worldPositionStays: false);
		Transform root = source.transform;
		Bounds bounds = default;
		bool any = false;
		for (int index = 0; index < filters.Length; index++)
		{
			MeshFilter filter = filters[index];
			Mesh mesh = (((object)filter == null || filter == null) ? null : filter.sharedMesh);
			MeshRenderer renderer = filter?.GetComponent<MeshRenderer>();
			if ((object)mesh != null && !(mesh == null) && (object)renderer != null && !(renderer == null))
			{
				GameObject part = new GameObject(filter.name);
				part.transform.SetParent(model.transform, worldPositionStays: false);
				Transform transform = filter.transform;
				part.transform.localPosition = root.InverseTransformPoint(transform.position);
				part.transform.localRotation = Quaternion.Inverse(root.rotation) * transform.rotation;
				part.transform.localScale = transform.lossyScale;
				part.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer meshRenderer = part.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterials = Plain(renderer.sharedMaterials);
				meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
				Bounds local = mesh.bounds;
				Vector3 centre = part.transform.localPosition + part.transform.localRotation * Vector3.Scale(local.center, part.transform.localScale);
				Vector3 size = Vector3.Scale(local.size, part.transform.localScale);
				if (!any)
				{
					bounds = new Bounds(centre, size);
					any = true;
				}
				else
				{
					bounds.Encapsulate(new Bounds(centre, size));
				}
			}
		}
		if (!any)
		{
			UnityEngine.Object.Destroy(model);
			return null;
		}
		Vector3 extent = bounds.size;
		Vector3 fromDirection;
		if (extent.x >= extent.y && extent.x >= extent.z)
		{
			fromDirection = Vector3.right;
		}
		else
		{
			fromDirection = ((extent.y >= extent.z) ? Vector3.up : Vector3.forward);
		}
		Quaternion turn = Quaternion.FromToRotation(fromDirection, Vector3.forward);
		GameObject wrapper = new GameObject("Nozzle " + name);
		wrapper.SetActive(value: false);
		wrapper.transform.SetParent(holder.transform, worldPositionStays: false);
		model.transform.SetParent(wrapper.transform, worldPositionStays: false);
		model.transform.localRotation = turn;
		model.transform.localPosition = -(turn * bounds.center);
		float length = Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z));
		if (length > maxLength || length < 0.02f)
		{
			model.transform.localScale = Vector3.one * (0.08f / Mathf.Max(0.0001f, length));
		}
		model.SetActive(value: true);
		return wrapper;
	}

	private static int ToggleId()
	{
		if (WasherFixes.ToggleProperty != 0)
		{
			return WasherFixes.ToggleProperty;
		}
		if (toggleId != 0)
		{
			return toggleId;
		}
		try
		{
			CharacterVisualsFirstPerson visuals = UnityEngine.Object.FindObjectOfType<CharacterVisualsFirstPerson>();
			if ((object)visuals != null && visuals != null)
			{
				toggleId = visuals.m_fovTogglePropID;
			}
		}
		catch
		{
		}
		return toggleId;
	}

	internal Material PlainOf(Material material)
	{
		return Plain(new Material[1] { material })[0];
	}

	private Material[] Plain(Material[] source)
	{
		Material[] result = new Material[source.Length];
		for (int index = 0; index < source.Length; index++)
		{
			Material material = source[index];
			if ((object)material == null || material == null)
			{
				continue;
			}
			if (!plain.TryGetValue(material.Pointer, out Material copy) || copy == null)
			{
				copy = new Material(material)
				{
					name = material.name + " (plain)"
				};
				try
				{
					Il2CppStringArray keywords = copy.shaderKeywords;
					int key = 0;
					while (keywords != null && key < keywords.Length)
					{
						if (!string.IsNullOrEmpty(keywords[key]) && keywords[key].Contains("FOV", StringComparison.OrdinalIgnoreCase))
						{
							copy.DisableKeyword(keywords[key]);
						}
						key++;
					}
					Shader shader = copy.shader;
					int count = shader?.GetPropertyCount() ?? 0;
					for (int property = 0; property < count; property++)
					{
						string name = shader.GetPropertyName(property);
						ShaderPropertyType type = shader.GetPropertyType(property);
						if (name != null && (type == ShaderPropertyType.Float || type == ShaderPropertyType.Range) && name.Contains("FOV", StringComparison.OrdinalIgnoreCase) && name.Contains("Toggle", StringComparison.OrdinalIgnoreCase))
						{
							copy.SetFloat(name, 0f);
						}
					}
					int toggle = ToggleId();
					if (toggle != 0 && copy.HasProperty(toggle))
					{
						copy.SetFloat(toggle, 0f);
					}
				}
				catch
				{
				}
				plain[material.Pointer] = copy;
			}
			result[index] = copy;
		}
		return result;
	}

	private void EnsureHolder()
	{
		if ((object)holder == null || !(holder != null))
		{
			holder = new GameObject("PowerWashVR Nozzle Models");
			holder.SetActive(value: false);
			UnityEngine.Object.DontDestroyOnLoad(holder);
		}
	}
}
