using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace OperatorGroceryStore;

/// <summary>
/// Unity 6 AssetBundle entry points use ManagedSpanWrapper-based icalls. The
/// generated managed wrapper in this Operator build is not ABI-compatible with
/// the IL2CPP runtime, so this small adapter calls the injected icall directly.
/// Keep this class isolated: a bad native signature can terminate the process.
/// </summary>
public static unsafe class NativeAssetBundleLoader
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ManagedSpanWrapper
    {
        public void* begin;
        public int length;
    }

    private delegate IntPtr LoadFromFileInternalUnity6Delegate(
        ref ManagedSpanWrapper path,
        uint crc,
        ulong offset);

    private delegate IntPtr LoadAssetInternalUnity6Delegate(
        IntPtr bundle,
        IntPtr name,
        IntPtr type);

    public static AssetBundleCreateRequest LoadFromFileAsync(string path, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            diagnostic = "AssetBundle path was empty.";
            return null;
        }

        try
        {
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadFromFileAsync_Internal_");
            if (methodInfo == IntPtr.Zero)
            {
                diagnostic = "AssetBundle.LoadFromFileAsync_Internal MethodInfo pointer could not be found.";
                return null;
            }

            var pathPointer = IL2CPP.ManagedStringToIl2Cpp(path);
            var crc = 0u;
            var offset = 0UL;
            var exception = IntPtr.Zero;
            var args = new void*[]
            {
                (void*)pathPointer,
                &crc,
                &offset
            };
            fixed (void** pArgs = args)
            {
                var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, IntPtr.Zero, pArgs, ref exception);
                if (exception != IntPtr.Zero)
                {
                    diagnostic = "AssetBundle.LoadFromFileAsync_Internal raised a native exception.";
                    return null;
                }
                if (requestPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null AssetBundleCreateRequest pointer.";
                    return null;
                }

                diagnostic = "Started through LoadFromFileAsync_Internal via il2cpp_runtime_invoke.";
                return new AssetBundleCreateRequest(requestPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Synchronous compatibility path for the Unity 6 span-based binding.
    /// This is intentionally separate from the normal async path so it can be
    /// enabled only while diagnosing a target runtime that does not advance
    /// AssetBundleCreateRequest through the expected player-loop hook.
    /// </summary>
    public static AssetBundle LoadFromFileCompatibility(string path, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            diagnostic = "AssetBundle path was empty.";
            return null;
        }

        try
        {
            var loader = IL2CPP.ResolveICall<LoadFromFileInternalUnity6Delegate>(
                "UnityEngine.AssetBundle::LoadFromFile_Internal_Injected");
            if (loader == null)
            {
                diagnostic = "UnityEngine.AssetBundle::LoadFromFile_Internal_Injected was not registered.";
                return null;
            }

            fixed (char* charPtr = path)
            {
                var span = new ManagedSpanWrapper { begin = charPtr, length = path.Length };
                var bundleHandle = loader(ref span, 0u, 0UL);
                if (bundleHandle == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null AssetBundle GCHandle from the compatibility icall.";
                    return null;
                }

                var bundlePointer = IL2CPP.il2cpp_gchandle_get_target(bundleHandle);
                if (bundlePointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned an AssetBundle GCHandle whose target was null.";
                    return null;
                }

                diagnostic = "Loaded through LoadFromFile_Internal_Injected.";
                return new AssetBundle(bundlePointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

public static AssetBundle LoadFromFile(string path, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            diagnostic = "AssetBundle path was empty.";
            return null;
        }

        try
        {
            // The generated LoadFromFile wrapper is span-bound in this Unity 6
            // IL2CPP build.  Calling it through the managed wrapper produces
            // ReadOnlySpan<T>.GetPinnableReference failures.  The toolkit's
            // working route is the native async MethodInfo with an IL2CPP
            // string, then synchronously completing the returned request.
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadFromFileAsync_Internal_");
            if (methodInfo != IntPtr.Zero)
            {
                var pathPointer = IL2CPP.ManagedStringToIl2Cpp(path);
                var crc = 0u;
                var offset = 0UL;
                var exception = IntPtr.Zero;
                var args = new void*[]
                {
                    (void*)pathPointer,
                    &crc,
                    &offset
                };
                fixed (void** pArgs = args)
                {
                    var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, IntPtr.Zero, pArgs, ref exception);
                    if (exception != IntPtr.Zero)
                    {
                        diagnostic = "AssetBundle.LoadFromFileAsync_Internal raised a native exception.";
                        return null;
                    }
                    if (requestPointer == IntPtr.Zero)
                    {
                        diagnostic = "Unity returned a null AssetBundleCreateRequest pointer.";
                        return null;
                    }

                    var request = new AssetBundleCreateRequest(requestPointer);
                    var bundle = request.assetBundle;
                    if (bundle == null)
                    {
                        diagnostic = "AssetBundleCreateRequest completed with a null AssetBundle.";
                        return null;
                    }
                    diagnostic = "Loaded through LoadFromFileAsync_Internal via il2cpp_runtime_invoke.";
                    return bundle;
                }
            }

            // Compatibility fallback for a future interop build that exposes
            // only the old Unity 6 icall. It is deliberately never preferred.
            var loader = IL2CPP.ResolveICall<LoadFromFileInternalUnity6Delegate>(
                "UnityEngine.AssetBundle::LoadFromFile_Internal_Injected");
            if (loader == null)
            {
                diagnostic = "No AssetBundle.LoadFromFileAsync_Internal MethodInfo and no compatibility icall were available.";
                return null;
            }

            fixed (char* charPtr = path)
            {
                var span = new ManagedSpanWrapper { begin = charPtr, length = path.Length };
                var gcHandle = loader(ref span, 0u, 0UL);
                if (gcHandle == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null AssetBundle GCHandle from the compatibility path.";
                    return null;
                }

                var bundlePointer = IL2CPP.il2cpp_gchandle_get_target(gcHandle);
                if (bundlePointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a GCHandle whose target was null from the compatibility path.";
                    return null;
                }

                diagnostic = "Loaded through the compatibility synchronous icall.";
                return new AssetBundle(bundlePointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    public static GameObject LoadGameObject(AssetBundle bundle, string assetName, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (bundle == null)
        {
            diagnostic = "AssetBundle was null.";
            return null;
        }
        if (string.IsNullOrWhiteSpace(assetName))
        {
            diagnostic = "Asset name was empty.";
            return null;
        }

        try
        {
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
            if (methodInfo == IntPtr.Zero)
            {
                diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
                return null;
            }

            var bundlePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle);
            var type = Il2CppType.Of<GameObject>();
            var typePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(type);
            var namePointer = IL2CPP.ManagedStringToIl2Cpp(assetName);
            var exception = IntPtr.Zero;
            var args = new void*[]
            {
                (void*)namePointer,
                (void*)typePointer
            };
            fixed (void** pArgs = args)
            {
                var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, bundlePointer, pArgs, ref exception);
                if (exception != IntPtr.Zero)
                {
                    diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception.";
                    return null;
                }
                if (requestPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null AssetBundleRequest pointer.";
                    return null;
                }
                var request = new AssetBundleRequest(requestPointer);
                var asset = request.asset;
                if (asset == null)
                {
                    diagnostic = "AssetBundleRequest completed with a null asset.";
                    return null;
                }

                // AssetBundleRequest.asset is generated as UnityEngine.Object in
                // this interop build even when the native object is a GameObject.
                var assetPointer = IL2CPP.Il2CppObjectBaseToPtr(asset);
                if (assetPointer == IntPtr.Zero)
                {
                    diagnostic = "AssetBundleRequest returned an object with a null native pointer.";
                    return null;
                }
                return new GameObject(assetPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Loads a Texture2D through the same generated Unity 6 native
    /// LoadAssetAsync_Internal path as the prefab loader. This is used for
    /// binary TerrainData payloads, whose original TerrainData object is not
    /// reliably materialized by Unity AssetBundle deserialization.
    /// </summary>
    public static Texture2D LoadTexture2D(AssetBundle bundle, string assetName, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (bundle == null)
        {
            diagnostic = "AssetBundle was null.";
            return null;
        }
        if (string.IsNullOrWhiteSpace(assetName))
        {
            diagnostic = "Texture asset name was empty.";
            return null;
        }

        try
        {
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
            if (methodInfo == IntPtr.Zero)
            {
                diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
                return null;
            }

            var bundlePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle);
            var type = Il2CppType.Of<Texture2D>();
            var typePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(type);
            var namePointer = IL2CPP.ManagedStringToIl2Cpp(assetName);
            var exception = IntPtr.Zero;
            var args = new void*[]
            {
                (void*)namePointer,
                (void*)typePointer
            };
            fixed (void** pArgs = args)
            {
                var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, bundlePointer, pArgs, ref exception);
                if (exception != IntPtr.Zero)
                {
                    diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception for Texture2D.";
                    return null;
                }
                if (requestPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null Texture2D AssetBundleRequest pointer.";
                    return null;
                }
                var request = new AssetBundleRequest(requestPointer);
                var asset = request.asset;
                if (asset == null)
                {
                    diagnostic = "Texture2D AssetBundleRequest completed with a null asset.";
                    return null;
                }
                var assetPointer = IL2CPP.Il2CppObjectBaseToPtr(asset);
                if (assetPointer == IntPtr.Zero)
                {
                    diagnostic = "Texture2D AssetBundleRequest returned an object with a null native pointer.";
                    return null;
                }
                diagnostic = "Loaded Texture2D through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
                return new Texture2D(assetPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Loads a Texture3D through the same generated Unity 6 native
    /// LoadAssetAsync_Internal path as the prefab and TerrainData payload
    /// loaders.  The PVP-map external tonemapper uses a 32^3 RGBAHalf LUT;
    /// loading it by native pointer avoids the managed AssetBundle wrapper
    /// changing its concrete Unity object type at the IL2CPP boundary.
    /// </summary>
    public static Texture3D LoadTexture3D(AssetBundle bundle, string assetName, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (bundle == null)
        {
            diagnostic = "AssetBundle was null.";
            return null;
        }
        if (string.IsNullOrWhiteSpace(assetName))
        {
            diagnostic = "Texture3D asset name was empty.";
            return null;
        }

        try
        {
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
            if (methodInfo == IntPtr.Zero)
            {
                diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
                return null;
            }

            var bundlePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle);
            var type = Il2CppType.Of<Texture3D>();
            var typePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(type);
            var namePointer = IL2CPP.ManagedStringToIl2Cpp(assetName);
            var exception = IntPtr.Zero;
            var args = new void*[]
            {
                (void*)namePointer,
                (void*)typePointer
            };
            fixed (void** pArgs = args)
            {
                var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, bundlePointer, pArgs, ref exception);
                if (exception != IntPtr.Zero)
                {
                    diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception for Texture3D.";
                    return null;
                }
                if (requestPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null Texture3D AssetBundleRequest pointer.";
                    return null;
                }
                var request = new AssetBundleRequest(requestPointer);
                var asset = request.asset;
                if (asset == null)
                {
                    diagnostic = "Texture3D AssetBundleRequest completed with a null asset.";
                    return null;
                }
                var assetPointer = IL2CPP.Il2CppObjectBaseToPtr(asset);
                if (assetPointer == IntPtr.Zero)
                {
                    diagnostic = "Texture3D AssetBundleRequest returned an object with a null native pointer.";
                    return null;
                }
                diagnostic = "Loaded Texture3D through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
                return new Texture3D(assetPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Synchronous companion to LoadFromFileCompatibility. The native call
    /// returns the IL2CPP UnityEngine.Object pointer directly.
    /// </summary>
    public static GameObject LoadGameObjectCompatibility(AssetBundle bundle, string assetName, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (bundle == null)
        {
            diagnostic = "AssetBundle was null.";
            return null;
        }
        if (string.IsNullOrWhiteSpace(assetName))
        {
            diagnostic = "Asset name was empty.";
            return null;
        }

        try
        {
            var loader = IL2CPP.ResolveICall<LoadAssetInternalUnity6Delegate>(
                "UnityEngine.AssetBundle::LoadAsset_Internal_Injected");
            if (loader == null)
            {
                diagnostic = "UnityEngine.AssetBundle::LoadAsset_Internal_Injected was not registered.";
                return null;
            }

            var bundlePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle);
            var type = Il2CppType.Of<GameObject>();
            var typePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(type);
            fixed (char* charPtr = assetName)
            {
                var span = new ManagedSpanWrapper { begin = charPtr, length = assetName.Length };
                var assetHandle = loader(bundlePointer, (IntPtr)(&span), typePointer);
                if (assetHandle == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null GameObject GCHandle from LoadAsset_Internal_Injected.";
                    return null;
                }

                var assetPointer = IL2CPP.il2cpp_gchandle_get_target(assetHandle);
                if (assetPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a GameObject GCHandle whose target was null.";
                    return null;
                }

                diagnostic = "Loaded through LoadAsset_Internal_Injected.";
                return new GameObject(assetPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    public static AssetBundleRequest LoadGameObjectAsync(AssetBundle bundle, string assetName, out string diagnostic)
    {
        diagnostic = string.Empty;
        if (bundle == null)
        {
            diagnostic = "AssetBundle was null.";
            return null;
        }
        if (string.IsNullOrWhiteSpace(assetName))
        {
            diagnostic = "Asset name was empty.";
            return null;
        }

        try
        {
            var methodInfo = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
            if (methodInfo == IntPtr.Zero)
            {
                diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
                return null;
            }

            var bundlePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle);
            var type = Il2CppType.Of<GameObject>();
            var typePointer = IL2CPP.Il2CppObjectBaseToPtrNotNull(type);
            var namePointer = IL2CPP.ManagedStringToIl2Cpp(assetName);
            var exception = IntPtr.Zero;
            var args = new void*[]
            {
                (void*)namePointer,
                (void*)typePointer
            };
            fixed (void** pArgs = args)
            {
                var requestPointer = IL2CPP.il2cpp_runtime_invoke(methodInfo, bundlePointer, pArgs, ref exception);
                if (exception != IntPtr.Zero)
                {
                    diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception.";
                    return null;
                }
                if (requestPointer == IntPtr.Zero)
                {
                    diagnostic = "Unity returned a null AssetBundleRequest pointer.";
                    return null;
                }

                diagnostic = "Started through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
                return new AssetBundleRequest(requestPointer);
            }
        }
        catch (Exception ex)
        {
            diagnostic = ex.GetType().Name + ": " + ex.Message;
            return null;
        }
    }

    private static IntPtr FindNativeMethodInfo(Type declaringType, string fieldPrefix)
    {
        var fields = declaringType.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            if (!field.Name.StartsWith(fieldPrefix, StringComparison.Ordinal))
                continue;
            if (field.GetValue(null) is IntPtr pointer && pointer != IntPtr.Zero)
                return pointer;
        }
        return IntPtr.Zero;
    }
}
