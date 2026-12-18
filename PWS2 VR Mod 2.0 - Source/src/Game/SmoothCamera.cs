using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PowerWashVR.Game;

internal sealed class SmoothCamera
{
	private readonly MelonLogger.Instance log;

	private GameObject? root;

	private Camera? camera;

	private Vector3 position;

	private Quaternion rotation = Quaternion.identity;

	private bool placed;

	private IntPtr copiedFrom;

	private RenderTexture? texture;

	private const int WasherLayers = 8192;

	private const int SprayLayer = 1048576;

	private bool active;

	private int sprayLogs;

	private float nextSprayLook;

	private readonly System.Collections.Generic.HashSet<IntPtr> sprayMaterialsSeen = new System.Collections.Generic.HashSet<IntPtr>();

	internal RenderTexture? Output
	{
		get
		{
			if (!Active)
			{
				return null;
			}
			return texture;
		}
	}

	internal bool Active
	{
		get
		{
			return active;
		}
		private set
		{
			active = value;
			Patches.KeepFirstPersonVisuals = value;
		}
	}

	internal SmoothCamera(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig, Settings settings, bool vr)
	{
		if (!vr || !settings.SmoothCamera || (object)rig.Camera == null || !rig.HasPose)
		{
			if (Active)
			{
				Active = false;
				if ((object)camera != null && camera != null)
				{
					camera.enabled = false;
					camera.targetTexture = null;
				}
				if ((object)texture != null && texture != null)
				{
					texture.Release();
				}
				texture = null;
				log.Msg("smooth camera: off, the window mirrors the right eye");
			}
			return;
		}
		Camera eye = rig.Camera;
		if ((object)camera == null || camera == null)
		{
			Build();
		}
		if ((object)camera == null || camera == null)
		{
			return;
		}
		if (UiPresenter.VoidActive)
		{
			int mask = 1 << Props.UiLayer;
			if (camera.cullingMask != mask)
			{
				camera.cullingMask = mask;
			}
			if (camera.clearFlags != CameraClearFlags.Color)
			{
				camera.clearFlags = CameraClearFlags.Color;
			}
			if (camera.backgroundColor != UiPresenter.VoidBlue)
			{
				camera.backgroundColor = UiPresenter.VoidBlue;
			}
			copiedFrom = IntPtr.Zero;
		}
		else if (copiedFrom != eye.Pointer)
		{
			copiedFrom = eye.Pointer;
			camera.cullingMask = eye.cullingMask | 0x2000 | 0x100000;
			try
			{
				UniversalAdditionalCameraData data = eye.GetUniversalAdditionalCameraData();
				UniversalAdditionalCameraData universalAdditionalCameraData = camera.GetUniversalAdditionalCameraData();
				universalAdditionalCameraData.requiresDepthTexture = true;
				universalAdditionalCameraData.requiresColorTexture = true;
				universalAdditionalCameraData.renderPostProcessing = data.renderPostProcessing;
				log.Msg($"smooth camera: eye culling mask {eye.cullingMask}, renderer {data.m_RendererIndex}, depth {data.requiresDepthOption}, colour {data.requiresColorOption}, post {data.renderPostProcessing}; own mask {camera.cullingMask}, depth and colour textures on");
			}
			catch (Exception ex)
			{
				log.Warning("smooth camera: camera data not copied (" + ex.GetType().Name + ")");
			}
			camera.clearFlags = eye.clearFlags;
			camera.backgroundColor = eye.backgroundColor;
			camera.nearClipPlane = Mathf.Max(0.02f, eye.nearClipPlane);
			camera.farClipPlane = eye.farClipPlane;
		}
		int width = Mathf.Max(320, Screen.width);
		int height = Mathf.Max(180, Screen.height);
		if ((object)texture == null || texture == null || texture.width != width || texture.height != height)
		{
			if ((object)texture != null && texture != null)
			{
				texture.Release();
			}
			texture = new RenderTexture(width, height, 24, RenderTextureFormat.Default)
			{
				name = "PowerWashVR Smooth Camera"
			};
			texture.Create();
			camera.targetTexture = texture;
		}
		camera.fieldOfView = settings.SmoothCameraFov;
		if (!camera.enabled)
		{
			camera.enabled = true;
		}
		Vector3 headPosition = rig.HeadPosition;
		Quaternion level = Quaternion.LookRotation(rig.HeadRotation * Vector3.forward, Vector3.up);
		if (!placed || (headPosition - position).sqrMagnitude > 1f)
		{
			position = headPosition;
			rotation = level;
			placed = true;
		}
		else
		{
			float t = MathUtil.Damp(Mathf.Max(0.01f, settings.SmoothCameraSmoothing), Time.unscaledDeltaTime);
			position = Vector3.Lerp(position, headPosition, Mathf.Min(1f, t * 3f));
			rotation = Quaternion.Slerp(rotation, level, t);
		}
		Apply(rig);
		if (Time.unscaledTime >= nextSprayLook)
		{
			nextSprayLook = Time.unscaledTime + 4f;
			InspectSpray();
		}
		if (!Active)
		{
			Active = true;
			log.Msg($"smooth camera: on ({settings.SmoothCameraFov:0}° field of view)");
		}
	}

	private void InspectSpray()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<SprayVfx>());
			int index = 0;
			while (all != null && index < all.Length)
			{
				SprayVfx spray = all[index]?.TryCast<SprayVfx>();
				if ((object)spray != null && !(spray == null))
				{
					Il2CppArrayBase<Renderer> renderers = spray.GetComponentsInChildren<Renderer>(includeInactive: true);
					bool log = Diag.Verbose && sprayLogs < 2 && spray.IsActive;
					List<string> parts = new List<string>();
					Il2CppStructArray<Plane> planes = GeometryUtility.CalculateFrustumPlanes(camera);
					int r = 0;
					while (renderers != null && r < renderers.Length)
					{
						Renderer renderer = renderers[r];
						if ((object)renderer != null && !(renderer == null))
						{
							int bit = 1 << renderer.gameObject.layer;
							if ((camera.cullingMask & bit) == 0 && BodyHider.Role(renderer).Length == 0)
							{
								camera.cullingMask |= bit;
								this.log.Msg($"spray: layer {renderer.gameObject.layer} (\"{renderer.name}\") added to the smooth camera");
							}
							Il2CppReferenceArray<Material> materials = renderer.sharedMaterials;
							List<string> notes = new List<string>();
							int slot = 0;
							while (materials != null && slot < materials.Length)
							{
								Material material = materials[slot];
								if ((object)material != null && !(material == null))
								{
									bool first = sprayMaterialsSeen.Add(material.Pointer);
									if (log | first)
									{
										notes.Add(Describe(material));
									}
									if (first)
									{
										Neutralise(material);
									}
								}
								slot++;
							}
							if (log && parts.Count < 12)
							{
								Bounds bounds = renderer.bounds;
								parts.Add($"{renderer.name}[{renderer.GetIl2CppType().Name} layer {renderer.gameObject.layer} {(renderer.enabled ? "on" : "off")}{(renderer.forceRenderingOff ? " forced-off" : "")} {(renderer.gameObject.activeInHierarchy ? "active" : "inactive")}{BodyHider.Role(renderer)} visible {renderer.isVisible} bounds {bounds.center:F2} size {bounds.size:F2} in view {GeometryUtility.TestPlanesAABB(planes, bounds)} dist {Vector3.Distance(bounds.center, camera.transform.position):F2} | {string.Join(" | ", notes)}]");
							}
						}
						r++;
					}
					if (log)
					{
						sprayLogs++;
						Transform parent = spray.transform.parent;
						string path = (((object)parent != null && parent != null) ? Path(parent) : "-");
						this.log.Msg($"spray ({sprayLogs}): \"{spray.name}\" under \"{path}\", smooth camera at {camera.transform.position:F2} near {camera.nearClipPlane:F2} far {camera.farClipPlane:F0} mask {camera.cullingMask}: " + string.Join("; ", parts));
					}
				}
				index++;
			}
		}
		catch (Exception ex)
		{
			if (sprayLogs++ < 6)
			{
				this.log.Msg($"spray: not inspected ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	private static string Describe(Material material)
	{
		Il2CppStringArray keywords = material.shaderKeywords;
		List<string> values = new List<string>();
		(string, int)[] array = new (string, int)[3]
		{
			("fovToggle", WasherFixes.ToggleProperty),
			("minDist", WasherFixes.MinDistProperty),
			("depthScale", WasherFixes.ScaleProperty)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (label, id) = array[i];
			if (id != 0 && material.HasProperty(id))
			{
				values.Add($"{label} {material.GetFloat(id):0.##}");
			}
		}
		return $"{material.shader.name} queue {material.renderQueue} keywords [{((keywords == null) ? "" : string.Join(",", keywords))}] {string.Join(" ", values)}";
	}

	private void Neutralise(Material material)
	{
		bool changed = false;
		if (WasherFixes.ToggleProperty != 0 && material.HasProperty(WasherFixes.ToggleProperty) && material.GetFloat(WasherFixes.ToggleProperty) != 0f)
		{
			material.SetFloat(WasherFixes.ToggleProperty, 0f);
			changed = true;
		}
		Il2CppStringArray keywords = material.shaderKeywords;
		int key = 0;
		while (keywords != null && key < keywords.Length)
		{
			string name = keywords[key];
			if (name != null && name.Contains("FOV", StringComparison.OrdinalIgnoreCase))
			{
				material.DisableKeyword(name);
				changed = true;
			}
			key++;
		}
		if ((WasherFixes.MinDistProperty != 0 && material.HasProperty(WasherFixes.MinDistProperty)) || (WasherFixes.ScaleProperty != 0 && material.HasProperty(WasherFixes.ScaleProperty)))
		{
			WasherFixes.ExtraMaterials.Add(material);
			changed = true;
		}
		if (changed)
		{
			log.Msg("spray: first-person projection switched off on \"" + material.name + "\"");
		}
	}

	private static string Path(Transform node)
	{
		List<string> names = new List<string>();
		Transform current = node;
		while ((object)current != null && current != null && names.Count < 8)
		{
			names.Add(current.name);
			current = current.parent;
		}
		names.Reverse();
		return string.Join("/", names);
	}

	internal void Reapply(PlayerRig rig)
	{
		if (Active && rig.HasPose)
		{
			Apply(rig);
		}
	}

	private void Apply(PlayerRig rig)
	{
		if ((object)camera != null && !(camera == null))
		{
			Quaternion toWorld = rig.TrackingToWorldRotation;
			camera.transform.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * position, toWorld * rotation);
		}
	}

	private void Build()
	{
		try
		{
			root = new GameObject("PowerWashVR Smooth Camera");
			UnityEngine.Object.DontDestroyOnLoad(root);
			camera = root.AddComponent<Camera>();
			BodyHider.SmoothCameraPointer = camera.Pointer;
			camera.stereoTargetEye = StereoTargetEyeMask.None;
			camera.depth = -50f;
			camera.enabled = false;
			placed = false;
			copiedFrom = IntPtr.Zero;
		}
		catch (Exception ex)
		{
			log.Warning($"smooth camera: not created ({ex.GetType().Name}: {ex.Message})");
			camera = null;
		}
	}
}
