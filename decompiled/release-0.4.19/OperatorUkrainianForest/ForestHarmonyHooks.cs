using UnityEngine;
using UnityEngine.SceneManagement;

namespace OperatorUkrainianForest;

internal static class ForestHarmonyHooks
{
	public static void GameManagerTick()
	{
		OperatorUkrainianForestPlugin.GameManagerTick();
	}

	public static void MovePlayerToSpawnPrefix(ref Vector3 position, ref Quaternion rotation)
	{
		OperatorUkrainianForestPlugin.RewritePlayerSpawn(ref position, ref rotation);
	}

	public static void SpawnSelectorPostfix(ref Transform __result)
	{
		OperatorUkrainianForestPlugin.RewriteSelectedSpawn(ref __result);
	}

	public static void GameManagerSceneLoadedPrefix(Scene scene, LoadSceneMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		OperatorUkrainianForestPlugin.PrepareGameManagerSceneSpawn(scene);
	}

	public static void GameModeSpawnPrefix()
	{
		OperatorUkrainianForestPlugin.PrepareGameModeSpawnPath();
	}

	public static bool InfiltrationServerAllPlayersLoadedPrefix()
	{
		return OperatorUkrainianForestPlugin.AllowInfiltrationServerAllPlayersLoaded();
	}

	public static bool NativeRaidSpawnPrefix()
	{
		return OperatorUkrainianForestPlugin.AllowNativeRaidSpawn();
	}

	public static void NetworkPlayerObjectReadyPostfix(object __instance)
	{
		OperatorUkrainianForestPlugin.GroundLateNetworkPlayerObject(__instance);
	}
}
