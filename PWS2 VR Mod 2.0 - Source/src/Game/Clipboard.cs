using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.TaskList;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class Clipboard
{
	internal const float BoardWidth = 0.3f;

	internal const float BoardHeight = 0.4f;

	private const float EarReach = 0.2f;

	private readonly MelonLogger.Instance log;

	private readonly BodyFrame body;

	private GameObject? board;

	private Transform? boardTransform;

	private float heldSince;

	private float nextListSearch;

	private bool listOpened;

	private bool awayUntilRelease;

	private RectTransform? widget;

	private Transform? widgetParent;

	private int widgetSibling;

	private Vector2 widgetAnchorMin;

	private Vector2 widgetAnchorMax;

	private Vector2 widgetPivot;

	private Vector2 widgetPosition;

	private Vector2 widgetSize;

	private Vector3 widgetScale;

	private Quaternion widgetRotation;

	private ScrollRect? widgetScroll;

	private float scroll;

	private bool structureLogged;

	private GameObject? canvasObject;

	private RectTransform? viewport;

	private RectTransform? content;

	private const float PixelsPerMetre = 2000f;

	private const float ViewWidth = 0.27f;

	private const float ViewHeight = 0.304f;

	private TaskListWidget? list;

	private bool wasActive;

	private readonly List<(Canvas Canvas, bool Override, int Order)> sortedCanvases = new List<(Canvas, bool, int)>();

	private ContentSizeFitter? resizer;

	private bool resizerWasOn;

	private RectMask2D? addedMask;

	private int diagnosticsLeft = 3;

	private const float ListWidth = 900f;

	private const float ListHeight = 1200f;

	private float alignX;

	private float alignY;

	private int fitLogs;

	private float nextTidy;

	private readonly System.Collections.Generic.HashSet<IntPtr> throughMaterials = new System.Collections.Generic.HashSet<IntPtr>();

	private int tidyLogs;

	private int resortLogs;

	private readonly List<(Transform Node, Vector3 Scale)> collapsed = new List<(Transform, Vector3)>();

	internal static bool Held { get; private set; }

	internal static bool Open { get; private set; }

	internal static Vector3 BoardPosition { get; private set; }

	internal static Quaternion BoardRotation { get; private set; } = Quaternion.identity;

	internal static ScrollRect? List { get; private set; }

	internal static Canvas? Canvas { get; private set; }

	internal static RectTransform? Window { get; private set; }

	internal Clipboard(MelonLogger.Instance log, BodyFrame body)
	{
		this.log = log;
		this.body = body;
	}

	internal void Update(PlayerRig rig, GameState state, Controllers controllers, GameInput input, Haptics haptics, UiPresenter ui, Settings settings)
	{
		ref HandInput hand = ref settings.LeftHanded ? ref controllers.Left : ref controllers.Right;
		ref HandInput other = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
		bool washerIsRight = !settings.LeftHanded;
		bool player = rig.IsPlayer && rig.HasPose && hand.Tracked;
		bool near = player && state.Mode == UiMode.Gameplay && !Held && (!PhysicalWasher.Active || !PhysicalWasher.Holding) && AtEar(rig, settings, in hand);
		input.WasherGripClaimed = near || Held;
		if (awayUntilRelease && !input.WasherGrip.Down)
		{
			awayUntilRelease = false;
		}
		if (near && input.WasherGrip.Pressed && !awayUntilRelease)
		{
			Held = true;
			heldSince = Time.unscaledTime;
			haptics.Pulse(washerIsRight, 0.5f, 0.05f);
			log.Msg("clipboard: out");
		}
		if (Held && (!input.WasherGrip.Down || !player))
		{
			Held = false;
			haptics.Pulse(washerIsRight, 0.25f, 0.03f);
			GiveBack();
			log.Msg("clipboard: put away");
		}
		if (Held && !Alive(widget) && Time.unscaledTime >= nextListSearch && Time.unscaledTime - heldSince < 2f)
		{
			nextListSearch = Time.unscaledTime + 0.15f;
			Borrow();
		}
		Place(rig, in hand, settings);
		if (Held)
		{
			Fit();
			Scroll(other.Stick.y, Time.unscaledDeltaTime);
		}
	}

	internal void PutAway()
	{
		if (Held)
		{
			Held = false;
			awayUntilRelease = true;
			GiveBack();
			log.Msg("clipboard: put away (furniture storage)");
		}
	}

	private static bool Alive(UnityEngine.Object? value)
	{
		if ((object)value != null)
		{
			return value != null;
		}
		return false;
	}

	private void Toggle(GameState state)
	{
		try
		{
			state.Input?.InvokeToggleTaskList();
		}
		catch (Exception ex)
		{
			log.Msg("clipboard: task list not toggled (" + ex.GetType().Name + ")");
		}
	}

	private void Borrow()
	{
		Il2CppReferenceArray<UnityEngine.Object> found = Resources.FindObjectsOfTypeAll(Il2CppType.Of<TaskListWidget>());
		TaskListWidget best = null;
		int index = 0;
		while (found != null && index < found.Length)
		{
			TaskListWidget candidate = found[index]?.TryCast<TaskListWidget>();
			if ((object)candidate != null && !(candidate == null) && candidate.gameObject.scene.IsValid() && ((object)best == null || candidate.gameObject.activeInHierarchy))
			{
				best = candidate;
			}
			index++;
		}
		RectTransform rect = best?.transform.TryCast<RectTransform>();
		if ((object)best == null || (object)rect == null)
		{
			return;
		}
		EnsureCanvas();
		list = best;
		widget = rect;
		widgetParent = rect.parent;
		widgetSibling = rect.GetSiblingIndex();
		widgetAnchorMin = rect.anchorMin;
		widgetAnchorMax = rect.anchorMax;
		widgetPivot = rect.pivot;
		widgetPosition = rect.anchoredPosition;
		widgetSize = rect.sizeDelta;
		widgetScale = rect.localScale;
		widgetRotation = rect.localRotation;
		Vector2 size = rect.rect.size;
		wasActive = rect.gameObject.activeSelf;
		try
		{
			widgetScroll = best.m_scrollRect;
		}
		catch
		{
			widgetScroll = rect.GetComponentInChildren<ScrollRect>(includeInactive: true);
		}
		rect.SetParent(content, worldPositionStays: false);
		Vector2 anchorMin = (rect.anchorMax = new Vector2(0.5f, 1f));
		rect.anchorMin = anchorMin;
		rect.pivot = new Vector2(0.5f, 1f);
		rect.sizeDelta = new Vector2(900f, 1200f);
		rect.localRotation = Quaternion.identity;
		rect.anchoredPosition3D = Vector3.zero;
		float fit = 0.6f;
		rect.localScale = new Vector3(fit, fit, 1f);
		if (!rect.gameObject.activeSelf)
		{
			rect.gameObject.SetActive(value: true);
		}
		scroll = 0f;
		alignX = (alignY = 0f);
		Content(0f);
		try
		{
			resizer = best.m_scrollResizer;
			resizerWasOn = (object)resizer != null && resizer != null && resizer.enabled;
			if (resizerWasOn)
			{
				resizer.enabled = false;
			}
		}
		catch
		{
			resizer = null;
		}
		sortedCanvases.Clear();
		Il2CppArrayBase<Canvas> nested = rect.GetComponentsInChildren<Canvas>(includeInactive: true);
		int index2 = 0;
		while (nested != null && index2 < nested.Length)
		{
			Canvas canvas = nested[index2];
			if ((object)canvas != null && !(canvas == null))
			{
				sortedCanvases.Add((canvas, canvas.overrideSorting, canvas.sortingOrder));
				canvas.overrideSorting = false;
			}
			index2++;
		}
		RectTransform listView = (Alive(widgetScroll) ? widgetScroll.viewport : null);
		addedMask = null;
		if ((object)listView != null && listView != null && (object)listView.GetComponent<RectMask2D>() == null && (object)listView.GetComponent<Mask>() == null)
		{
			addedMask = listView.gameObject.AddComponent<RectMask2D>();
		}
		try
		{
			best.HandleTaskListToggled(visible: true);
		}
		catch (Exception ex)
		{
			log.Msg($"clipboard: list not opened ({ex.GetType().Name}: {ex.Message})");
		}
		try
		{
			best.ToggleCanvasVisibility(visibility: true);
		}
		catch
		{
		}
		nextTidy = 0f;
		if (diagnosticsLeft-- > 0)
		{
			Diagnose(rect, size);
			log.Msg($"clipboard: {sortedCanvases.Count} list canvas(es) folded into the board (were {string.Join(", ", sortedCanvases.Select(((Canvas Canvas, bool Override, int Order) entry) => $"{entry.Canvas.name} override {entry.Override} order {entry.Order}"))})");
		}
	}

	private void Diagnose(RectTransform rect, Vector2 originalSize)
	{
		try
		{
			Il2CppArrayBase<CanvasGroup> groups = rect.GetComponentsInChildren<CanvasGroup>(includeInactive: true);
			int hiddenGroups = 0;
			int index = 0;
			while (groups != null && index < groups.Length)
			{
				CanvasGroup group = groups[index];
				if ((object)group != null && group != null && group.alpha < 0.01f)
				{
					hiddenGroups++;
				}
				index++;
			}
			Il2CppArrayBase<Canvas> canvases = rect.GetComponentsInChildren<Canvas>(includeInactive: true);
			List<string> canvasInfo = new List<string>();
			int index2 = 0;
			while (canvases != null && index2 < canvases.Length)
			{
				Canvas canvas = canvases[index2];
				if ((object)canvas != null && canvas != null)
				{
					canvasInfo.Add($"{canvas.name}:{(canvas.enabled ? "on" : "off")}/order {canvas.sortingOrder}/override {canvas.overrideSorting}/root {canvas.isRootCanvas}");
				}
				index2++;
			}
			Il2CppArrayBase<TaskListItem> items = rect.GetComponentsInChildren<TaskListItem>(includeInactive: false);
			log.Msg($"clipboard: borrowed \"{rect.name}\" (was {originalSize.x:0}x{originalSize.y:0}, active {wasActive}) from \"{Path(widgetParent)}\"; {items?.Length ?? 0} task item(s) shown, {hiddenGroups} transparent group(s), canvases [{string.Join(", ", canvasInfo)}], scroll view {(((object)widgetScroll == null) ? "none" : ("\"" + widgetScroll.name + "\""))}");
		}
		catch (Exception ex)
		{
			log.Msg("clipboard: diagnose failed (" + ex.GetType().Name + ")");
		}
	}

	private void GiveBack()
	{
		RectTransform rect = widget;
		TaskListWidget owner = list;
		widget = null;
		widgetScroll = null;
		list = null;
		if (!Alive(rect))
		{
			return;
		}
		try
		{
			if ((object)owner != null && owner != null)
			{
				owner.HandleTaskListToggled(visible: false);
				owner.ToggleCanvasVisibility(visibility: false);
			}
		}
		catch
		{
		}
		if (!Alive(widgetParent))
		{
			UnityEngine.Object.Destroy(rect.gameObject);
			return;
		}
		if ((object)addedMask != null && addedMask != null)
		{
			UnityEngine.Object.Destroy(addedMask);
		}
		addedMask = null;
		foreach (var (canvas, overrideSorting, order) in sortedCanvases)
		{
			if ((object)canvas != null && !(canvas == null))
			{
				canvas.overrideSorting = overrideSorting;
				canvas.sortingOrder = order;
			}
		}
		sortedCanvases.Clear();
		if (resizerWasOn && (object)resizer != null && resizer != null)
		{
			resizer.enabled = true;
		}
		resizer = null;
		foreach (var (node, scale) in collapsed)
		{
			if ((object)node != null && node != null)
			{
				node.localScale = scale;
			}
		}
		collapsed.Clear();
		rect.SetParent(widgetParent, worldPositionStays: false);
		rect.SetSiblingIndex(widgetSibling);
		rect.anchorMin = widgetAnchorMin;
		rect.anchorMax = widgetAnchorMax;
		rect.pivot = widgetPivot;
		rect.sizeDelta = widgetSize;
		rect.anchoredPosition = widgetPosition;
		rect.localScale = widgetScale;
		rect.localRotation = widgetRotation;
		if (rect.gameObject.activeSelf != wasActive)
		{
			rect.gameObject.SetActive(wasActive);
		}
	}

	private void Scroll(float stick, float deltaTime)
	{
		if (Alive(widget) && !(Mathf.Abs(stick) < 0.15f))
		{
			if (Alive(widgetScroll) && (object)widgetScroll.content != null)
			{
				ScrollRect list = widgetScroll;
				float contentHeight = list.content.rect.height;
				float view = (((object)list.viewport != null && list.viewport != null) ? list.viewport.rect.height : contentHeight);
				float range = Mathf.Max(1f, contentHeight - view);
				list.verticalNormalizedPosition = Mathf.Clamp01(list.verticalNormalizedPosition + stick * deltaTime * Mathf.Max(view, 200f) * 1.5f / range);
			}
			else
			{
				Content(scroll - stick * deltaTime * 0.304f * 2000f * 1.2f);
			}
		}
	}

	private void Content(float offset)
	{
		if (Alive(widget) && (object)content != null)
		{
			float height = widget.rect.height * widget.localScale.y;
			float max = Mathf.Max(0f, height - 608f);
			scroll = Mathf.Clamp(offset, 0f, max);
			content.anchoredPosition = new Vector2(alignX, scroll + alignY);
		}
	}

	private void Fit()
	{
		if (!Alive(widget) || (object)content == null || (object)canvasObject == null)
		{
			return;
		}
		Tidy();
		RectTransform area;
		if (Alive(widgetScroll) && (object)widgetScroll.viewport != null && widgetScroll.viewport != null)
		{
			area = widgetScroll.viewport;
		}
		else
		{
			area = (Alive(widgetScroll) ? widgetScroll.transform.TryCast<RectTransform>() : widget);
		}
		if ((object)area == null)
		{
			return;
		}
		Transform root = viewport.transform;
		Il2CppStructArray<Vector3> corners = new Il2CppStructArray<Vector3>(4L);
		area.GetWorldCorners(corners);
		float left = float.MaxValue;
		float right = float.MinValue;
		float top = float.MinValue;
		for (int index = 0; index < 4; index++)
		{
			Vector3 local = root.InverseTransformPoint(corners[index]);
			left = Mathf.Min(left, local.x);
			right = Mathf.Max(right, local.x);
			top = Mathf.Max(top, local.y);
		}
		float width = right - left;
		if (width < 1f)
		{
			return;
		}
		float factor = 540f / width;
		if (Mathf.Abs(factor - 1f) > 0.02f)
		{
			float scale = widget.localScale.x * factor;
			widget.localScale = new Vector3(scale, scale, 1f);
			return;
		}
		float bottom = float.MaxValue;
		for (int i = 0; i < 4; i++)
		{
			bottom = Mathf.Min(bottom, root.InverseTransformPoint(corners[i]).y);
		}
		float height = top - bottom;
		float viewHeight = 608f;
		if (height > viewHeight + 1f && widget.localScale.y > 0.0001f)
		{
			Vector2 size = widget.sizeDelta;
			widget.sizeDelta = new Vector2(size.x, Mathf.Max(200f, size.y - (height - viewHeight) / widget.localScale.y));
			return;
		}
		float centre = (left + right) * 0.5f;
		float viewTop = 304f;
		if (Mathf.Abs(centre) > 0.5f || Mathf.Abs(top - viewTop) > 0.5f)
		{
			alignX -= centre;
			alignY += viewTop - top;
			content.anchoredPosition = new Vector2(alignX, scroll + alignY);
			if (fitLogs++ < 3)
			{
				log.Msg($"clipboard: list \"{area.name}\" fitted to the board (moved {0f - centre:0},{viewTop - top:0} px)");
			}
		}
	}

	private void Tidy()
	{
		if (Time.unscaledTime < nextTidy || !Alive(widget))
		{
			return;
		}
		nextTidy = Time.unscaledTime + 0.5f;
		int resorted = 0;
		foreach (var sortedCanvase in sortedCanvases)
		{
			Canvas canvas = sortedCanvase.Canvas;
			if ((object)canvas != null && canvas != null && canvas.overrideSorting)
			{
				canvas.overrideSorting = false;
				resorted++;
			}
		}
		if (resorted > 0 && resortLogs++ < 3)
		{
			log.Msg($"clipboard: {resorted} list canvas(es) had sorted themselves again; folded back into the board");
		}
		Transform keep = (Alive(widgetScroll) ? widgetScroll.transform : widget.transform);
		int culled = 0;
		Transform node = keep;
		while ((object)node != null && node != null && node.Pointer != widget.Pointer)
		{
			Transform parent = node.parent;
			if ((object)parent == null || parent == null)
			{
				break;
			}
			for (int index = 0; index < parent.childCount; index++)
			{
				Transform child = parent.GetChild(index);
				if ((object)child != null && !(child == null) && !(child.Pointer == node.Pointer) && !(child.localScale == Vector3.zero))
				{
					collapsed.Add((child, child.localScale));
					child.localScale = Vector3.zero;
					culled++;
				}
			}
			node = node.parent;
		}
		Il2CppArrayBase<Graphic> graphics = keep.GetComponentsInChildren<Graphic>(includeInactive: true);
		for (int i = 0; graphics != null && i < graphics.Length; i++)
		{
			Graphic graphic = graphics[i];
			if ((object)graphic == null || graphic == null)
			{
				continue;
			}
			Material material;
			try
			{
				material = graphic.materialForRendering;
			}
			catch
			{
				continue;
			}
			if ((object)material == null || material == null || !throughMaterials.Add(material.Pointer))
			{
				continue;
			}
			string[] array = new string[3] { "unity_GUIZTestMode", "_ZTestMode", "_ZTest" };
			foreach (string name in array)
			{
				if (material.HasProperty(name))
				{
					material.SetInt(name, 8);
				}
			}
		}
		if (culled > 0 && tidyLogs++ < 3)
		{
			log.Msg($"clipboard: {culled} part(s) outside the task list hidden");
		}
	}

	private void EnsureCanvas()
	{
		if (!Alive(canvasObject))
		{
			canvasObject = new GameObject("PowerWashVR Clipboard List");
			canvasObject.layer = Props.UiLayer;
			UnityEngine.Object.DontDestroyOnLoad(canvasObject);
			Canvas canvas = canvasObject.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.WorldSpace;
			canvas.sortingOrder = 20;
			Canvas = canvas;
			RectTransform root = canvasObject.GetComponent<RectTransform>();
			root.sizeDelta = new Vector2(600f, 800f);
			root.pivot = new Vector2(0.5f, 0.5f);
			float scale = 0.0005f;
			root.localScale = new Vector3(scale, scale, scale);
			GameObject gameObject = new GameObject("Board")
			{
				layer = Props.UiLayer
			};
			RectTransform rectTransform = gameObject.AddComponent<RectTransform>();
			rectTransform.SetParent(root, worldPositionStays: false);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			rectTransform.sizeDelta = Vector2.zero;
			Image image = gameObject.AddComponent<Image>();
			image.color = new Color(0.55f, 0.38f, 0.22f, 1f);
			image.raycastTarget = false;
			GameObject gameObject2 = new GameObject("Clip")
			{
				layer = Props.UiLayer
			};
			RectTransform rectTransform2 = gameObject2.AddComponent<RectTransform>();
			rectTransform2.SetParent(root, worldPositionStays: false);
			Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(0.5f, 1f));
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.pivot = new Vector2(0.5f, 1f);
			rectTransform2.sizeDelta = new Vector2(240.00002f, 70f);
			Image image2 = gameObject2.AddComponent<Image>();
			image2.color = new Color(0.75f, 0.76f, 0.8f, 1f);
			image2.raycastTarget = false;
			GameObject view = new GameObject("Viewport");
			view.layer = Props.UiLayer;
			viewport = view.AddComponent<RectTransform>();
			viewport.SetParent(root, worldPositionStays: false);
			RectTransform? rectTransform3 = viewport;
			anchorMin = (viewport.anchorMax = new Vector2(0.5f, 0.5f));
			rectTransform3.anchorMin = anchorMin;
			viewport.pivot = new Vector2(0.5f, 0.5f);
			viewport.sizeDelta = new Vector2(540f, 608f);
			viewport.anchoredPosition = new Vector2(0f, -20f);
			view.AddComponent<RectMask2D>();
			Window = viewport;
			GameObject holder = new GameObject("Content");
			holder.layer = Props.UiLayer;
			content = holder.AddComponent<RectTransform>();
			content.SetParent(viewport, worldPositionStays: false);
			RectTransform? rectTransform4 = content;
			anchorMin = (content.anchorMax = new Vector2(0.5f, 1f));
			rectTransform4.anchorMin = anchorMin;
			content.pivot = new Vector2(0.5f, 1f);
			content.sizeDelta = Vector2.zero;
			canvasObject.SetActive(value: false);
		}
	}

	private static string Path(Transform? node)
	{
		if ((object)node == null || node == null)
		{
			return "none";
		}
		string path = node.name;
		Transform parent = node.parent;
		int depth = 0;
		while ((object)parent != null && parent != null && depth < 6)
		{
			path = parent.name + "/" + path;
			parent = parent.parent;
			depth++;
		}
		return path;
	}

	internal void Reapply(PlayerRig rig, Controllers controllers, Settings settings)
	{
		Place(rig, in settings.LeftHanded ? ref controllers.Left : ref controllers.Right, settings);
	}

	private bool AtEar(PlayerRig rig, Settings settings, in HandInput hand)
	{
		float side = (settings.LeftHanded ? (-1f) : 1f);
		Vector3 ear = rig.HeadPosition + body.Rotation * new Vector3(0.15f * side, -0.04f, -0.05f);
		if ((hand.GripPosition - ear).magnitude < 0.2f)
		{
			return true;
		}
		Vector3 local = Quaternion.Inverse(body.Rotation) * (hand.GripPosition - rig.HeadPosition);
		if (local.z < -0.12f && local.y > -0.35f && local.y < 0.2f)
		{
			return Mathf.Abs(local.x) < 0.3f;
		}
		return false;
	}

	private void Place(PlayerRig rig, in HandInput hand, Settings settings)
	{
		if (!Held || !rig.HasPose || !hand.Tracked)
		{
			Props.SetActive(board, active: false);
			Props.SetActive(canvasObject, active: false);
			return;
		}
		EnsureBoard();
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Quaternion grip = toWorld * hand.GripRotation;
		Vector3 vector = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
		Vector3 head = rig.TrackingToWorldPosition + toWorld * rig.HeadPosition;
		Vector3 position = vector + grip * new Vector3(0f, 0.06f, 0.1f) + Vector3.up * 0.14f;
		Vector3 away = position - head;
		away.y *= 0.5f;
		if (away.sqrMagnitude < 0.0001f)
		{
			away = grip * Vector3.forward;
		}
		Quaternion rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
		BoardPosition = position;
		BoardRotation = rotation;
		bool listShown = Alive(canvasObject) && Alive(widget);
		Props.SetActive(board, !listShown);
		boardTransform.SetPositionAndRotation(position + rotation * new Vector3(0f, 0f, 0.008f), rotation);
		if (Alive(canvasObject))
		{
			Props.SetActive(canvasObject, listShown);
			Camera camera = rig.Camera;
			if ((object)Canvas != null && (object)camera != null && Canvas.worldCamera != camera)
			{
				Canvas.worldCamera = camera;
			}
			canvasObject.transform.SetPositionAndRotation(position, rotation);
		}
	}

	private void EnsureBoard()
	{
		if ((object)board == null || !(board != null))
		{
			board = new GameObject("PowerWashVR Clipboard");
			UnityEngine.Object.DontDestroyOnLoad(board);
			boardTransform = board.transform;
			Props.Primitive(PrimitiveType.Cube, "Board", boardTransform, Props.Lit(new Color(0.55f, 0.38f, 0.22f, 1f))).transform.localScale = new Vector3(0.3f, 0.4f, 0.008f);
			GameObject gameObject = Props.Primitive(PrimitiveType.Cube, "Clip", boardTransform, Props.Lit(new Color(0.75f, 0.76f, 0.8f, 1f)));
			gameObject.transform.localScale = new Vector3(0.120000005f, 0.035f, 0.02f);
			gameObject.transform.localPosition = new Vector3(0f, 0.19f, -0.006f);
			board.SetActive(value: false);
		}
	}
}
