using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace PowerWashVR.OpenXR;

internal static class Native
{
	internal enum NativeEvent
	{
		XrSetupConfigValues,
		XrSystemIdChanged,
		XrInstanceChanged,
		XrSessionChanged,
		XrBeginSession,
		XrSessionStateChanged,
		XrChangedSpaceApp,
		XrEndSession,
		XrDestroySession,
		XrDestroyInstance,
		XrIdle,
		XrReady,
		XrSynchronized,
		XrVisible,
		XrFocused,
		XrStopping,
		XrExiting,
		XrLossPending,
		XrInstanceLossPending,
		XrRestartRequested,
		XrRequestRestartLoop,
		XrRequestGetSystemLoop,
		XrExtensionsReady
	}

	internal enum RenderMode
	{
		MultiPass,
		SinglePassInstanced
	}

	internal enum LatencyOptimization
	{
		PrioritizeRendering,
		PrioritizeInputPolling
	}

	internal delegate void ReceiveNativeEvent(NativeEvent nativeEvent, ulong payload);

	[StructLayout(LayoutKind.Explicit)]
	internal struct SerializedGuid
	{
		[FieldOffset(0)]
		public ulong Low;

		[FieldOffset(8)]
		public ulong High;
	}

	internal struct SerializedBinding
	{
		public ulong ActionId;

		public string Path;
	}

	internal const string Library = "UnityOpenXR";

	private static bool resolverInstalled;

	internal static void InstallResolver(Assembly assembly, string pluginDirectory)
	{
		if (resolverInstalled)
		{
			return;
		}
		resolverInstalled = true;
		NativeLibrary.SetDllImportResolver(assembly, (string name, Assembly _, DllImportSearchPath? _) =>
		{
			if (!string.Equals(name, "UnityOpenXR", StringComparison.Ordinal))
			{
				return IntPtr.Zero;
			}
			IntPtr handle;
			return (!NativeLibrary.TryLoad(Path.Combine(pluginDirectory, "UnityOpenXR.dll"), out handle)) ? IntPtr.Zero : handle;
		});
	}

	internal static byte[] Wide(string value)
	{
		return Encoding.Unicode.GetBytes(value + "\0");
	}

	[DllImport("UnityOpenXR", EntryPoint = "main_LoadOpenXRLibrary")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool LoadOpenXRLibrary(byte[] loaderPath);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetCallbacks")]
	internal static extern void SetCallbacks(ReceiveNativeEvent callback);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "NativeConfig_SetApplicationInfo")]
	internal static extern void SetApplicationInfo(string applicationName, string applicationVersion, uint applicationVersionHash, string engineVersion);

	[DllImport("UnityOpenXR", EntryPoint = "session_SetSuccessfullyInitialized")]
	internal static extern void SetSuccessfullyInitialized([MarshalAs(UnmanagedType.I1)] bool value);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_GetProcAddressPtr")]
	internal static extern IntPtr GetProcAddressPtr([MarshalAs(UnmanagedType.I1)] bool loaderDefault);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetProcAddressPtrAndLoadStage1")]
	internal static extern void SetProcAddressPtrAndLoadStage1(IntPtr function);

	[DllImport("UnityOpenXR", EntryPoint = "session_InitializeSession")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool InitializeSession();

	[DllImport("UnityOpenXR", EntryPoint = "session_CreateSessionIfNeeded")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool CreateSessionIfNeeded();

	[DllImport("UnityOpenXR", EntryPoint = "session_BeginSession")]
	internal static extern void BeginSession();

	[DllImport("UnityOpenXR", EntryPoint = "session_EndSession")]
	internal static extern void EndSession();

	[DllImport("UnityOpenXR", EntryPoint = "messagepump_PumpMessageLoop")]
	internal static extern void PumpMessageLoop();

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "unity_ext_RequestEnableExtensionString")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool RequestEnableExtensionString(string extension);

	[DllImport("UnityOpenXR", EntryPoint = "OpenXRInputProvider_GetXRSession")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool GetXrSession(out ulong session);

	[DllImport("UnityOpenXR", EntryPoint = "OpenXRInputProvider_GetAppSpace")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool GetAppSpace(out ulong space);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "unity_ext_IsExtensionEnabled")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool IsExtensionEnabled(string extension);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_IsSessionFocused")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool IsSessionFocused();

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "NativeConfig_GetRuntimeName")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool GetRuntimeName(out IntPtr runtimeName);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetRenderMode")]
	internal static extern void SetRenderMode(RenderMode renderMode);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_GetRenderMode")]
	internal static extern RenderMode GetRenderMode();

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetLatencyOptimization")]
	internal static extern void SetLatencyOptimization(LatencyOptimization latencyOptimization);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetDepthSubmissionMode")]
	internal static extern void SetDepthSubmissionMode(int depthSubmissionMode);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetSymmetricProjection")]
	internal static extern void SetSymmetricProjection([MarshalAs(UnmanagedType.I1)] bool enabled);

	[DllImport("UnityOpenXR", EntryPoint = "NativeConfig_SetOptimizeBufferDiscards")]
	internal static extern void SetOptimizeBufferDiscards([MarshalAs(UnmanagedType.I1)] bool enabled);

	[DllImport("UnityOpenXR", EntryPoint = "Internal_StringToPath")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool StringToPath([MarshalAs(UnmanagedType.LPStr)] string path, out ulong pathId);

	[DllImport("UnityOpenXR", EntryPoint = "Internal_GetCurrentInteractionProfile")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool GetCurrentInteractionProfile(ulong pathId, out ulong interactionProfile);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "OpenXRInputProvider_RegisterDeviceDefinition")]
	internal static extern ulong RegisterDeviceDefinition(string userPath, string interactionProfile, [MarshalAs(UnmanagedType.I1)] bool isAdditive, uint characteristics, string name, string manufacturer, string serialNumber);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "OpenXRInputProvider_CreateActionSet")]
	internal static extern ulong CreateActionSet(string name, string localizedName, SerializedGuid guid);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "OpenXRInputProvider_CreateAction")]
	internal static extern ulong CreateAction(ulong actionSetId, string name, string localizedName, uint actionType, SerializedGuid guid, string[] userPaths, uint userPathCount, [MarshalAs(UnmanagedType.I1)] bool isAdditive, string[]? usages, uint usageCount);

	[DllImport("UnityOpenXR", CharSet = CharSet.Ansi, EntryPoint = "OpenXRInputProvider_SuggestBindings")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool SuggestBindings(string interactionProfile, SerializedBinding[] serializedBindings, uint serializedBindingCount);

	[DllImport("UnityOpenXR", EntryPoint = "OpenXRInputProvider_AttachActionSets")]
	[return: MarshalAs(UnmanagedType.U1)]
	internal static extern bool AttachActionSets();

	[DllImport("UnityOpenXR", CallingConvention = CallingConvention.Cdecl, EntryPoint = "OpenXRInputProvider_SendHapticImpulseNoISX")]
	internal static extern void SendHapticImpulse(uint deviceId, float amplitude, float frequency, float duration);

	[DllImport("UnityOpenXR", CallingConvention = CallingConvention.Cdecl, EntryPoint = "OpenXRInputProvider_StopHapticsNoISX")]
	internal static extern void StopHaptics(uint deviceId);
}
