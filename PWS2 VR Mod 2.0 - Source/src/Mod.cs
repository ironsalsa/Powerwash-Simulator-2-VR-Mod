using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Il2CppFuturLab.PW2;
using MelonLoader;
using MelonLoader.Utils;
using Microsoft.Win32;
using PowerWashVR.Game;
using PowerWashVR.Input;
using PowerWashVR.OpenXR;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;

namespace PowerWashVR;

public sealed class Mod : MelonMod
{
	public const string Version = "2.1";

	private Settings settings;

	private XrSession session;

	private readonly Controllers controllers = new Controllers();

	private readonly Haptics haptics = new Haptics();

	private readonly BodyFrame body = new BodyFrame();

	private PlayerRig rig;

	private WasherFixes washer;

	private UiPresenter ui;

	private RenderTweaks render;

	private GameState state;

	private GameInput input;

	private MenuPointer pointer;

	private WristHud wrist;

	private Hands hands;

	private Belt belt;

	private Backpack backpack;

	private Mirror mirror;

	private BodyHider bodyHider;

	private bool running;

	private Action? beforeRender;

	private int framesSeen;

	private float firstFrameTime = -1f;

	private readonly float[] recentFrames = new float[30];

	private bool autoStartDone;

	private float reportAt = -1f;

	private bool inert;

	private bool closeSent;

	private readonly Dictionary<string, int> errorCounts = new Dictionary<string, int>();

	private int reportsLeft;

	private float nextDeviceCheck;

	private bool loggedDevices;

	private VrSettings vrSettings;

	private SmoothCamera smoothCamera;

	private Clipboard clipboard;

	private readonly PalmLine palmLine = new PalmLine();

	private TaskMarker? taskMarker;

	private Ladders? ladders;

	private BodySync bodySync;

	private FlatSettings flatSettings;

	private Action? bodyBeforeRender;

	private bool occlusionLogged;

	private float nextFlatRecovery;

	private int sentStance = -1;

	private float sentStanceAt;

	private int stanceLogs;

	private bool firstRecenterDone;

	private float firstRecenterAt = -1f;

	private PhysicalWasher physicalWasher;

	private Tutorial? tutorial;

	private HubPlacement? hubPlacement;

	private static string MarkerPath => Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR", "starting.marker");

	private static bool SteamVrRunning()
	{
		string[] array = new string[3] { "vrserver", "vrmonitor", "vrcompositor" };
		foreach (string name in array)
		{
			try
			{
				Process[] processesByName = Process.GetProcessesByName(name);
				bool any = processesByName.Length != 0;
				Process[] array2 = processesByName;
				for (int j = 0; j < array2.Length; j++)
				{
					array2[j].Dispose();
				}
				if (any)
				{
					return true;
				}
			}
			catch
			{
			}
		}
		return false;
	}

	public override void OnInitializeMelon()
	{
		settings = new Settings();
		AutoUpdater.Start(settings, LoggerInstance);
		flatSettings = new FlatSettings(LoggerInstance);
		bodySync = new BodySync(LoggerInstance);
		bodyBeforeRender = () =>
		{
			try
			{
				bodySync.BeforeRender();
			}
			catch
			{
			}
		};
		Application.add_onBeforeRender(bodyBeforeRender);
		vrSettings = new VrSettings(LoggerInstance);
		Splitscreen.Install(HarmonyInstance, settings, LoggerInstance);
		Player2Save.Install(HarmonyInstance, LoggerInstance);
		Couch.Install(HarmonyInstance, LoggerInstance);
		CalderaFix.Install(HarmonyInstance, LoggerInstance);
		if (settings.AutoDetectSteamVR && !SteamVrRunning())
		{
			inert = true;
			Patches.InstallPacks(HarmonyInstance, LoggerInstance);
			LoggerInstance.Msg("PowerWash VR 2.1: SteamVR is not running and Auto Detect SteamVR is on - no VR this session; only other VR players' arms, fingers and crouching are shown.");
			return;
		}
		session = new XrSession(LoggerInstance);
		rig = new PlayerRig(LoggerInstance);
		Ladders.Install(HarmonyInstance, LoggerInstance);
		CleanDing.Haptics = haptics;
		CleanDing.Install(HarmonyInstance, LoggerInstance);
		washer = new WasherFixes(LoggerInstance);
		ui = new UiPresenter(LoggerInstance);
		render = new RenderTweaks(LoggerInstance);
		state = new GameState(LoggerInstance);
		input = new GameInput(LoggerInstance);
		pointer = new MenuPointer(LoggerInstance);
		wrist = new WristHud(LoggerInstance);
		hands = new Hands(LoggerInstance);
		belt = new Belt(LoggerInstance, body);
		belt.hands = hands;
		backpack = new Backpack(LoggerInstance, body);
		physicalWasher = new PhysicalWasher(LoggerInstance, body);
		backpack.Belt = belt;
		mirror = new Mirror(LoggerInstance);
		bodyHider = new BodyHider(LoggerInstance);
		bodyHider.InstallCameraHooks();
		smoothCamera = new SmoothCamera(LoggerInstance);
		clipboard = new Clipboard(LoggerInstance, body);
		mirror.Override = () => smoothCamera.Output;
		haptics.Settings = settings;
		Native.InstallResolver(typeof(Mod).Assembly, XrSession.PluginDirectory);
		Patches.Install(HarmonyInstance, LoggerInstance);
		Prompts.Install(HarmonyInstance, LoggerInstance);
		Patches.CameraPreRender = OnCameraPreRender;
		Patches.CameraPostRender = () =>
		{
			mirror.AfterEyeCamera();
		};
		if (!XrSession.FilesPresent(out string missing))
		{
			LoggerInstance.Error("OpenXR files are not installed (" + missing + " missing). Run Install.ps1 again.");
		}
		if (StartMarkerPresent())
		{
			autoStartDone = true;
			LoggerInstance.Warning("The last automatic VR start did not finish, so this one is skipped. " + $"Press {settings.StartKey} to start VR by hand.");
		}
		LoggerInstance.Msg("PowerWash VR 2.1 loaded. " + (settings.AutoStart ? "VR starts automatically once the game has loaded." : $"Press {settings.StartKey} to start VR."));
	}

	[DllImport("user32.dll")]
	private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll")]
	private static extern IntPtr GetActiveWindow();

	private void CloseGame()
	{
		if (closeSent)
		{
			return;
		}
		closeSent = true;
		try
		{
			IntPtr window = Process.GetCurrentProcess().MainWindowHandle;
			if (window == IntPtr.Zero)
			{
				window = GetActiveWindow();
			}
			if (window != IntPtr.Zero && PostMessage(window, 16u, IntPtr.Zero, IntPtr.Zero))
			{
				LoggerInstance.Msg("VR exited: closing the game (as Alt+F4)");
				return;
			}
		}
		catch (Exception ex)
		{
			LoggerInstance.Warning("VR exited: window close failed (" + ex.GetType().Name + "); quitting");
		}
		Application.Quit();
	}

	public override void OnUpdate()
	{
		AutoUpdater.Update();
		Player2Save.Update();
		CalderaFix.Update();
		if (session != null && session.RuntimeEnded && !closeSent)
		{
			CloseGame();
		}
		if (inert || !running)
		{
			try
			{
				flatSettings.Update(settings);
			}
			catch (Exception exception)
			{
				Report("Settings", exception);
			}
			Splitscreen.Update();
			if ((inert || session.Current == XrSession.State.Failed) && Time.unscaledTime >= nextFlatRecovery)
			{
				nextFlatRecovery = Time.unscaledTime + 1f;
				try
				{
					vrSettings.RecoverFlat();
				}
				catch (Exception exception2)
				{
					Report("Settings", exception2);
				}
			}
		}
		if (inert)
		{
			return;
		}
		try
		{
			bool flag = UnityEngine.Input.GetKeyDown(settings.StartKey);
			if (flag)
			{
				XrSession.State current = session.Current;
				bool flag2 = ((current == XrSession.State.Idle || current == XrSession.State.Failed) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				StartVr();
			}
			if (!autoStartDone && settings.AutoStart && session.Current == XrSession.State.Idle && Settled())
			{
				autoStartDone = true;
				StartVr();
			}
			UpdateRunning();
			if (!running)
			{
				return;
			}
			if (session.SpaceChanged)
			{
				session.SpaceChanged = false;
				rig.BodyToHead();
				rig.RequestRecenter();
			}
			rig.Resolve();
			state.Update(rig);
			if (!firstRecenterDone && state.Mode == UiMode.Gameplay && rig.IsPlayer && rig.HasPose)
			{
				if (firstRecenterAt < 0f)
				{
					firstRecenterAt = Time.unscaledTime + 1f;
				}
				else if (Time.unscaledTime >= firstRecenterAt)
				{
					firstRecenterDone = true;
					PlayerRig.FirstRecenterMark = PlayerRig.Recenters;
					rig.BodyToHead();
					rig.RequestRecenter();
					LoggerInstance.Msg("rig: recentered once after the first load");
				}
			}
			vrSettings.Update(state, settings, vr: true);
			if (Time.unscaledTime >= nextDeviceCheck)
			{
				nextDeviceCheck = Time.unscaledTime + 5f;
				FlatDevices(enable: false);
				NoOcclusionMesh();
			}
			try
			{
				controllers.ReadButtons();
				input.Update(controllers, state, rig, settings, haptics, Time.unscaledDeltaTime);
				if (input.TurnDelta != 0f)
				{
					rig.Turn(input.TurnDelta);
				}
			}
			catch (Exception exception3)
			{
				Report("Input", exception3);
			}
			render.Update(settings, rig);
			hands.Update(rig, settings);
			WashEquipment equipment = washer.Equipment;
			haptics.Update(settings, state.Mode == UiMode.Gameplay && (object)equipment != null && equipment.IsWashing);
			if (Diag.Verbose && reportAt > 0f && Time.unscaledTime >= reportAt)
			{
				reportAt = ((reportsLeft-- > 0) ? (Time.unscaledTime + 20f) : (-1f));
				if (reportsLeft == 2)
				{
					session.LogBindings();
				}
				LoggerInstance.Msg("  tracking: " + controllers.Describe());
				LoggerInstance.Msg($"  buttons: {controllers.DescribeButtons()}   state {state.StateName} ({state.Mode})   fire reads {Patches.FireReads}");
			}
		}
		catch (Exception exception4)
		{
			Report("Update", exception4);
		}
	}

	public override void OnLateUpdate()
	{
		try
		{
			this.bodySync.ApplyRemotes();
		}
		catch (Exception exception)
		{
			Report("Body sync", exception);
		}
		if (inert || !running)
		{
			return;
		}
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
		}
		if (!Cursor.visible)
		{
			Cursor.visible = true;
		}
		try
		{
			float deltaTime = Time.unscaledDeltaTime;
			controllers.ReadPoses();
			rig.ApplyHead(controllers);
			rig.DriveAnchor = hands.Settled;
			try
			{
				physicalWasher.Update(rig, state, controllers, settings, haptics, deltaTime, backpack.WasherHidden);
			}
			catch (Exception exception2)
			{
				Report("Physical washer", exception2);
			}
			PlaceWasher();
			washer.Update(rig);
			rig.SyncLookAngles();
			body.Update(rig, deltaTime);
		}
		catch (Exception exception3)
		{
			Report("LateUpdate", exception3);
		}
		float dt = Time.unscaledDeltaTime;
		try
		{
			hands.Apply(rig, controllers, settings, dt, lateUpdate: true);
		}
		catch (Exception exception4)
		{
			Report("Hands", exception4);
		}
		Belt.CaseOut = backpack.Held || backpack.Placed;
		UpdateCaseWasher();
		GripZones.Sweep();
		Props.HideHints = settings.HideInteractionHints;
		try
		{
			belt.Update(rig, state, controllers, input, hands, haptics, settings, dt);
		}
		catch (Exception exception5)
		{
			Report("Belt", exception5);
		}
		try
		{
			backpack.Update(rig, state, controllers, input, haptics, hands, settings);
		}
		catch (Exception exception6)
		{
			Report("Backpack", exception6);
		}
		input.FreeGripClaimed = belt.Claims || backpack.Claims || PhysicalWasher.ClaimsFree;
		input.WasherAway = PhysicalWasher.Away;
		input.PhysicalWasherOn = PhysicalWasher.Active;
		if (PhysicalWasher.Away)
		{
			hands.WasherFree = true;
		}
		hands.WasherHandHolding = belt.HeldByWasherHand;
		PhysicalWasher.HandBusy[0] = belt.HoldsLeft || backpack.Holds(left: true);
		PhysicalWasher.HandBusy[1] = belt.HoldsRight || backpack.Holds(left: false);
		if (settings.PhysicalWasher && backpack.Held)
		{
			PhysicalWasher.HandBusy[settings.LeftHanded ? 1u : 0u] = true;
		}
		PlayerCharacter player = state.Character;
		PhysicalWasher.PlayerRoot = (((object)player != null && player != null) ? player.transform.root : null);
		ref HandInput free = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
		Patches.AimValid = rig.HasPose && free.Tracked && rig.IsPlayer;
		if (Patches.AimValid)
		{
			Quaternion toWorld = rig.TrackingToWorldRotation;
			Patches.AimRotation = toWorld * (free.AimTracked ? free.AimRotation : free.GripRotation);
			Patches.AimPosition = rig.TrackingToWorldPosition + toWorld * free.GripPosition;
		}
		try
		{
			clipboard.Update(rig, state, controllers, input, haptics, ui, settings);
		}
		catch (Exception exception7)
		{
			Report("Clipboard", exception7);
		}
		input.WasherGripClaimed |= backpack.ClaimsWasherGrip;
		try
		{
			(tutorial ?? (tutorial = new Tutorial(LoggerInstance, body))).Update(rig, state, settings, backpack.Held);
		}
		catch (Exception exception8)
		{
			Report("Tutorial", exception8);
		}
		try
		{
			(hubPlacement ?? (hubPlacement = new HubPlacement(LoggerInstance))).Update(state, input, clipboard);
		}
		catch (Exception exception9)
		{
			Report("Placement", exception9);
		}
		try
		{
			palmLine.Update(state);
		}
		catch (Exception exception10)
		{
			Report("Palm line", exception10);
		}
		try
		{
			(taskMarker ?? (taskMarker = new TaskMarker(LoggerInstance))).Update(rig, state);
		}
		catch (Exception exception11)
		{
			Report("Task marker", exception11);
		}
		try
		{
			(ladders ?? (ladders = new Ladders(LoggerInstance))).Update(rig, state);
		}
		catch (Exception exception12)
		{
			Report("Ladders", exception12);
		}
		this.bodySync.WasherLeft = settings.LeftHanded;
		this.bodySync.WasherAway = PhysicalWasher.Away;
		Patches.LocalController = rig.Controller?.Pointer ?? IntPtr.Zero;
		PlayerCharacter me = state.Character;
		Patches.LocalPlayer = (((object)me != null && me != null) ? me.Pointer : IntPtr.Zero);
		PlayerInteractionManager interaction = Patches.Interaction;
		if ((object)interaction != null)
		{
			if (interaction == null)
			{
				goto IL_0657;
			}
			if (Patches.LocalPlayer != IntPtr.Zero)
			{
				PlayerCharacter who = interaction.m_player;
				if ((object)who != null && who != null && who.Pointer != Patches.LocalPlayer)
				{
					goto IL_0657;
				}
			}
		}
		goto IL_065d;
		IL_0657:
		Patches.Interaction = null;
		goto IL_065d;
		IL_065d:
		BodySync bodySync = this.bodySync;
		int washerHidden;
		if (!backpack.WasherHidden && !hands.WasherHidden)
		{
			Transform assembly = rig.Assembly;
			washerHidden = (((object)assembly != null && assembly != null && !assembly.gameObject.activeInHierarchy) ? 1 : 0);
		}
		else
		{
			washerHidden = 1;
		}
		bodySync.WasherHidden = (byte)washerHidden != 0;
		try
		{
			this.bodySync.SendOwn(rig, state, hands, backpack, belt, controllers);
		}
		catch (Exception exception13)
		{
			Report("Body sync", exception13);
		}
		try
		{
			PlayerRig playerRig = rig;
			bool flag = settings.CrouchHitbox;
			if (flag)
			{
				UiMode mode = state.Mode;
				bool flag2 = (uint)mode <= 1u;
				flag = flag2;
			}
			playerRig.UpdateHitbox(flag && !state.OnLadder && !Ladders.Climbing);
		}
		catch (Exception exception14)
		{
			Report("Collider", exception14);
		}
		try
		{
			input.LateUpdate(controllers, state, rig, settings);
		}
		catch (Exception exception15)
		{
			Report("Wheel", exception15);
		}
		try
		{
			ui.Update(rig, settings, state.Mode, input, state.StateName);
		}
		catch (Exception exception16)
		{
			Report("Menus", exception16);
		}
		try
		{
			pointer.Update(rig, state, ui, controllers, input, settings);
		}
		catch (Exception exception17)
		{
			Report("Pointer", exception17);
		}
		try
		{
			wrist.Update(rig, state, controllers, settings);
		}
		catch (Exception exception18)
		{
			Report("Wrist", exception18);
		}
		try
		{
			bodyHider.Update(rig, state);
		}
		catch (Exception exception19)
		{
			Report("Body", exception19);
		}
		try
		{
			smoothCamera.Update(rig, settings, vr: true);
		}
		catch (Exception exception20)
		{
			Report("Smooth camera", exception20);
		}
	}

	private void OnBeforeRender()
	{
		try
		{
			session.Pump();
			if (!running || session.Current != XrSession.State.Running)
			{
				return;
			}
			controllers.ReadPoses();
			rig.ApplyHead(controllers);
			physicalWasher.Reapply(rig, settings);
			PlaceWasher();
			washer.Reapply();
		}
		catch (Exception exception)
		{
			Report("BeforeRender", exception);
			return;
		}
		try
		{
			hands.Apply(rig, controllers, settings, 0f, lateUpdate: false);
			belt.Reapply(rig, controllers, settings);
			backpack.Reapply(rig, settings, controllers);
			wrist.Reapply(rig, controllers, settings);
			taskMarker?.Reapply(rig);
			clipboard.Reapply(rig, controllers, settings);
			smoothCamera.Reapply(rig);
			ui.Reapply(rig);
		}
		catch (Exception exception2)
		{
			Report("BeforeRender (props)", exception2);
		}
	}

	private void OnCameraPreRender()
	{
		rig.ReapplyWasher();
		washer.Reapply();
	}

	public override void OnSceneWasInitialized(int buildIndex, string sceneName)
	{
		if (!inert && running)
		{
			washer.Reset();
			render.OnSceneLoaded();
		}
	}

	public override void OnApplicationQuit()
	{
		if (!inert)
		{
			try
			{
				vrSettings?.Shutdown();
			}
			catch
			{
			}
			haptics.Stop();
			FlatDevices(enable: true);
		}
	}

	private void Report(string where, Exception exception)
	{
		errorCounts.TryGetValue(where, out var count);
		count = (errorCounts[where] = count + 1);
		if (count <= 3 || count % 1000 == 0)
		{
			LoggerInstance.Error($"{where} (error #{count}): {exception}");
		}
	}

	private void FlatDevices(bool enable)
	{
		try
		{
			Keyboard keyboard = Keyboard.current;
			Mouse mouse = Mouse.current;
			InputDevice[] array = new InputDevice[2] { keyboard, mouse };
			foreach (InputDevice device in array)
			{
				if (device != null && device.enabled != enable)
				{
					if (enable)
					{
						InputSystem.EnableDevice(device);
					}
					else
					{
						InputSystem.DisableDevice(device);
					}
				}
			}
			if (!enable && !loggedDevices)
			{
				loggedDevices = true;
				LoggerInstance.Msg("input: keyboard and mouse ignored while in VR");
			}
		}
		catch (Exception ex)
		{
			if (!loggedDevices)
			{
				loggedDevices = true;
				LoggerInstance.Warning("input: keyboard/mouse not switched (" + ex.GetType().Name + ")");
			}
		}
	}

	private void UpdateCaseWasher()
	{
		bool caseWasher = false;
		if (caseWasher != settings.CaseWasher)
		{
			if (caseWasher)
			{
				settings.PhysicalLeft = settings.LeftHandedSetting;
			}
			settings.CaseWasher = caseWasher;
			LoggerInstance.Msg(caseWasher ? "case washer: the washer is physical while the case is out (on the belt)" : "case washer: case put away, the washer is back in the dominant hand");
		}
	}

	private void NoOcclusionMesh()
	{
		try
		{
			if (XRSystem.GetOcclusionMeshScale() != 0f)
			{
				XRSystem.SetOcclusionMeshScale(0f);
				if (!occlusionLogged)
				{
					occlusionLogged = true;
					LoggerInstance.Msg("render: headset hidden-area mesh switched off");
				}
			}
		}
		catch (Exception ex)
		{
			if (!occlusionLogged)
			{
				occlusionLogged = true;
				LoggerInstance.Msg("render: hidden-area mesh switch not available (" + ex.GetType().Name + ")");
			}
		}
	}

	private void SyncStance()
	{
		try
		{
			BaseCharacterController controller = state.Character?.CharacterController;
			if ((object)controller == null || controller == null || !rig.IsPlayer)
			{
				return;
			}
			int game = (int)controller.CharacterStance;
			int wanted = rig.CrouchStage;
			if (wanted != sentStance)
			{
				bool ok = controller.TrySetStance((CharacterStance)wanted, ignoreObstructions: false);
				if (!ok)
				{
					ok = controller.TrySetStance((CharacterStance)wanted, ignoreObstructions: true);
				}
				sentStance = wanted;
				sentStanceAt = Time.unscaledTime;
				if (stanceLogs++ < 10)
				{
					LoggerInstance.Msg($"rig: stance {(CharacterStance)(byte)wanted} {(ok ? "set" : "refused by the game")}");
				}
			}
			else if (game != wanted && Time.unscaledTime - sentStanceAt > 0.5f)
			{
				rig.SetCrouchStage(game);
				sentStance = game;
				sentStanceAt = Time.unscaledTime;
				if (stanceLogs++ < 10)
				{
					LoggerInstance.Msg($"rig: the game changed the stance to {(CharacterStance)(byte)game}; the view follows");
				}
			}
		}
		catch (Exception ex)
		{
			if (stanceLogs++ < 10)
			{
				LoggerInstance.Msg("rig: stance not synced (" + ex.GetType().Name + ")");
			}
		}
	}

	private ref HandInput WasherHand()
	{
		if (!settings.LeftHanded)
		{
			return ref controllers.Right;
		}
		return ref controllers.Left;
	}

	private void PlaceWasher()
	{
		if (PhysicalWasher.Away)
		{
			rig.ApplyWasherPose(physicalWasher.Position, physicalWasher.Rotation);
		}
		else
		{
			rig.ApplyWasher(in WasherHand(), settings);
		}
	}

	private void StartVr()
	{
		if (!XrSession.FilesPresent(out string missing))
		{
			LoggerInstance.Error("Cannot start VR: " + missing + " is missing. Run Install.ps1 again.");
		}
		else if (!RuntimeAvailable())
		{
			LoggerInstance.Warning($"No OpenXR runtime is active. Start SteamVR (or your headset's PC software), then press {settings.StartKey}.");
		}
		else if (XrDevices.Resolve(LoggerInstance))
		{
			HookFrame();
			WriteStartMarker();
			if (!session.Initialize(settings.RenderMode, settings.Latency))
			{
				ClearStartMarker();
				LoggerInstance.Error("VR did not start: " + session.FailureReason);
			}
		}
	}

	private void HookFrame()
	{
		if (beforeRender == null)
		{
			beforeRender = OnBeforeRender;
			Application.add_onBeforeRender(beforeRender);
		}
	}

	private void UpdateRunning()
	{
		bool nowRunning = session.Current == XrSession.State.Running;
		if (nowRunning == running)
		{
			return;
		}
		running = nowRunning;
		Patches.VrActive = nowRunning;
		if (nowRunning)
		{
			ClearStartMarker();
			Application.runInBackground = true;
			try
			{
				InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
			}
			catch (Exception ex)
			{
				LoggerInstance.Warning("Input focus behaviour not changed (" + ex.GetType().Name + ")");
			}
			input.Reset();
			FlatDevices(enable: false);
			render.OnVrStarted(settings);
			mirror.Display = session.Display;
			mirror.Start();
			rig.RequestRecenter();
			reportAt = Time.unscaledTime + 5f;
			reportsLeft = 3;
			LoggerInstance.Msg("VR is running.");
			NoOcclusionMesh();
		}
		else
		{
			haptics.Stop();
			input.Reset();
			FlatDevices(enable: true);
			vrSettings.Update(state, settings, vr: false);
			smoothCamera.Update(rig, settings, vr: false);
			LoggerInstance.Msg("VR stopped.");
		}
	}

	private bool Settled()
	{
		if (firstFrameTime < 0f)
		{
			firstFrameTime = Time.unscaledTime;
		}
		recentFrames[framesSeen % recentFrames.Length] = Time.unscaledDeltaTime;
		framesSeen++;
		if (framesSeen < 120 || Time.unscaledTime - firstFrameTime < 6f)
		{
			return false;
		}
		for (int index = 0; index < recentFrames.Length; index++)
		{
			if (recentFrames[index] > 0.1f)
			{
				return false;
			}
		}
		return true;
	}

	private static bool RuntimeAvailable()
	{
		try
		{
			return !string.IsNullOrEmpty(Registry.GetValue("HKEY_LOCAL_MACHINE\\SOFTWARE\\Khronos\\OpenXR\\1", "ActiveRuntime", null) as string);
		}
		catch
		{
			return true;
		}
	}

	private static bool StartMarkerPresent()
	{
		try
		{
			return File.Exists(MarkerPath);
		}
		catch
		{
			return false;
		}
	}

	private static void WriteStartMarker()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath));
			File.WriteAllText(MarkerPath, DateTime.Now.ToString("O"));
		}
		catch
		{
		}
	}

	private static void ClearStartMarker()
	{
		try
		{
			if (File.Exists(MarkerPath))
			{
				File.Delete(MarkerPath);
			}
		}
		catch
		{
		}
	}
}
