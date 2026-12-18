using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVLB;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace PowerWashVR.Game;

internal sealed class RenderTweaks
{
	private readonly MelonLogger.Instance log;

	private float nextScan = float.MaxValue;

	private int scansLeft;

	private string appliedMirror = "";

	private IntPtr smoothedBody;

	private IntPtr checkedController;

	private static readonly Dictionary<IntPtr, (UpscalingFilterSelection Filter, float Scale)> beforeFsr = new Dictionary<IntPtr, (UpscalingFilterSelection, float)>();

	private int lastTerrains = -1;

	private readonly System.Collections.Generic.HashSet<IntPtr> fixedTerrains = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly string[] OneEyeFeatures = new string[4] { "Buto", "LightScattering", "SceneOverlay", "ModulatedOutline" };

	private static readonly string[] OneEyeEffects = new string[3] { "ScreenSpaceLensFlare", "LensDistortion", "PaniniProjection" };

	private bool featuresListed;

	private int lastGrass = -1;

	private readonly System.Collections.Generic.HashSet<IntPtr> overridesLogged = new System.Collections.Generic.HashSet<IntPtr>();

	internal RenderTweaks(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void OnVrStarted(Settings settings)
	{
		try
		{
			XRSettings.eyeTextureResolutionScale = settings.ResolutionScale;
		}
		catch (Exception ex)
		{
			log.Warning("render: resolution scale not applied (" + ex.GetType().Name + ")");
		}
		appliedMirror = "";
		ResidentDrawer(settings);
		Fsr(settings);
		ScheduleScans();
	}

	private void ResidentDrawer(Settings settings)
	{
		try
		{
			List<RenderPipelineAsset> list = new List<RenderPipelineAsset>
			{
				GraphicsSettings.defaultRenderPipeline,
				QualitySettings.renderPipeline,
				GraphicsSettings.currentRenderPipeline
			};
			System.Collections.Generic.HashSet<IntPtr> seen = new System.Collections.Generic.HashSet<IntPtr>();
			foreach (RenderPipelineAsset item in list)
			{
				UniversalRenderPipelineAsset urp = item?.TryCast<UniversalRenderPipelineAsset>();
				if ((object)urp != null && !(urp == null) && seen.Add(urp.Pointer))
				{
					log.Msg($"render: \"{urp.name}\" GPU resident drawer {urp.m_GPUResidentDrawerMode}, GPU occlusion culling {urp.m_GPUResidentDrawerEnableOcclusionCullingInCameras}");
					if (!settings.GpuResidentDrawer)
					{
						urp.m_GPUResidentDrawerEnableOcclusionCullingInCameras = false;
						urp.m_GPUResidentDrawerMode = GPUResidentDrawerMode.Disabled;
						log.Msg("render: \"" + urp.name + "\" GPU resident drawer switched off");
					}
				}
			}
		}
		catch (Exception ex)
		{
			log.Warning($"render: GPU resident drawer not changed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private void Fsr(Settings settings)
	{
		ApplyFsr(Settings.FsrScale(settings.Fsr), log);
	}

	internal static void ApplyFsr(float scale, MelonLogger.Instance log)
	{
		Patches.FsrScale = scale;
		try
		{
			List<RenderPipelineAsset> list = new List<RenderPipelineAsset>
			{
				GraphicsSettings.defaultRenderPipeline,
				QualitySettings.renderPipeline,
				GraphicsSettings.currentRenderPipeline
			};
			System.Collections.Generic.HashSet<IntPtr> seen = new System.Collections.Generic.HashSet<IntPtr>();
			foreach (RenderPipelineAsset item in list)
			{
				UniversalRenderPipelineAsset urp = item?.TryCast<UniversalRenderPipelineAsset>();
				if ((object)urp == null || urp == null || !seen.Add(urp.Pointer))
				{
					continue;
				}
				(UpscalingFilterSelection, float) before;
				if (scale > 0f)
				{
					if (!beforeFsr.ContainsKey(urp.Pointer))
					{
						beforeFsr[urp.Pointer] = (urp.upscalingFilter, urp.renderScale);
					}
					urp.upscalingFilter = UpscalingFilterSelection.FSR;
					urp.fsrOverrideSharpness = true;
					urp.fsrSharpness = 0.9f;
					Patches.ForceRenderScale(urp, scale);
					log.Msg($"render: FSR 1 on \"{urp.name}\" (render scale {urp.renderScale:0.##}, filter {urp.upscalingFilter})");
				}
				else if (beforeFsr.TryGetValue(urp.Pointer, out before))
				{
					beforeFsr.Remove(urp.Pointer);
					(urp.upscalingFilter, _) = before;
					Patches.ForceRenderScale(urp, (Patches.RequestedRenderScale > 0f) ? Patches.RequestedRenderScale : before.Item2);
					log.Msg($"render: FSR 1 off on \"{urp.name}\" (render scale {urp.renderScale:0.##}, filter {urp.upscalingFilter})");
				}
			}
			if (scale <= 0f && seen.Count > 0 && beforeFsr.Count == 0)
			{
				log.Msg("render: FSR 1 off");
			}
		}
		catch (Exception ex)
		{
			log.Warning($"render: FSR 1 not applied ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private void LogTerrains()
	{
		try
		{
			Il2CppReferenceArray<Terrain> terrains = Terrain.activeTerrains;
			if (terrains == null)
			{
				return;
			}
			for (int index = 0; index < terrains.Length; index++)
			{
				Terrain terrain = terrains[index];
				if ((object)terrain == null || terrain == null || !fixedTerrains.Add(terrain.Pointer))
				{
					continue;
				}
				TerrainData data = terrain.terrainData;
				int num;
				if ((object)data != null && data != null)
				{
					Il2CppReferenceArray<TerrainLayer> list = data.terrainLayers;
					if (list != null)
					{
						num = list.Length;
						goto IL_0072;
					}
				}
				num = 0;
				goto IL_0072;
				IL_0072:
				int layers = num;
				if (terrain.drawInstanced)
				{
					terrain.drawInstanced = false;
				}
				if (layers > 4)
				{
					terrain.basemapDistance = 0f;
					log.Msg($"render: terrain \"{terrain.name}\" has {layers} texture layers; drawn from its base map (all layers, both eyes)");
				}
				else
				{
					log.Msg($"render: terrain \"{terrain.name}\" has {layers} texture layer(s); left as it is");
				}
			}
			if (terrains.Length == lastTerrains)
			{
				return;
			}
			lastTerrains = terrains.Length;
			for (int i = 0; i < terrains.Length && i < 6; i++)
			{
				Terrain terrain2 = terrains[i];
				if ((object)terrain2 != null && !(terrain2 == null))
				{
					TerrainData data2 = terrain2.terrainData;
					Material material = terrain2.materialTemplate;
					log.Msg($"render: terrain \"{terrain2.name}\" material \"{(((object)material == null || material == null) ? "none" : material.name)}\" shader \"{(((object)material == null || material == null || (object)material.shader == null) ? "default" : material.shader.name)}\", basemap distance {terrain2.basemapDistance}");
					log.Msg($"render: terrain \"{terrain2.name}\" draw instanced {terrain2.drawInstanced}, details {data2?.detailPrototypes.Length ?? 0} (density {terrain2.detailObjectDensity}, distance {terrain2.detailObjectDistance}), trees {data2?.treeInstanceCount ?? 0}, draw details {terrain2.drawTreesAndFoliage}");
				}
			}
		}
		catch (Exception ex)
		{
			log.Msg("render: terrain scan failed (" + ex.GetType().Name + ")");
		}
	}

	internal void OnSceneLoaded()
	{
		ScheduleScans();
	}

	private void ScheduleScans()
	{
		scansLeft = 3;
		nextScan = Time.unscaledTime + 1f;
	}

	internal void Update(Settings settings, PlayerRig rig)
	{
		ApplyMirror(settings);
		if (settings.SmoothPlayerBody)
		{
			SmoothBody(rig);
		}
		float now = Time.unscaledTime;
		if (!(now < nextScan))
		{
			if (scansLeft > 0)
			{
				scansLeft--;
				nextScan = now + 3f;
			}
			else
			{
				nextScan = now + 60f;
			}
			IEnumerable<string> features = settings.DisabledRenderFeatures.Concat(OneEyeFeatures);
			if (!settings.AmbientOcclusion)
			{
				features = features.Append("ScreenSpaceAmbientOcclusion");
			}
			DisableFeatures(features.ToArray());
			if (!settings.LightBeams)
			{
				DisableBeams();
			}
			LogTerrains();
			DisablePostEffects(settings.DisabledPostEffects.Concat(OneEyeEffects).ToArray());
		}
	}

	private void ApplyMirror(Settings settings)
	{
		if (appliedMirror.Length > 0)
		{
			return;
		}
		appliedMirror = "none";
		try
		{
			XRSettings.gameViewRenderMode = GameViewRenderMode.None;
			XRSettings.showDeviceView = false;
		}
		catch (Exception ex)
		{
			log.Warning("render: mirror mode not applied (" + ex.GetType().Name + ")");
		}
	}

	private void DisableBeams()
	{
		try
		{
			int beams = 0;
			int dust = 0;
			Il2CppReferenceArray<UnityEngine.Object> found = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<VolumetricLightBeam>());
			int index = 0;
			while (found != null && index < found.Length)
			{
				Behaviour beam = found[index]?.TryCast<Behaviour>();
				if ((object)beam != null && !(beam == null))
				{
					beam.gameObject.SetActive(value: false);
					beams++;
				}
				index++;
			}
			Il2CppReferenceArray<UnityEngine.Object> particles = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<VolumetricDustParticles>());
			int index2 = 0;
			while (particles != null && index2 < particles.Length)
			{
				Behaviour item = particles[index2]?.TryCast<Behaviour>();
				if ((object)item != null && !(item == null))
				{
					item.enabled = false;
					dust++;
				}
				index2++;
			}
			Il2CppReferenceArray<UnityEngine.Object> grass = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<ShellTextureGeometry>());
			int grassCount = grass?.Length ?? 0;
			if (grassCount != lastGrass)
			{
				int index3 = 0;
				while (grass != null && index3 < grass.Length && index3 < 6)
				{
					ShellTextureGeometry patch = grass[index3]?.TryCast<ShellTextureGeometry>();
					if ((object)patch != null && !(patch == null))
					{
						MeshRenderer mesh = patch.m_meshRenderer;
						log.Msg($"render: grass \"{patch.name}\" enabled {patch.isActiveAndEnabled} mode {patch.m_grassMode} hide mesh {patch.m_hideMesh} renderer {(((object)mesh == null || mesh == null) ? "none" : $"{mesh.enabled} \"{mesh.sharedMaterial?.name}\"")}");
					}
					index3++;
				}
			}
			if (beams + dust > 0 || grassCount != lastGrass)
			{
				log.Msg($"render: {beams} light beam(s) and {dust} dust effect(s) switched off; {grassCount} shell-grass patch(es) present (not drawn in VR, grass skips so far {Patches.GrassSkips})");
			}
			lastGrass = grassCount;
		}
		catch (Exception ex)
		{
			log.Warning("render: light beam scan failed (" + ex.GetType().Name + ")");
		}
	}

	private bool OverrideToOneEyeTarget(ScriptableRendererFeature feature)
	{
		try
		{
			DrawRendererFeatureData data = feature.TryCast<ObjectMaterialOverrideFeature>()?.m_passData;
			if (data == null)
			{
				return false;
			}
			Material material = data.Material;
			string description = $"\"{feature.name}\" material \"{(((object)material == null || material == null) ? "none" : material.name)}\" target {(data.CustomRenderTarget ? data.RenderTargetName : "camera")} layers {data.CullingMask.value} event {data.PassEvent}";
			if (!data.CustomRenderTarget)
			{
				if (overridesLogged.Add(feature.Pointer))
				{
					log.Msg("render: material override " + description + " left on");
				}
				return false;
			}
			if (overridesLogged.Add(feature.Pointer))
			{
				log.Msg("render: material override " + description + " left on");
			}
			return false;
		}
		catch (Exception ex)
		{
			log.Msg("render: material override not inspected (" + ex.GetType().Name + ")");
			return false;
		}
	}

	private static string Details(ScriptableRendererFeature feature)
	{
		try
		{
			RenderObjects.RenderObjectsSettings settings = feature.TryCast<RenderObjects>()?.settings;
			if (settings == null)
			{
				return "";
			}
			Material material = settings.overrideMaterial;
			RenderObjects.CustomCameraSettings camera = settings.cameraSettings;
			return $" (event {settings.Event}, layers {settings.filterSettings.LayerMask.value}, queue {settings.filterSettings.RenderQueueType}, override \"{(((object)material == null || material == null) ? "none" : material.name)}\", camera override {((camera != null && camera.overrideCamera) ? $"fov {camera.cameraFieldOfView}, offset {camera.offset}" : "none")})";
		}
		catch
		{
			return "";
		}
	}

	private void DisableFeatures(string[] names)
	{
		if (names.Length == 0)
		{
			return;
		}
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<ScriptableRendererFeature>());
			for (int index = 0; index < all.Length; index++)
			{
				ScriptableRendererFeature feature = all[index]?.TryCast<ScriptableRendererFeature>();
				if ((object)feature == null || !feature.isActive)
				{
					continue;
				}
				string type = feature.GetIl2CppType().Name;
				if (type == "ObjectMaterialOverrideFeature" && OverrideToOneEyeTarget(feature))
				{
					continue;
				}
				if (!Matches(type, names))
				{
					if (!featuresListed)
					{
						log.Msg($"render: {type} \"{feature.name}\" left on{Details(feature)}");
					}
				}
				else
				{
					feature.SetActive(active: false);
					log.Msg("render: " + type + " switched off");
				}
			}
			featuresListed = true;
		}
		catch (Exception ex)
		{
			featuresListed = true;
			log.Warning("render: renderer feature scan failed (" + ex.GetType().Name + ")");
		}
	}

	private void DisablePostEffects(string[] names)
	{
		if (names.Length == 0)
		{
			return;
		}
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<VolumeComponent>());
			int count = 0;
			for (int index = 0; index < all.Length; index++)
			{
				VolumeComponent component = all[index]?.TryCast<VolumeComponent>();
				if ((object)component != null && component.active && Matches(component.GetIl2CppType().Name, names))
				{
					component.active = false;
					count++;
				}
			}
			if (count > 0)
			{
				log.Msg($"render: {count} post effect(s) switched off");
			}
		}
		catch (Exception ex)
		{
			log.Warning("render: post effect scan failed (" + ex.GetType().Name + ")");
		}
	}

	private void SmoothBody(PlayerRig rig)
	{
		PlayerCameraController player = rig.Controller;
		if ((object)player == null || player.Pointer == checkedController)
		{
			return;
		}
		checkedController = player.Pointer;
		try
		{
			PhysicalCharacterController physical = player.m_controller;
			if ((object)physical == null || physical == null)
			{
				return;
			}
			Rigidbody body = physical.Rigidbody;
			if ((object)body != null && !(body == null) && !(body.Pointer == smoothedBody))
			{
				smoothedBody = body.Pointer;
				if (body.interpolation == RigidbodyInterpolation.None)
				{
					body.interpolation = RigidbodyInterpolation.Interpolate;
					log.Msg("render: player body interpolation on");
				}
			}
		}
		catch (Exception ex)
		{
			smoothedBody = new IntPtr(-1);
			log.Warning("render: player body not reachable (" + ex.GetType().Name + ")");
		}
	}

	private static bool Matches(string name, string[] fragments)
	{
		for (int index = 0; index < fragments.Length; index++)
		{
			if (name.Contains(fragments[index], StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}
