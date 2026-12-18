using System;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.RadialMenu;
using Il2CppSystem;
using MelonLoader;
using PowerWashVR.Input;
using PowerWashVR.OpenXR;
using UnityEngine;
using UnityEngine.Localization;

namespace PowerWashVR.Game;

internal sealed class GameInput
{
	internal enum Prop
	{
		None,
		Extension,
		Soap
	}

	internal enum Side
	{
		None,
		Washer,
		Free
	}

	private enum WheelHold
	{
		None,
		ButtonB,
		ButtonX,
		Case,
		Prop
	}

	private readonly MelonLogger.Instance log;

	internal Edge WasherTrigger;

	internal Edge WasherGrip;

	internal Edge WasherStickClick;

	internal Edge WasherPrimary;

	internal Edge WasherSecondary;

	internal Edge LeftTrigger;

	internal Edge RightTrigger;

	internal Edge FreeTrigger;

	internal Edge FreeGrip;

	internal Edge FreeStickClick;

	internal Edge FreePrimary;

	internal Edge FreeSecondary;

	internal Edge FreeMenu;

	internal Edge RightBumper;

	internal Edge LeftBumper;

	internal Edge FrameY;

	internal Edge DpadUp;

	internal Edge DpadDown;

	internal Edge DpadLeft;

	internal Edge DpadRight;

	private bool frame;

	internal bool WasherAway;

	internal static int Scans;

	internal bool PhysicalWasherOn;

	internal bool WasherHandBusy;

	internal bool FreeHandBusy;

	internal bool FreeGripClaimed;

	internal bool WasherGripClaimed;

	private bool snapArmed = true;

	private bool sprinting;

	private float stillTime;

	private Vector2 wroteMovement;

	private bool jumpSent;

	private bool interactSent;

	private Vector2 wheelDirection;

	internal bool CaseHeld;

	internal bool CaseWheel;

	internal Prop PropHeld;

	private WheelHold buttonWheel;

	private WheelHold openHold;

	private EquipmentType openType;

	private float openedAt;

	private bool seenRadial;

	private WheelHold blocked;

	private int settleFrames;

	private bool buttonsLeft;

	private Vector2 moveStick;

	private Vector2 turnStick;

	private int tabArmed;

	private RadialMenuUI? wheelUi;

	private float nextWheelSearch;

	private int edgesLogged;

	private bool menuAfterDrop;

	private float nextAdaptableCheck;

	private float widthRepeat;

	private int widthHeld;

	private bool widthFirst;

	private bool adaptable;

	private bool heldCached;

	private float nextHeldCached;

	private float nextHeldCheck;

	private float rotateRepeat;

	private System.IntPtr heldChecked;

	private bool heldRotatable;

	private bool rotateLogged;

	internal float TurnDelta { get; private set; }

	internal bool ContinuousSpray { get; private set; }

	internal Side WheelAtHand => AtOf(openHold);

	internal bool WheelOpen => openHold != WheelHold.None;

	internal bool WheelTargetValid { get; private set; }

	internal Vector3 WheelTargetPosition { get; private set; }

	internal Quaternion WheelTargetRotation { get; private set; } = Quaternion.identity;

	internal Transform? WheelRoot
	{
		get
		{
			if (!PlayerRig.Alive(wheelUi))
			{
				return null;
			}
			return wheelUi.transform;
		}
	}

	internal Transform? WheelTransform
	{
		get
		{
			if (!PlayerRig.Alive(wheelUi))
			{
				return null;
			}
			try
			{
				RectTransform entries = wheelUi.m_entriesRoot;
				return ((object)entries != null && entries != null) ? entries : wheelUi.transform;
			}
			catch
			{
				return wheelUi.transform;
			}
		}
	}

	private WheelHold Desired()
	{
		if (PropHeld == Prop.None)
		{
			if (!CaseWheel)
			{
				return buttonWheel;
			}
			return WheelHold.Case;
		}
		return WheelHold.Prop;
	}

	private EquipmentType TypeOf(WheelHold hold)
	{
		return hold switch
		{
			WheelHold.ButtonB => EquipmentType.Extension, 
			WheelHold.ButtonX => EquipmentType.Nozzle, 
			WheelHold.Case => EquipmentType.PowerWasher, 
			WheelHold.Prop => (PropHeld == Prop.Extension) ? EquipmentType.Extension : EquipmentType.Nozzle, 
			_ => EquipmentType.None, 
		};
	}

	private bool AimFromLeft(WheelHold hold, bool leftHanded)
	{
		return hold switch
		{
			WheelHold.ButtonB => frame || !buttonsLeft, 
			WheelHold.ButtonX => frame || buttonsLeft, 
			_ => (AimOf(hold) == Side.Free) ? (!leftHanded) : leftHanded, 
		};
	}

	private static Side AimOf(WheelHold hold)
	{
		return hold switch
		{
			WheelHold.ButtonB => Side.Free, 
			WheelHold.ButtonX => Side.Washer, 
			WheelHold.Case => Side.Free, 
			WheelHold.Prop => Side.Washer, 
			_ => Side.None, 
		};
	}

	private static Side AtOf(WheelHold hold)
	{
		if (hold != WheelHold.Prop)
		{
			return Side.None;
		}
		return Side.Washer;
	}

	private bool Held(WheelHold hold)
	{
		return hold switch
		{
			WheelHold.ButtonB => frame ? FrameY.Down : WasherSecondary.Down, 
			WheelHold.ButtonX => FreePrimary.Down, 
			WheelHold.Case => CaseWheel, 
			WheelHold.Prop => PropHeld != Prop.None && TypeOf(WheelHold.Prop) == openType, 
			_ => false, 
		};
	}

	private void Wheels(PwsPlayerInput input, UiMode mode, GameState state)
	{
		WheelHold desired = Desired();
		if (blocked != WheelHold.None && desired != blocked)
		{
			blocked = WheelHold.None;
		}
		if (openHold != WheelHold.None)
		{
			bool radial = mode == UiMode.Radial;
			seenRadial |= radial;
			if (seenRadial ? (!radial) : (Time.unscaledTime - openedAt > 0.8f))
			{
				if (desired == openHold)
				{
					blocked = openHold;
				}
				openHold = WheelHold.None;
				settleFrames = 0;
			}
			else if (!Held(openHold))
			{
				Close(input, take: true, state);
			}
			else if (desired != openHold)
			{
				Close(input, take: false, state);
			}
		}
		if (openHold == WheelHold.None && desired != WheelHold.None && desired != blocked)
		{
			settleFrames = ((mode == UiMode.Gameplay) ? (settleFrames + 1) : 0);
			if (settleFrames >= 3)
			{
				Open(input, desired);
			}
		}
	}

	private void Open(PwsPlayerInput input, WheelHold hold)
	{
		EquipmentType type = TypeOf(hold);
		try
		{
			input.HandleEquipmentHeld(type);
			openHold = hold;
			openType = type;
			openedAt = Time.unscaledTime;
			seenRadial = false;
			wheelDirection = Vector2.zero;
		}
		catch (System.Exception ex)
		{
			blocked = hold;
			log.Warning($"input: {type} wheel did not open ({ex.GetType().Name})");
		}
	}

	private void Close(PwsPlayerInput input, bool take, GameState state)
	{
		try
		{
			if (!take)
			{
				KeepEquipped(state);
			}
			input.HandleEquipmentReleased(openType);
		}
		catch (System.Exception ex)
		{
			log.Warning($"input: {openType} wheel did not close ({ex.GetType().Name})");
		}
		openHold = WheelHold.None;
		settleFrames = 0;
	}

	internal GameInput(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(Controllers controllers, GameState state, PlayerRig rig, Settings settings, Haptics haptics, float deltaTime)
	{
		bool leftHanded = settings.LeftHanded;
		ref HandInput washer = ref leftHanded ? ref controllers.Left : ref controllers.Right;
		ref HandInput free = ref leftHanded ? ref controllers.Right : ref controllers.Left;
		buttonsLeft = settings.SwapHandButtons;
		ref HandInput main = ref buttonsLeft ? ref controllers.Left : ref controllers.Right;
		ref HandInput other = ref buttonsLeft ? ref controllers.Right : ref controllers.Left;
		moveStick = controllers.Left.Stick;
		turnStick = controllers.Right.Stick;
		if (ContinuousSpray && (state.Mode != UiMode.Gameplay || WheelOpen))
		{
			ContinuousSpray = false;
		}
		LeftTrigger.Update(controllers.Left.Trigger);
		RightTrigger.Update(controllers.Right.Trigger);
		WasherTrigger.Update(washer.Trigger);
		WasherGrip.Update(washer.Grip, 0.7f, 0.45f);
		WasherStickClick.Update(controllers.Right.StickClick);
		frame = Bindings.IsFrame;
		WasherPrimary.Update(frame ? controllers.Right.Primary : main.Primary);
		WasherSecondary.Update(frame ? controllers.Right.Secondary : main.Secondary);
		RightBumper.Update(controllers.Right.Bumper);
		LeftBumper.Update(controllers.Left.Bumper);
		FrameY.Update(frame && controllers.Right.Y);
		DpadUp.Update(frame && controllers.Left.DpadUp);
		DpadDown.Update(frame && controllers.Left.DpadDown);
		DpadLeft.Update(frame && controllers.Left.DpadLeft);
		DpadRight.Update(frame && controllers.Left.DpadRight);
		FreeTrigger.Update(free.Trigger);
		FreeGrip.Update(free.Grip, 0.7f, 0.45f);
		FreeStickClick.Update(controllers.Left.StickClick);
		FreePrimary.Update(frame ? controllers.Right.X : other.Primary);
		FreeSecondary.Update(!frame && other.Secondary);
		FreeMenu.Update(controllers.Left.Menu || controllers.Right.Menu);
		LogEdges();
		TurnDelta = 0f;
		PwsPlayerInput input = state.Input;
		UiMode mode = state.Mode;
		if ((object)input == null)
		{
			Patches.FireWanted = false;
			openHold = (buttonWheel = WheelHold.None);
			if (mode == UiMode.Menu)
			{
				MenuButtons(state, controllers.Left.Stick);
			}
			return;
		}
		int preset = settings.ControlPreset;
		bool num;
		if (mode == UiMode.Gameplay && !CaseHeld && buttonWheel == WheelHold.None)
		{
			if (!frame)
			{
				if (WasherSecondary.Pressed)
				{
					num = preset == 0;
					goto IL_03bc;
				}
			}
			else if (FrameY.Pressed)
			{
				num = preset != 1;
				goto IL_03bc;
			}
			goto IL_03c7;
		}
		goto IL_03e0;
		IL_03e0:
		if ((buttonWheel == WheelHold.ButtonB && !(frame ? FrameY.Down : WasherSecondary.Down)) || (buttonWheel == WheelHold.ButtonX && !FreePrimary.Down))
		{
			buttonWheel = WheelHold.None;
		}
		if ((uint)mode <= 1u)
		{
			Wheels(input, mode, state);
		}
		else if (openHold != WheelHold.None)
		{
			openHold = WheelHold.None;
		}
		Patches.WheelForced = mode == UiMode.Radial;
		if (Patches.WheelForced)
		{
			bool aimFromLeft = AimFromLeft(openHold, leftHanded);
			if (openHold == WheelHold.None)
			{
				aimFromLeft = true;
			}
			Vector2 stick = (aimFromLeft ? controllers.Left.Stick : controllers.Right.Stick);
			if (stick.sqrMagnitude > 0.16f)
			{
				wheelDirection = stick.normalized;
			}
			Patches.WheelDirection = wheelDirection;
		}
		switch (mode)
		{
		case UiMode.Gameplay:
			Gameplay(state, input, rig, settings, haptics, in washer, in free, deltaTime);
			break;
		case UiMode.Radial:
			Radial(input, settings, in washer, deltaTime);
			break;
		default:
			StopGameplay(input);
			MenuButtons(state, controllers.Left.Stick);
			break;
		}
		return;
		IL_03bc:
		if (!num)
		{
			goto IL_03c7;
		}
		buttonWheel = WheelHold.ButtonB;
		goto IL_03e0;
		IL_03c7:
		if (FreePrimary.Pressed && preset != 1)
		{
			buttonWheel = WheelHold.ButtonX;
		}
		goto IL_03e0;
	}

	private void Gameplay(GameState state, PwsPlayerInput input, PlayerRig rig, Settings settings, Haptics haptics, in HandInput washer, in HandInput free, float deltaTime)
	{
		Vector2 stick = (wroteMovement = (input.MovementRaw = (Clipboard.Held ? Vector2.zero : MathUtil.Deadzone(moveStick, 0.15f))));
		if (FreeStickClick.Pressed && !Clipboard.Held)
		{
			sprinting = !sprinting;
			if (sprinting && settings.SprintToStand && rig.Crouched)
			{
				rig.Stand();
				rig.BodyToHead();
			}
		}
		stillTime = ((stick.sqrMagnitude < 0.04f) ? (stillTime + deltaTime) : 0f);
		if (stillTime > 0.4f)
		{
			sprinting = false;
		}
		if (input.Sprint != sprinting)
		{
			input.Sprint = sprinting;
		}
		if (buttonWheel == WheelHold.None && !HoldsWorldItemCached(state) && AdaptableEquipped(state))
		{
			AdjustWidth(state, frame, turnStick.y, deltaTime);
		}
		bool rotating = RotatableHeld(state, rig);
		if (rotating)
		{
			RotateItem(input, frame ? 0f : turnStick.x, deltaTime);
		}
		if (buttonWheel == WheelHold.None && !CaseWheel && (!rotating || frame))
		{
			Turn(turnStick, settings, deltaTime);
		}
		bool rStickScan = settings.ControlPreset == 2;
		bool crouch;
		if (frame)
		{
			crouch = WasherSecondary.Pressed || (!rStickScan && WasherStickClick.Pressed);
		}
		else
		{
			crouch = (rStickScan ? WasherSecondary.Pressed : WasherStickClick.Pressed);
		}
		if (crouch)
		{
			rig.CycleCrouch();
			rig.BodyToHead();
		}
		Edge scanBumper = (settings.LeftHanded ? RightBumper : LeftBumper);
		if (frame && scanBumper.Pressed)
		{
			input.InvokeHighlightDirt();
			Scans++;
			haptics.Pulse(settings.LeftHanded, 0.3f, 0.05f);
		}
		if (rStickScan && WasherStickClick.Pressed && !crouch)
		{
			input.InvokeHighlightDirt();
			Scans++;
			haptics.Pulse(!settings.LeftHanded, 0.3f, 0.05f);
		}
		if (WasherPrimary.Pressed)
		{
			input.InvokeJump();
			jumpSent = true;
		}
		else if (WasherPrimary.Released && jumpSent)
		{
			input.InvokeJump(pressed: false);
			jumpSent = false;
		}
		if (FreeGrip.Pressed && !FreeGripClaimed && !FreeHandBusy)
		{
			input.InvokeItemInteraction(ItemInteraction.PickUp);
			interactSent = true;
		}
		else if (FreeGrip.Released && interactSent)
		{
			input.InvokeCancelInteraction(ItemInteraction.Use);
			interactSent = false;
		}
		if (menuAfterDrop)
		{
			menuAfterDrop = false;
			input.ToggleGameMenu();
		}
		else if (FreeSecondary.Pressed || FreeMenu.Pressed)
		{
			if (HubPlacement.PauseStores(input, HoldsWorldItem(state)))
			{
				interactSent = false;
				menuAfterDrop = true;
				log.Msg("input: furniture stored before pausing (No Clipboard Mode ended)");
			}
			else if (HoldsWorldItem(state))
			{
				input.InvokeItemInteraction(ItemInteraction.PickUp);
				input.InvokeCancelInteraction(ItemInteraction.Use);
				interactSent = false;
				menuAfterDrop = true;
				log.Msg("input: let go of the held item before pausing");
			}
			else
			{
				input.ToggleGameMenu();
			}
		}
		if (FreeTrigger.Pressed && !FreeHandBusy && !Clipboard.Held)
		{
			if (FreeHandAtFace(rig, in free))
			{
				input.InvokeHighlightDirt();
				Scans++;
				haptics.Pulse(settings.LeftHanded, 0.3f, 0.05f);
			}
			else if (FreeHandNearWasher(rig, in free, settings))
			{
				input.InvokeRotateNozzle();
				haptics.Pulse(!settings.LeftHanded, 0.4f, 0.05f);
				haptics.Pulse(settings.LeftHanded, 0.4f, 0.05f);
			}
		}
		Edge sprayBumper = (settings.LeftHanded ? LeftBumper : RightBumper);
		if (((!frame && !PhysicalWasherOn && WasherGrip.Pressed && !WasherGripClaimed) || (frame && sprayBumper.Pressed)) && !WasherHandBusy && !CaseWheel)
		{
			ContinuousSpray = !ContinuousSpray;
			haptics.Pulse(!settings.LeftHanded, ContinuousSpray ? 0.6f : 0.3f, 0.04f);
		}
		if (ContinuousSpray && WasherTrigger.Pressed)
		{
			ContinuousSpray = false;
			haptics.Pulse(!settings.LeftHanded, 0.3f, 0.04f);
		}
		if (Clipboard.Held || WasherAway)
		{
			ContinuousSpray = false;
		}
		bool fire = (Patches.FireWanted = (WasherTrigger.Down || ContinuousSpray) && !WasherHandBusy && !CaseWheel && !Clipboard.Held && !WasherAway && washer.Tracked);
		try
		{
			if (input._Fire_k__BackingField != fire)
			{
				input._Fire_k__BackingField = fire;
			}
		}
		catch
		{
		}
	}

	private void Radial(PwsPlayerInput input, Settings settings, in HandInput washer, float deltaTime)
	{
		Patches.FireWanted = false;
		ZeroMovement(input);
		Edge leftTrigger = (settings.LeftHanded ? WasherTrigger : FreeTrigger);
		Edge rightTrigger = (settings.LeftHanded ? FreeTrigger : WasherTrigger);
		try
		{
			if (leftTrigger.Pressed)
			{
				input.RadialNavigateSubMenu(-1);
			}
			if (rightTrigger.Pressed)
			{
				input.RadialNavigateSubMenu(1);
			}
		}
		catch
		{
		}
	}

	internal void LateUpdate(Controllers controllers, GameState state, PlayerRig rig, Settings settings)
	{
		WheelTargetValid = false;
		if (openHold == WheelHold.None || state.Mode != UiMode.Radial)
		{
			return;
		}
		bool washerIsLeft = settings.LeftHanded;
		Vector2 stick = (AimFromLeft(openHold, washerIsLeft) ? controllers.Left.Stick : controllers.Right.Stick);
		PlaceWheel(controllers, rig, settings);
		if (stick.sqrMagnitude > 0.16f)
		{
			wheelDirection = stick.normalized;
		}
		Patches.WheelDirection = wheelDirection;
		try
		{
			RadialMenuState radial = state.Viewport?.CurrentState?.TryCast<RadialMenuState>();
			if (radial != null && radial.m_inputMode != RadialMenuInputMode.ConsoleController)
			{
				radial.m_inputMode = RadialMenuInputMode.ConsoleController;
			}
			PwsPlayerInput input = state.Input;
			if ((object)input != null)
			{
				input.RadialWheelNavigateRaw = wheelDirection;
				input.RadialWheelNavigateAltRaw = Vector2.zero;
			}
		}
		catch
		{
		}
		RadialMenuUI ui = WheelUi();
		if ((object)ui == null)
		{
			return;
		}
		try
		{
			RectTransform pip = ui.m_radialPipVisual;
			if ((object)pip != null && pip != null && pip.localScale != Vector3.zero)
			{
				pip.localScale = Vector3.zero;
			}
			ui.UpdateInput(wheelDirection, RadialMenuInputMode.ConsoleController);
		}
		catch
		{
		}
	}

	private void PlaceWheel(Controllers controllers, PlayerRig rig, Settings settings)
	{
		Side at = AtOf(openHold);
		if (at == Side.None || !rig.HasPose)
		{
			return;
		}
		ref HandInput hand = ref ((at == Side.Free) ? (!settings.LeftHanded) : settings.LeftHanded) ? ref controllers.Left : ref controllers.Right;
		if (hand.Tracked)
		{
			Quaternion toWorld = rig.TrackingToWorldRotation;
			Vector3 handPosition = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
			Vector3 head = rig.TrackingToWorldPosition + toWorld * rig.HeadPosition;
			Vector3 toHead = head - handPosition;
			float distance = toHead.magnitude;
			if (!(distance < 0.05f))
			{
				Vector3 up = toWorld * Vector3.up;
				Vector3 target = (WheelTargetPosition = handPosition + toHead / distance * Mathf.Min(0.15f, distance * 0.4f) + up * 0.06f);
				WheelTargetRotation = Quaternion.LookRotation(target - head, up);
				WheelTargetValid = (object)WheelUi() != null;
			}
		}
	}

	private void KeepEquipped(GameState state)
	{
		try
		{
			WasherConfiguration current = state.Configuration?.CurrentConfiguration;
			RadialMenuUI ui = WheelUi();
			if (current != null && (object)ui != null)
			{
				BaseEquipmentData equipped = openType switch
				{
					EquipmentType.PowerWasher => (BaseEquipmentData)current.PressureGun, 
					EquipmentType.Extension => current.Extension, 
					EquipmentType.Nozzle => current.Nozzle, 
					_ => null, 
				};
				if ((object)equipped != null)
				{
					ui._CurrentSelection_k__BackingField = equipped;
				}
			}
		}
		catch
		{
		}
	}

	private RadialMenuUI? WheelUi()
	{
		if (PlayerRig.Alive(wheelUi))
		{
			return wheelUi;
		}
		if (Time.unscaledTime < nextWheelSearch)
		{
			return null;
		}
		nextWheelSearch = Time.unscaledTime + 0.25f;
		wheelUi = UnityEngine.Object.FindObjectOfType<RadialMenuUI>();
		if (!PlayerRig.Alive(wheelUi))
		{
			return null;
		}
		return wheelUi;
	}

	private void StopGameplay(PwsPlayerInput input)
	{
		Patches.FireWanted = false;
		ZeroMovement(input);
		if (sprinting)
		{
			sprinting = false;
			input.Sprint = false;
		}
		if (jumpSent)
		{
			input.InvokeJump(pressed: false);
			jumpSent = false;
		}
		if (interactSent)
		{
			input.InvokeCancelInteraction(ItemInteraction.Use);
			interactSent = false;
		}
		openHold = (buttonWheel = WheelHold.None);
	}

	private void ZeroMovement(PwsPlayerInput input)
	{
		if (wroteMovement.x != 0f || wroteMovement.y != 0f)
		{
			input.MovementRaw = Vector2.zero;
			wroteMovement = Vector2.zero;
		}
	}

	private void MenuButtons(GameState state, Vector2 freeStick)
	{
		PwsPlayerUIInput ui = state.Viewport?.PlayerUIInput;
		if ((object)ui != null)
		{
			if (WasherSecondary.Pressed && !Fire(ui.BackAction))
			{
				Fire(ui.CancelAction);
			}
			if ((FreeSecondary.Pressed || FreeMenu.Pressed) && !Fire(ui.GameMenuToggleAction) && !Fire(ui.BackAction))
			{
				Fire(ui.CancelAction);
			}
			float x = freeStick.x;
			if (tabArmed == 0 && Mathf.Abs(x) > 0.7f)
			{
				tabArmed = ((x > 0f) ? 1 : (-1));
				Fire((x > 0f) ? ui.NextTabAction : ui.PreviousTabAction);
			}
			else if (tabArmed != 0 && Mathf.Abs(x) < 0.3f)
			{
				tabArmed = 0;
			}
		}
	}

	private static bool Fire(UIAction? action)
	{
		if (action == null)
		{
			return false;
		}
		try
		{
			if (!action.m_enabled)
			{
				return false;
			}
			Il2CppSystem.Action pressed = action.Pressed;
			if ((object)pressed == null)
			{
				return false;
			}
			pressed.Invoke();
			return true;
		}
		catch
		{
			return false;
		}
	}

	private bool HoldsWorldItemCached(GameState state)
	{
		if (Time.unscaledTime >= nextHeldCached)
		{
			nextHeldCached = Time.unscaledTime + 0.2f;
			heldCached = HoldsWorldItem(state);
		}
		return heldCached;
	}

	private bool AdaptableEquipped(GameState state)
	{
		if (Time.unscaledTime < nextAdaptableCheck)
		{
			return adaptable;
		}
		nextAdaptableCheck = Time.unscaledTime + 0.5f;
		try
		{
			NozzleData nozzle = state.Configuration?.CurrentConfiguration?.Nozzle;
			adaptable = (object)nozzle != null && nozzle != null && nozzle.name.Contains("Adaptable", System.StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			adaptable = false;
		}
		return adaptable;
	}

	private void AdjustWidth(GameState state, bool frameControls, float stickY, float deltaTime)
	{
		int step = 0;
		int direction = 0;
		if (frameControls)
		{
			direction = (DpadRight.Down ? 1 : (DpadLeft.Down ? (-1) : 0));
		}
		else if (Mathf.Abs(stickY) > 0.6f)
		{
			direction = ((stickY > 0f) ? 1 : (-1));
		}
		if (direction == 0)
		{
			widthRepeat = 0f;
			widthHeld = 0;
		}
		else
		{
			if (direction != widthHeld)
			{
				widthHeld = direction;
				widthRepeat = 0f;
				widthFirst = true;
			}
			widthRepeat -= deltaTime;
			if (widthRepeat <= 0f)
			{
				step = direction;
				widthRepeat = (widthFirst ? 0.35f : 0.15f);
				widthFirst = false;
			}
		}
		if (step == 0)
		{
			return;
		}
		try
		{
			EquipmentManager equipment = state.Character?.EquipmentManager;
			if ((object)equipment != null && equipment != null)
			{
				equipment.SetDynamicScale(step);
			}
		}
		catch
		{
		}
	}

	private static bool HoldsWorldItem(GameState state)
	{
		try
		{
			PlayerInteractionManager manager = state.Character?.InteractionManager;
			MovableItemBase item = (((object)manager == null || manager == null) ? null : manager.GetHeldItem());
			return (object)item != null && item != null;
		}
		catch
		{
			return false;
		}
	}

	private bool RotatableHeld(GameState state, PlayerRig rig)
	{
		if (Time.unscaledTime < nextHeldCheck)
		{
			return heldRotatable;
		}
		nextHeldCheck = Time.unscaledTime + 0.2f;
		try
		{
			PlayerCharacter character = state.Character;
			PlayerInteractionManager manager = character?.InteractionManager;
			MovableItemBase item = (((object)manager == null || manager == null) ? null : manager.GetHeldItem());
			rig.HeldItem(((object)item == null || item == null) ? null : item.transform);
			if ((object)item == null || item == null)
			{
				heldChecked = System.IntPtr.Zero;
				heldRotatable = false;
				return false;
			}
			if (item.Pointer != heldChecked)
			{
				heldChecked = item.Pointer;
				LocalizedString term = item.GetRotateTerm(character);
				heldRotatable = term != null && term != null && !term.IsEmpty;
				if (!rotateLogged || heldRotatable)
				{
					rotateLogged = true;
					log.Msg($"input: holding \"{item.name}\" ({(heldRotatable ? "turns with the turn stick" : "does not turn")})");
				}
			}
		}
		catch
		{
			heldRotatable = false;
		}
		return heldRotatable;
	}

	private void RotateItem(PwsPlayerInput input, float stickX, float deltaTime)
	{
		int direction = 0;
		if (DpadLeft.Pressed)
		{
			direction = -1;
		}
		else if (DpadRight.Pressed)
		{
			direction = 1;
		}
		if (Mathf.Abs(stickX) > 0.6f)
		{
			rotateRepeat -= deltaTime;
			if (rotateRepeat <= 0f)
			{
				direction = ((stickX > 0f) ? 1 : (-1));
				rotateRepeat = ((rotateRepeat < -1f) ? 0.35f : 0.25f);
			}
		}
		else
		{
			rotateRepeat = 0f;
		}
		if (direction == 0)
		{
			return;
		}
		try
		{
			int step = input.m_amountOfRotationThroughWheel;
			input.InvokeItemRotated(direction * ((step != 0) ? step : 45));
		}
		catch
		{
		}
	}

	private void Turn(Vector2 stick, Settings settings, float deltaTime)
	{
		if (settings.TurnOff)
		{
			return;
		}
		float x = stick.x;
		float absX = Mathf.Abs(x);
		if (settings.SnapTurn)
		{
			if (snapArmed && absX > 0.7f)
			{
				snapArmed = false;
				TurnDelta = Mathf.Sign(x) * settings.SnapAngle;
			}
			else if (!snapArmed && absX < 0.3f)
			{
				snapArmed = true;
			}
		}
		else if (absX > 0.2f)
		{
			float scaled = (absX - 0.2f) / 0.8f;
			TurnDelta = Mathf.Sign(x) * scaled * scaled * settings.SmoothTurnSpeed * deltaTime;
		}
	}

	private static bool FreeHandAtFace(PlayerRig rig, in HandInput free)
	{
		if (free.Tracked && rig.HasPose)
		{
			return (free.GripPosition - rig.HeadPosition).sqrMagnitude < 0.0484f;
		}
		return false;
	}

	private static bool FreeHandNearWasher(PlayerRig rig, in HandInput free, Settings settings)
	{
		if (!rig.HasWasher || !rig.HasPose || !free.Tracked)
		{
			return false;
		}
		Vector3 hand = rig.TrackingToWorldPosition + rig.TrackingToWorldRotation * free.GripPosition;
		float near = settings.NozzleRotateReach;
		if ((hand - rig.WasherPosition).sqrMagnitude < near * near)
		{
			return true;
		}
		if (WasherFixes.JetCount > 0)
		{
			return (hand - WasherFixes.JetOrigin[0]).sqrMagnitude < near * near;
		}
		return false;
	}

	internal void Reset()
	{
		Patches.FireWanted = false;
		ContinuousSpray = false;
		openHold = (buttonWheel = WheelHold.None);
		sprinting = false;
		wroteMovement = new Vector2(float.NaN, 0f);
		jumpSent = (interactSent = false);
	}

	private void LogEdges()
	{
		if (edgesLogged < 24)
		{
			Note(in WasherTrigger, "washer trigger");
			Note(in WasherGrip, "washer grip");
			Note(in WasherStickClick, "washer stick click");
			Note(in WasherPrimary, "A");
			Note(in WasherSecondary, "B");
			Note(in FreeTrigger, "free trigger");
			Note(in FreeGrip, "free grip");
			Note(in FreeStickClick, "free stick click");
			Note(in FreePrimary, "X");
			Note(in FreeSecondary, "Y");
			Note(in FreeMenu, "menu");
		}
	}

	private void Note(in Edge edge, string name)
	{
		if (edge.Pressed && edgesLogged < 24)
		{
			edgesLogged++;
			if (Diag.Verbose)
			{
				log.Msg($"input: {name} pressed   fire reads {Patches.FireReads}");
			}
		}
	}
}
