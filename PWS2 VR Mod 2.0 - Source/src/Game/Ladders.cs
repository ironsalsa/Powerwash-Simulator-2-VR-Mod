using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class Ladders
{
	private const float Near = 1.6f;

	private const float CheckEvery = 0.2f;

	private const float ScanEvery = 5f;

	private readonly MelonLogger.Instance log;

	private readonly List<(Transform Owner, Func<(Vector3 Bottom, Vector3 Top)> Line)> ladders = new List<(Transform, Func<(Vector3, Vector3)>)>();

	private float nextScan;

	private float nextCheck;

	private bool wasClimbing;

	private int lastCount = -1;

	private int moves;

	private int nearLogs;

	private bool wasNear;

	private static bool installed;

	internal static bool Climbing { get; private set; }

	internal Ladders(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal static void Install(HarmonyLib.Harmony harmony, MelonLogger.Instance logger)
	{
		if (installed)
		{
			return;
		}
		installed = true;
		try
		{
			harmony.Patch(AccessTools.Method(typeof(ClimbingMovementState), "Enter"), null, new HarmonyMethod(typeof(Ladders), "AfterEnter"));
			harmony.Patch(AccessTools.Method(typeof(ClimbingMovementState), "Exit"), null, new HarmonyMethod(typeof(Ladders), "AfterExit"));
		}
		catch (Exception ex)
		{
			logger.Msg($"ladders: climbing not watched ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static bool Local(PlayerMovementState state)
	{
		try
		{
			PlayerCharacter player = state.PlayerCharacter;
			return (object)player != null && player != null && player.Pointer == Patches.LocalPlayer;
		}
		catch
		{
			return false;
		}
	}

	private static void AfterEnter(ClimbingMovementState __instance)
	{
		if (Local(__instance))
		{
			Climbing = true;
		}
	}

	private static void AfterExit(PlayerMovementState __instance)
	{
		if (Local(__instance))
		{
			Climbing = false;
		}
	}

	internal void Update(PlayerRig rig, GameState state)
	{
		if (!rig.IsPlayer || !rig.HasPose || state.Mode != UiMode.Gameplay)
		{
			if (!rig.IsPlayer)
			{
				Climbing = false;
			}
			wasClimbing = false;
			return;
		}
		if (Climbing != wasClimbing)
		{
			wasClimbing = Climbing;
			rig.ViewToBody();
			log.Msg(Climbing ? "ladders: on a ladder, view on the climber" : "ladders: off the ladder, view on the body");
		}
		if (Climbing)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (now >= nextScan)
		{
			nextScan = now + 5f;
			Scan();
		}
		if (now < nextCheck || ladders.Count == 0)
		{
			return;
		}
		nextCheck = now + 0.2f;
		if (!rig.TryHeadWorld(out var head))
		{
			return;
		}
		bool near = NearAny(head);
		if (near != wasNear)
		{
			wasNear = near;
			if (nearLogs++ < 10)
			{
				log.Msg(near ? "ladders: near a ladder, the body follows your head" : "ladders: away from ladders");
			}
		}
		if (near && rig.BodyTowardHead(3f, out var moved) && moves++ < 10)
		{
			log.Msg($"ladders: body moved {moved:0.00} m toward your head");
		}
	}

	private bool NearAny(Vector3 head)
	{
		for (int index = ladders.Count - 1; index >= 0; index--)
		{
			var (owner, line) = ladders[index];
			try
			{
				if ((object)owner == null || owner == null)
				{
					ladders.RemoveAt(index);
				}
				else if (owner.gameObject.activeInHierarchy)
				{
					var (bottom, top) = line();
					if (!(bottom == top) && (Close(head, bottom, top) || InBounds(owner, head)))
					{
						return true;
					}
				}
			}
			catch
			{
				ladders.RemoveAt(index);
			}
		}
		return false;
	}

	private static bool InBounds(Transform owner, Vector3 head)
	{
		Il2CppArrayBase<Collider> colliders = owner.GetComponentsInChildren<Collider>(includeInactive: false);
		if (colliders == null || colliders.Length == 0)
		{
			return false;
		}
		bool found = false;
		Bounds bounds = default;
		for (int index = 0; index < colliders.Length; index++)
		{
			Collider collider = colliders[index];
			if ((object)collider != null && !(collider == null) && collider.enabled)
			{
				if (!found)
				{
					bounds = collider.bounds;
					found = true;
				}
				else
				{
					bounds.Encapsulate(collider.bounds);
				}
			}
		}
		if (!found)
		{
			return false;
		}
		if (head.y < bounds.min.y - 0.5f || head.y > bounds.max.y + 2.5f)
		{
			return false;
		}
		float num = Mathf.Max(0f, Mathf.Max(bounds.min.x - head.x, head.x - bounds.max.x));
		float dz = Mathf.Max(0f, Mathf.Max(bounds.min.z - head.z, head.z - bounds.max.z));
		return num * num + dz * dz < 2.25f;
	}

	private static bool Close(Vector3 head, Vector3 bottom, Vector3 top)
	{
		Vector3 axis = top - bottom;
		float length = axis.magnitude;
		if (length < 0.3f || length > 40f)
		{
			return false;
		}
		if (head.y < Mathf.Min(bottom.y, top.y) - 0.5f || head.y > Mathf.Max(bottom.y, top.y) + 2.5f)
		{
			return false;
		}
		float along = Mathf.Clamp01(Vector3.Dot(head - bottom, axis) / (length * length));
		Vector3 point = bottom + axis * along;
		return new Vector3(head.x - point.x, 0f, head.z - point.z).sqrMagnitude < 2.5600002f;
	}

	private void Scan()
	{
		ladders.Clear();
		try
		{
			Il2CppArrayBase<Climbable> fixedOnes = UnityEngine.Object.FindObjectsByType<Climbable>(FindObjectsSortMode.None);
			int index = 0;
			while (fixedOnes != null && index < fixedOnes.Length)
			{
				Climbable climbable = fixedOnes[index];
				if ((object)climbable != null && climbable != null)
				{
					ladders.Add((climbable.transform, () => (Bottom: climbable.ClimbableBottom, Top: climbable.ClimbableTop)));
				}
				index++;
			}
			Il2CppArrayBase<Ladder> movable = UnityEngine.Object.FindObjectsByType<Ladder>(FindObjectsSortMode.None);
			int index2 = 0;
			while (movable != null && index2 < movable.Length)
			{
				Ladder ladder = movable[index2];
				if ((object)ladder != null && ladder != null)
				{
					ladders.Add((ladder.transform, () => (!ladder.State.ToString().Contains("Carr", StringComparison.Ordinal)) ? (Bottom: ladder.ClimbableBottom, Top: ladder.ClimbableTop) : (Bottom: Vector3.zero, Top: Vector3.zero)));
				}
				index2++;
			}
		}
		catch (Exception ex)
		{
			log.Msg($"ladders: not found ({ex.GetType().Name}: {ex.Message})");
		}
		if (ladders.Count != lastCount)
		{
			lastCount = ladders.Count;
			log.Msg($"ladders: {ladders.Count} in the level");
		}
	}
}
