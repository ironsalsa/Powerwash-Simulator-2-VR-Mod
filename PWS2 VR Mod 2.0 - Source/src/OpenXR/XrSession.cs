using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Il2CppSystem.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.SubsystemsImplementation;
using UnityEngine.XR;

namespace PowerWashVR.OpenXR;

internal sealed class XrSession
{
	internal enum State
	{
		Idle,
		WaitingForReady,
		Running,
		Stopped,
		Failed
	}

	private readonly MelonLogger.Instance log;

	private XRDisplaySubsystem? display;

	private XRInputSubsystem? input;

	private Native.NativeEvent lastEvent = Native.NativeEvent.XrIdle;

	private bool readyPending;

	private bool stoppingPending;

	private bool exitPending;

	private bool sessionBegun;

	private static Native.ReceiveNativeEvent? callback;

	private static XrSession? instance;

	internal State Current { get; private set; }

	internal bool Focused => lastEvent == Native.NativeEvent.XrFocused;

	internal bool SpaceChanged { get; set; }

	internal string FailureReason { get; private set; } = "";

	internal XRDisplaySubsystem? Display => display;

	internal bool RuntimeEnded { get; private set; }

	internal static string PluginDirectory => Path.Combine(Application.dataPath, "Plugins", "x86_64");

	internal XrSession(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal static bool FilesPresent(out string missing)
	{
		string[] array = new string[2] { "UnityOpenXR.dll", "openxr_loader.dll" };
		foreach (string file in array)
		{
			if (!File.Exists(Path.Combine(PluginDirectory, file)))
			{
				missing = file;
				return false;
			}
		}
		if (!File.Exists(Path.Combine(Application.dataPath, "UnitySubsystems", "UnityOpenXR", "UnitySubsystemsManifest.json")))
		{
			missing = "UnitySubsystems/UnityOpenXR/UnitySubsystemsManifest.json";
			return false;
		}
		missing = "";
		return true;
	}

	internal bool Initialize(Native.RenderMode renderMode, Native.LatencyOptimization latency)
	{
		log.Msg("OpenXR: initializing");
		instance = this;
		try
		{
			Native.SetSuccessfullyInitialized(value: false);
			if (!Native.LoadOpenXRLibrary(Native.Wide(Path.Combine(PluginDirectory, "openxr_loader.dll"))))
			{
				return Fail("the OpenXR loader library could not be loaded");
			}
			IntPtr procAddress = Native.GetProcAddressPtr(loaderDefault: true);
			if (procAddress == IntPtr.Zero)
			{
				return Fail("the plugin returned no xrGetInstanceProcAddr");
			}
			procAddress = HandTracking.Hook(procAddress);
			Native.SetProcAddressPtrAndLoadStage1(procAddress);
			RequestExtensions();
			if (!Native.InitializeSession())
			{
				return Fail("session_InitializeSession failed - is the headset software running?");
			}
			RequestExtensions();
			callback = OnNativeEvent;
			Native.SetCallbacks(callback);
			Native.SetSymmetricProjection(enabled: false);
			Native.SetRenderMode(renderMode);
			Native.SetLatencyOptimization(latency);
			Native.SetDepthSubmissionMode(0);
			Native.SetOptimizeBufferDiscards(enabled: false);
			Native.SetApplicationInfo(Application.productName, Application.version, VersionHash(Application.version), Application.unityVersion);
			display = Create<XRDisplaySubsystemDescriptor, XRDisplaySubsystem>("OpenXR Display");
			if (display == null)
			{
				return Fail("the OpenXR display subsystem could not be created (see Player.log)");
			}
			input = Create<XRInputSubsystemDescriptor, XRInputSubsystem>("OpenXR Input");
			if (input == null)
			{
				return Fail("the OpenXR input subsystem could not be created (see Player.log)");
			}
			if (!Native.CreateSessionIfNeeded())
			{
				return Fail("no OpenXR session - headset not connected or runtime not ready");
			}
			Current = State.WaitingForReady;
			log.Msg("OpenXR: initialized, waiting for the runtime to become ready");
			return true;
		}
		catch (DllNotFoundException ex)
		{
			return Fail("UnityOpenXR.dll could not be loaded (" + ex.Message + ")");
		}
		catch (EntryPointNotFoundException ex2)
		{
			return Fail("UnityOpenXR.dll is the wrong version (" + ex2.Message + ")");
		}
		catch (Exception ex3)
		{
			return Fail(ex3.GetType().Name + ": " + ex3.Message);
		}
	}

	internal void Pump()
	{
		State current = Current;
		if ((current == State.Idle || current == State.Failed) ? true : false)
		{
			return;
		}
		Native.PumpMessageLoop();
		if (Current == State.Running)
		{
			HandTracking.Start(log);
		}
		if (readyPending)
		{
			readyPending = false;
			Start();
		}
		if (stoppingPending)
		{
			stoppingPending = false;
			if (sessionBegun)
			{
				log.Msg("OpenXR: runtime is stopping the session");
				Native.EndSession();
				sessionBegun = false;
			}
			if (Current == State.Running)
			{
				Current = State.WaitingForReady;
			}
		}
		if (exitPending)
		{
			exitPending = false;
			log.Msg("OpenXR: the runtime ended the session (VR exited); closing the game the normal way");
			StopSubsystems();
			Current = State.Stopped;
			RuntimeEnded = true;
		}
	}

	private void Start()
	{
		if (!Native.CreateSessionIfNeeded())
		{
			Fail("session_CreateSessionIfNeeded failed on XrReady");
		}
		else
		{
			if (display == null || input == null)
			{
				return;
			}
			if (!display.running)
			{
				display.Start();
			}
			if (!display.running)
			{
				Fail("the display subsystem did not start");
				return;
			}
			Native.BeginSession();
			sessionBegun = true;
			Bindings.Attach(log);
			if (!input.running)
			{
				input.Start();
			}
			Current = State.Running;
			log.Msg("OpenXR: running");
			LogRuntime();
		}
	}

	internal void Stop()
	{
		State current = Current;
		if ((current != State.Idle && (uint)(current - 3) > 1u) || 1 == 0)
		{
			StopSubsystems();
			if (sessionBegun)
			{
				Native.EndSession();
				sessionBegun = false;
				Native.PumpMessageLoop();
			}
			Current = State.Stopped;
		}
	}

	private void StopSubsystems()
	{
		try
		{
			if (input != null && input.running)
			{
				input.Stop();
			}
			if (display != null && display.running)
			{
				display.Stop();
			}
		}
		catch (Exception ex)
		{
			log.Warning("OpenXR: stopping subsystems threw " + ex.GetType().Name);
		}
	}

	internal bool TryGetRefreshRate(out float hz)
	{
		hz = 0f;
		try
		{
			return display != null && display.running && display.TryGetDisplayRefreshRate(out hz) && hz > 0f;
		}
		catch
		{
			return false;
		}
	}

	private static void OnNativeEvent(Native.NativeEvent nativeEvent, ulong payload)
	{
		XrSession session = instance;
		if (session != null)
		{
			if ((uint)(nativeEvent - 10) <= 8u)
			{
				session.lastEvent = nativeEvent;
				session.log.Msg($"OpenXR: {nativeEvent}");
			}
			switch (nativeEvent)
			{
			case Native.NativeEvent.XrReady:
				session.readyPending = true;
				break;
			case Native.NativeEvent.XrStopping:
				session.stoppingPending = true;
				break;
			case Native.NativeEvent.XrExiting:
			case Native.NativeEvent.XrLossPending:
			case Native.NativeEvent.XrInstanceLossPending:
				session.exitPending = true;
				break;
			case Native.NativeEvent.XrChangedSpaceApp:
				session.SpaceChanged = true;
				break;
			}
		}
	}

	private void RequestExtensions()
	{
		string[] extensions = Bindings.Extensions;
		foreach (string extension in extensions)
		{
			try
			{
				Native.RequestEnableExtensionString(extension);
			}
			catch
			{
			}
		}
	}

	private void LogRuntime()
	{
		try
		{
			string name = ((Native.GetRuntimeName(out var pointer) && pointer != IntPtr.Zero) ? (Marshal.PtrToStringAnsi(pointer) ?? "?") : "?");
			string rate = (TryGetRefreshRate(out var hz) ? $"{hz:0.#} Hz" : "unknown");
			log.Msg($"  runtime {name}   refresh {rate}   render mode {Native.GetRenderMode()}");
		}
		catch (Exception ex)
		{
			log.Msg("  runtime info unavailable (" + ex.GetType().Name + ")");
		}
	}

	internal void LogBindings()
	{
		log.Msg($"  bound profile: left {Bindings.CurrentProfile("/user/hand/left")}   right {Bindings.CurrentProfile("/user/hand/right")}");
		log.Msg($"  eye buffer {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}   stereo {XRSettings.stereoRenderingMode}");
	}

	private bool Fail(string reason)
	{
		FailureReason = reason;
		Current = State.Failed;
		log.Error("OpenXR: " + reason);
		return false;
	}

	private TSubsystem? Create<TDescriptor, TSubsystem>(string id) where TDescriptor : IntegratedSubsystemDescriptor<TSubsystem> where TSubsystem : IntegratedSubsystem
	{
		List<IntegratedSubsystemDescriptor> descriptors = SubsystemDescriptorStore.s_IntegratedDescriptors;
		if (descriptors == null)
		{
			return null;
		}
		for (int index = 0; index < descriptors.Count; index++)
		{
			IntegratedSubsystemDescriptor descriptor = descriptors[index];
			if (descriptor != null && string.Equals(descriptor.id, id, StringComparison.Ordinal))
			{
				TDescriptor typed = descriptor.TryCast<TDescriptor>();
				if (typed == null)
				{
					return null;
				}
				try
				{
					return typed.Create();
				}
				catch (NullReferenceException)
				{
					return null;
				}
			}
		}
		log.Error("  no subsystem descriptor \"" + id + "\" is registered - the manifest is missing");
		return null;
	}

	private static uint VersionHash(string version)
	{
		uint hash = 2166136261u;
		byte[] bytes = Encoding.UTF8.GetBytes(version);
		foreach (byte b in bytes)
		{
			hash = (hash ^ b) * 16777619;
		}
		return hash;
	}
}
