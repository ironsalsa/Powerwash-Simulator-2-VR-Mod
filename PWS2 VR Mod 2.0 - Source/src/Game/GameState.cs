using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class GameState
{
	private readonly MelonLogger.Instance log;

	private readonly RawField currentState = new RawField(typeof(PwsScreenViewport), "_CurrentState_k__BackingField");

	private PwsScreenViewport? viewport;

	private float nextViewportSearch;

	private IntPtr lastState = new IntPtr(-1);

	private IntPtr lastClass;

	private readonly Dictionary<IntPtr, UiMode> classModes = new Dictionary<IntPtr, UiMode>();

	private PwsPlayerInput? input;

	private IntPtr inputFor;

	private PlayerCharacter? character;

	private Transform? attach;

	internal UiMode Mode { get; private set; } = UiMode.Menu;

	internal string StateName { get; private set; } = "none";

	internal static IntPtr StatePointer { get; private set; }

	internal bool InHub { get; private set; }

	internal bool InFurnitureStorage { get; private set; }

	internal bool InPlacement { get; private set; }

	internal bool InSettings { get; private set; }

	internal bool OnLadder { get; private set; }

	internal PwsScreenViewport? Viewport
	{
		get
		{
			if (!PlayerRig.Alive(viewport))
			{
				return null;
			}
			return viewport;
		}
	}

	internal PwsPlayerInput? Input
	{
		get
		{
			if (!PlayerRig.Alive(input))
			{
				return null;
			}
			return input;
		}
	}

	internal PlayerCharacter? Character
	{
		get
		{
			if (!PlayerRig.Alive(character))
			{
				return null;
			}
			return character;
		}
	}

	internal ConfigurationManager? Configuration
	{
		get
		{
			try
			{
				EquipmentManager equipment = Character?.EquipmentManager;
				return ((object)equipment == null || equipment == null) ? null : equipment.ConfigurationManager;
			}
			catch
			{
				return null;
			}
		}
	}

	internal GameState(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig)
	{
		ResolveViewport();
		ResolvePlayer(rig);
		Classify(rig);
	}

	private void ResolveViewport()
	{
		if (PlayerRig.Alive(viewport) || Time.unscaledTime < nextViewportSearch)
		{
			return;
		}
		nextViewportSearch = Time.unscaledTime + 1f;
		try
		{
			viewport = PwsScreenManager.Instance?.MainViewport;
			if (PlayerRig.Alive(viewport))
			{
				log.Msg("game: screen viewport found");
			}
		}
		catch
		{
			viewport = null;
		}
	}

	private void ResolvePlayer(PlayerRig rig)
	{
		PlayerCameraController controller = rig.Controller;
		if ((object)controller == null)
		{
			input = null;
			character = null;
			inputFor = IntPtr.Zero;
		}
		else
		{
			if (controller.Pointer == inputFor && PlayerRig.Alive(input))
			{
				return;
			}
			inputFor = controller.Pointer;
			try
			{
				input = controller.PlayerInput;
				character = controller.m_character;
				attach = null;
				try
				{
					BaseCharacterVisuals visuals = (PlayerRig.Alive(character) ? character.FirstPersonVisuals : null);
					attach = (((object)visuals == null || visuals == null) ? null : visuals.m_rigEquipmentAttachPoint);
				}
				catch
				{
					attach = null;
				}
				rig.AttachPoint = (PlayerRig.Alive(attach) ? attach : null);
				Patches.InputPointer = (PlayerRig.Alive(input) ? input.Pointer : IntPtr.Zero);
				log.Msg($"game: player input {(PlayerRig.Alive(input) ? "found" : "NOT found")}, character {(PlayerRig.Alive(character) ? "found" : "NOT found")}");
			}
			catch (Exception ex)
			{
				input = null;
				log.Warning("game: player input not reachable (" + ex.GetType().Name + ")");
			}
		}
	}

	private void Classify(PlayerRig rig)
	{
		PwsScreenViewport view = Viewport;
		IntPtr state = (((object)view == null || !currentState.Valid) ? IntPtr.Zero : currentState.Read(view.Pointer));
		if (state == lastState)
		{
			return;
		}
		lastState = state;
		StatePointer = state;
		UiMode mode = UiMode.Menu;
		string name = "none";
		if (state != IntPtr.Zero)
		{
			IntPtr klass = (lastClass = IL2CPP.il2cpp_object_get_class(state));
			if (!classModes.TryGetValue(klass, out mode))
			{
				mode = UiMode.Menu;
				if (IsA(klass, Il2CppClassPointerStore<RadialMenuState>.NativeClassPtr))
				{
					mode = UiMode.Radial;
				}
				else if (IsA(klass, Il2CppClassPointerStore<GameplayStateBase>.NativeClassPtr))
				{
					mode = UiMode.Gameplay;
				}
				classModes[klass] = mode;
			}
			name = ClassName(klass);
		}
		else if (rig.IsPlayer && !currentState.Valid)
		{
			mode = UiMode.Gameplay;
		}
		if (mode != Mode || !string.Equals(name, StateName, StringComparison.Ordinal))
		{
			log.Msg($"game: state {name} -> {mode}");
		}
		Mode = mode;
		StateName = name;
		InHub = name.Contains("Hub", StringComparison.Ordinal);
		InFurnitureStorage = name.Contains("FurnitureInventory", StringComparison.Ordinal);
		InPlacement = name.Contains("FurniturePlacement", StringComparison.Ordinal);
		InSettings = name.Contains("Settings", StringComparison.Ordinal);
		OnLadder = name.Contains("Ladder", StringComparison.Ordinal);
	}

	private static bool IsA(IntPtr klass, IntPtr baseClass)
	{
		if (baseClass != IntPtr.Zero)
		{
			if (!(klass == baseClass))
			{
				return IL2CPP.il2cpp_class_is_subclass_of(klass, baseClass, check_interfaces: false);
			}
			return true;
		}
		return false;
	}

	private static string ClassName(IntPtr klass)
	{
		try
		{
			return Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(klass)) ?? "?";
		}
		catch
		{
			return "?";
		}
	}
}
