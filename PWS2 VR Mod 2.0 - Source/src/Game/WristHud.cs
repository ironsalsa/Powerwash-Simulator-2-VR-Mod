using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.TexturePainter;
using Il2CppFuturLab.PW2.UI.Widgets.HUD;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using Il2CppTMPro;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class WristHud
{
	private sealed class Moved
	{
		internal RectTransform? Widget;

		internal Transform? OriginalParent;

		internal string Kind = "";
	}

	private const float PixelsPerMetre = 3400f;

	private float wristScale = 1f;

	private const float ItemWidth = 460f;

	private const float ItemScale = 0.5f;

	private const float ItemShift = 0.03f;

	private bool leftHanded;

	private readonly MelonLogger.Instance log;

	private GameObject? root;

	private Transform? rootTransform;

	private float nextSearch;

	private Canvas? rootCanvas;

	private System.IntPtr canvasCamera;

	private readonly Moved progress = new Moved
	{
		Kind = "job progress"
	};

	private readonly Moved tasks = new Moved
	{
		Kind = "remaining tasks"
	};

	private readonly Moved item = new Moved
	{
		Kind = "pointed-at item"
	};

	private bool hub;

	private bool hubApplied = true;

	private bool washingFurniture;

	private float nextFurnitureCheck;

	private bool tapArmed = true;

	private Vector3 panelPosition;

	private Quaternion panelRotation = Quaternion.identity;

	private bool visible;

	private readonly System.Collections.Generic.HashSet<System.IntPtr> onTop = new System.Collections.Generic.HashSet<System.IntPtr>();

	private readonly System.Collections.Generic.Dictionary<System.IntPtr, Material> overMaterials = new System.Collections.Generic.Dictionary<System.IntPtr, Material>();

	private static readonly int ZTestId = Shader.PropertyToID("unity_GUIZTestMode");

	private static readonly int TmpZTestId = Shader.PropertyToID("_ZTestMode");

	private bool onTopLogged;

	internal static bool TaskListOpen { get; private set; }

	internal static bool TaskPanelValid { get; private set; }

	internal static Vector3 TaskPanelPosition { get; private set; }

	internal static Quaternion TaskPanelRotation { get; private set; } = Quaternion.identity;

	private bool DirtyFurnitureOut()
	{
		try
		{
			System.IntPtr pointer = GameState.StatePointer;
			if (pointer == System.IntPtr.Zero)
			{
				return false;
			}
			HubGameplayStateBase hubState = new Il2CppSystem.Object(pointer).TryCast<HubGameplayStateBase>();
			WashableFurniture furniture = hubState?.m_washableFurniture;
			bool dirty = (object)furniture != null && furniture != null && !furniture.IsClean;
			if (dirty != washingFurniture)
			{
				log.Msg("wrist: furniture " + (dirty ? "to clean - progress shown" : "clean or gone - progress hidden"));
			}
			if (dirty && hubState != null && (object)furniture != null)
			{
				FurniturePlacementHubGameplayState? furniturePlacementHubGameplayState = hubState.TryCast<FurniturePlacementHubGameplayState>();
				Il2CppSystem.Collections.Generic.List<FurnitureWashTarget> targets = furniture.m_furnitureWashTargets;
				if (furniturePlacementHubGameplayState != null && targets != null)
				{
					float value = WashTarget.GetTotalCleanProgress(new Il2CppSystem.Collections.Generic.IReadOnlyList<WashTarget>(targets.Pointer));
					if (value != hubState.m_previousDirtyWashableProgress)
					{
						hubState.ShowTotalWashingProgress(value, animate: true);
						hubState.m_previousDirtyWashableProgress = value;
					}
				}
			}
			return dirty;
		}
		catch
		{
			return false;
		}
	}

	internal WristHud(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig, GameState state, Controllers controllers, Settings settings)
	{
		TaskListOpen = string.Equals(state.StateName, "TaskListState", System.StringComparison.Ordinal) && rig.IsPlayer;
		bool playing = (state.Mode == UiMode.Gameplay || TaskListOpen) && rig.IsPlayer && (object)rig.Camera != null;
		if (playing && Time.unscaledTime >= nextSearch)
		{
			nextSearch = Time.unscaledTime + 1f;
			Keep(progress, Il2CppType.Of<JobProgressWidget>(), 0);
			Keep(item, Il2CppType.Of<ItemProgressWidget>(), 2);
			Keep(tasks, Il2CppType.Of<RemainingTasksWidget>(), 1);
			Moved[] array = new Moved[3] { progress, item, tasks };
			foreach (Moved moved in array)
			{
				if (Alive(moved))
				{
					OnTop(moved.Widget);
				}
			}
		}
		bool inHub = state.InHub;
		if (inHub && Time.unscaledTime >= nextFurnitureCheck)
		{
			nextFurnitureCheck = Time.unscaledTime + (washingFurniture ? 0.25f : 0.5f);
			washingFurniture = DirtyFurnitureOut();
		}
		else if (!inHub && washingFurniture)
		{
			washingFurniture = false;
		}
		hub = inHub && !washingFurniture;
		if (hub != hubApplied)
		{
			hubApplied = hub;
			Restack();
		}
		visible = playing && (Alive(progress) || Alive(tasks) || Alive(item));
		if (visible)
		{
			Place(rig, controllers, settings);
		}
		else if ((object)rootTransform != null && rootTransform != null)
		{
			rootTransform.localScale = Vector3.zero;
		}
		if (!visible)
		{
			TaskPanelValid = false;
		}
	}

	private void Tap(PlayerRig rig, GameState state, Controllers controllers, Settings settings)
	{
		ref HandInput tapper = ref settings.LeftHanded ? ref controllers.Left : ref controllers.Right;
		if (!tapper.Tracked)
		{
			return;
		}
		Quaternion toWorld = rig.TrackingToWorldRotation;
		float distance = (rig.TrackingToWorldPosition + toWorld * (tapper.GripPosition + tapper.GripRotation * new Vector3(0f, -0.01f, 0.05f)) - panelPosition).magnitude;
		if (!tapArmed)
		{
			tapArmed = distance > 0.13f;
		}
		else
		{
			if (distance > 0.07f)
			{
				return;
			}
			tapArmed = false;
			try
			{
				if (TaskListOpen)
				{
					UIAction<bool> action = state.Viewport?.PlayerUIInput?.TaskListToggleAction;
					Il2CppSystem.Action pressed = action?.Pressed;
					if ((object)pressed != null)
					{
						pressed.Invoke();
						action.Released?.Invoke();
					}
					else
					{
						state.Input?.InvokeToggleTaskList();
					}
				}
				else
				{
					PwsPlayerInput input = state.Input;
					if ((object)input == null)
					{
						return;
					}
					input.InvokeToggleTaskList();
				}
				log.Msg("wrist: task list " + (TaskListOpen ? "closed" : "opened") + " by a tap");
			}
			catch (System.Exception ex)
			{
				log.Msg("wrist: task list not toggled (" + ex.GetType().Name + ")");
			}
		}
	}

	private Material Over(Material source)
	{
		if (overMaterials.TryGetValue(source.Pointer, out Material known) && known != null)
		{
			return known;
		}
		Material copy = new Material(source)
		{
			name = source.name + " (over hand)"
		};
		if (copy.HasProperty(ZTestId))
		{
			copy.SetInt(ZTestId, 8);
		}
		if (copy.HasProperty(TmpZTestId))
		{
			copy.SetFloat(TmpZTestId, 8f);
		}
		copy.renderQueue = 4000;
		overMaterials[source.Pointer] = copy;
		overMaterials[copy.Pointer] = copy;
		return copy;
	}

	private void OnTop(RectTransform widget)
	{
		try
		{
			int count = 0;
			Il2CppArrayBase<Graphic> graphics = widget.GetComponentsInChildren<Graphic>(includeInactive: true);
			int index = 0;
			while (graphics != null && index < graphics.Length)
			{
				Graphic graphic = graphics[index];
				if ((object)graphic != null && !(graphic == null))
				{
					TMP_Text text = graphic.TryCast<TMP_Text>();
					if ((object)text != null)
					{
						Material shared = text.fontSharedMaterial;
						if ((object)shared != null && shared != null && (!overMaterials.TryGetValue(shared.Pointer, out Material mine) || !(mine.Pointer == shared.Pointer)))
						{
							text.fontSharedMaterial = Over(shared);
							count++;
						}
					}
					else if (onTop.Add(graphic.Pointer))
					{
						Material material = graphic.material;
						if ((object)material == null || material == null)
						{
							material = Graphic.defaultGraphicMaterial;
						}
						graphic.material = Over(material);
						count++;
					}
				}
				index++;
			}
			if (count <= 0 || onTopLogged)
			{
				return;
			}
			onTopLogged = true;
			string sample = "";
			int index2 = 0;
			while (graphics != null && index2 < graphics.Length && sample.Length == 0)
			{
				Material rendering = graphics[index2]?.materialForRendering;
				if ((object)rendering != null && rendering != null)
				{
					sample = $"; e.g. \"{rendering.name}\" queue {rendering.renderQueue}, depth test {(rendering.HasProperty(ZTestId) ? rendering.GetInt(ZTestId).ToString() : "n/a")}";
				}
				index2++;
			}
			log.Msg($"wrist: {count} part(s) drawn over the hand{sample}");
		}
		catch (System.Exception ex)
		{
			if (!onTopLogged)
			{
				onTopLogged = true;
				log.Msg("wrist: not drawn over the hand (" + ex.GetType().Name + ")");
			}
		}
	}

	internal void Reapply(PlayerRig rig, Controllers controllers, Settings settings)
	{
		if (visible)
		{
			Place(rig, controllers, settings);
		}
	}

	private static bool Alive(Moved moved)
	{
		if ((object)moved.Widget != null)
		{
			return moved.Widget != null;
		}
		return false;
	}

	private void Keep(Moved moved, Il2CppSystem.Type type, int slot)
	{
		if (Alive(moved) && ((object)moved.OriginalParent == null || moved.OriginalParent == null))
		{
			UnityEngine.Object.Destroy(moved.Widget.gameObject);
			moved.Widget = null;
		}
		if (Alive(moved))
		{
			return;
		}
		Il2CppReferenceArray<UnityEngine.Object> found = UnityEngine.Object.FindObjectsOfType(type);
		if (found == null || found.Length == 0)
		{
			return;
		}
		for (int index = 0; index < found.Length; index++)
		{
			Component component = found[index]?.TryCast<Component>();
			if ((object)component != null && !(component == null))
			{
				RectTransform rect = component.transform.TryCast<RectTransform>();
				if ((object)rect != null && ((object)root == null || !rect.IsChildOf(root.transform)))
				{
					Adopt(moved, rect, slot);
					break;
				}
			}
		}
	}

	private void Adopt(Moved moved, RectTransform widget, int slot)
	{
		EnsureRoot();
		moved.OriginalParent = widget.parent;
		Vector2 size = widget.rect.size;
		if (size.x < 1f || size.y < 1f)
		{
			size = new Vector2(420f, 160f);
		}
		widget.SetParent(rootTransform, worldPositionStays: false);
		Vector2 anchorMin = (widget.anchorMax = new Vector2(0.5f, 0.5f));
		widget.anchorMin = anchorMin;
		widget.pivot = new Vector2(0.5f, 1f);
		widget.sizeDelta = size;
		widget.localScale = Vector3.one;
		widget.localRotation = Quaternion.identity;
		widget.anchoredPosition3D = Vector3.zero;
		moved.Widget = widget;
		Restack();
		log.Msg($"wrist: {moved.Kind} widget moved to the wrist ({size.x:0}x{size.y:0}), from \"{Path(moved.OriginalParent)}\"");
	}

	private void Restack()
	{
		System.Collections.Generic.List<(RectTransform, float)> items = new System.Collections.Generic.List<(RectTransform, float)>();
		Moved[] array = new Moved[2] { progress, item };
		foreach (Moved hidden in array)
		{
			if (Alive(hidden) && hub)
			{
				hidden.Widget.localScale = Vector3.zero;
			}
		}
		if (Alive(progress) && !hub)
		{
			items.Add((progress.Widget, 1f));
		}
		if (Alive(item) && !hub)
		{
			RectTransform bar = item.Widget;
			if (Mathf.Abs(bar.sizeDelta.x - 460f) > 1f)
			{
				bar.sizeDelta = new Vector2(460f, bar.sizeDelta.y);
			}
			items.Add((bar, 0.5f));
		}
		if (Alive(tasks))
		{
			items.Add((tasks.Widget, 0.45f));
		}
		float total = 0f;
		foreach (var item in items)
		{
			RectTransform widget = item.Item1;
			float scale = item.Item2;
			total += widget.rect.height * scale + 10f;
		}
		float y = total * 0.5f;
		foreach (var item2 in items)
		{
			RectTransform widget2 = item2.Item1;
			float scale2 = item2.Item2;
			widget2.localScale = new Vector3(scale2, scale2, 1f);
			float x = (((object)this.item.Widget != null && widget2.Pointer == this.item.Widget.Pointer) ? ((leftHanded ? 1f : (-1f)) * 0.03f * 3400f / wristScale) : 0f);
			widget2.anchoredPosition3D = new Vector3(x, y, 0f);
			y -= widget2.rect.height * scale2 + 10f;
		}
	}

	private void EnsureRoot()
	{
		if ((object)root == null || !(root != null))
		{
			root = new GameObject("PowerWashVR Wrist");
			root.layer = Props.UiLayer;
			UnityEngine.Object.DontDestroyOnLoad(root);
			Canvas canvas = (rootCanvas = root.AddComponent<Canvas>());
			canvasCamera = System.IntPtr.Zero;
			canvas.renderMode = RenderMode.WorldSpace;
			canvas.sortingOrder = 10;
			RectTransform component = root.GetComponent<RectTransform>();
			component.sizeDelta = new Vector2(600f, 600f);
			component.pivot = new Vector2(0.5f, 0.5f);
			rootTransform = root.transform;
		}
	}

	private void Place(PlayerRig rig, Controllers controllers, Settings settings)
	{
		if ((object)rootTransform == null || !rig.HasPose)
		{
			return;
		}
		ref HandInput free = ref settings.LeftHanded ? ref controllers.Right : ref controllers.Left;
		if (!free.Tracked)
		{
			return;
		}
		Camera camera = rig.Camera;
		if ((object)camera != null && (object)rootCanvas != null && camera.Pointer != canvasCamera)
		{
			rootCanvas.worldCamera = camera;
			canvasCamera = camera.Pointer;
		}
		float side = (settings.LeftHanded ? (-1f) : 1f);
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Quaternion gripRotation = toWorld * free.GripRotation;
		Vector3 position = rig.TrackingToWorldPosition + toWorld * free.GripPosition + gripRotation * new Vector3(-0.04f * side, 0f, -0.15f);
		Quaternion rotation = gripRotation * Quaternion.Euler(0f, 90f * side, 0f) * Quaternion.Euler(-15f, 0f, 0f) * Quaternion.Euler(0f, 0f, 180f);
		rootTransform.SetPositionAndRotation(position, rotation);
		panelPosition = position;
		panelRotation = rotation;
		TaskPanelPosition = position + rotation * new Vector3(0f, -0.17f, 0f);
		TaskPanelRotation = rotation;
		TaskPanelValid = true;
		if ((Mathf.Abs(settings.WristScale - wristScale) > 0.001f && settings.WristScale > 0.01f) || settings.LeftHanded != leftHanded)
		{
			if (settings.WristScale > 0.01f)
			{
				wristScale = settings.WristScale;
			}
			leftHanded = settings.LeftHanded;
			Restack();
		}
		float scale = settings.WristScale / 3400f;
		rootTransform.localScale = new Vector3(scale, scale, scale);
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
}
