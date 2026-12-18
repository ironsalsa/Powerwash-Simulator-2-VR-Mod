using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.OpenXR;

internal static class HandTracking
{
	private const string Extension = "XR_EXT_hand_tracking";

	private const int JointCount = 26;

	private const int TypeCreateInfo = 1000051001;

	private const int TypeLocateInfo = 1000051002;

	private const int TypeLocations = 1000051003;

	private static IntPtr realGetProcAddr;

	private unsafe static delegate* unmanaged<ulong, byte*, IntPtr*, int> realGet;

	private unsafe static delegate* unmanaged<void*, ulong*, int> realCreateInstance;

	private unsafe static delegate* unmanaged<ulong, void*, void*, int> realWaitFrame;

	private static ulong instance;

	private static long displayTime;

	private unsafe static delegate* unmanaged<ulong, void*, ulong*, int> createTracker;

	private unsafe static delegate* unmanaged<ulong, void*, void*, int> locateJoints;

	private static ulong leftTracker;

	private static ulong rightTracker;

	private static ulong appSpace;

	private static bool ready;

	private static bool failed;

	private static string status = "not started";

	private static readonly float[] leftCurls = new float[5];

	private static readonly float[] rightCurls = new float[5];

	private static int leftFrame = -1;

	private static int rightFrame = -1;

	private static IntPtr joints;

	private unsafe static delegate* unmanaged<ulong, long*, long*, int> convertCounter;

	private static bool dataSource;

	private static int locateLogs;

	private static int locateFailures;

	private static float nextSampleLog;

	private static MelonLogger.Instance? logger;

	internal static string Status => status;

	internal unsafe static IntPtr Hook(IntPtr procAddress)
	{
		if (procAddress == IntPtr.Zero)
		{
			return procAddress;
		}
		realGetProcAddr = procAddress;
		realGet = (delegate* unmanaged<ulong, byte*, IntPtr*, int>)(void*)procAddress;
		return (IntPtr)(delegate* unmanaged<ulong, byte*, IntPtr*, int>)(&GetProcAddr);
	}

	[UnmanagedCallersOnly]
	private unsafe static int GetProcAddr(ulong forInstance, byte* name, IntPtr* function)
	{
		int result = realGet(forInstance, name, function);
		if (result < 0 || function == null || *function == IntPtr.Zero || name == null)
		{
			return result;
		}
		string text = Marshal.PtrToStringAnsi((IntPtr)name);
		if (text == "xrCreateInstance")
		{
			realCreateInstance = (delegate* unmanaged<void*, ulong*, int>)(void*)(*function);
			delegate* unmanaged<void*, ulong*, int> hook = &CreateInstance;
			*function = (IntPtr)hook;
		}
		else if (text == "xrWaitFrame")
		{
			realWaitFrame = (delegate* unmanaged<ulong, void*, void*, int>)(void*)(*function);
			delegate* unmanaged<ulong, void*, void*, int> hook2 = &WaitFrame;
			*function = (IntPtr)hook2;
		}
		return result;
	}

	[UnmanagedCallersOnly]
	private unsafe static int CreateInstance(void* info, ulong* created)
	{
		int num = realCreateInstance(info, created);
		if (num >= 0 && created != null)
		{
			instance = *created;
		}
		return num;
	}

	[UnmanagedCallersOnly]
	private unsafe static int WaitFrame(ulong session, void* waitInfo, void* frameState)
	{
		int num = realWaitFrame(session, waitInfo, frameState);
		if (num >= 0 && frameState != null)
		{
			Volatile.Write(ref displayTime, ((long*)frameState)[2]);
		}
		return num;
	}

	internal unsafe static void Start(MelonLogger.Instance log)
	{
		if (ready || failed)
		{
			return;
		}
		try
		{
			if (instance == 0L || realGet == (delegate* unmanaged<ulong, byte*, IntPtr*, int>)null)
			{
				Fail(log, "no OpenXR instance seen");
				return;
			}
			if (!Native.IsExtensionEnabled("XR_EXT_hand_tracking"))
			{
				Fail(log, "XR_EXT_hand_tracking not offered by the runtime");
				return;
			}
			IntPtr create = IntPtr.Zero;
			IntPtr locate = IntPtr.Zero;
			fixed (byte* a = Encoding.ASCII.GetBytes("xrCreateHandTrackerEXT\0"))
			{
				realGet(instance, a, &create);
			}
			fixed (byte* b = Encoding.ASCII.GetBytes("xrLocateHandJointsEXT\0"))
			{
				realGet(instance, b, &locate);
			}
			if (create == IntPtr.Zero || locate == IntPtr.Zero)
			{
				Fail(log, "the hand tracking functions are missing");
				return;
			}
			createTracker = (delegate* unmanaged<ulong, void*, ulong*, int>)(void*)create;
			locateJoints = (delegate* unmanaged<ulong, void*, void*, int>)(void*)locate;
			if (Native.IsExtensionEnabled("XR_KHR_win32_convert_performance_counter_time"))
			{
				IntPtr convert = IntPtr.Zero;
				fixed (byte* c = Encoding.ASCII.GetBytes("xrConvertWin32PerformanceCounterToTimeKHR\0"))
				{
					realGet(instance, c, &convert);
				}
				convertCounter = (delegate* unmanaged<ulong, long*, long*, int>)(void*)convert;
			}
			dataSource = Native.IsExtensionEnabled("XR_EXT_hand_tracking_data_source");
			if (GetSession(out var session) && session != 0L && GetAppSpace(out appSpace) && appSpace != 0L)
			{
				leftTracker = Tracker(session, 1);
				rightTracker = Tracker(session, 2);
				joints = Marshal.AllocHGlobal(1040);
				ready = leftTracker != 0L || rightTracker != 0;
				logger = log;
				status = (ready ? "on" : "trackers refused");
				log.Msg($"hands: finger tracking {(ready ? "ready (used on Index and Steam Frame controllers)" : "not available: trackers refused")}; data source request {(dataSource ? "on" : "not offered")}, own frame time {((convertCounter != (delegate* unmanaged<ulong, long*, long*, int>)null) ? "available" : "not offered")}");
				if (!ready)
				{
					failed = true;
				}
			}
		}
		catch (Exception ex)
		{
			Fail(log, ex.GetType().Name + ": " + ex.Message);
		}
	}

	private static void Fail(MelonLogger.Instance log, string why)
	{
		failed = true;
		status = why;
		log.Msg("hands: finger tracking not available (" + why + ")");
	}

	private unsafe static ulong Tracker(ulong session, int hand)
	{
		byte* info = stackalloc byte[24];
		new Span<byte>(info, 24).Clear();
		*(int*)info = 1000051001;
		byte* source = stackalloc byte[32];
		int* kinds = stackalloc int[2];
		if (dataSource)
		{
			new Span<byte>(source, 32).Clear();
			*kinds = 2;
			kinds[1] = 1;
			*(int*)source = 1000428000;
			((int*)source)[4] = 2;
			*(int**)(source + 24) = kinds;
			*(byte**)(info + 8) = source;
		}
		((int*)info)[4] = hand;
		((int*)info)[5] = 0;
		ulong tracker = 0uL;
		if (createTracker(session, info, &tracker) < 0)
		{
			return 0uL;
		}
		return tracker;
	}

	internal static bool TryGetCurls(bool left, float[] into)
	{
		if (!ready)
		{
			return false;
		}
		int frame = Time.frameCount;
		float[] curls = (left ? leftCurls : rightCurls);
		if ((left ? leftFrame : rightFrame) != frame)
		{
			if (!Locate(left ? leftTracker : rightTracker, curls))
			{
				return false;
			}
			if (left)
			{
				leftFrame = frame;
			}
			else
			{
				rightFrame = frame;
			}
		}
		Array.Copy(curls, into, Math.Min(into.Length, curls.Length));
		return true;
	}

	private unsafe static bool Locate(ulong tracker, float[] curls)
	{
		long time = Volatile.Read(ref displayTime);
		if (time == 0L && convertCounter != (delegate* unmanaged<ulong, long*, long*, int>)null)
		{
			long counter = Stopwatch.GetTimestamp();
			long converted = 0L;
			if (convertCounter(instance, &counter, &converted) >= 0)
			{
				time = converted;
			}
		}
		if (tracker == 0L || time == 0L)
		{
			Note("no frame time");
			return false;
		}
		byte* info = stackalloc byte[32];
		new Span<byte>(info, 32).Clear();
		*(int*)info = 1000051002;
		((long*)info)[2] = (long)appSpace;
		((long*)info)[3] = time;
		byte* locations = stackalloc byte[32];
		new Span<byte>(locations, 32).Clear();
		*(int*)locations = 1000051003;
		((int*)locations)[5] = 26;
		*(IntPtr*)(locations + 24) = joints;
		int result = locateJoints(tracker, info, locations);
		if (result < 0)
		{
			Note($"locate failed ({result})");
			return false;
		}
		if (((int*)locations)[4] == 0)
		{
			Note("hand not active");
			return false;
		}
		curls[0] = Mathf.Clamp01((Quaternion.Angle(Joint(2), Joint(3)) + Quaternion.Angle(Joint(3), Joint(4)) - 10f) / 80f);
		for (int finger = 1; finger < 5; finger++)
		{
			int first = 6 + (finger - 1) * 5;
			float bend = Quaternion.Angle(Joint(first), Joint(first + 1)) + Quaternion.Angle(Joint(first + 1), Joint(first + 2)) + Quaternion.Angle(Joint(first + 2), Joint(first + 3));
			curls[finger] = Mathf.Clamp01((bend - 10f) / 200f);
		}
		if (Time.unscaledTime >= nextSampleLog && logger != null)
		{
			nextSampleLog = Time.unscaledTime + 30f;
			if (Diag.Verbose)
			{
				logger.Msg($"hands: finger tracking live: curls {curls[0]:0.00} {curls[1]:0.00} {curls[2]:0.00} {curls[3]:0.00} {curls[4]:0.00}");
			}
		}
		return true;
		unsafe static Quaternion Joint(int index)
		{
			float* at = (float*)((byte*)(void*)joints + index * 40) + 2;
			return new Quaternion(*at, at[1], at[2], at[3]);
		}
	}

	private static void Note(string why)
	{
		locateFailures++;
		if (logger != null && (locateLogs < 5 || locateFailures % 3000 == 0))
		{
			locateLogs++;
			logger.Msg($"hands: finger tracking: {why} ({locateFailures} so far, frame time {((displayTime != 0L) ? "seen" : "not seen")})");
		}
	}

	private static bool GetSession(out ulong session)
	{
		return Native.GetXrSession(out session);
	}

	private static bool GetAppSpace(out ulong space)
	{
		return Native.GetAppSpace(out space);
	}
}
