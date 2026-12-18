using System;
using System.Reflection;
using Il2CppInterop.Runtime;

namespace PowerWashVR.Game;

internal sealed class RawField
{
	private readonly int offset = -1;

	internal bool Valid => offset > 0;

	internal RawField(Type interopType, string fieldName)
	{
		try
		{
			if (interopType.GetField("NativeFieldInfoPtr_" + fieldName, BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is IntPtr field && field != IntPtr.Zero)
			{
				offset = (int)IL2CPP.il2cpp_field_get_offset(field);
			}
		}
		catch
		{
			offset = -1;
		}
	}

	internal unsafe IntPtr Read(IntPtr instance)
	{
		if (!(instance == IntPtr.Zero) && offset > 0)
		{
			return *(IntPtr*)((byte*)(void*)instance + offset);
		}
		return IntPtr.Zero;
	}
}
