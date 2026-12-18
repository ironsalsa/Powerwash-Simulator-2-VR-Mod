using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace PowerWashVR.Game;

internal sealed class BodyHider
{
	private sealed class Entry
	{
		internal Renderer Renderer;

		internal ShadowCastingMode Shadows;

		internal bool FirstPerson;

		internal bool Enabled;
	}

	private readonly MelonLogger.Instance log;

	private float nextScan;

	private System.IntPtr scannedFor;

	private bool hidden;

	private int count;

	private bool loggedCamera;

	private readonly List<Entry> entries = new List<Entry>();

	private readonly System.Collections.Generic.HashSet<System.IntPtr> known = new System.Collections.Generic.HashSet<System.IntPtr>();

	private int lastHierarchy = -1;

	private Transform? thirdRoot;

	private Transform? firstRoot;

	private PlayerCharacter? lastCharacter;

	private PlayerRig? lastRig;

	private static BodyHider? instance;

	private bool perCamera;

	private bool cameraHidden;

	private float lastEyeBegin = -1f;

	private float hiddenSince = -1f;

	internal static System.IntPtr EyeCamera;

	internal static System.IntPtr SmoothCameraPointer;

	private int HierarchySize()
	{
		return (((object)thirdRoot != null && thirdRoot != null) ? thirdRoot.hierarchyCount : 0) + (((object)firstRoot != null && firstRoot != null) ? (firstRoot.hierarchyCount * 7919) : 0);
	}

	private void CatchRebuild()
	{
		if ((object)lastCharacter == null || lastCharacter == null || lastRig == null)
		{
			return;
		}
		int size = HierarchySize();
		if (size != lastHierarchy)
		{
			lastHierarchy = size;
			Scan(lastCharacter, lastRig);
			if (hidden)
			{
				Hide();
			}
		}
	}

	internal BodyHider(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig, GameState state)
	{
		PlayerCharacter character = state.Character;
		bool show = (object)character == null || ShowsBody(state.StateName);
		if ((object)character != null && state.Mode != UiMode.Menu && Time.frameCount % 15 == 0)
		{
			try
			{
				if (character.CameraMode == PlayerCameraMode.ThirdPerson)
				{
					character.SetCameraMode(PlayerCameraMode.FirstPerson);
					if (!loggedCamera)
					{
						loggedCamera = true;
						log.Msg("body: the game switched to third person; switched back to first person");
					}
				}
			}
			catch
			{
			}
		}
		Camera eye = rig.Camera;
		EyeCamera = (((object)eye != null && eye != null) ? eye.Pointer : System.IntPtr.Zero);
		if (perCamera && hidden && EyeCamera != System.IntPtr.Zero)
		{
			if (hiddenSince < 0f)
			{
				hiddenSince = Time.unscaledTime;
			}
			if (Time.unscaledTime - hiddenSince > 3f && Time.unscaledTime - lastEyeBegin > 3f)
			{
				perCamera = false;
				log.Warning("body: the per-camera hook does not see the eyes render; hiding the body for every camera");
				Hide();
			}
		}
		else if (!hidden)
		{
			hiddenSince = -1f;
		}
		bool changed = false;
		lastCharacter = character;
		lastRig = rig;
		if ((object)character != null)
		{
			try
			{
				BaseCharacterVisuals third = character.ThirdPersonVisuals;
				BaseCharacterVisuals first = character.FirstPersonVisuals;
				thirdRoot = (((object)third != null && third != null) ? third.transform : null);
				firstRoot = (((object)first != null && first != null) ? first.transform : null);
				int size = HierarchySize();
				changed = size != lastHierarchy;
				lastHierarchy = size;
			}
			catch
			{
			}
		}
		if ((object)character != null && (changed || Time.unscaledTime >= nextScan))
		{
			nextScan = Time.unscaledTime + 1f;
			if (character.Pointer != scannedFor)
			{
				Restore();
				entries.Clear();
				known.Clear();
				scannedFor = character.Pointer;
			}
			Scan(character, rig);
			if (!show)
			{
				Hide();
			}
		}
		if (show && hidden)
		{
			Restore();
		}
		else if (!show && (!hidden || Time.frameCount % 30 == 0))
		{
			Hide();
		}
		if (Time.frameCount % 600 == 0)
		{
			entries.RemoveAll((Entry entry) => (object)entry.Renderer == null || entry.Renderer == null);
		}
	}

	private static bool ShowsBody(string state)
	{
		if (!state.Contains("JobComplete", System.StringComparison.Ordinal) && !state.Contains("Cutscene", System.StringComparison.Ordinal))
		{
			return state.Contains("Customisation", System.StringComparison.Ordinal);
		}
		return true;
	}

	private void Scan(PlayerCharacter character, PlayerRig rig)
	{
		int before = entries.Count;
		Collect(character.ThirdPersonVisuals, firstPerson: false, rig);
		Collect(character.FirstPersonVisuals, firstPerson: true, rig);
		if (entries.Count != before)
		{
			count = entries.Count;
			log.Msg($"body: {count} body renderer(s) kept out of view");
		}
	}

	private void Collect(BaseCharacterVisuals? visuals, bool firstPerson, PlayerRig rig)
	{
		if ((object)visuals == null || visuals == null)
		{
			return;
		}
		Il2CppArrayBase<Renderer> renderers = visuals.GetComponentsInChildren<Renderer>(includeInactive: true);
		if (renderers == null)
		{
			return;
		}
		Transform anchor = rig.Anchor;
		_ = rig.ArmsPivot;
		for (int index = 0; index < renderers.Length; index++)
		{
			Renderer renderer = renderers[index];
			if ((object)renderer != null && !(renderer == null) && !known.Contains(renderer.Pointer))
			{
				Transform transform = renderer.transform;
				if ((!firstPerson || (object)anchor == null || !(anchor != null) || !transform.IsChildOf(anchor)) && ((object)renderer.TryCast<SkinnedMeshRenderer>() != null || (object)renderer.TryCast<MeshRenderer>() != null))
				{
					known.Add(renderer.Pointer);
					entries.Add(new Entry
					{
						Renderer = renderer,
						Shadows = renderer.shadowCastingMode,
						FirstPerson = firstPerson,
						Enabled = renderer.enabled
					});
				}
			}
		}
	}

	private void Hide()
	{
		hidden = true;
		foreach (Entry entry in entries)
		{
			Renderer renderer = entry.Renderer;
			if ((object)renderer == null || renderer == null)
			{
				continue;
			}
			if (entry.FirstPerson)
			{
				if (!renderer.forceRenderingOff)
				{
					renderer.forceRenderingOff = true;
				}
			}
			else if (!perCamera && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
			{
				renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
			}
		}
	}

	internal static string Role(Renderer renderer)
	{
		BodyHider self = instance;
		if (self == null)
		{
			return "";
		}
		foreach (Entry entry in self.entries)
		{
			if ((object)entry.Renderer != null && entry.Renderer != null && entry.Renderer.Pointer == renderer.Pointer)
			{
				return entry.FirstPerson ? " body-hider:first-person" : " body-hider:third-person";
			}
		}
		return "";
	}

	internal void InstallCameraHooks()
	{
		instance = this;
		try
		{
			Il2CppSystem.Action<ScriptableRenderContext, Camera> begin = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Camera>>(new System.Action<ScriptableRenderContext, Camera>(OnBeginCamera));
			Il2CppSystem.Action<ScriptableRenderContext, Camera>? value = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Camera>>(new System.Action<ScriptableRenderContext, Camera>(OnEndCamera));
			RenderPipelineManager.add_beginCameraRendering(begin);
			RenderPipelineManager.add_endCameraRendering(value);
			perCamera = true;
			log.Msg("body: hidden per camera (the game's own captures still see the player)");
		}
		catch (System.Exception ex)
		{
			perCamera = false;
			log.Warning("body: per-camera hiding not available (" + ex.GetType().Name + "); the body is hidden for every camera");
		}
	}

	private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
	{
		if ((object)camera != null && SmoothCameraPointer != System.IntPtr.Zero && camera.Pointer == SmoothCameraPointer)
		{
			WasherFixes.BeforeOtherCamera();
		}
		BodyHider self = instance;
		if (self == null || !self.perCamera || !self.hidden || (object)camera == null)
		{
			return;
		}
		System.IntPtr pointer = camera.Pointer;
		if (pointer != EyeCamera && pointer != SmoothCameraPointer)
		{
			return;
		}
		try
		{
			self.CatchRebuild();
			Backpack.BeforeCamera();
		}
		catch
		{
		}
		self.cameraHidden = true;
		self.lastEyeBegin = Time.unscaledTime;
		foreach (Entry entry in self.entries)
		{
			Renderer renderer = entry.Renderer;
			if (!entry.FirstPerson && (object)renderer != null && !(renderer == null))
			{
				renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
			}
		}
	}

	private static void OnEndCamera(ScriptableRenderContext context, Camera camera)
	{
		BodyHider self = instance;
		if (self == null || !self.cameraHidden)
		{
			return;
		}
		self.cameraHidden = false;
		foreach (Entry entry in self.entries)
		{
			Renderer renderer = entry.Renderer;
			if (!entry.FirstPerson && (object)renderer != null && !(renderer == null))
			{
				renderer.shadowCastingMode = entry.Shadows;
			}
		}
	}

	private void Restore()
	{
		hidden = false;
		foreach (Entry entry in entries)
		{
			Renderer renderer = entry.Renderer;
			if ((object)renderer != null && !(renderer == null))
			{
				if (entry.FirstPerson)
				{
					renderer.forceRenderingOff = false;
				}
				else
				{
					renderer.shadowCastingMode = entry.Shadows;
				}
			}
		}
	}
}
