using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.RadialMenu;
using Il2CppFuturLab.PW2.UI.Widgets;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal static class Splitscreen
{
	private sealed class Original
	{
		internal RectTransform Rect;

		internal Vector2 AnchorMin;

		internal Vector2 AnchorMax;

		internal Vector2 Pivot;

		internal Vector2 Position;

		internal Vector2 Size;

		internal Vector3 Scale;
	}

	private static Settings? settings;

	private static MelonLogger.Instance? log;

	private static bool installed;

	private static bool horizontalNow;

	private static readonly System.Collections.Generic.HashSet<IntPtr> openLists = new System.Collections.Generic.HashSet<IntPtr>();

	private const float OpenListScale = 0.4433333f;

	private const float OpenListRaiseCm = 1.5f;

	private static int lastCount = 1;

	private static ViewportLayoutMode lastMode = ViewportLayoutMode.Resize;

	private static readonly Dictionary<IntPtr, float> gameFov = new Dictionary<IntPtr, float>();

	private static readonly Dictionary<IntPtr, PlayerCameraController> fovCameras = new Dictionary<IntPtr, PlayerCameraController>();

	private static float nextCheck;

	private const float ScreenScale = 0.75f;

	private const float WheelScale = 0.5f;

	private static readonly Dictionary<IntPtr, Original> changed = new Dictionary<IntPtr, Original>();

	private static readonly Dictionary<IntPtr, (float Factor, Vector2 Parent)> fitted = new Dictionary<IntPtr, (float, Vector2)>();

	private static readonly System.Collections.Generic.HashSet<string> named = new System.Collections.Generic.HashSet<string>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> dumped = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> currencySearched = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> logged = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.HashSet<IntPtr> seen = new System.Collections.Generic.HashSet<IntPtr>();

	private static readonly System.Collections.Generic.HashSet<(IntPtr, string)> loggedMoves = new System.Collections.Generic.HashSet<(IntPtr, string)>();

	private static readonly Dictionary<IntPtr, RectTransform[]> loadoutMessages = new Dictionary<IntPtr, RectTransform[]>();

	private static readonly Dictionary<IntPtr, List<Graphic>> hiddenShadows = new Dictionary<IntPtr, List<Graphic>>();

	private static bool listedListImages;

	private static readonly List<(HorizontalOrVerticalLayoutGroup Group, TextAnchor Alignment)> feedAlignments = new List<(HorizontalOrVerticalLayoutGroup, TextAnchor)>();

	private static float listCheckAt = -1f;

	private static RectTransform? listChecked;

	private static readonly List<RectTransform> currencyGroups = new List<RectTransform>();

	private static bool Active => horizontalNow;

	private static bool Wanted
	{
		get
		{
			if (settings != null && settings.Splitscreen == 1)
			{
				return !Patches.VrActive;
			}
			return false;
		}
	}

	private static void ReapplyFov()
	{
		KeyValuePair<IntPtr, PlayerCameraController>[] array = fovCameras.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			KeyValuePair<IntPtr, PlayerCameraController> pair = array[i];
			try
			{
				PlayerCameraController camera = pair.Value;
				float fov;
				if ((object)camera == null || camera == null)
				{
					fovCameras.Remove(pair.Key);
				}
				else if (gameFov.TryGetValue(pair.Key, out fov))
				{
					camera.UpdateFOV(fov);
				}
			}
			catch
			{
				fovCameras.Remove(pair.Key);
			}
		}
	}

	internal static void Install(HarmonyLib.Harmony harmony, Settings modSettings, MelonLogger.Instance logger)
	{
		if (!installed)
		{
			installed = true;
			settings = modSettings;
			log = logger;
			Type type = typeof(Splitscreen);
			TryPatch(harmony, AccessTools.Method(typeof(PwsScreenManager), "GetViewportRect"), null, new HarmonyMethod(type, "AfterViewportRect"), "PwsScreenManager.GetViewportRect");
			TryPatch(harmony, AccessTools.Method(typeof(PwsScreenManager), "SetViewportLayout"), null, new HarmonyMethod(type, "AfterViewportLayout"), "PwsScreenManager.SetViewportLayout");
			TryPatch(harmony, AccessTools.Method(typeof(GameplayStateBase), "UpdateViewportLayout"), null, new HarmonyMethod(type, "AfterGameplayLayout"), "GameplayStateBase.UpdateViewportLayout");
			TryPatch(harmony, AccessTools.Method(typeof(RadialMenuUI), "OpenMenu"), null, new HarmonyMethod(type, "AfterOpenWheel"), "RadialMenuUI.OpenMenu");
			TryPatch(harmony, AccessTools.Method(typeof(TaskListWidget), "HandleTaskListToggled"), null, new HarmonyMethod(type, "AfterTaskListToggled"), "TaskListWidget.HandleTaskListToggled");
			TryPatch(harmony, AccessTools.Method(typeof(PrimaryCurrencyWidget), "OnVisibilityChanged"), null, new HarmonyMethod(type, "AfterCurrencyVisibility"), "PrimaryCurrencyWidget.OnVisibilityChanged");
			TryPatch(harmony, AccessTools.Method(typeof(PlayerCameraController), "UpdateFOV"), new HarmonyMethod(type, "BeforeUpdateFov"), null, "PlayerCameraController.UpdateFOV");
		}
	}

	private static void TryPatch(HarmonyLib.Harmony harmony, MethodBase? method, HarmonyMethod? prefix, HarmonyMethod? postfix, string name)
	{
		try
		{
			if ((object)method == null)
			{
				log?.Msg("splitscreen: " + name + " not found");
			}
			else
			{
				harmony.Patch(method, prefix, postfix);
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"splitscreen: {name} not patched ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void AfterViewportRect(int viewportIndex, int viewportCount, ref Rect __result)
	{
		if (viewportCount == 2 && Wanted)
		{
			__result = ((viewportIndex == 0) ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0f, 0f, 1f, 0.5f));
		}
	}

	private static void AfterViewportLayout(PwsScreenManager __instance, int viewportCount, ViewportLayoutMode layoutMode)
	{
		lastMode = layoutMode;
		Relayout(viewportCount, layoutMode == ViewportLayoutMode.Resize, "screen manager");
	}

	private static void AfterGameplayLayout()
	{
		PwsScreenManager manager = PwsScreenManager.Instance;
		if ((object)manager != null && !(manager == null))
		{
			Relayout(manager.GetActiveViewportCount(), resize: true, "gameplay");
		}
	}

	private static void Relayout(int viewportCount, bool resize, string from)
	{
		try
		{
			lastCount = viewportCount;
			bool was = Active;
			bool flag = horizontalNow;
			horizontalNow = ((viewportCount == 2) & resize) && Wanted;
			if (flag != horizontalNow)
			{
				ReapplyFov();
				log?.Msg($"splitscreen: {(horizontalNow ? "horizontal (one above the other)" : "game layout")} for {viewportCount} viewport(s) ({from})");
				if (was)
				{
					Restore();
				}
			}
			PwsScreenManager manager = PwsScreenManager.Instance;
			if ((object)manager != null && !(manager == null))
			{
				if (Active)
				{
					Fit(manager);
				}
				else if (was)
				{
					Restore();
				}
			}
		}
		catch (Exception ex)
		{
			log?.Msg($"splitscreen: layout failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static void AfterOpenWheel(RadialMenuUI __instance)
	{
		if (!horizontalNow)
		{
			return;
		}
		try
		{
			RectTransform rect = __instance.transform.TryCast<RectTransform>();
			if ((object)rect == null)
			{
				return;
			}
			float inside = 1f;
			Transform node = rect.parent;
			while ((object)node != null && node != null)
			{
				if (fitted.TryGetValue(node.Pointer, out (float, Vector2) f))
				{
					(inside, _) = f;
					break;
				}
				node = node.parent;
			}
			Shrink(rect, 0.5f / inside);
			Transform up = rect.parent;
			while ((object)up != null && up != null)
			{
				if (up.name.StartsWith("Screen_GameplayHUD", StringComparison.Ordinal))
				{
					HideLoadoutMessage(up);
					break;
				}
				up = up.parent;
			}
		}
		catch
		{
		}
	}

	private static void BeforeUpdateFov(PlayerCameraController __instance, ref float newFOV)
	{
		try
		{
			gameFov[__instance.Pointer] = newFOV;
			fovCameras[__instance.Pointer] = __instance;
			if (horizontalNow)
			{
				newFOV = Narrowed(newFOV);
			}
		}
		catch
		{
		}
	}

	private static float Narrowed(float fov)
	{
		return 2f * Mathf.Atan(Mathf.Tan(Mathf.Clamp(fov, 1f, 170f) * 0.5f * Mathf.Deg2Rad) * 0.5f) * Mathf.Rad2Deg;
	}

	private static void Fit(PwsScreenManager manager)
	{
		for (int index = 0; index < manager.ViewportCount && index < 2; index++)
		{
			PwsScreenViewport viewport = manager.GetViewport(index);
			if ((object)viewport == null || viewport == null)
			{
				continue;
			}
			Transform top = viewport.transform;
			for (int a = 0; a < top.childCount; a++)
			{
				Transform root = top.GetChild(a);
				for (int b = 0; b < root.childCount; b++)
				{
					RectTransform screen = root.GetChild(b)?.TryCast<RectTransform>();
					if ((object)screen == null)
					{
						continue;
					}
					string name = screen.name;
					float factor = Kind(name, root.name);
					if (named.Add(name))
					{
						log?.Msg($"splitscreen: screen \"{root.name}/{name}\" -> {factor * 100f:0}%");
					}
					Shrink(screen, factor);
					if (!horizontalNow || !name.StartsWith("Screen_GameplayHUD", StringComparison.Ordinal))
					{
						continue;
					}
					if (dumped.Add(screen.Pointer))
					{
						Dump(screen, index);
					}
					HideLoadoutMessage(screen);
					RectTransform lists = screen.Find("ViewportContainer/HUD_WashList")?.TryCast<RectTransform>();
					if ((object)lists != null && openLists.Contains(lists.Pointer))
					{
						OpenListFit(lists);
					}
					if (index == 1)
					{
						MessagesLeft(screen.Find("ViewportOverlay/HUD_MessageBox")?.TryCast<RectTransform>());
					}
					if (index == 0)
					{
						PwsScreenViewport second = manager.GetViewport(1);
						if ((object)second != null && second != null)
						{
							MessagesToPlayer2(screen.Find("ViewportOverlay/HUD_MessageBox")?.TryCast<RectTransform>(), second.transform);
						}
					}
					if (index == 0)
					{
						RectTransform progress = screen.Find("ViewportOverlay/HUD_WashingProgress")?.TryCast<RectTransform>();
						TopLeft(progress);
						TaskListLeft(screen.Find("ViewportOverlay/RemainingTasks"), progress);
					}
					Transform secondViewport = manager.GetViewport(1)?.transform;
					if ((object)secondViewport != null && secondViewport != null)
					{
						for (int c = currencyGroups.Count - 1; c >= 0; c--)
						{
							RectTransform group = currencyGroups[c];
							if ((object)group == null || group == null)
							{
								currencyGroups.RemoveAt(c);
							}
							else
							{
								PlaceCurrency(group, secondViewport);
							}
						}
					}
					if (currencySearched.Add(screen.Pointer))
					{
						Il2CppArrayBase<PrimaryCurrencyWidget> widgets = screen.GetComponentsInChildren<PrimaryCurrencyWidget>(includeInactive: true);
						int w = 0;
						while (widgets != null && w < widgets.Length)
						{
							Currency(widgets[w]);
							w++;
						}
					}
				}
			}
		}
	}

	private static float Kind(string name, string root)
	{
		if (name.Contains("Radial", StringComparison.OrdinalIgnoreCase))
		{
			return 0.5f;
		}
		if (name.Contains("Pause", StringComparison.OrdinalIgnoreCase) || name.Contains("CommonMenu", StringComparison.OrdinalIgnoreCase) || root.Contains("Pause", StringComparison.OrdinalIgnoreCase) || root.Contains("CommonMenu", StringComparison.OrdinalIgnoreCase))
		{
			return 1f;
		}
		return 0.75f;
	}

	private static Original Remember(RectTransform rect)
	{
		if (!changed.TryGetValue(rect.Pointer, out Original original))
		{
			original = new Original
			{
				Rect = rect,
				AnchorMin = rect.anchorMin,
				AnchorMax = rect.anchorMax,
				Pivot = rect.pivot,
				Position = rect.anchoredPosition,
				Size = rect.sizeDelta,
				Scale = rect.localScale
			};
			changed[rect.Pointer] = original;
		}
		return original;
	}

	private static void Shrink(RectTransform rect, float factor)
	{
		RectTransform parent = rect.parent?.TryCast<RectTransform>();
		if ((object)parent != null)
		{
			Vector2 parentSize = parent.rect.size;
			if ((!fitted.TryGetValue(rect.Pointer, out (float, Vector2) done) || !(Mathf.Abs(done.Item1 - factor) < 0.0001f) || !((done.Item2 - parentSize).sqrMagnitude < 1f) || !(Mathf.Abs(rect.localScale.x - factor) < 0.0001f)) && (!(factor >= 0.999f) || changed.ContainsKey(rect.Pointer)))
			{
				Original original = Remember(rect);
				Vector2 span = original.AnchorMax - original.AnchorMin;
				Vector2 size = new Vector2(span.x * parentSize.x, span.y * parentSize.y) + original.Size;
				rect.sizeDelta = size / factor - new Vector2(span.x * parentSize.x, span.y * parentSize.y);
				rect.localScale = new Vector3(original.Scale.x * factor, original.Scale.y * factor, original.Scale.z);
				fitted[rect.Pointer] = (factor, parentSize);
			}
		}
	}

	private static void TopLeft(RectTransform? rect)
	{
		if ((object)rect == null || rect == null)
		{
			return;
		}
		Original original = Remember(rect);
		Vector2 target = new Vector2(0f, 1f);
		if (!(rect.anchorMin == target) || !(rect.anchorMax == target) || !(rect.pivot == target))
		{
			rect.anchorMin = target;
			rect.anchorMax = target;
			rect.pivot = target;
			rect.anchoredPosition = new Vector2(60f, -60f);
			if (logged.Add(rect.Pointer))
			{
				log?.Msg($"splitscreen: player 1's cleaning % to the top left (was anchors {original.AnchorMin}-{original.AnchorMax})");
			}
		}
	}

	private static void TaskListLeft(Transform? holder, RectTransform? progress)
	{
		if ((object)holder == null || holder == null || (object)progress == null || progress == null)
		{
			return;
		}
		Il2CppStructArray<Vector3> corners = new Il2CppStructArray<Vector3>(4L);
		progress.GetWorldCorners(corners);
		float target = corners[2].x + (corners[2].x - corners[0].x) * 0.1f;
		Rect area = Area(holder);
		for (int index = 0; index < holder.childCount; index++)
		{
			RectTransform widget = holder.GetChild(index)?.TryCast<RectTransform>();
			if ((object)widget == null || widget == null || openLists.Contains(widget.Pointer))
			{
				continue;
			}
			bool active = widget.gameObject.activeInHierarchy;
			Rect? found = ((active && Drawn(widget, area, out var bounds, out var _)) ? new Rect?(bounds) : ((Rect?)null));
			if (seen.Add(widget.Pointer))
			{
				MelonLogger.Instance? instance = log;
				if (instance != null)
				{
					DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(58, 6);
					defaultInterpolatedStringHandler.AppendLiteral("splitscreen: task list part \"");
					defaultInterpolatedStringHandler.AppendFormatted(holder.name);
					defaultInterpolatedStringHandler.AppendLiteral("/");
					defaultInterpolatedStringHandler.AppendFormatted(widget.name);
					defaultInterpolatedStringHandler.AppendLiteral("\": ");
					defaultInterpolatedStringHandler.AppendFormatted(active ? "on" : "off");
					defaultInterpolatedStringHandler.AppendLiteral(", drawn ");
					string value;
					if (found.HasValue)
					{
						Rect f = found.GetValueOrDefault();
						value = $"x {f.xMin:0.0}-{f.xMax:0.0}";
					}
					else
					{
						value = "nothing";
					}
					defaultInterpolatedStringHandler.AppendFormatted(value);
					defaultInterpolatedStringHandler.AppendLiteral(" (cleaning % x ");
					defaultInterpolatedStringHandler.AppendFormatted(corners[0].x, "0.0");
					defaultInterpolatedStringHandler.AppendLiteral("-");
					defaultInterpolatedStringHandler.AppendFormatted(corners[2].x, "0.0");
					defaultInterpolatedStringHandler.AppendLiteral(")");
					instance.Msg(defaultInterpolatedStringHandler.ToStringAndClear());
				}
			}
			if (found.HasValue)
			{
				Slide(widget, target - found.GetValueOrDefault().xMin, 0f, "moved left beside the cleaning %");
			}
		}
	}

	private static void CenterOpenList(RectTransform widget, Transform viewport)
	{
		Vector2 middle = new Vector2(0.5f, 0.5f);
		float dpi = ((Screen.dpi > 1f) ? Screen.dpi : 96f);
		float parentScale = (((object)widget.parent == null) ? 1f : Mathf.Max(widget.parent.lossyScale.y, 1E-06f));
		Vector2 raise = new Vector2(0f, 75f / 127f * dpi / parentScale);
		if (!(widget.anchorMin == middle) || !(widget.anchorMax == middle) || !(widget.pivot == middle) || !((widget.anchoredPosition - raise).sqrMagnitude < 1f))
		{
			Original original = Remember(widget);
			Vector2 size = widget.rect.size;
			widget.anchorMin = middle;
			widget.anchorMax = middle;
			widget.pivot = middle;
			if (widget.anchorMin != middle || widget.anchorMax != middle)
			{
				widget.sizeDelta = size;
			}
			widget.anchorMin = middle;
			widget.anchorMax = middle;
			widget.anchoredPosition = raise;
			if (loggedMoves.Add((widget.Pointer, "centre")))
			{
				log?.Msg($"splitscreen: open task list \"{widget.name}\" centred in its player's half (was anchors {original.AnchorMin}-{original.AnchorMax}, pivot {original.Pivot})");
			}
		}
	}

	private static void HideLoadoutMessage(Transform screen)
	{
		if (!loadoutMessages.TryGetValue(screen.Pointer, out RectTransform[] found))
		{
			List<RectTransform> list = new List<RectTransform>();
			Il2CppArrayBase<RectTransform> all = screen.GetComponentsInChildren<RectTransform>(includeInactive: true);
			int index = 0;
			while (all != null && index < all.Length)
			{
				RectTransform rect = all[index];
				if ((object)rect != null && rect != null && rect.name.Contains("LoadoutMessage", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(rect);
				}
				index++;
			}
			found = list.ToArray();
			loadoutMessages[screen.Pointer] = found;
			log?.Msg($"splitscreen: {found.Length} \"equipment assigned\" message(s) hidden ({string.Join(", ", found.Select((RectTransform r) => r.name))})");
		}
		RectTransform[] array = found;
		foreach (RectTransform rect2 in array)
		{
			if ((object)rect2 != null && !(rect2 == null) && !(rect2.localScale == Vector3.zero))
			{
				Remember(rect2);
				rect2.localScale = Vector3.zero;
			}
		}
	}

	private static void Slide(RectTransform widget, float dx, float dy, string what)
	{
		Vector3 scale = widget.parent?.lossyScale ?? Vector3.one;
		if ((!(Mathf.Abs(dx) < 0.5f) || !(Mathf.Abs(dy) < 0.5f)) && !(Mathf.Abs(scale.x) < 1E-06f) && !(Mathf.Abs(scale.y) < 1E-06f))
		{
			Original original = Remember(widget);
			widget.anchoredPosition += new Vector2(dx / scale.x, dy / scale.y);
			if (loggedMoves.Add((widget.Pointer, what)))
			{
				log?.Msg($"splitscreen: \"{widget.name}\" {what} (by {dx:0.0}, {dy:0.0}; was at {original.Position})");
			}
		}
	}

	private static Rect PlayerHalf(Transform node, int index)
	{
		Canvas canvas = node.GetComponentInParent<Canvas>();
		Canvas root = (((object)canvas == null || canvas == null) ? null : canvas.rootCanvas);
		RectTransform rect = (((object)root == null || root == null) ? null : root.transform.TryCast<RectTransform>());
		if ((object)rect == null)
		{
			if (index != 0)
			{
				return new Rect(0f, 0f, Screen.width, (float)Screen.height * 0.5f);
			}
			return new Rect(0f, (float)Screen.height * 0.5f, Screen.width, (float)Screen.height * 0.5f);
		}
		Il2CppStructArray<Vector3> corners = new Il2CppStructArray<Vector3>(4L);
		rect.GetWorldCorners(corners);
		Rect whole = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
		if (index != 0)
		{
			return new Rect(whole.xMin, whole.yMin, whole.width, whole.height * 0.5f);
		}
		return new Rect(whole.xMin, whole.center.y, whole.width, whole.height * 0.5f);
	}

	private static Rect Area(Transform node)
	{
		Transform up = node;
		while ((object)up != null && up != null)
		{
			if (up.name.StartsWith("Viewport", StringComparison.Ordinal) && (object)up.GetComponent<PwsScreenViewport>() != null)
			{
				RectTransform rect = up.TryCast<RectTransform>();
				if ((object)rect == null)
				{
					break;
				}
				Il2CppStructArray<Vector3> corners = new Il2CppStructArray<Vector3>(4L);
				rect.GetWorldCorners(corners);
				return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
			}
			up = up.parent;
		}
		return new Rect(0f, 0f, Screen.width, Screen.height);
	}

	private static bool Drawn(Transform node, Rect area, out Rect bounds, out int count)
	{
		bounds = default;
		count = 0;
		Il2CppArrayBase<Graphic> graphics = node.GetComponentsInChildren<Graphic>(includeInactive: false);
		Il2CppStructArray<Vector3> corners = new Il2CppStructArray<Vector3>(4L);
		float minX = float.MaxValue;
		float minY = float.MaxValue;
		float maxX = float.MinValue;
		float maxY = float.MinValue;
		int index = 0;
		while (graphics != null && index < graphics.Length)
		{
			Graphic graphic = graphics[index];
			if ((object)graphic != null && !(graphic == null) && graphic.enabled && !(graphic.color.a < 0.05f))
			{
				float alpha = 1f;
				Transform up = graphic.transform;
				while ((object)up != null && up != null)
				{
					CanvasGroup group = up.GetComponent<CanvasGroup>();
					if ((object)group != null && group != null)
					{
						alpha *= group.alpha;
					}
					if (up.Pointer == node.Pointer)
					{
						break;
					}
					up = up.parent;
				}
				if (!(alpha < 0.05f))
				{
					graphic.rectTransform.GetWorldCorners(corners);
					if (!(corners[2].x - corners[0].x > area.width * 0.8f))
					{
						minX = Mathf.Min(minX, corners[0].x);
						minY = Mathf.Min(minY, corners[0].y);
						maxX = Mathf.Max(maxX, corners[2].x);
						maxY = Mathf.Max(maxY, corners[2].y);
						count++;
					}
				}
			}
			index++;
		}
		if (count == 0)
		{
			return false;
		}
		bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
		return true;
	}

	private static void AfterTaskListToggled(TaskListWidget __instance, bool visible)
	{
		if (!horizontalNow)
		{
			return;
		}
		try
		{
			RectTransform holder = __instance.transform.parent?.TryCast<RectTransform>();
			if ((object)holder == null)
			{
				return;
			}
			if (visible)
			{
				openLists.Add(holder.Pointer);
				OpenListFit(holder);
				HideListShadows(holder, hide: true);
				listCheckAt = Time.unscaledTime + 1f;
				listChecked = __instance.transform.TryCast<RectTransform>();
				return;
			}
			openLists.Remove(holder.Pointer);
			if (changed.Remove(holder.Pointer, out Original original))
			{
				holder.pivot = original.Pivot;
				holder.anchoredPosition = original.Position;
				holder.localScale = original.Scale;
			}
			HideListShadows(holder, hide: false);
		}
		catch
		{
		}
	}

	private static void HideListShadows(Transform? holder, bool hide)
	{
		try
		{
			if (!hide)
			{
				KeyValuePair<IntPtr, List<Graphic>>[] array = hiddenShadows.ToArray();
				for (int i = 0; i < array.Length; i++)
				{
					KeyValuePair<IntPtr, List<Graphic>> pair = array[i];
					if ((object)holder != null && pair.Key != holder.Pointer)
					{
						continue;
					}
					foreach (Graphic graphic in pair.Value)
					{
						if ((object)graphic != null && graphic != null)
						{
							graphic.enabled = true;
						}
					}
					hiddenShadows.Remove(pair.Key);
				}
				return;
			}
			if (!hiddenShadows.TryGetValue(holder.Pointer, out List<Graphic> mine))
			{
				mine = (hiddenShadows[holder.Pointer] = new List<Graphic>());
			}
			if ((object)holder == null)
			{
				return;
			}
			Il2CppArrayBase<Graphic> graphics = holder.GetComponentsInChildren<Graphic>(includeInactive: true);
			StringBuilder names = new StringBuilder();
			int index = 0;
			while (graphics != null && index < graphics.Length)
			{
				Graphic graphic2 = graphics[index];
				if ((object)graphic2 != null && !(graphic2 == null))
				{
					string name = graphic2.gameObject.name;
					if (!listedListImages && names.Length < 6000)
					{
						StringBuilder stringBuilder = names;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 5, stringBuilder);
						handler.AppendFormatted(name);
						handler.AppendLiteral("[");
						handler.AppendFormatted((graphic2.enabled && graphic2.gameObject.activeInHierarchy) ? "on" : "off");
						handler.AppendLiteral(" ");
						handler.AppendFormatted(graphic2.rectTransform.rect.size.x, "0");
						handler.AppendLiteral("x");
						handler.AppendFormatted(graphic2.rectTransform.rect.size.y, "0");
						handler.AppendLiteral(" a");
						handler.AppendFormatted(graphic2.color.a, "0.##");
						handler.AppendLiteral("] ");
						stringBuilder.Append(ref handler);
					}
					if ((name.Contains("shadow", StringComparison.OrdinalIgnoreCase) || name == "BgrdGradient") && graphic2.enabled)
					{
						graphic2.enabled = false;
						mine.Add(graphic2);
					}
				}
				index++;
			}
			if (!listedListImages)
			{
				listedListImages = true;
				log?.Msg($"splitscreen: open task list images: {names}");
				log?.Msg($"splitscreen: {mine.Count} task list shadow(s) hidden");
			}
		}
		catch
		{
		}
	}

	private static void MessagesLeft(RectTransform? box)
	{
		if ((object)box == null || box == null)
		{
			return;
		}
		Vector2 target = new Vector2(0f, 0f);
		Vector2 position = new Vector2(60f, 60f);
		if (!(box.anchorMin == target) || !(box.anchorMax == target) || !(box.pivot == target) || !((box.anchoredPosition - position).sqrMagnitude < 1f))
		{
			Original original = Remember(box);
			box.anchorMin = target;
			box.anchorMax = target;
			box.pivot = target;
			box.anchoredPosition = position;
			if (logged.Add(box.Pointer))
			{
				log?.Msg($"splitscreen: player 2's job messages to the bottom left (was anchors {original.AnchorMin}-{original.AnchorMax}, pivot {original.Pivot}, at {original.Position})");
			}
		}
	}

	private static void MessagesToPlayer2(RectTransform? box, Transform secondViewport)
	{
		if ((object)box == null || box == null)
		{
			return;
		}
		Rect area = PlayerHalf(secondViewport, 1);
		if (area.width <= 0f)
		{
			return;
		}
		Vector3 target = new Vector3(area.xMin + area.width * 0.02f, area.yMin + area.height * 0.04f, box.position.z);
		Vector2 pivot = new Vector2(0f, 0f);
		if (!(box.pivot == pivot) || !((box.position - target).sqrMagnitude < 1f))
		{
			Original original = Remember(box);
			box.pivot = pivot;
			box.position = target;
			if (logged.Add(box.Pointer))
			{
				log?.Msg($"splitscreen: player 1's message box (characters' messages) to the bottom left of player 2's half (was anchors {original.AnchorMin}-{original.AnchorMax}, pivot {original.Pivot}, at {original.Position})");
			}
		}
	}

	private static void OpenListFit(RectTransform holder)
	{
		float inside = 1f;
		Transform node = holder.parent;
		while ((object)node != null && node != null)
		{
			if (fitted.TryGetValue(node.Pointer, out (float, Vector2) f))
			{
				(inside, _) = f;
				break;
			}
			node = node.parent;
		}
		float want = 0.4433333f / inside;
		float dpi = ((Screen.dpi > 1f) ? Screen.dpi : 96f);
		float parentScale = (((object)holder.parent == null) ? 1f : Mathf.Max(holder.parent.lossyScale.y, 1E-06f));
		Vector2 raise = new Vector2(0f, 75f / 127f * dpi / parentScale);
		Vector2 middle = new Vector2(0.5f, 0.5f);
		if (!(Mathf.Abs(holder.localScale.x - want) < 0.0001f) || !(holder.pivot == middle) || !((holder.anchoredPosition - raise).sqrMagnitude < 1f))
		{
			Original original = Remember(holder);
			holder.pivot = middle;
			holder.anchoredPosition = raise;
			holder.localScale = new Vector3(want, want, 1f);
			if (loggedMoves.Add((holder.Pointer, "open")))
			{
				log?.Msg($"splitscreen: open task list drawn at {44.33333f:0.#}% ({want:0.###} inside the HUD), raised {1.5f} cm (was scale {original.Scale.x:0.##})");
			}
		}
	}

	private static void AfterCurrencyVisibility(PrimaryCurrencyWidget __instance)
	{
		if (horizontalNow)
		{
			Currency(__instance);
		}
	}

	private static void Currency(PrimaryCurrencyWidget? widget)
	{
		try
		{
			if ((object)widget == null || widget == null)
			{
				return;
			}
			Transform screen = null;
			Transform node = widget.transform;
			Transform group = node;
			while ((object)node.parent != null && node.parent != null)
			{
				if (node.parent.name.StartsWith("Screen_", StringComparison.Ordinal))
				{
					screen = node.parent;
					break;
				}
				group = node;
				node = node.parent;
			}
			if ((object)screen == null)
			{
				return;
			}
			RectTransform rect = group.TryCast<RectTransform>();
			if ((object)rect == null)
			{
				return;
			}
			PwsScreenManager instance = PwsScreenManager.Instance;
			Transform first = instance?.GetViewport(0)?.transform;
			Transform second = instance?.GetViewport(1)?.transform;
			if ((object)second != null && !(second == null))
			{
				bool inFirst = (object)first != null && screen.IsChildOf(first);
				currencyGroups.Add(rect);
				PlaceCurrency(rect, second);
				if (logged.Add(rect.Pointer))
				{
					log?.Msg($"splitscreen: cash display \"{Path(rect)}\" (player {(inFirst ? 1 : 2)}'s HUD) to player 2's top right");
				}
			}
		}
		catch
		{
		}
	}

	private static void PlaceCurrency(RectTransform rect, Transform second)
	{
		Rect area = PlayerHalf(second, 1);
		if (!(area.width <= 0f))
		{
			Vector3 target = new Vector3(area.xMax - area.width * 0.02f, area.yMax - area.height * 0.05f, rect.position.z);
			Vector2 pivot = new Vector2(1f, 1f);
			if (!(rect.pivot == pivot) || !((rect.position - target).sqrMagnitude < 1f))
			{
				Remember(rect);
				rect.pivot = pivot;
				rect.position = target;
			}
		}
	}

	private static string Path(Transform node)
	{
		string path = node.name;
		Transform up = node.parent;
		while ((object)up != null && up != null && !up.name.StartsWith("Viewport", StringComparison.Ordinal))
		{
			path = up.name + "/" + path;
			up = up.parent;
		}
		return path;
	}

	private static void Dump(Transform screen, int index)
	{
		StringBuilder parts = new StringBuilder();
		for (int a = 0; a < screen.childCount; a++)
		{
			Transform group = screen.GetChild(a);
			for (int b = 0; b < group.childCount; b++)
			{
				RectTransform part = group.GetChild(b)?.TryCast<RectTransform>();
				if ((object)part != null)
				{
					StringBuilder stringBuilder = parts;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(9, 7, stringBuilder);
					handler.AppendFormatted(group.name);
					handler.AppendLiteral("/");
					handler.AppendFormatted(part.name);
					handler.AppendLiteral("[");
					handler.AppendFormatted(part.gameObject.activeSelf ? "on" : "off");
					handler.AppendLiteral(" ");
					handler.AppendFormatted(part.anchorMin);
					handler.AppendLiteral("-");
					handler.AppendFormatted(part.anchorMax);
					handler.AppendLiteral(" ");
					handler.AppendFormatted(part.rect.size.x, "0");
					handler.AppendLiteral("x");
					handler.AppendFormatted(part.rect.size.y, "0");
					handler.AppendLiteral("]; ");
					stringBuilder.Append(ref handler);
				}
			}
		}
		log?.Msg($"splitscreen: player {index + 1}'s HUD parts: {parts}");
	}

	private static void Restore()
	{
		foreach (Original original in changed.Values)
		{
			RectTransform rect = original.Rect;
			if ((object)rect != null && !(rect == null))
			{
				rect.anchorMin = original.AnchorMin;
				rect.anchorMax = original.AnchorMax;
				rect.pivot = original.Pivot;
				rect.anchoredPosition = original.Position;
				rect.sizeDelta = original.Size;
				rect.localScale = original.Scale;
			}
		}
		foreach (var (group, alignment) in feedAlignments)
		{
			if ((object)group != null && group != null)
			{
				group.childAlignment = alignment;
			}
		}
		feedAlignments.Clear();
		changed.Clear();
		fitted.Clear();
		currencySearched.Clear();
		currencyGroups.Clear();
		openLists.Clear();
		HideListShadows(null, hide: false);
		loadoutMessages.Clear();
	}

	internal static void Changed()
	{
		try
		{
			PwsScreenManager manager = PwsScreenManager.Instance;
			if ((object)manager == null || manager == null)
			{
				return;
			}
			manager.SetViewportLayout(lastCount, lastMode);
			Il2CppArrayBase<PlayerCameraController> cameras = UnityEngine.Object.FindObjectsOfType<PlayerCameraController>();
			int index = 0;
			while (cameras != null && index < cameras.Length)
			{
				PlayerCameraController camera = cameras[index];
				if ((object)camera != null && !(camera == null))
				{
					camera.UpdateViewportLayout(lastCount);
					if (gameFov.TryGetValue(camera.Pointer, out var fov))
					{
						camera.UpdateFOV(fov);
					}
				}
				index++;
			}
			manager.ViewportLayoutChanged?.Invoke();
		}
		catch (Exception ex)
		{
			log?.Msg($"splitscreen: change not applied ({ex.GetType().Name}: {ex.Message})");
		}
	}

	internal static void Update()
	{
		if (!Active || Time.unscaledTime < nextCheck)
		{
			return;
		}
		nextCheck = Time.unscaledTime + 0.5f;
		if (listCheckAt >= 0f && Time.unscaledTime >= listCheckAt && (object)listChecked != null)
		{
			listCheckAt = -1f;
			try
			{
				RectTransform list = listChecked;
				Transform holder = list.parent;
				log?.Msg($"splitscreen: open task list check - list scale {list.localScale.x:0.###}, holder scale {holder?.localScale.x:0.###}, drawn at {list.lossyScale.x:0.###} of the screen canvas (list size {list.rect.size.x:0}x{list.rect.size.y:0})");
			}
			catch
			{
			}
		}
		try
		{
			PwsScreenManager manager = PwsScreenManager.Instance;
			if ((object)manager != null && !(manager == null))
			{
				if (Patches.VrActive || (horizontalNow && !Wanted))
				{
					horizontalNow = false;
					Restore();
					manager.SetViewportLayout(lastCount, lastMode);
				}
				else
				{
					Fit(manager);
				}
			}
		}
		catch
		{
		}
	}
}
