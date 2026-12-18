using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppFuturLab;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.RadialMenu;
using Il2CppFuturLab.PW2.UI.Widgets.HUD;
using Il2CppFuturLab.Settings;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using Il2CppSystem.Threading.Tasks;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal static class Patches
{
	internal static bool VrActive;

	internal static System.Action? CameraPreRender;

	internal static System.Action? CameraPostRender;

	internal static bool WheelForced;

	internal static Vector2 WheelDirection;

	internal static bool FireWanted;

	internal static System.IntPtr InputPointer;

	internal static long FireReads;

	private static MelonLogger.Instance? patchLog;

	private static bool packsInstalled;

	private static int interactionErrors;

	internal static long GrassSkips;

	internal static System.IntPtr LastClickedButton;

	internal static int LastClickedFrame = -1;

	internal static bool ButtonHookSeen;

	internal static bool SoundHookSeen;

	internal static int PipelineApplySkips;

	internal static string PipelineApplied = "";

	internal static float DeferredRenderScale = -1f;

	private static System.IntPtr packState;

	private static int packCount;

	internal static int DataLogSkips;

	internal static string DataLogKinds = "";

	internal static int ResolutionSkips;

	private static int renderScaleBlocks;

	internal static float FsrScale;

	internal static float RequestedRenderScale = -1f;

	private static bool forcingScale;

	private static bool writingFlat;

	internal static bool AimValid;

	internal static Vector3 AimPosition;

	internal static Quaternion AimRotation = Quaternion.identity;

	private static int aimDepth;

	private static Vector3 savedPosition;

	private static Quaternion savedRotation;

	private static Transform? savedTransform;

	internal static PlayerInteractionManager? Interaction;

	internal static System.IntPtr LocalPlayer;

	private static int aimFrame = -1;

	private static int aimResets;

	internal static bool KeepFirstPersonVisuals;

	private static bool inPreRender;

	private static bool restoring;

	private static readonly System.Collections.Generic.List<(PowerWasherAssembler Assembler, GameLayer Layer)> fpLayers = new System.Collections.Generic.List<(PowerWasherAssembler, GameLayer)>();

	private static readonly System.Collections.Generic.List<(CharacterVisualsFirstPerson Visuals, bool On)> fpRenderers = new System.Collections.Generic.List<(CharacterVisualsFirstPerson, bool)>();

	internal static System.IntPtr LocalController;

	private static bool recordingLocal;

	internal static int RenderScaleBlocks => renderScaleBlocks;

	internal static void InstallPacks(HarmonyLib.Harmony harmony, MelonLogger.Instance log)
	{
		if (!packsInstalled)
		{
			packsInstalled = true;
			if (patchLog == null)
			{
				patchLog = log;
			}
			Prefix(harmony, log, Find(typeof(JobPackSelectionState), "PopulateScreen", null), "BeforePopulatePacks", "JobPackSelectionState.PopulateScreen");
			Prefix(harmony, log, typeof(UniversalRenderPipelineAsset).GetProperty("renderScale")?.GetSetMethod(), "BeforeRenderScaleSet", "UniversalRenderPipelineAsset.renderScale (set)");
		}
	}

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance log)
	{
		patchLog = log;
		Prefix(harmony, log, Find(typeof(SettingsSaveManager), "TrySave", new System.Type[1] { typeof(string) }), "BeforeSettingsWrite", "SettingsSaveManager.TrySave(string)");
		Prefix(harmony, log, Find(typeof(RenderScaleSettingStrategy), "HandleSettingChanged", null), "BeforeRenderScale", "RenderScaleSettingStrategy.HandleSettingChanged");
		Prefix(harmony, log, Find(typeof(SettingsSaveManager), "GetDataLogString", null), "BeforeDataLogString", "SettingsSaveManager.GetDataLogString");
		InstallPacks(harmony, log);
		Prefix(harmony, log, Find(typeof(SettingsScreenState), "SendUnboundControlsWarningToastIfNeeded", System.Type.EmptyTypes), "SkipInVr", "SettingsScreenState.SendUnboundControlsWarningToastIfNeeded");
		Prefix(harmony, log, Find(typeof(KeyRebindingController), "AreControlsUnbound", System.Type.EmptyTypes), "NotUnboundInVr", "KeyRebindingController.AreControlsUnbound");
		Prefix(harmony, log, Find(typeof(TutorialWidget), "DisplayNewTutorialStep", null), "SkipInVr", "TutorialWidget.DisplayNewTutorialStep");
		Prefix(harmony, log, Find(typeof(FurnitureInventoryItem), "OnItemClicked", System.Type.EmptyTypes), "BeforeFurnitureItemClicked", "FurnitureInventoryItem.OnItemClicked");
		MethodInfo[] methods = typeof(Screen).GetMethods(BindingFlags.Static | BindingFlags.Public);
		foreach (MethodInfo method in methods)
		{
			if (method.Name == "SetResolution" && method.ReturnType == typeof(void) && method.GetParameters().All((ParameterInfo parameter) => !parameter.ParameterType.IsByRef))
			{
				Prefix(harmony, log, method, "BeforeSetResolution", "Screen.SetResolution(" + string.Join(", ", from parameter in method.GetParameters()
					select parameter.ParameterType.Name) + ")");
			}
		}
		Prefix(harmony, log, Find(typeof(WashEquipment), "SetWashDirection", System.Type.EmptyTypes), "SkipWhileVr", "WashEquipment.SetWashDirection");
		Postfix(harmony, log, Find(typeof(WashEquipment), "RaycastUpdate", System.Type.EmptyTypes), "AfterRaycastUpdate", "WashEquipment.RaycastUpdate");
		Postfix(harmony, log, Find(typeof(PlayerCameraController), "OnPlayerCameraPreRender", null), "AfterCameraPreRender", "PlayerCameraController.OnPlayerCameraPreRender");
		Postfix(harmony, log, typeof(BaseInput).GetProperty("Fire", BindingFlags.Instance | BindingFlags.Public)?.GetGetMethod(), "AfterFire", "BaseInput.get_Fire");
		Postfix(harmony, log, Find(typeof(PlayerCameraController), "OnPlayerCameraPostRender", null), "AfterCameraPostRender", "PlayerCameraController.OnPlayerCameraPostRender");
		System.Type manager = typeof(PlayerInteractionManager);
		string[] array = new string[4] { "Update", "FixedUpdate", "LateUpdate", "RefreshTargetAndUpdatePrompts" };
		foreach (string name in array)
		{
			MethodInfo target = Find(manager, name, System.Type.EmptyTypes);
			Prefix(harmony, log, target, "BeforeInteraction", "PlayerInteractionManager." + name);
			Postfix(harmony, log, target, "AfterSelect", "PlayerInteractionManager." + name + " (after)");
			Finalizer(harmony, log, target, "PlayerInteractionManager." + name + " (on error)");
		}
		MethodInfo onInput = Find(manager, "OnInteractInput", null);
		Prefix(harmony, log, onInput, "BeforeInteraction", "PlayerInteractionManager.OnInteractInput");
		Postfix(harmony, log, onInput, "AfterSelect", "PlayerInteractionManager.OnInteractInput (after)");
		Finalizer(harmony, log, onInput, "PlayerInteractionManager.OnInteractInput (on error)");
		Prefix(harmony, log, Find(typeof(PlayerCameraController), "OnPlayerCameraPreRender", null), "BeforePlayerPreRender", "PlayerCameraController.OnPlayerCameraPreRender (before)");
		Postfix(harmony, log, Find(typeof(PowerWasherAssembler), "SetVisualsLayer", null), "AfterSetVisualsLayer", "PowerWasherAssembler.SetVisualsLayer");
		Postfix(harmony, log, Find(typeof(CharacterVisualsFirstPerson), "SetRenderersEnabled", null), "AfterSetRenderersEnabled", "CharacterVisualsFirstPerson.SetRenderersEnabled");
		Postfix(harmony, log, Find(typeof(PlayerCameraController), "OnPlayerCameraPostRender", null), "KeepFirstPerson", "PlayerCameraController.OnPlayerCameraPostRender (first person)");
		Prefix(harmony, log, Find(typeof(RadialMenuUI), "UpdateInput", new System.Type[2]
		{
			typeof(Vector2),
			typeof(RadialMenuInputMode)
		}), "BeforeWheelInput", "RadialMenuUI.UpdateInput");
		Prefix(harmony, log, Find(typeof(ShellTextureGeometry), "Update", System.Type.EmptyTypes), "SkipGrass", "ShellTextureGeometry.Update");
		Postfix(harmony, log, Find(typeof(FuturButton), "OnClick", System.Type.EmptyTypes), "AfterButtonClick", "FuturButton.OnClick");
		Postfix(harmony, log, Find(typeof(PlayFmodEventOnButtonPress), "OnButtonClick", System.Type.EmptyTypes), "AfterButtonSound", "PlayFmodEventOnButtonPress.OnButtonClick");
		Prefix(harmony, log, Find(typeof(GraphicsPipelineManager), "ApplySettings", null), "BeforePipelineApply", "GraphicsPipelineManager.ApplySettings");
		Prefix(harmony, log, Find(typeof(PlayerCharacter), "SetCameraMode", new System.Type[1] { typeof(PlayerCameraMode) }), "BeforeSetCameraMode", "PlayerCharacter.SetCameraMode");
		System.Type couch = typeof(CouchPlayWidget);
		Prefix(harmony, log, Find(couch, "OnStartCouchPlayButtonClicked", System.Type.EmptyTypes), "BlockCouchPlay", "CouchPlayWidget.OnStartCouchPlayButtonClicked");
		Postfix(harmony, log, Find(couch, "WidgetAwake", System.Type.EmptyTypes), "HideCouchPlay", "CouchPlayWidget.WidgetAwake");
		Postfix(harmony, log, Find(couch, "UpdateCouchPlayVisuals", null), "HideCouchPlay", "CouchPlayWidget.UpdateCouchPlayVisuals");
	}

	private static bool BlockCouchPlay()
	{
		return !VrActive;
	}

	private static void HideCouchPlay(CouchPlayWidget __instance)
	{
		if (!VrActive)
		{
			return;
		}
		try
		{
			GameObject go = __instance.gameObject;
			(go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>()).ignoreLayout = true;
			go.transform.localScale = Vector3.zero;
		}
		catch
		{
		}
	}

	private static MethodInfo? Find(System.Type type, string name, System.Type[]? parameters)
	{
		try
		{
			return (parameters == null) ? type.GetMethod(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public) : type.GetMethod(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, parameters);
		}
		catch (AmbiguousMatchException)
		{
			return null;
		}
	}

	private static void Prefix(HarmonyLib.Harmony harmony, MelonLogger.Instance log, MethodInfo? target, string handler, string label)
	{
		Patch(harmony, log, target, handler, label, prefix: true);
	}

	private static void Postfix(HarmonyLib.Harmony harmony, MelonLogger.Instance log, MethodInfo? target, string handler, string label)
	{
		Patch(harmony, log, target, handler, label, prefix: false);
	}

	private static void Finalizer(HarmonyLib.Harmony harmony, MelonLogger.Instance log, MethodInfo? target, string label)
	{
		if ((object)target == null)
		{
			return;
		}
		try
		{
			harmony.Patch(target, null, null, null, new HarmonyMethod(typeof(Patches).GetMethod("OnInteractionError", BindingFlags.Static | BindingFlags.NonPublic)), null);
		}
		catch (System.Exception ex)
		{
			log.Warning($"patch: {label} not patched ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static System.Exception? OnInteractionError(System.Exception? __exception)
	{
		if (__exception == null)
		{
			return null;
		}
		AfterSelect();
		if (interactionErrors++ < 3)
		{
			patchLog?.Msg("interaction: the game's interaction update failed this frame (camera put back): " + __exception.Message.Split('\n')[0]);
		}
		return null;
	}

	private static void Patch(HarmonyLib.Harmony harmony, MelonLogger.Instance log, MethodInfo? target, string handler, string label, bool prefix)
	{
		if ((object)target == null)
		{
			log.Warning("patch: " + label + " not found in this game version");
			return;
		}
		try
		{
			HarmonyMethod method = new HarmonyMethod(typeof(Patches).GetMethod(handler, BindingFlags.Static | BindingFlags.NonPublic));
			if (prefix)
			{
				harmony.Patch(target, method);
			}
			else
			{
				harmony.Patch(target, null, method);
			}
		}
		catch (System.Exception ex)
		{
			log.Warning($"patch: {label} failed: {ex.GetType().Name}: {ex.Message}");
		}
	}

	private static void AfterButtonClick(FuturButton __instance)
	{
		LastClickedButton = __instance?.Pointer ?? System.IntPtr.Zero;
		LastClickedFrame = Time.frameCount;
		ButtonHookSeen = true;
	}

	private static void AfterButtonSound(PlayFmodEventOnButtonPress __instance)
	{
		try
		{
			FuturButton button = __instance?.m_button;
			if ((object)button != null && !(button == null))
			{
				LastClickedButton = button.Pointer;
				LastClickedFrame = Time.frameCount;
				SoundHookSeen = true;
			}
		}
		catch
		{
		}
	}

	private static bool BeforePipelineApply(SavedGraphicsSettings __0, ref Task __result)
	{
		if (!VrActive)
		{
			return true;
		}
		PipelineApplySkips++;
		try
		{
			UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline?.TryCast<UniversalRenderPipelineAsset>();
			if ((object)asset != null && asset != null && __0 != null)
			{
				asset.shadowDistance = __0.URPCustom_ShadowDistance;
				asset.SetMainLightShadowsEnabled(__0.URPCustom_ShadowsEnabled);
				asset.SetMainLightShadowResolution((UnityEngine.Rendering.Universal.ShadowResolution)__0.URPCustom_ShadowResolution);
				PipelineApplied = $"shadows {__0.URPCustom_ShadowsEnabled}, distance {__0.URPCustom_ShadowDistance:0}, resolution {__0.URPCustom_ShadowResolution} on \"{asset.name}\"";
			}
		}
		catch (System.Exception ex)
		{
			PipelineApplied = $"failed ({ex.GetType().Name}: {ex.Message})";
		}
		__result = Task.CompletedTask;
		return false;
	}

	private static bool SkipInVr()
	{
		return !VrActive;
	}

	private static bool BeforeFurnitureItemClicked(FurnitureInventoryItem __instance)
	{
		if (!VrActive)
		{
			return true;
		}
		try
		{
			FurnitureUIPlacementState placement = __instance.FurniturePlacementData.PlacementState;
			if (placement != FurnitureUIPlacementState.DirtyInWorld && placement != FurnitureUIPlacementState.CleanInWorld)
			{
				return true;
			}
			System.IntPtr pointer = GameState.StatePointer;
			if (pointer == System.IntPtr.Zero)
			{
				return true;
			}
			FurnitureInventoryState state = new Il2CppSystem.Object(pointer).TryCast<FurnitureInventoryState>();
			if (state == null)
			{
				return true;
			}
			state.m_lastHoveredFurnitureItem = __instance;
			state.SecondaryActionPressed();
			patchLog?.Msg($"placement: furniture that was out stored from the storage ({placement})");
			return false;
		}
		catch (System.Exception ex)
		{
			patchLog?.Warning($"placement: storing the clicked furniture failed ({ex.GetType().Name}: {ex.Message})");
			return true;
		}
	}

	private static bool BeforePopulatePacks(JobPackSelectionState __instance, Il2CppSystem.Collections.Generic.List<CampaignProgressData> __0)
	{
		try
		{
			int count = __0?.Count ?? 0;
			if (__instance.Pointer != packState)
			{
				packState = __instance.Pointer;
				packCount = 0;
			}
			if (count == 0 && packCount > 0)
			{
				patchLog?.Msg($"job packs: an empty refill skipped (the {packCount} pack(s) shown stay)");
				return false;
			}
			patchLog?.Msg($"job packs: {count} pack(s) shown");
			packCount = System.Math.Max(packCount, count);
		}
		catch (System.Exception ex)
		{
			patchLog?.Msg("job packs: not checked (" + ex.GetType().Name + ")");
		}
		return true;
	}

	private static bool NotUnboundInVr(ref bool __result)
	{
		if (!VrActive)
		{
			return true;
		}
		__result = false;
		return false;
	}

	private static bool BeforeDataLogString(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> __0, ref string __result)
	{
		if (!VrActive)
		{
			return true;
		}
		if (DataLogSkips == 0 && __0 != null)
		{
			try
			{
				System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
				foreach (Il2CppSystem.Collections.Generic.KeyValuePair<SettingType, Il2CppSystem.Object> entry in __0)
				{
					Il2CppSystem.Object value = entry.Value;
					System.IntPtr klass = ((value == null) ? System.IntPtr.Zero : IL2CPP.il2cpp_object_get_class(value.Pointer));
					string name = ((klass == System.IntPtr.Zero) ? "null" : (Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(klass)) ?? "?"));
					parts.Add($"{(int)entry.Key}:{name}");
				}
				DataLogKinds = string.Join(" ", parts);
				patchLog?.Msg("settings: saving in VR; value classes: " + DataLogKinds);
				DataLogKinds = "";
			}
			catch (System.Exception ex)
			{
				DataLogKinds = "not read (" + ex.GetType().Name + ")";
			}
		}
		try
		{
			if (__0 != null)
			{
				VrSettings.Current?.Repair(__0);
			}
		}
		catch (System.Exception ex2)
		{
			patchLog?.Warning($"settings: save check failed ({ex2.GetType().Name}: {ex2.Message})");
		}
		DataLogSkips++;
		__result = "";
		return false;
	}

	private static bool BeforeSetResolution()
	{
		if (!VrActive)
		{
			return true;
		}
		ResolutionSkips++;
		return false;
	}

	internal static void ForceRenderScale(UniversalRenderPipelineAsset asset, float scale)
	{
		forcingScale = true;
		try
		{
			asset.renderScale = scale;
		}
		finally
		{
			forcingScale = false;
		}
	}

	private static bool BeforeRenderScaleSet(UniversalRenderPipelineAsset __instance, float __0)
	{
		if (forcingScale)
		{
			return true;
		}
		RequestedRenderScale = __0;
		if (FsrScale > 0f)
		{
			if (Mathf.Abs(__0 - FsrScale) < 0.0001f)
			{
				return true;
			}
			if (!VrActive || VrSettings.Applying)
			{
				ForceRenderScale(__instance, FsrScale);
			}
			else
			{
				DeferredRenderScale = __0;
			}
			return false;
		}
		if (!VrActive || VrSettings.Applying)
		{
			return true;
		}
		try
		{
			if (Mathf.Abs(__instance.renderScale - __0) < 0.0001f)
			{
				return true;
			}
		}
		catch
		{
		}
		DeferredRenderScale = __0;
		renderScaleBlocks++;
		return false;
	}

	private static bool BeforeRenderScale(float __0)
	{
		if (!VrActive || VrSettings.Applying)
		{
			return true;
		}
		DeferredRenderScale = __0;
		return false;
	}

	internal static bool SaveToGameFile(SettingsSaveManager saver, Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> data)
	{
		writingFlat = true;
		try
		{
			return saver.TrySave(data);
		}
		finally
		{
			writingFlat = false;
		}
	}

	private static bool BeforeSettingsWrite(SettingsSaveManager __instance, string __0, ref bool __result)
	{
		if (writingFlat)
		{
			return true;
		}
		if (!VrSettings.KeepsGameFileClosed)
		{
			return true;
		}
		try
		{
			VrSettings.Current?.SaveVr();
		}
		catch
		{
		}
		__result = true;
		return false;
	}

	private static void BeforeSettingsSave(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> __0)
	{
		try
		{
			VrSettings.Current?.BeforeGameSave(__0);
		}
		catch
		{
		}
	}

	private static void AfterSettingsSave(Il2CppSystem.Collections.Generic.Dictionary<SettingType, Il2CppSystem.Object> __0)
	{
		try
		{
			VrSettings.Current?.AfterGameSave(__0);
		}
		catch
		{
		}
	}

	private static void AfterWindowModes(ref Il2CppStringArray __result)
	{
		try
		{
			if (VrActive && !VrSettings.UnfilteredOptions && __result != null)
			{
				string[] kept = __result.Where((string value) => value == null || !value.Contains("Exclusive", System.StringComparison.OrdinalIgnoreCase)).ToArray();
				if (kept.Length != __result.Length && kept.Length != 0)
				{
					__result = new Il2CppStringArray(kept);
				}
			}
		}
		catch
		{
		}
	}

	private static bool SkipGrass()
	{
		if (!VrActive)
		{
			return true;
		}
		GrassSkips++;
		return false;
	}

	private static bool SkipWhileVr()
	{
		if (VrActive)
		{
			return !WasherFixes.Active;
		}
		return true;
	}

	private static void AfterRaycastUpdate(WashEquipment __instance)
	{
		if (!VrActive || !WasherFixes.Active || __instance.Pointer != WasherFixes.EquipmentPointer)
		{
			return;
		}
		try
		{
			Il2CppReferenceArray<WashEquipment.NozzleInstance> instances = __instance.m_nozzleInstances;
			if (instances == null)
			{
				return;
			}
			int count = System.Math.Min(instances.Length, WasherFixes.JetCount);
			for (int index = 0; index < count; index++)
			{
				WashEquipment.NozzleInstance instance = instances[index];
				if (instance != null)
				{
					instance.Origin = WasherFixes.JetOrigin[index];
					instance.Direction = WasherFixes.JetDirection[index];
					instances[index] = instance;
				}
			}
		}
		catch
		{
		}
	}

	private static void BeforeInteraction(PlayerInteractionManager __instance)
	{
		try
		{
			int frame = Time.frameCount;
			if (frame != aimFrame)
			{
				aimFrame = frame;
				if (aimDepth != 0)
				{
					if (aimResets++ < 5)
					{
						patchLog?.Msg($"interaction aim: left at depth {aimDepth} by a call that did not finish; reset");
					}
					aimDepth = 0;
					if ((object)savedTransform != null && savedTransform != null)
					{
						savedTransform.SetPositionAndRotation(savedPosition, savedRotation);
					}
					savedTransform = null;
				}
			}
			if (!VrActive || !AimValid || (object)__instance == null || aimDepth++ > 0)
			{
				return;
			}
			if (LocalPlayer != System.IntPtr.Zero)
			{
				PlayerCharacter player = __instance.m_player;
				if ((object)player == null || player == null || player.Pointer != LocalPlayer)
				{
					return;
				}
			}
			InteractionSelectorBase selector = __instance.InteractionSelector;
			if ((object)selector != null && !(selector == null) && (object)selector.TryCast<PlayerCameraInteractionSelector>() != null)
			{
				Interaction = __instance;
				Camera camera = selector.TryCast<PlayerCameraInteractionSelector>().m_playerCharacter?.PlayerCamera;
				if ((object)camera != null && !(camera == null))
				{
					Transform transform = camera.transform;
					transform.GetPositionAndRotation(out savedPosition, out savedRotation);
					savedTransform = transform;
					transform.SetPositionAndRotation(AimPosition, AimRotation);
				}
			}
		}
		catch
		{
			savedTransform = null;
		}
	}

	private static void AfterSelect()
	{
		try
		{
			if (aimDepth > 0 && --aimDepth == 0 && (object)savedTransform != null && savedTransform != null)
			{
				savedTransform.SetPositionAndRotation(savedPosition, savedRotation);
			}
		}
		catch
		{
		}
		finally
		{
			if (aimDepth == 0)
			{
				savedTransform = null;
			}
		}
	}

	private static bool IsLocal(PlayerCameraController? controller)
	{
		if ((object)controller != null)
		{
			if (!(LocalController == System.IntPtr.Zero))
			{
				return controller.Pointer == LocalController;
			}
			return true;
		}
		return false;
	}

	private static void BeforePlayerPreRender(PlayerCameraController __instance)
	{
		inPreRender = true;
		recordingLocal = IsLocal(__instance);
		if (recordingLocal)
		{
			fpLayers.Clear();
			fpRenderers.Clear();
		}
	}

	private static void AfterSetVisualsLayer(PowerWasherAssembler __instance, GameLayer __0)
	{
		if (!inPreRender || !recordingLocal || restoring || (object)__instance == null)
		{
			return;
		}
		System.IntPtr pointer = __instance.Pointer;
		for (int index = fpLayers.Count - 1; index >= 0; index--)
		{
			PowerWasherAssembler assembler = fpLayers[index].Assembler;
			if ((object)assembler == null || assembler.Pointer == pointer || assembler == null)
			{
				fpLayers.RemoveAt(index);
			}
		}
		fpLayers.Add((__instance, __0));
	}

	private static void AfterSetRenderersEnabled(CharacterVisualsFirstPerson __instance, bool __0)
	{
		if (!inPreRender || !recordingLocal || restoring || (object)__instance == null)
		{
			return;
		}
		System.IntPtr pointer = __instance.Pointer;
		for (int index = fpRenderers.Count - 1; index >= 0; index--)
		{
			CharacterVisualsFirstPerson visuals = fpRenderers[index].Visuals;
			if ((object)visuals == null || visuals.Pointer == pointer || visuals == null)
			{
				fpRenderers.RemoveAt(index);
			}
		}
		fpRenderers.Add((__instance, __0));
	}

	private static void KeepFirstPerson(PlayerCameraController __instance)
	{
		inPreRender = false;
		if (!VrActive || !KeepFirstPersonVisuals || restoring || !IsLocal(__instance))
		{
			return;
		}
		restoring = true;
		try
		{
			foreach (var (assembler, layer) in fpLayers)
			{
				if ((object)assembler != null && assembler != null && assembler.gameObject.activeInHierarchy)
				{
					assembler.SetVisualsLayer(layer);
				}
			}
			foreach (var (visuals, on) in fpRenderers)
			{
				if ((object)visuals != null && visuals != null)
				{
					visuals.SetRenderersEnabled(on);
				}
			}
		}
		catch
		{
		}
		finally
		{
			restoring = false;
		}
	}

	private static void AfterCameraPostRender(Camera __1)
	{
		if (VrActive && (object)__1 != null && __1.stereoTargetEye != StereoTargetEyeMask.None)
		{
			CameraPostRender?.Invoke();
		}
	}

	private static void AfterCameraPreRender()
	{
		inPreRender = false;
		if (VrActive)
		{
			CameraPreRender?.Invoke();
		}
	}

	private static void BeforeSetCameraMode(ref PlayerCameraMode __0)
	{
		if (VrActive && __0 == PlayerCameraMode.ThirdPerson)
		{
			__0 = PlayerCameraMode.FirstPerson;
		}
	}

	private static void BeforeWheelInput(ref Vector2 __0, ref RadialMenuInputMode __1)
	{
		if (VrActive && WheelForced)
		{
			__0 = WheelDirection;
			__1 = RadialMenuInputMode.ConsoleController;
		}
	}

	private static void AfterFire(BaseInput __instance, ref bool __result)
	{
		if (VrActive && !(InputPointer == System.IntPtr.Zero) && !(__instance.Pointer != InputPointer))
		{
			FireReads++;
			__result = FireWanted;
		}
	}
}
