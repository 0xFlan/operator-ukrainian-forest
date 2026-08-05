using System;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace OperatorUkrainianForest;

public sealed class ForestUpdateDriver : MonoBehaviour
{
	public static Action Tick;

	public ForestUpdateDriver(IntPtr ptr)
		: base(ptr)
	{
	}

	public ForestUpdateDriver()
		: base(ClassInjector.DerivedConstructorPointer<ForestUpdateDriver>())
	{
		ClassInjector.DerivedConstructorBody((Il2CppObjectBase)(object)this);
	}

	public void Update()
	{
		Tick?.Invoke();
	}
}
