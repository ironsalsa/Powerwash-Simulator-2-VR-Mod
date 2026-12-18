using System;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Input;

internal static class XrDevices
{
	private struct Span
	{
		public unsafe char* Begin;

		public int Length;
	}

	private const int NodeLeftHand = 4;

	private const int NodeRightHand = 5;

	private const int NodeHead = 3;

	private const int NodeCenterEye = 2;

	private unsafe static delegate* unmanaged<int, ulong> deviceAtNode;

	private unsafe static delegate* unmanaged<ulong, byte> isValid;

	private unsafe static delegate* unmanaged<ulong, uint> characteristics;

	private unsafe static delegate* unmanaged<ulong, Span*, Vector3*, byte> readVector3;

	private unsafe static delegate* unmanaged<ulong, Span*, Quaternion*, byte> readQuaternion;

	private unsafe static delegate* unmanaged<ulong, Span*, Vector2*, byte> readVector2;

	private unsafe static delegate* unmanaged<ulong, Span*, float*, byte> readFloat;

	private unsafe static delegate* unmanaged<ulong, Span*, byte*, byte> readBool;

	private const uint HeadMounted = 1u;

	private const uint HeldInHand = 4u;

	private const uint Controller = 64u;

	private const uint Left = 256u;

	private const uint Right = 512u;

	internal static bool Ready { get; private set; }

	internal unsafe static bool Resolve(MelonLogger.Instance log)
	{
		if (Ready)
		{
			return true;
		}
		deviceAtNode = (delegate* unmanaged<int, ulong>)(void*)Icall(log, "UnityEngine.XR.InputTracking::GetDeviceIdAtXRNode");
		isValid = (delegate* unmanaged<ulong, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::IsDeviceValid");
		characteristics = (delegate* unmanaged<ulong, uint>)(void*)Icall(log, "UnityEngine.XR.InputDevices::GetDeviceCharacteristics");
		readVector3 = (delegate* unmanaged<ulong, Span*, Vector3*, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::TryGetFeatureValue_Vector3f_Injected");
		readQuaternion = (delegate* unmanaged<ulong, Span*, Quaternion*, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::TryGetFeatureValue_Quaternionf_Injected");
		readVector2 = (delegate* unmanaged<ulong, Span*, Vector2*, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::TryGetFeatureValue_Vector2f_Injected");
		readFloat = (delegate* unmanaged<ulong, Span*, float*, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::TryGetFeatureValue_float_Injected");
		readBool = (delegate* unmanaged<ulong, Span*, byte*, byte>)(void*)Icall(log, "UnityEngine.XR.InputDevices::TryGetFeatureValue_bool_Injected");
		Ready = deviceAtNode != (delegate* unmanaged<int, ulong>)null && isValid != (delegate* unmanaged<ulong, byte>)null && characteristics != (delegate* unmanaged<ulong, uint>)null && readVector3 != (delegate* unmanaged<ulong, Span*, Vector3*, byte>)null && readQuaternion != (delegate* unmanaged<ulong, Span*, Quaternion*, byte>)null && readVector2 != (delegate* unmanaged<ulong, Span*, Vector2*, byte>)null && readFloat != (delegate* unmanaged<ulong, Span*, float*, byte>)null && readBool != (delegate* unmanaged<ulong, Span*, byte*, byte>)null;
		if (!Ready)
		{
			log.Error("XR input: engine calls missing; tracking cannot work in this Unity build.");
		}
		return Ready;
	}

	private static IntPtr Icall(MelonLogger.Instance log, string name)
	{
		IntPtr intPtr = IL2CPP.il2cpp_resolve_icall(name);
		if (intPtr == IntPtr.Zero)
		{
			log.Error("XR input: engine call not found: " + name);
		}
		return intPtr;
	}

	internal static ulong Head()
	{
		ulong id = DeviceAt(2);
		if (id == 0L)
		{
			id = DeviceAt(3);
		}
		if (id == 0L)
		{
			return Scan(1u, 0u);
		}
		return id;
	}

	internal static ulong Hand(bool right)
	{
		ulong id = DeviceAt(right ? 5 : 4);
		if (id == 0L)
		{
			return Scan((uint)(0x44 | (right ? 512 : 256)), right ? 256u : 512u);
		}
		return id;
	}

	private unsafe static ulong DeviceAt(int node)
	{
		ulong id = deviceAtNode(node);
		if (id == 0L || isValid(id) == 0)
		{
			return 0uL;
		}
		return id;
	}

	private unsafe static ulong Scan(uint required, uint excluded)
	{
		for (ulong id = 1uL; id <= 64; id++)
		{
			if (isValid(id) != 0)
			{
				uint flags = characteristics(id);
				if ((flags & required) == required && (flags & excluded) == 0)
				{
					return id;
				}
			}
		}
		return 0uL;
	}

	internal unsafe static bool Read(ulong device, string usage, out Vector3 value)
	{
		fixed (char* chars = usage)
		{
			fixed (Vector3* result = &value)
			{
				Span span = new Span
				{
					Begin = chars,
					Length = usage.Length
				};
				return readVector3(device, &span, result) != 0;
			}
		}
	}

	internal unsafe static bool Read(ulong device, string usage, out Quaternion value)
	{
		fixed (char* chars = usage)
		{
			fixed (Quaternion* result = &value)
			{
				Span span = new Span
				{
					Begin = chars,
					Length = usage.Length
				};
				return readQuaternion(device, &span, result) != 0;
			}
		}
	}

	internal unsafe static bool Read(ulong device, string usage, out Vector2 value)
	{
		fixed (char* chars = usage)
		{
			fixed (Vector2* result = &value)
			{
				Span span = new Span
				{
					Begin = chars,
					Length = usage.Length
				};
				return readVector2(device, &span, result) != 0;
			}
		}
	}

	internal unsafe static bool Read(ulong device, string usage, out float value)
	{
		fixed (char* chars = usage)
		{
			fixed (float* result = &value)
			{
				Span span = new Span
				{
					Begin = chars,
					Length = usage.Length
				};
				return readFloat(device, &span, result) != 0;
			}
		}
	}

	internal unsafe static bool ReadButton(ulong device, string usage, out bool value)
	{
		byte raw = 0;
		bool ok;
		fixed (char* chars = usage)
		{
			Span span = new Span
			{
				Begin = chars,
				Length = usage.Length
			};
			ok = readBool(device, &span, &raw) != 0;
		}
		value = ok && raw != 0;
		return ok;
	}
}
