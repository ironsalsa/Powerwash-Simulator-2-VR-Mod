using MelonLoader;
using PowerWashVR.OpenXR;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class Tutorial
{
	private sealed class Hint
	{
		internal GameObject? Line;

		internal Props.Card? Card;

		internal bool Done;

		internal bool Shown;
	}

	private readonly MelonLogger.Instance log;

	private readonly BodyFrame body;

	private readonly Hint backpack = new Hint();

	private readonly Hint clipboard = new Hint();

	private readonly Hint scan = new Hint();

	private bool started;

	private int scansAtStart = -1;

	private bool finished;

	private bool hiddenWhileOff;

	internal Tutorial(MelonLogger.Instance log, BodyFrame body)
	{
		this.log = log;
		this.body = body;
	}

	internal void Update(PlayerRig rig, GameState state, Settings settings, bool caseHeld)
	{
		if (finished)
		{
			return;
		}
		if (backpack.Done && clipboard.Done && scan.Done)
		{
			finished = true;
			return;
		}
		if (settings.DisableTutorials)
		{
			if (!hiddenWhileOff)
			{
				hiddenWhileOff = true;
				Hide(backpack);
				Hide(clipboard);
				Hide(scan);
			}
			return;
		}
		hiddenWhileOff = false;
		bool playing = state.Mode == UiMode.Gameplay && rig.IsPlayer && rig.HasPose && !UiPresenter.VoidActive;
		if ((!started & playing) && PlayerRig.FirstRecenterApplied && !state.InHub)
		{
			started = true;
			log.Msg("tutorial: shoulder hints shown");
		}
		if (!settings.Backpack && !backpack.Done)
		{
			backpack.Done = true;
		}
		if (caseHeld && !backpack.Done)
		{
			Finish(backpack, "backpack");
		}
		if (Clipboard.Held && !clipboard.Done)
		{
			Finish(clipboard, "clipboard");
		}
		bool show = (started & playing) && !settings.DisableTutorials;
		bool shouldersDone = backpack.Done && clipboard.Done;
		if (shouldersDone && scansAtStart < 0)
		{
			scansAtStart = GameInput.Scans;
		}
		if (shouldersDone && !scan.Done && GameInput.Scans > scansAtStart)
		{
			Finish(scan, "dirt scan");
		}
		float freeSide = (settings.LeftHanded ? 1f : (-1f));
		Place(backpack, rig, show && !backpack.Done, new Vector3(0.15f * freeSide, -0.04f, -0.05f), new Vector3(0.32f * freeSide, 0.02f, 0.38f), "Grab here (behind your shoulder) to take out the backpack");
		Place(clipboard, rig, show && !clipboard.Done, new Vector3(-0.15f * freeSide, -0.04f, -0.05f), new Vector3(-0.32f * freeSide, 0.02f, 0.38f), "Grab here (behind your shoulder) to take out the clipboard");
		string scanText = (Bindings.IsFrame ? ("Press the " + (settings.LeftHanded ? "right" : "left") + " bumper to scan for dirt") : "Bring your hand up to your face and pull the trigger to scan for dirt");
		Place(scan, rig, (show & shouldersDone) && !scan.Done, new Vector3(0.08f * freeSide, -0.06f, 0.12f), new Vector3(0.2f * freeSide, -0.12f, 0.42f), scanText);
	}

	private static void Hide(Hint hint)
	{
		Props.SetActive(hint.Line, active: false);
		hint.Card?.SetActive(active: false);
	}

	private void Finish(Hint hint, string what)
	{
		hint.Done = true;
		Props.SetActive(hint.Line, active: false);
		hint.Card?.SetActive(active: false);
		log.Msg("tutorial: " + what + " done");
	}

	private void Place(Hint hint, PlayerRig rig, bool visible, Vector3 from, Vector3 to, string text)
	{
		if (!visible)
		{
			if (hint.Shown)
			{
				hint.Shown = false;
				Hide(hint);
			}
			return;
		}
		hint.Shown = true;
		if ((object)hint.Line == null || hint.Line == null)
		{
			hint.Line = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Tutorial Line", null, Props.Transparent(new Color(1f, 1f, 1f, 0.6f)));
			Object.DontDestroyOnLoad(hint.Line);
		}
		if (hint.Card == null || hint.Card.Root == null)
		{
			hint.Card = new Props.Card("PowerWashVR Tutorial", null, new Vector2(0.24f, 0.06f));
			Object.DontDestroyOnLoad(hint.Card.Root);
		}
		hint.Card.SetText(text);
		Props.SetActive(hint.Line, active: true);
		hint.Card.SetActive(active: true);
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Quaternion bodyRotation = body.Rotation;
		Vector3 head = rig.HeadPosition;
		Vector3 start = rig.TrackingToWorldPosition + toWorld * (head + bodyRotation * from);
		Vector3 end = rig.TrackingToWorldPosition + toWorld * (head + bodyRotation * to);
		Vector3 span = end - start;
		float length = span.magnitude;
		if (length > 0.001f)
		{
			Transform transform = hint.Line.transform;
			transform.SetPositionAndRotation(start + span * 0.5f, Quaternion.LookRotation(span / length));
			transform.localScale = new Vector3(0.004f, 0.004f, length);
		}
		Vector3 eyes = rig.TrackingToWorldPosition + toWorld * head;
		Transform card = hint.Card.Root.transform;
		card.position = end;
		Vector3 facing = card.position - eyes;
		if (facing.sqrMagnitude > 1E-06f)
		{
			card.rotation = Quaternion.LookRotation(facing, toWorld * Vector3.up);
		}
	}
}
