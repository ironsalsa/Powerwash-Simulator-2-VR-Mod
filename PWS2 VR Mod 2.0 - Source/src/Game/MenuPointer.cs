using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppFuturLab;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.Buttons.ContextButtons;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Reflection;
using Il2CppTMPro;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class MenuPointer
{
	private static class Types
	{
		internal static readonly Il2CppSystem.Type Enter = Il2CppType.Of<IPointerEnterHandler>();

		internal static readonly Il2CppSystem.Type Exit = Il2CppType.Of<IPointerExitHandler>();

		internal static readonly Il2CppSystem.Type Down = Il2CppType.Of<IPointerDownHandler>();

		internal static readonly Il2CppSystem.Type Up = Il2CppType.Of<IPointerUpHandler>();

		internal static readonly Il2CppSystem.Type Click = Il2CppType.Of<IPointerClickHandler>();

		internal static readonly Il2CppSystem.Type Scroll = Il2CppType.Of<IScrollHandler>();

		internal static readonly Il2CppSystem.Type Drag = Il2CppType.Of<IDragHandler>();

		internal static readonly Il2CppSystem.Type BeginDrag = Il2CppType.Of<IBeginDragHandler>();

		internal static readonly Il2CppSystem.Type EndDrag = Il2CppType.Of<IEndDragHandler>();
	}

	private sealed class GraphicCache
	{
		internal List<Graphic>? Graphics;

		internal float Expires;
	}

	private const int PointerId = 20567;

	private readonly MelonLogger.Instance log;

	private PointerEventData? data;

	private EventSystem? system;

	private GameObject? hovered;

	private GameObject? enterTarget;

	private GameObject? pressTarget;

	private GameObject? dragTarget;

	private bool dragging;

	private Vector2 pressPosition;

	private float dragThreshold = 40f;

	private bool rightActive = true;

	private GameObject? laser;

	private GameObject? dot;

	private Transform? laserTransform;

	private Transform? dotTransform;

	private bool failed;

	private int clicksLogged;

	private Vector3 rayOrigin;

	private Vector3 rayEnd;

	private bool rayHit;

	private bool visible;

	private readonly Dictionary<System.IntPtr, GraphicCache> graphics = new Dictionary<System.IntPtr, GraphicCache>();

	private float nextScroll;

	private int activationsLogged;

	private GameState? lastState;

	private string loggedState = "";

	private int diagnosticsLogged;

	private int releasesLogged;

	private static readonly Il2CppSystem.Type ComponentType = Il2CppType.Of<Component>();

	private int pressFrame;

	private bool actionsLogged;

	private bool clipboardMode;

	private bool smoothValid;

	private bool smoothRight;

	private Quaternion smoothRotation = Quaternion.identity;

	private Vector3 smoothOrigin;

	private ScrollRect? listScroll;

	private float nextListSearch;

	private static Il2CppSystem.Type EnterType => Types.Enter;

	private static Il2CppSystem.Type ExitType => Types.Exit;

	private static Il2CppSystem.Type DownType => Types.Down;

	private static Il2CppSystem.Type UpType => Types.Up;

	private static Il2CppSystem.Type ClickType => Types.Click;

	private static Il2CppSystem.Type ScrollType => Types.Scroll;

	private static Il2CppSystem.Type DragType => Types.Drag;

	private static Il2CppSystem.Type BeginDragType => Types.BeginDrag;

	private static Il2CppSystem.Type EndDragType => Types.EndDrag;

	internal MenuPointer(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig, GameState state, UiPresenter ui, Controllers controllers, GameInput input, Settings settings)
	{
		Canvas board = Clipboard.Canvas;
		clipboardMode = Clipboard.Held && (object)board != null && board != null && board.isActiveAndEnabled && rig.HasPose && !failed;
		if ((state.Mode != UiMode.Menu || !ui.Shown || !rig.HasPose || failed) && !clipboardMode)
		{
			Release();
			SetVisible(show: false);
			return;
		}
		try
		{
			Drive(rig, state, ui, controllers, input, settings);
		}
		catch (System.Exception ex)
		{
			failed = true;
			Release();
			SetVisible(show: false);
			log.Warning($"menu pointer: {ex.GetType().Name}: {ex.Message} - pointer off until restart");
		}
	}

	private void Drive(PlayerRig rig, GameState state, UiPresenter ui, Controllers controllers, GameInput input, Settings settings)
	{
		lastState = state;
		if (state.StateName != loggedState)
		{
			loggedState = state.StateName;
			diagnosticsLogged = System.Math.Min(diagnosticsLogged, 26);
			releasesLogged = System.Math.Min(releasesLogged, 26);
		}
		bool leftHanded = settings.LeftHanded;
		if (clipboardMode)
		{
			rightActive = leftHanded;
		}
		else if (input.RightTrigger.Pressed)
		{
			rightActive = true;
		}
		else if (input.LeftTrigger.Pressed)
		{
			rightActive = false;
		}
		ref HandInput hand = ref rightActive ? ref controllers.Right : ref controllers.Left;
		Edge trigger = (rightActive ? input.RightTrigger : input.LeftTrigger);
		if (!hand.Tracked)
		{
			SetVisible(show: false);
			return;
		}
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Quaternion rotation = toWorld * (hand.AimTracked ? hand.AimRotation : hand.GripRotation);
		Vector3 origin = rig.TrackingToWorldPosition + toWorld * (hand.AimTracked ? hand.AimPosition : hand.GripPosition);
		if (settings.LaserSmoothing)
		{
			float dt = Time.unscaledDeltaTime;
			if (!smoothValid || smoothRight != rightActive || Quaternion.Angle(smoothRotation, rotation) > 25f)
			{
				smoothRotation = rotation;
				smoothOrigin = origin;
			}
			else
			{
				smoothRotation = Quaternion.Slerp(smoothRotation, rotation, MathUtil.Damp(0.06f, dt));
				smoothOrigin = Vector3.Lerp(smoothOrigin, origin, MathUtil.Damp(0.03f, dt));
			}
			smoothValid = true;
			smoothRight = rightActive;
			rotation = smoothRotation;
			origin = smoothOrigin;
		}
		else
		{
			smoothValid = false;
		}
		Vector3 direction = rotation * Vector3.forward;
		Camera camera = rig.Camera;
		dragThreshold = Mathf.Max(20f, (float)camera.pixelHeight * 0.04f);
		EnsureEventObjects(state);
		if (data == null)
		{
			return;
		}
		GameObject target = null;
		float bestDistance = float.MaxValue;
		Vector2 bestScreen = Vector2.zero;
		RaycastResult bestResult = null;
		Canvas root = (clipboardMode ? Clipboard.Canvas : ui.Root);
		if ((object)root != null)
		{
			Test(root, clipboardMode ? null : ui.RootRaycaster, camera, origin, direction, ref target, ref bestDistance, ref bestScreen, ref bestResult);
		}
		IReadOnlyList<Canvas> others = ui.Others;
		IReadOnlyList<GraphicRaycaster> raycasters = ui.OtherRaycasters;
		int index = 0;
		while (!clipboardMode && index < others.Count)
		{
			Canvas canvas = others[index];
			if ((object)canvas != null && !(canvas == null) && canvas.isActiveAndEnabled && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
			{
				Test(canvas, raycasters[index], camera, origin, direction, ref target, ref bestDistance, ref bestScreen, ref bestResult);
			}
			index++;
		}
		rayOrigin = origin;
		rayHit = bestDistance < float.MaxValue;
		if (!rayHit && (object)root != null && Plane(root.transform, origin, direction, out var planeDistance))
		{
			bestDistance = planeDistance;
			Vector3 onPlane = camera.WorldToScreenPoint(origin + direction * planeDistance);
			if (onPlane.z > 0f)
			{
				bestScreen = new Vector2(onPlane.x, onPlane.y);
			}
		}
		rayEnd = origin + direction * ((bestDistance < float.MaxValue) ? bestDistance : 2f);
		SetVisible(show: true);
		DrawLaser();
		Vector2 delta = bestScreen - data.position;
		data.position = bestScreen;
		data.delta = delta;
		if ((object)target != null && bestResult != null)
		{
			data.pointerCurrentRaycast = bestResult;
		}
		Hover(target);
		if (trigger.Pressed)
		{
			Press(target, bestScreen, bestResult);
		}
		if (trigger.Down && (object)pressTarget != null)
		{
			Drag();
		}
		if (trigger.Released)
		{
			Up(target);
		}
		Vector2 stick = hand.Stick;
		if (!clipboardMode && (object)target != null && Mathf.Abs(stick.y) > 0.2f)
		{
			Scroll(target, stick.y);
		}
	}

	private void Test(Canvas canvas, GraphicRaycaster? raycaster, Camera camera, Vector3 origin, Vector3 direction, ref GameObject? target, ref float bestDistance, ref Vector2 bestScreen, ref RaycastResult? bestResult)
	{
		if (!Plane(canvas.transform, origin, direction, out var distance) || distance >= bestDistance)
		{
			return;
		}
		Vector3 hit = origin + direction * distance;
		Vector3 screen3 = camera.WorldToScreenPoint(hit);
		if (screen3.z <= 0f)
		{
			return;
		}
		Vector2 screen4 = new Vector2(screen3.x, screen3.y);
		if (clipboardMode)
		{
			RectTransform area = Clipboard.Window ?? canvas.transform.TryCast<RectTransform>();
			if ((object)area != null && !RectTransformUtility.RectangleContainsScreenPoint(area, screen4, camera))
			{
				return;
			}
		}
		float now = Time.unscaledTime;
		if (!graphics.TryGetValue(canvas.Pointer, out GraphicCache cache))
		{
			cache = new GraphicCache();
			graphics[canvas.Pointer] = cache;
		}
		if (cache.Graphics == null || now >= cache.Expires)
		{
			Il2CppArrayBase<Graphic> all = canvas.GetComponentsInChildren<Graphic>(includeInactive: false);
			GraphicCache graphicCache = cache;
			if (graphicCache.Graphics == null)
			{
				graphicCache.Graphics = new List<Graphic>();
			}
			cache.Graphics.Clear();
			for (int index = 0; index < all.Length; index++)
			{
				Graphic graphic = all[index];
				if ((object)graphic != null && graphic != null && graphic.raycastTarget)
				{
					cache.Graphics.Add(graphic);
				}
			}
			cache.Expires = now + 1f;
		}
		List<Graphic> list = cache.Graphics;
		Graphic best = null;
		int bestOrder = int.MinValue;
		int bestDepth = int.MinValue;
		for (int i = 0; i < list.Count; i++)
		{
			Graphic graphic2 = list[i];
			if ((object)graphic2 == null || graphic2 == null || !graphic2.isActiveAndEnabled)
			{
				continue;
			}
			int depth = graphic2.depth;
			if (depth >= 0)
			{
				int order = graphic2.canvas?.sortingOrder ?? 0;
				if (order >= bestOrder && (order != bestOrder || depth > bestDepth) && RectTransformUtility.RectangleContainsScreenPoint(graphic2.rectTransform, screen4, camera) && graphic2.Raycast(screen4, camera))
				{
					best = graphic2;
					bestOrder = order;
					bestDepth = depth;
				}
			}
		}
		if ((object)best != null)
		{
			RaycastResult result = new RaycastResult
			{
				gameObject = best.gameObject,
				distance = distance,
				worldPosition = hit,
				screenPosition = screen4,
				depth = bestDepth,
				sortingOrder = bestOrder
			};
			if ((object)raycaster != null && raycaster != null)
			{
				result.module = raycaster;
			}
			target = best.gameObject;
			bestDistance = distance;
			bestScreen = screen4;
			bestResult = result;
		}
	}

	private static bool Plane(Transform panel, Vector3 origin, Vector3 direction, out float distance)
	{
		panel.GetPositionAndRotation(out var position, out var rotation);
		Vector3 normal = rotation * Vector3.forward;
		float facing = Vector3.Dot(direction, normal);
		distance = 0f;
		if (Mathf.Abs(facing) < 0.0001f)
		{
			return false;
		}
		distance = Vector3.Dot(position - origin, normal) / facing;
		if (distance > 0.02f)
		{
			return distance < 20f;
		}
		return false;
	}

	private void EnsureEventObjects(GameState state)
	{
		EventSystem wanted = state.Viewport?.EventSystem;
		if ((object)wanted == null || wanted == null)
		{
			wanted = EventSystem.current;
		}
		if ((object)wanted != null && !(wanted == null) && ((object)system == null || !(system != null) || !(system.Pointer == wanted.Pointer) || data == null))
		{
			system = wanted;
			data = new PointerEventData(system)
			{
				pointerId = 20567,
				button = PointerEventData.InputButton.Left
			};
			hovered = (enterTarget = (pressTarget = (dragTarget = null)));
			dragging = false;
		}
	}

	private void Hover(GameObject? target)
	{
		if (Same(target, hovered))
		{
			return;
		}
		hovered = target;
		GameObject newEnter = (((object)target == null) ? null : Handler(target, EnterType));
		if (Same(newEnter, enterTarget))
		{
			return;
		}
		if ((object)enterTarget != null && enterTarget != null)
		{
			IPointerExitHandler handler = Handler(enterTarget, ExitType)?.GetComponent(ExitType)?.TryCast<IPointerExitHandler>();
			if (handler != null)
			{
				ExecuteEvents.Execute(handler, data);
			}
		}
		enterTarget = newEnter;
		data.pointerEnter = newEnter;
		if ((object)newEnter != null)
		{
			IPointerEnterHandler handler2 = newEnter.GetComponent(EnterType)?.TryCast<IPointerEnterHandler>();
			if (handler2 != null)
			{
				ExecuteEvents.Execute(handler2, data);
			}
		}
	}

	private void Press(GameObject? target, Vector2 screen, RaycastResult? result)
	{
		Release();
		if ((object)target == null)
		{
			return;
		}
		pressPosition = screen;
		pressFrame = Time.frameCount;
		data.pressPosition = screen;
		if (result != null)
		{
			data.pointerPressRaycast = result;
		}
		data.eligibleForClick = true;
		data.useDragThreshold = true;
		data.rawPointerPress = target;
		GameObject down = Handler(target, DownType);
		GameObject click = Handler(target, ClickType);
		pressTarget = down ?? click;
		data.pointerPress = pressTarget;
		data.pointerClick = click;
		if ((object)down != null)
		{
			IPointerDownHandler handler = down.GetComponent(DownType)?.TryCast<IPointerDownHandler>();
			if (handler != null)
			{
				ExecuteEvents.Execute(handler, data);
			}
		}
		dragTarget = Handler(target, DragType);
		data.pointerDrag = dragTarget;
		dragging = false;
		if (Diag.Verbose && diagnosticsLogged < 30)
		{
			diagnosticsLogged++;
			Diagnose(target);
		}
		if (ReplayTimelapse(target))
		{
			pressTarget = null;
			return;
		}
		VrSettings? current = VrSettings.Current;
		if (current != null && current.Click(target))
		{
			pressTarget = null;
			return;
		}
		if ((object)pressTarget == null)
		{
			Prompt(target);
		}
		if (Diag.Verbose && clicksLogged < 16)
		{
			clicksLogged++;
			MelonLogger.Instance instance = log;
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(44, 4);
			defaultInterpolatedStringHandler.AppendLiteral("menu pointer: press on \"");
			defaultInterpolatedStringHandler.AppendFormatted(target.name);
			defaultInterpolatedStringHandler.AppendLiteral("\"  handler ");
			defaultInterpolatedStringHandler.AppendFormatted(((object)pressTarget == null) ? "none" : ("\"" + pressTarget.name + "\""));
			defaultInterpolatedStringHandler.AppendLiteral("  button ");
			Component found = Button(target);
			defaultInterpolatedStringHandler.AppendFormatted(((object)found != null) ? found.GetIl2CppType().Name : "none");
			FuturButton futur = Up<FuturButton>(target);
			defaultInterpolatedStringHandler.AppendFormatted(((object)futur != null) ? (" (pointer events " + (PointerEvents(futur) ? "on" : "off") + ")") : "");
			instance.Msg(defaultInterpolatedStringHandler.ToStringAndClear());
		}
	}

	private void Drag()
	{
		if ((object)dragTarget == null || dragTarget == null)
		{
			return;
		}
		float num;
		if (!dragging)
		{
			Slider slider = dragTarget.GetComponent<Slider>();
			if ((object)slider == null || !(slider != null))
			{
				Scrollbar bar = dragTarget.GetComponent<Scrollbar>();
				if ((object)bar == null || !(bar != null))
				{
					num = dragThreshold;
					goto IL_0065;
				}
			}
			num = 2f;
			goto IL_0065;
		}
		goto IL_00ea;
		IL_00ea:
		IDragHandler handler = dragTarget.GetComponent(DragType)?.TryCast<IDragHandler>();
		if (handler != null)
		{
			ExecuteEvents.Execute(handler, data);
		}
		return;
		IL_0065:
		float threshold = num;
		if ((data.position - pressPosition).sqrMagnitude < threshold * threshold)
		{
			return;
		}
		dragging = true;
		data.dragging = true;
		IBeginDragHandler beginHandler = Handler(dragTarget, BeginDragType)?.GetComponent(BeginDragType)?.TryCast<IBeginDragHandler>();
		if (beginHandler != null)
		{
			ExecuteEvents.Execute(beginHandler, data);
		}
		data.eligibleForClick = false;
		goto IL_00ea;
	}

	private void Up(GameObject? target)
	{
		if ((object)pressTarget == null || pressTarget == null)
		{
			Release();
			return;
		}
		int ups = 0;
		foreach (Component item in All(pressTarget, UpType))
		{
			IPointerUpHandler up = item.TryCast<IPointerUpHandler>();
			if (up != null)
			{
				ExecuteEvents.Execute(up, data);
				ups++;
			}
		}
		GameObject click = (((object)target == null) ? null : Handler(target, ClickType));
		int clicks = 0;
		string clickNote = "";
		if ((object)click == null)
		{
			clickNote = (((object)target == null) ? "released over nothing" : ("no click handler under \"" + target.name + "\""));
		}
		else if (!data.eligibleForClick)
		{
			clickNote = "not eligible (dragged)";
		}
		else if (!Same(click, Handler(pressTarget, ClickType) ?? pressTarget))
		{
			clickNote = "released over another handler \"" + click.name + "\"";
		}
		else
		{
			foreach (Component item2 in All(click, ClickType))
			{
				IPointerClickHandler handler = item2.TryCast<IPointerClickHandler>();
				if (handler != null)
				{
					ExecuteEvents.Execute(handler, data);
					clicks++;
				}
			}
		}
		string completed = (dragging ? "drag, not completed" : Complete(pressTarget));
		if (Diag.Verbose && releasesLogged < 30)
		{
			releasesLogged++;
			log.Msg($"menu pointer: release on \"{(((object)target == null) ? "nothing" : target.name)}\" (pressed \"{pressTarget.name}\"): {ups} up handler(s), {clicks} click handler(s){((clickNote.Length > 0) ? (" [" + clickNote + "]") : "")}, {completed}");
		}
		if (dragging && (object)dragTarget != null && dragTarget != null)
		{
			IEndDragHandler endHandler = Handler(dragTarget, EndDragType)?.GetComponent(EndDragType)?.TryCast<IEndDragHandler>();
			if (endHandler != null)
			{
				ExecuteEvents.Execute(endHandler, data);
			}
		}
		pressTarget = null;
		dragTarget = null;
		dragging = false;
		if (data != null)
		{
			data.pointerPress = null;
			data.rawPointerPress = null;
			data.pointerDrag = null;
			data.dragging = false;
			data.eligibleForClick = false;
		}
	}

	private static bool SameButton(GameObject released, GameObject pressed)
	{
		Component a = Button(released);
		Component b = Button(pressed);
		if ((object)a != null && (object)b != null)
		{
			return a.Pointer == b.Pointer;
		}
		return false;
	}

	private static Component? Button(GameObject node)
	{
		return (Component?)(((object)Up<ClickableContextButton>(node)) ?? ((object)Up<FuturButton>(node)));
	}

	private static T? Up<T>(GameObject node) where T : Component
	{
		Il2CppSystem.Type type = Il2CppType.Of<T>();
		Transform at = node.transform;
		int depth = 0;
		while ((object)at != null && at != null && depth < 10)
		{
			Component found = at.GetComponent(type);
			if ((object)found != null && found != null)
			{
				return found.TryCast<T>();
			}
			at = at.parent;
			depth++;
		}
		return null;
	}

	private static bool PointerEvents(FuturButton button)
	{
		try
		{
			return button.m_pointerEventsEnabled;
		}
		catch
		{
			return true;
		}
	}

	private static List<Component> All(GameObject node, Il2CppSystem.Type type)
	{
		List<Component> list = new List<Component>();
		Il2CppReferenceArray<Component> found = node.GetComponents(type);
		if (found == null)
		{
			return list;
		}
		for (int index = 0; index < found.Length; index++)
		{
			Component component = found[index];
			if ((object)component != null && component != null)
			{
				Behaviour behaviour = component.TryCast<Behaviour>();
				if ((object)behaviour == null || behaviour.isActiveAndEnabled)
				{
					list.Add(component);
				}
			}
		}
		return list;
	}

	private static ClickableContextButton? ContextOf(GameObject node, FuturButton? futur, out string how)
	{
		how = "parent";
		ClickableContextButton context = Up<ClickableContextButton>(node);
		if ((object)context != null && context != null)
		{
			return context;
		}
		how = "scene";
		if ((object)futur == null || futur == null)
		{
			return null;
		}
		Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<ClickableContextButton>());
		if (all == null)
		{
			return null;
		}
		for (int index = 0; index < all.Length; index++)
		{
			ClickableContextButton candidate = all[index]?.TryCast<ClickableContextButton>();
			if ((object)candidate != null && !(candidate == null))
			{
				FuturButton own = null;
				try
				{
					own = candidate.m_button;
				}
				catch
				{
				}
				if (((object)own != null && own != null && own.Pointer == futur.Pointer) || futur.transform.IsChildOf(candidate.transform) || candidate.transform.IsChildOf(futur.transform))
				{
					return candidate;
				}
			}
		}
		return null;
	}

	private static bool Social(Transform node)
	{
		Transform current = node;
		while ((object)current != null && current != null)
		{
			string name = current.name;
			if (name.StartsWith("SocialMenu", System.StringComparison.Ordinal) || name.StartsWith("PartyContainer", System.StringComparison.Ordinal) || name.StartsWith("PartyMemberContainer", System.StringComparison.Ordinal) || name == "LeaveSessionButton" || name == "Invite_Button")
			{
				return true;
			}
			current = current.parent;
		}
		return false;
	}

	private static bool Dropdown(Transform node)
	{
		return node.name.Contains("Dropdown", System.StringComparison.OrdinalIgnoreCase);
	}

	private string Complete(GameObject pressed)
	{
		try
		{
			FuturButton futur = Up<FuturButton>(pressed);
			int num;
			if ((object)futur != null && futur != null)
			{
				if (Patches.LastClickedButton == futur.Pointer && Patches.LastClickedFrame >= pressFrame)
				{
					return "game button reacted (OnClick ran)";
				}
				if (!futur.IsInteractable)
				{
					return "game button is not interactable (greyed out), left alone";
				}
				PlayFmodEventOnButtonPress sound = futur.GetComponent<PlayFmodEventOnButtonPress>();
				if ((object)sound != null && sound != null)
				{
					FuturButton own = sound.m_button;
					if ((object)own != null && own != null)
					{
						num = ((own.Pointer == futur.Pointer) ? 1 : 0);
						goto IL_009a;
					}
				}
				num = 0;
				goto IL_009a;
			}
			ClickableContextButton context = ContextOf(pressed, null, out string foundBy);
			if ((object)context != null && context != null)
			{
				context.OnButtonClicked();
				return $"context button ({foundBy}, action {context.ActionID}) clicked";
			}
			ContextButton prompt = Up<ContextButton>(pressed);
			if ((object)prompt != null && prompt != null)
			{
				return Raise(prompt);
			}
			return "no game button";
			IL_009a:
			bool soundKnown = (byte)num != 0;
			if (soundKnown && (Dropdown(futur.transform) || Dropdown(pressed.transform)))
			{
				return "dropdown - pointer click only";
			}
			if (soundKnown)
			{
				futur.OnClick();
				return "OnClick() called directly - the pointer did not press it (Clicked " + Listeners(futur.Clicked) + ")";
			}
			if (!Patches.ButtonHookSeen && PointerEvents(futur) && !futur.name.Contains("CONTEXTBUTTON", System.StringComparison.OrdinalIgnoreCase) && !Social(futur.transform))
			{
				return "plain game button, click hook not confirmed yet - pointer click only";
			}
			if (Patches.ButtonHookSeen && PointerEvents(futur) && !Social(futur.transform) && !futur.name.Contains("CONTEXTBUTTON", System.StringComparison.OrdinalIgnoreCase))
			{
				return "plain game button - pointer click only";
			}
			futur.OnClick();
			bool reacted = Patches.LastClickedButton == futur.Pointer && Patches.LastClickedFrame == Time.frameCount;
			return "OnClick() called directly (Clicked " + Listeners(futur.Clicked) + ")" + (reacted ? "" : " - OnClick hook did not see it");
		}
		catch (System.Exception ex)
		{
			return $"completion failed ({ex.GetType().Name}: {ex.Message})";
		}
	}

	private bool ReplayTimelapse(GameObject target)
	{
		try
		{
			bool asked = false;
			Transform node = target.transform;
			int depth = 0;
			while (depth < 4 && (object)node != null && node != null && !asked && node.childCount <= 12)
			{
				Il2CppArrayBase<TMP_Text> texts = node.GetComponentsInChildren<TMP_Text>(includeInactive: false);
				int index = 0;
				while (texts != null && index < texts.Length && !asked)
				{
					string text = texts[index]?.text;
					if (text != null && text.Contains("replay", System.StringComparison.OrdinalIgnoreCase) && (text.Contains("lapse", System.StringComparison.OrdinalIgnoreCase) || node.name.Contains("lapse", System.StringComparison.OrdinalIgnoreCase) || text.Length < 24))
					{
						asked = true;
					}
					index++;
				}
				depth++;
				node = node.parent;
			}
			if (!asked)
			{
				return false;
			}
			Il2CppReferenceArray<UnityEngine.Object> screens = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<JobCompleteScreen>());
			int index2 = 0;
			while (screens != null && index2 < screens.Length)
			{
				JobCompleteScreen screen = screens[index2]?.TryCast<JobCompleteScreen>();
				if ((object)screen != null && !(screen == null) && screen.gameObject.activeInHierarchy)
				{
					screen.RequestReplayTimelapse();
					log.Msg("menu pointer: \"" + target.name + "\" - timelapse replay asked for");
					return true;
				}
				index2++;
			}
			log.Msg("menu pointer: \"" + target.name + "\" says replay, but no job complete screen is open");
		}
		catch (System.Exception ex)
		{
			log.Msg($"menu pointer: timelapse replay failed ({ex.GetType().Name}: {ex.Message})");
		}
		return false;
	}

	private void Prompt(GameObject target)
	{
		ContextButton prompt = Up<ContextButton>(target);
		if ((object)prompt != null && !(prompt == null))
		{
			log.Msg("menu pointer: prompt \"" + target.name + "\": " + Raise(prompt));
		}
	}

	private string Raise(ContextButton prompt)
	{
		Il2CppSystem.Guid id = prompt.ActionID;
		if (!RaiseAction(id, out string name))
		{
			return $"prompt with no matching UI action ({id})";
		}
		return "prompt action " + name + " raised";
	}

	private void Diagnose(GameObject target)
	{
		try
		{
			List<string> lines = new List<string>();
			Transform at = target.transform;
			int depth = 0;
			while ((object)at != null && at != null && depth < 7)
			{
				List<string> names = new List<string>();
				Il2CppReferenceArray<Component> components = at.GetComponents(ComponentType);
				int index = 0;
				while (components != null && index < components.Length)
				{
					Component component = components[index];
					if ((object)component != null && !(component == null))
					{
						string name = component.GetIl2CppType().Name;
						if ((!(name == "RectTransform") && !(name == "CanvasRenderer")) || 1 == 0)
						{
							Behaviour behaviour = component.TryCast<Behaviour>();
							names.Add(((object)behaviour != null && !behaviour.isActiveAndEnabled) ? (name + "(off)") : name);
						}
					}
					index++;
				}
				lines.Add($"{new string(' ', depth)}\"{at.name}\"{(at.gameObject.activeInHierarchy ? "" : " (inactive)")}: {string.Join(", ", names)}");
				at = at.parent;
				depth++;
			}
			log.Msg($"menu pointer: diagnose \"{target.name}\" in state {lastState?.StateName ?? "?"}\n    " + string.Join("\n    ", lines));
			FuturButton futur = Up<FuturButton>(target);
			if ((object)futur != null && futur != null)
			{
				Button button = futur.m_button;
				string caption = "";
				try
				{
					TextMeshProUGUI text = futur.m_text;
					caption = (((object)text != null && text != null) ? text.text : "");
				}
				catch
				{
				}
				log.Msg($"menu pointer:   FuturButton \"{futur.name}\" caption \"{caption}\" interactable {futur.IsInteractable} pointer events {PointerEvents(futur)} select events {futur.m_selectEventsEnabled} click on down {futur.m_clickOnPointerDown} once {futur.m_canBePressedOnlyOnce} Clicked {Listeners(futur.Clicked)}; UI Button {(((object)button == null || button == null) ? "none" : $"\"{button.name}\" interactable {button.interactable} active {button.isActiveAndEnabled} onClick listeners {button.onClick.GetPersistentEventCount()} persistent")}");
			}
			ClickableContextButton context = ContextOf(target, futur, out string how);
			if ((object)context != null && context != null)
			{
				log.Msg($"menu pointer:   ClickableContextButton \"{context.name}\" found by {how}, action {context.ActionID}, hidden {context.IsHidden}, Clicked {Listeners(context.Clicked)}");
			}
			else
			{
				log.Msg("menu pointer:   no ClickableContextButton owns it");
			}
			ContextButton prompt = Up<ContextButton>(target);
			if ((object)prompt != null && prompt != null)
			{
				log.Msg($"menu pointer:   ContextButton \"{prompt.name}\" ({prompt.GetIl2CppType().Name}) action {prompt.ActionID}");
			}
			if (actionsLogged)
			{
				return;
			}
			actionsLogged = true;
			PwsPlayerUIInput ui = lastState?.Viewport?.PlayerUIInput;
			if ((object)ui != null)
			{
				(string, UIAction)[] array = Actions(ui);
				for (int i = 0; i < array.Length; i++)
				{
					var (name2, action) = array[i];
					log.Msg("menu pointer:   UI action " + name2 + ": " + ((action == null) ? "none" : $"{action.ID} pressed {Listeners(action.Pressed)}"));
				}
			}
		}
		catch (System.Exception ex)
		{
			log.Msg($"menu pointer: diagnose failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static string Listeners(Il2CppSystem.Delegate? handler)
	{
		if ((object)handler == null)
		{
			return "none";
		}
		try
		{
			Il2CppReferenceArray<Il2CppSystem.Delegate> list = handler.GetInvocationList();
			List<string> names = new List<string>();
			int index = 0;
			while (list != null && index < list.Length)
			{
				Il2CppSystem.Delegate obj = list[index];
				MethodInfo method = obj?.Method;
				Il2CppSystem.Object owner = obj?.Target;
				names.Add(((owner == null) ? "static" : owner.GetIl2CppType().Name) + "." + (method?.Name ?? "?"));
				index++;
			}
			return (names.Count == 0) ? "none" : string.Join(" + ", names);
		}
		catch
		{
			return "some";
		}
	}

	private static (string Name, UIAction? Action)[] Actions(PwsPlayerUIInput ui)
	{
		return new (string, UIAction)[12]
		{
			("Primary", ui.PrimaryAction),
			("Secondary", ui.SecondaryAction),
			("Tertiary", ui.TertiaryAction),
			("Back", ui.BackAction),
			("Cancel", ui.CancelAction),
			("Submit", ui.SubmitAction),
			("NextTab", ui.NextTabAction),
			("PreviousTab", ui.PreviousTabAction),
			("NextPage", ui.NextPageAction),
			("PreviousPage", ui.PreviousPageAction),
			("GameMenu", ui.GameMenuToggleAction),
			("TaskList", ui.TaskListToggleAction)
		};
	}

	private bool RaiseAction(Il2CppSystem.Guid id, out string name)
	{
		name = "";
		PwsPlayerUIInput ui = lastState?.Viewport?.PlayerUIInput;
		if ((object)ui == null)
		{
			return false;
		}
		string wanted = id.ToString();
		(string, UIAction)[] array = Actions(ui);
		for (int i = 0; i < array.Length; i++)
		{
			var (actionName, action) = array[i];
			if (action == null)
			{
				continue;
			}
			string actionId;
			try
			{
				actionId = action.ID.ToString();
			}
			catch
			{
				continue;
			}
			if (string.Equals(actionId, wanted, System.StringComparison.Ordinal))
			{
				Il2CppSystem.Action pressed = action.Pressed;
				if ((object)pressed == null)
				{
					return false;
				}
				pressed.Invoke();
				action.Released?.Invoke();
				name = actionName;
				return true;
			}
		}
		return false;
	}

	private void Scroll(GameObject target, float amount)
	{
		GameObject scroller = Handler(target, ScrollType);
		if ((object)scroller != null && !(Time.unscaledTime < nextScroll))
		{
			nextScroll = Time.unscaledTime + 0.016f;
			data.scrollDelta = new Vector2(0f, amount * 2.4f);
			IScrollHandler handler = scroller.GetComponent(ScrollType)?.TryCast<IScrollHandler>();
			if (handler != null)
			{
				ExecuteEvents.Execute(handler, data);
			}
			data.scrollDelta = Vector2.zero;
		}
	}

	private void ScrollList(UiPresenter ui, float stick)
	{
		if (Mathf.Abs(stick) < 0.15f)
		{
			return;
		}
		ScrollRect clipboardList = Clipboard.List;
		if ((object)clipboardList != null && clipboardList != null)
		{
			listScroll = clipboardList;
		}
		if (((object)listScroll == null || listScroll == null || !listScroll.isActiveAndEnabled) && Time.unscaledTime >= nextListSearch)
		{
			nextListSearch = Time.unscaledTime + 0.5f;
			listScroll = null;
			Il2CppArrayBase<ScrollRect> found = ui.Root?.GetComponentsInChildren<ScrollRect>(includeInactive: false);
			float bestHeight = 0f;
			int index = 0;
			while (found != null && index < found.Length)
			{
				ScrollRect candidate = found[index];
				if ((object)candidate != null && !(candidate == null) && candidate.vertical && (object)candidate.content != null)
				{
					float height = candidate.content.rect.height;
					if (height > bestHeight)
					{
						bestHeight = height;
						listScroll = candidate;
					}
				}
				index++;
			}
		}
		ScrollRect list = listScroll;
		if ((object)list != null && !(list == null) && (object)list.content != null)
		{
			float content = list.content.rect.height;
			float view = (((object)list.viewport == null) ? content : list.viewport.rect.height);
			float range = Mathf.Max(1f, content - view);
			float step = stick * Time.unscaledDeltaTime * Mathf.Max(view, 200f) * 1.5f / range;
			list.verticalNormalizedPosition = Mathf.Clamp01(list.verticalNormalizedPosition + step);
		}
	}

	private void Release()
	{
		if ((object)pressTarget != null && pressTarget != null && data != null)
		{
			IPointerUpHandler up = pressTarget.GetComponent(UpType)?.TryCast<IPointerUpHandler>();
			if (up != null)
			{
				ExecuteEvents.Execute(up, data);
			}
		}
		if ((object)enterTarget != null && enterTarget != null && data != null)
		{
			IPointerExitHandler exit = enterTarget.GetComponent(ExitType)?.TryCast<IPointerExitHandler>();
			if (exit != null)
			{
				ExecuteEvents.Execute(exit, data);
			}
		}
		pressTarget = (dragTarget = (enterTarget = (hovered = null)));
		dragging = false;
	}

	private static GameObject? Handler(GameObject start, Il2CppSystem.Type type)
	{
		Transform node = start.transform;
		int depth = 0;
		while ((object)node != null && node != null && depth < 16)
		{
			Component component = node.GetComponent(type);
			if ((object)component != null && component != null)
			{
				Behaviour behaviour = component.TryCast<Behaviour>();
				if ((object)behaviour == null || behaviour.isActiveAndEnabled)
				{
					return node.gameObject;
				}
			}
			node = node.parent;
			depth++;
		}
		return null;
	}

	private static bool Same(UnityEngine.Object? a, UnityEngine.Object? b)
	{
		bool aliveA = (object)a != null && a != null;
		bool aliveB = (object)b != null && b != null;
		if (!aliveA || !aliveB)
		{
			return aliveA == aliveB;
		}
		return a.Pointer == b.Pointer;
	}

	private void SetVisible(bool show)
	{
		if (show != visible || ((object)laser == null && show))
		{
			visible = show;
			if (show && ((object)laser == null || laser == null))
			{
				Build();
			}
			Props.SetActive(laser, show);
			Props.SetActive(dot, show);
		}
	}

	private void Build()
	{
		laser = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Laser", null, Props.Overlay(new Color(0.55f, 0.85f, 1f, 1f)));
		dot = Props.Primitive(PrimitiveType.Sphere, "PowerWashVR Cursor", null, Props.Overlay(Color.white));
		UnityEngine.Object.DontDestroyOnLoad(laser);
		UnityEngine.Object.DontDestroyOnLoad(dot);
		GameObject[] array = new GameObject[2] { laser, dot };
		for (int i = 0; i < array.Length; i++)
		{
			Renderer renderer = array[i].GetComponent<Renderer>();
			if ((object)renderer != null && !(renderer == null))
			{
				Il2CppStructArray<SortingLayer> layers = SortingLayer.layers;
				if (layers != null && layers.Length > 0)
				{
					renderer.sortingLayerID = layers[layers.Length - 1].id;
				}
				renderer.sortingOrder = 32767;
			}
		}
		laserTransform = laser.transform;
		dotTransform = dot.transform;
	}

	private void DrawLaser()
	{
		if ((object)laserTransform != null && !(laserTransform == null) && (object)dotTransform != null)
		{
			Vector3 span = rayEnd - rayOrigin;
			float length = span.magnitude;
			if (!(length < 0.001f))
			{
				laserTransform.SetPositionAndRotation(rayOrigin + span * 0.5f, Quaternion.LookRotation(span / length));
				laserTransform.localScale = new Vector3(0.003f, 0.003f, length);
				dotTransform.position = rayEnd;
				dotTransform.localScale = Vector3.one * (rayHit ? 0.027f : 0.015f);
			}
		}
	}
}
