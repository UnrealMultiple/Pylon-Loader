using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Il2CppInterop.Runtime.Runtime;

internal struct InjectedClassData
{
    public IntPtr managedGcHandle;
}

public static class ClassInjectorBase
{
    // Instance sizes are fixed once a class is initialized; caching avoids allocating a versioned
    // struct wrapper on the hot path (il2cpp -> managed delegate trampolines).
    private static readonly ConcurrentDictionary<IntPtr, uint> s_instanceSizes = new();

    public static object GetMonoObjectFromIl2CppPointer(IntPtr pointer)
    {
        var gcHandle = GetGcHandlePtrFromIl2CppObject(pointer);

        if (gcHandle == IntPtr.Zero) // The garbage collector handle might return a null pointer
        {
            gcHandle = FallbackGetGcHandlePtrFromIl2CppDelegateMTarget(pointer);
        }

        return GCHandle.FromIntPtr(gcHandle).Target;
    }

    /// <summary>
    ///     Tries to get the garbage collector pointer from the m_target object from the m_target of the delegate.
    ///     Fixes Harmony in Unity 2021.2.x.
    /// </summary>
    private static IntPtr FallbackGetGcHandlePtrFromIl2CppDelegateMTarget(IntPtr pointer)
    {
        if (IL2CPP.il2cpp_class_is_assignable_from(Il2CppClassPointerStore<Il2CppSystem.MulticastDelegate>.NativeClassPtr, IL2CPP.il2cpp_object_get_class(pointer)))
        {
            var delegateObject = new Il2CppSystem.Delegate(pointer);
            if (delegateObject.m_target != null && delegateObject.m_target.Pointer != IntPtr.Zero)
                return GetGcHandlePtrFromIl2CppObject(delegateObject.m_target.Pointer);
        }
        return IntPtr.Zero;
    }

    public static unsafe IntPtr GetGcHandlePtrFromIl2CppObject(IntPtr pointer)
    {
        return GetInjectedData(pointer)->managedGcHandle;
    }

    internal static unsafe InjectedClassData* GetInjectedData(IntPtr objectPointer)
    {
        var classPointer = IL2CPP.il2cpp_object_get_class(objectPointer);
        var instanceSize = s_instanceSizes.GetOrAdd(classPointer, static c =>
            UnityVersionHandler.Wrap((Il2CppClass*)c).InstanceSize);
        return (InjectedClassData*)(objectPointer + (int)instanceSize - sizeof(InjectedClassData)).ToPointer();
    }
}
