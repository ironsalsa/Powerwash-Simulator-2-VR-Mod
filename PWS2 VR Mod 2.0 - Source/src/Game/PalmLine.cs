using Il2CppFuturLab.PW2;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class PalmLine
{
	private GameObject? line;

	private Transform? lineTransform;

	private bool visible;

	private static readonly Color Blue = new Color(0.2f, 0.55f, 1f, 1f);

	internal void Update(GameState state)
	{
		Transform target = Target(state);
		if ((object)target == null)
		{
			Show(show: false);
			return;
		}
		Vector3 origin = Patches.AimPosition;
		Vector3 forward = Patches.AimRotation * Vector3.forward;
		float length = Mathf.Clamp(Vector3.Dot(target.position - origin, forward), 0.05f, 4f);
		if (Physics.Raycast(origin, forward, out var hit, 4f, -1, QueryTriggerInteraction.Ignore) && hit.distance > 0.02f)
		{
			length = hit.distance;
		}
		Show(show: true);
		if ((object)lineTransform != null && !(lineTransform == null))
		{
			lineTransform.SetPositionAndRotation(origin + forward * (length * 0.5f), Patches.AimRotation);
			lineTransform.localScale = new Vector3(0.004f, 0.004f, length);
		}
	}

	private static Transform? Target(GameState state)
	{
		if (!Patches.AimValid || state.Mode != UiMode.Gameplay || Clipboard.Held)
		{
			return null;
		}
		PlayerInteractionManager manager = Patches.Interaction;
		if ((object)manager == null || manager == null)
		{
			return null;
		}
		try
		{
			PlayerInteractableBase item = manager.m_targetItem;
			return ((object)item == null || item == null) ? null : item.transform;
		}
		catch
		{
			return null;
		}
	}

	private void Show(bool show)
	{
		if (show != visible || (show && ((object)line == null || !(line != null))))
		{
			visible = show;
			if (show && ((object)line == null || line == null))
			{
				line = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Palm Line", null, Props.Unlit(Blue));
				Object.DontDestroyOnLoad(line);
				lineTransform = line.transform;
			}
			Props.SetActive(line, show);
		}
	}
}
