using System;
using System.Reflection;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace OperatorGroceryStore;

public static class NativeAssetBundleLoader
{
	private struct ManagedSpanWrapper
	{
		public unsafe void* begin;

		public int length;
	}

	private delegate IntPtr LoadFromFileInternalUnity6Delegate(ref ManagedSpanWrapper path, uint crc, ulong offset);

	private delegate IntPtr LoadAssetInternalUnity6Delegate(IntPtr bundle, IntPtr name, IntPtr type);

	public unsafe static AssetBundleCreateRequest LoadFromFileAsync(string path, out string diagnostic)
	{
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Expected O, but got Unknown
		diagnostic = string.Empty;
		if (string.IsNullOrWhiteSpace(path))
		{
			diagnostic = "AssetBundle path was empty.";
			return null;
		}
		try
		{
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadFromFileAsync_Internal_");
			if (intPtr == IntPtr.Zero)
			{
				diagnostic = "AssetBundle.LoadFromFileAsync_Internal MethodInfo pointer could not be found.";
				return null;
			}
			IntPtr intPtr2 = IL2CPP.ManagedStringToIl2Cpp(path);
			uint num = 0u;
			ulong num2 = 0uL;
			IntPtr zero = IntPtr.Zero;
			void*[] array = new void*[3]
			{
				(void*)intPtr2,
				&num,
				&num2
			};
			fixed (void** ptr = array)
			{
				IntPtr intPtr3 = IL2CPP.il2cpp_runtime_invoke(intPtr, IntPtr.Zero, ptr, ref zero);
				if (zero != IntPtr.Zero)
				{
					diagnostic = "AssetBundle.LoadFromFileAsync_Internal raised a native exception.";
					return null;
				}
				if (intPtr3 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null AssetBundleCreateRequest pointer.";
					return null;
				}
				diagnostic = "Started through LoadFromFileAsync_Internal via il2cpp_runtime_invoke.";
				return new AssetBundleCreateRequest(intPtr3);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static AssetBundle LoadFromFileCompatibility(string path, out string diagnostic)
	{
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Expected O, but got Unknown
		diagnostic = string.Empty;
		if (string.IsNullOrWhiteSpace(path))
		{
			diagnostic = "AssetBundle path was empty.";
			return null;
		}
		try
		{
			LoadFromFileInternalUnity6Delegate loadFromFileInternalUnity6Delegate = IL2CPP.ResolveICall<LoadFromFileInternalUnity6Delegate>("UnityEngine.AssetBundle::LoadFromFile_Internal_Injected");
			if (loadFromFileInternalUnity6Delegate == null)
			{
				diagnostic = "UnityEngine.AssetBundle::LoadFromFile_Internal_Injected was not registered.";
				return null;
			}
			fixed (char* begin = path)
			{
				ManagedSpanWrapper path2 = new ManagedSpanWrapper
				{
					begin = begin,
					length = path.Length
				};
				IntPtr intPtr = loadFromFileInternalUnity6Delegate(ref path2, 0u, 0uL);
				if (intPtr == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null AssetBundle GCHandle from the compatibility icall.";
					return null;
				}
				IntPtr intPtr2 = IL2CPP.il2cpp_gchandle_get_target(intPtr);
				if (intPtr2 == IntPtr.Zero)
				{
					diagnostic = "Unity returned an AssetBundle GCHandle whose target was null.";
					return null;
				}
				diagnostic = "Loaded through LoadFromFile_Internal_Injected.";
				return new AssetBundle(intPtr2);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static AssetBundle LoadFromFile(string path, out string diagnostic)
	{
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c1: Expected O, but got Unknown
		diagnostic = string.Empty;
		if (string.IsNullOrWhiteSpace(path))
		{
			diagnostic = "AssetBundle path was empty.";
			return null;
		}
		try
		{
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadFromFileAsync_Internal_");
			if (intPtr != IntPtr.Zero)
			{
				IntPtr intPtr2 = IL2CPP.ManagedStringToIl2Cpp(path);
				uint num = 0u;
				ulong num2 = 0uL;
				IntPtr zero = IntPtr.Zero;
				void*[] array = new void*[3]
				{
					(void*)intPtr2,
					&num,
					&num2
				};
				fixed (void** ptr = array)
				{
					IntPtr intPtr3 = IL2CPP.il2cpp_runtime_invoke(intPtr, IntPtr.Zero, ptr, ref zero);
					if (zero != IntPtr.Zero)
					{
						diagnostic = "AssetBundle.LoadFromFileAsync_Internal raised a native exception.";
						return null;
					}
					if (intPtr3 == IntPtr.Zero)
					{
						diagnostic = "Unity returned a null AssetBundleCreateRequest pointer.";
						return null;
					}
					AssetBundle assetBundle = new AssetBundleCreateRequest(intPtr3).assetBundle;
					if ((Object)(object)assetBundle == (Object)null)
					{
						diagnostic = "AssetBundleCreateRequest completed with a null AssetBundle.";
						return null;
					}
					diagnostic = "Loaded through LoadFromFileAsync_Internal via il2cpp_runtime_invoke.";
					return assetBundle;
				}
			}
			LoadFromFileInternalUnity6Delegate loadFromFileInternalUnity6Delegate = IL2CPP.ResolveICall<LoadFromFileInternalUnity6Delegate>("UnityEngine.AssetBundle::LoadFromFile_Internal_Injected");
			if (loadFromFileInternalUnity6Delegate == null)
			{
				diagnostic = "No AssetBundle.LoadFromFileAsync_Internal MethodInfo and no compatibility icall were available.";
				return null;
			}
			fixed (char* begin = path)
			{
				ManagedSpanWrapper path2 = new ManagedSpanWrapper
				{
					begin = begin,
					length = path.Length
				};
				IntPtr intPtr4 = loadFromFileInternalUnity6Delegate(ref path2, 0u, 0uL);
				if (intPtr4 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null AssetBundle GCHandle from the compatibility path.";
					return null;
				}
				IntPtr intPtr5 = IL2CPP.il2cpp_gchandle_get_target(intPtr4);
				if (intPtr5 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a GCHandle whose target was null from the compatibility path.";
					return null;
				}
				diagnostic = "Loaded through the compatibility synchronous icall.";
				return new AssetBundle(intPtr5);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static GameObject LoadGameObject(AssetBundle bundle, string assetName, out string diagnostic)
	{
		//IL_00fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_0148: Expected O, but got Unknown
		diagnostic = string.Empty;
		if ((Object)(object)bundle == (Object)null)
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
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
			if (intPtr == IntPtr.Zero)
			{
				diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
				return null;
			}
			IntPtr intPtr2 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)bundle);
			IntPtr intPtr3 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)Il2CppType.Of<GameObject>());
			IntPtr intPtr4 = IL2CPP.ManagedStringToIl2Cpp(assetName);
			IntPtr zero = IntPtr.Zero;
			void*[] array = new void*[2]
			{
				(void*)intPtr4,
				(void*)intPtr3
			};
			fixed (void** ptr = array)
			{
				IntPtr intPtr5 = IL2CPP.il2cpp_runtime_invoke(intPtr, intPtr2, ptr, ref zero);
				if (zero != IntPtr.Zero)
				{
					diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception.";
					return null;
				}
				if (intPtr5 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null AssetBundleRequest pointer.";
					return null;
				}
				Object asset = new AssetBundleRequest(intPtr5).asset;
				if (asset == (Object)null)
				{
					diagnostic = "AssetBundleRequest completed with a null asset.";
					return null;
				}
				IntPtr intPtr6 = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)asset);
				if (intPtr6 == IntPtr.Zero)
				{
					diagnostic = "AssetBundleRequest returned an object with a null native pointer.";
					return null;
				}
				return new GameObject(intPtr6);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static Texture2D LoadTexture2D(AssetBundle bundle, string assetName, out string diagnostic)
	{
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Expected O, but got Unknown
		diagnostic = string.Empty;
		if ((Object)(object)bundle == (Object)null)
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
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
			if (intPtr == IntPtr.Zero)
			{
				diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
				return null;
			}
			IntPtr intPtr2 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)bundle);
			IntPtr intPtr3 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)Il2CppType.Of<Texture2D>());
			IntPtr intPtr4 = IL2CPP.ManagedStringToIl2Cpp(assetName);
			IntPtr zero = IntPtr.Zero;
			void*[] array = new void*[2]
			{
				(void*)intPtr4,
				(void*)intPtr3
			};
			fixed (void** ptr = array)
			{
				IntPtr intPtr5 = IL2CPP.il2cpp_runtime_invoke(intPtr, intPtr2, ptr, ref zero);
				if (zero != IntPtr.Zero)
				{
					diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception for Texture2D.";
					return null;
				}
				if (intPtr5 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null Texture2D AssetBundleRequest pointer.";
					return null;
				}
				Object asset = new AssetBundleRequest(intPtr5).asset;
				if (asset == (Object)null)
				{
					diagnostic = "Texture2D AssetBundleRequest completed with a null asset.";
					return null;
				}
				IntPtr intPtr6 = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)asset);
				if (intPtr6 == IntPtr.Zero)
				{
					diagnostic = "Texture2D AssetBundleRequest returned an object with a null native pointer.";
					return null;
				}
				diagnostic = "Loaded Texture2D through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
				return new Texture2D(intPtr6);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static Texture3D LoadTexture3D(AssetBundle bundle, string assetName, out string diagnostic)
	{
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Expected O, but got Unknown
		diagnostic = string.Empty;
		if ((Object)(object)bundle == (Object)null)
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
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
			if (intPtr == IntPtr.Zero)
			{
				diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
				return null;
			}
			IntPtr intPtr2 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)bundle);
			IntPtr intPtr3 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)Il2CppType.Of<Texture3D>());
			IntPtr intPtr4 = IL2CPP.ManagedStringToIl2Cpp(assetName);
			IntPtr zero = IntPtr.Zero;
			void*[] array = new void*[2]
			{
				(void*)intPtr4,
				(void*)intPtr3
			};
			fixed (void** ptr = array)
			{
				IntPtr intPtr5 = IL2CPP.il2cpp_runtime_invoke(intPtr, intPtr2, ptr, ref zero);
				if (zero != IntPtr.Zero)
				{
					diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception for Texture3D.";
					return null;
				}
				if (intPtr5 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null Texture3D AssetBundleRequest pointer.";
					return null;
				}
				Object asset = new AssetBundleRequest(intPtr5).asset;
				if (asset == (Object)null)
				{
					diagnostic = "Texture3D AssetBundleRequest completed with a null asset.";
					return null;
				}
				IntPtr intPtr6 = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)asset);
				if (intPtr6 == IntPtr.Zero)
				{
					diagnostic = "Texture3D AssetBundleRequest returned an object with a null native pointer.";
					return null;
				}
				diagnostic = "Loaded Texture3D through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
				return new Texture3D(intPtr6);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static GameObject LoadGameObjectCompatibility(AssetBundle bundle, string assetName, out string diagnostic)
	{
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Expected O, but got Unknown
		diagnostic = string.Empty;
		if ((Object)(object)bundle == (Object)null)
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
			LoadAssetInternalUnity6Delegate loadAssetInternalUnity6Delegate = IL2CPP.ResolveICall<LoadAssetInternalUnity6Delegate>("UnityEngine.AssetBundle::LoadAsset_Internal_Injected");
			if (loadAssetInternalUnity6Delegate == null)
			{
				diagnostic = "UnityEngine.AssetBundle::LoadAsset_Internal_Injected was not registered.";
				return null;
			}
			IntPtr bundle2 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)bundle);
			IntPtr type = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)Il2CppType.Of<GameObject>());
			fixed (char* begin = assetName)
			{
				ManagedSpanWrapper managedSpanWrapper = new ManagedSpanWrapper
				{
					begin = begin,
					length = assetName.Length
				};
				IntPtr intPtr = loadAssetInternalUnity6Delegate(bundle2, (IntPtr)(&managedSpanWrapper), type);
				if (intPtr == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null GameObject GCHandle from LoadAsset_Internal_Injected.";
					return null;
				}
				IntPtr intPtr2 = IL2CPP.il2cpp_gchandle_get_target(intPtr);
				if (intPtr2 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a GameObject GCHandle whose target was null.";
					return null;
				}
				diagnostic = "Loaded through LoadAsset_Internal_Injected.";
				return new GameObject(intPtr2);
			}
		}
		catch (Exception ex)
		{
			diagnostic = ex.GetType().Name + ": " + ex.Message;
			return null;
		}
	}

	public unsafe static AssetBundleRequest LoadGameObjectAsync(AssetBundle bundle, string assetName, out string diagnostic)
	{
		//IL_00fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Expected O, but got Unknown
		diagnostic = string.Empty;
		if ((Object)(object)bundle == (Object)null)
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
			IntPtr intPtr = FindNativeMethodInfo(typeof(AssetBundle), "NativeMethodInfoPtr_LoadAssetAsync_Internal_");
			if (intPtr == IntPtr.Zero)
			{
				diagnostic = "AssetBundle.LoadAssetAsync_Internal MethodInfo pointer could not be found.";
				return null;
			}
			IntPtr intPtr2 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)bundle);
			IntPtr intPtr3 = IL2CPP.Il2CppObjectBaseToPtrNotNull((Il2CppObjectBase)(object)Il2CppType.Of<GameObject>());
			IntPtr intPtr4 = IL2CPP.ManagedStringToIl2Cpp(assetName);
			IntPtr zero = IntPtr.Zero;
			void*[] array = new void*[2]
			{
				(void*)intPtr4,
				(void*)intPtr3
			};
			fixed (void** ptr = array)
			{
				IntPtr intPtr5 = IL2CPP.il2cpp_runtime_invoke(intPtr, intPtr2, ptr, ref zero);
				if (zero != IntPtr.Zero)
				{
					diagnostic = "IL2CPP LoadAssetAsync_Internal raised a native exception.";
					return null;
				}
				if (intPtr5 == IntPtr.Zero)
				{
					diagnostic = "Unity returned a null AssetBundleRequest pointer.";
					return null;
				}
				diagnostic = "Started through LoadAssetAsync_Internal via il2cpp_runtime_invoke.";
				return new AssetBundleRequest(intPtr5);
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
		FieldInfo[] fields = declaringType.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			if (fieldInfo.Name.StartsWith(fieldPrefix, StringComparison.Ordinal) && fieldInfo.GetValue(null) is IntPtr intPtr && intPtr != IntPtr.Zero)
			{
				return intPtr;
			}
		}
		return IntPtr.Zero;
	}
}
