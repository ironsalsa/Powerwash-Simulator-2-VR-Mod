using System;
using System.Collections.Generic;
using Il2CppFuturLab.PW2;
using Il2CppFuturLab.PW2.UI.Buttons.ContextButtons;
using Il2CppFuturLab.PW2.UI.Widgets;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class HubPlacement
{
	private sealed class Borrowed
	{
		internal RectTransform? Node;

		internal Transform? Parent;

		internal int Sibling;

		internal Vector3 Position;

		internal Vector3 Scale;

		internal Quaternion Rotation;

		internal Vector2 AnchorMin;

		internal Vector2 AnchorMax;

		internal Vector2 Pivot;

		internal Vector2 Anchored;
	}

	private readonly MelonLogger.Instance log;

	private float nextToggle;

	private float nextHeldCheck;

	private bool holdingCached;

	private bool heldInNoClipboard;

	private int logs;

	private readonly Borrowed limit = new Borrowed();

	private float nextWidgetSearch;

	private float nextFit;

	private GameObject? button;

	private RectTransform? buttonRect;

	private Image? buttonBack;

	private Sprite? icon;

	private bool iconSearched;

	private bool hovered;

	private static readonly Color ButtonColor = new Color(0.1f, 0.18f, 0.3f, 0.95f);

	private static readonly Color ButtonHover = new Color(0.2f, 0.45f, 0.75f, 1f);

	private bool onBoard;

	internal static bool NoClipboard { get; private set; }

	internal HubPlacement(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(GameState state, GameInput input, Clipboard clipboard)
	{
		string name = state.StateName;
		bool storageOpen = state.InFurnitureStorage;
		bool num = state.InHub | storageOpen;
		bool placing = state.InPlacement;
		PwsPlayerInput gameInput = state.Input;
		if (!num)
		{
			if (NoClipboard)
			{
				End("left the hub");
			}
			GiveBack();
			return;
		}
		if (Time.unscaledTime >= nextHeldCheck)
		{
			nextHeldCheck = Time.unscaledTime + 0.1f;
			holdingCached = HeldItem(state);
		}
		bool holding = holdingCached;
		if (NoClipboard && !storageOpen)
		{
			if (holding)
			{
				heldInNoClipboard = true;
			}
			else if (heldInNoClipboard)
			{
				End("item placed");
			}
		}
		bool want = (Clipboard.Held && state.Mode == UiMode.Gameplay) || NoClipboard;
		if ((object)gameInput != null && Time.unscaledTime >= nextToggle && !storageOpen)
		{
			if (want && !placing && state.InHub && name.Contains("HubGameplay", StringComparison.Ordinal))
			{
				nextToggle = Time.unscaledTime + 1f;
				gameInput.InvokeHeldFurnitureInventoryButton();
				Note("placement mode asked for (clipboard out)");
			}
			else if ((!want & placing) && !holding)
			{
				nextToggle = Time.unscaledTime + 1f;
				gameInput.InvokeHeldFurnitureInventoryButton();
				Note("placement mode left");
			}
		}
		if (Clipboard.Held & placing)
		{
			Borrow(state);
			bool over = Pointed(buttonRect);
			if (over != hovered && (object)buttonBack != null && buttonBack != null)
			{
				hovered = over;
				buttonBack.color = (over ? ButtonHover : ButtonColor);
			}
			if ((input.FreeTrigger.Pressed & over) && (object)gameInput != null)
			{
				gameInput.InvokeToggleFurnitureInventory();
				NoClipboard = true;
				heldInNoClipboard = false;
				GiveBack();
				clipboard.PutAway();
				Note("furniture storage opened from the clipboard; No Clipboard Mode on");
			}
		}
		else
		{
			GiveBack();
		}
	}

	internal static bool PauseStores(PwsPlayerInput? input, bool holding)
	{
		if (!NoClipboard)
		{
			return false;
		}
		try
		{
			if (holding)
			{
				input?.InvokeItemInteraction(ItemInteraction.Remove);
			}
		}
		catch
		{
		}
		NoClipboard = false;
		return true;
	}

	private void End(string why)
	{
		NoClipboard = false;
		heldInNoClipboard = false;
		Note("No Clipboard Mode off (" + why + ")");
	}

	private void Note(string message)
	{
		if (logs++ < 60)
		{
			log.Msg("placement: " + message);
		}
	}

	private static bool HeldItem(GameState state)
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

	private static bool Pointed(RectTransform? node)
	{
		if ((object)node == null || node == null || !Patches.AimValid || !node.gameObject.activeInHierarchy)
		{
			return false;
		}
		Vector3 direction = Patches.AimRotation * Vector3.forward;
		Plane plane = new Plane(node.forward, node.position);
		Ray ray = new Ray(Patches.AimPosition, direction);
		if (!plane.Raycast(ray, out var distance) || distance > 3f)
		{
			return false;
		}
		Vector3 local = node.InverseTransformPoint(ray.GetPoint(distance));
		return node.rect.Contains(new Vector2(local.x, local.y));
	}

	private void Borrow(GameState state)
	{
		onBoard = true;
		Canvas board = Clipboard.Canvas;
		if ((object)board != null && !(board == null))
		{
			if (((object)limit.Node == null || limit.Node == null) && Time.unscaledTime >= nextWidgetSearch)
			{
				nextWidgetSearch = Time.unscaledTime + 2f;
				Find<FurnitureInventoryLimitWidget>(limit);
			}
			Put(limit, board.transform, new Vector2(0f, 1f), new Vector2(50f, -70f), 120f);
			if (Time.unscaledTime >= nextFit)
			{
				nextFit = Time.unscaledTime + 1f;
				Fit(limit.Node, board.transform.TryCast<RectTransform>());
			}
			Button(state, board.transform);
		}
	}

	private void Button(GameState state, Transform board)
	{
		if ((object)button == null || button == null)
		{
			if (!iconSearched)
			{
				iconSearched = true;
				icon = StorageIcon();
			}
			button = new GameObject("PowerWashVR Furniture Storage");
			button.layer = Props.UiLayer;
			buttonRect = button.AddComponent<RectTransform>();
			buttonRect.SetParent(board, worldPositionStays: false);
			RectTransform? rectTransform = buttonRect;
			RectTransform? rectTransform2 = buttonRect;
			Vector2 vector = (buttonRect.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			buttonRect.sizeDelta = new Vector2(300f, 300f);
			Canvas canvas = button.AddComponent<Canvas>();
			canvas.overrideSorting = true;
			canvas.sortingOrder = 200;
			buttonBack = button.AddComponent<Image>();
			buttonBack.color = ButtonColor;
			buttonBack.raycastTarget = false;
			hovered = false;
			GameObject gameObject = new GameObject("Icon")
			{
				layer = Props.UiLayer
			};
			RectTransform rectTransform3 = gameObject.AddComponent<RectTransform>();
			rectTransform3.SetParent(buttonRect, worldPositionStays: false);
			vector = (rectTransform3.pivot = new Vector2(0.5f, 0.5f));
			anchorMin = (rectTransform3.anchorMax = vector);
			rectTransform3.anchorMin = anchorMin;
			rectTransform3.anchoredPosition = new Vector2(0f, 30f);
			rectTransform3.sizeDelta = new Vector2(170f, 170f);
			Image image = gameObject.AddComponent<Image>();
			image.raycastTarget = false;
			if ((object)icon != null && icon != null)
			{
				image.sprite = icon;
				image.preserveAspect = true;
				image.color = Color.white;
			}
			else
			{
				image.enabled = false;
			}
			GameObject gameObject2 = new GameObject("Label")
			{
				layer = Props.UiLayer
			};
			RectTransform rectTransform4 = gameObject2.AddComponent<RectTransform>();
			rectTransform4.SetParent(buttonRect, worldPositionStays: false);
			rectTransform4.anchorMin = new Vector2(0f, 0f);
			rectTransform4.anchorMax = new Vector2(1f, 0f);
			rectTransform4.pivot = new Vector2(0.5f, 0f);
			rectTransform4.anchoredPosition = new Vector2(0f, 14f);
			rectTransform4.sizeDelta = new Vector2(-20f, 80f);
			TextMeshProUGUI text = gameObject2.AddComponent<TextMeshProUGUI>();
			TMP_FontAsset font = Props.Font();
			if ((object)font != null)
			{
				text.font = font;
			}
			text.text = (((object)icon == null || icon == null) ? "Furniture\nStorage" : "Furniture Storage");
			text.fontSize = (((object)icon == null || icon == null) ? 48f : 30f);
			text.alignment = TextAlignmentOptions.Center;
			text.color = Color.white;
			text.raycastTarget = false;
			Note("storage button built on the clipboard (icon " + (((object)icon == null || icon == null) ? "not found" : ("\"" + icon.name + "\"")) + ")");
		}
		if ((object)button.transform.parent == null || button.transform.parent.Pointer != board.Pointer)
		{
			button.transform.SetParent(board, worldPositionStays: false);
		}
		if (!button.activeSelf)
		{
			button.SetActive(value: true);
		}
	}

	private Sprite? StorageIcon()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> found = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<FurnitureInventoryIndicatorWidget>());
			FurnitureInventoryIndicatorWidget widget = ((found == null || found.Length == 0) ? null : found[0]?.TryCast<FurnitureInventoryIndicatorWidget>());
			if ((object)widget == null)
			{
				return null;
			}
			Sprite best = null;
			int bestScore = int.MinValue;
			List<string> seen = new List<string>();
			foreach (Image image in widget.GetComponentsInChildren<Image>(includeInactive: true))
			{
				Sprite sprite = image.sprite;
				if ((object)sprite == null || sprite == null)
				{
					continue;
				}
				Rect rect = image.rectTransform.rect;
				string spriteName = sprite.name ?? "";
				string nodeName = image.name ?? "";
				if (seen.Count < 24)
				{
					seen.Add($"{nodeName}[{spriteName}] {rect.width:0}x{rect.height:0}");
				}
				if ((object)image.GetComponentInParent<ContextButton>(includeInactive: true) == null && !(rect.width < 32f) && !(rect.width > 700f) && !(rect.height > 700f))
				{
					string both = (nodeName + " " + spriteName).ToLowerInvariant();
					int score = 0;
					if (both.Contains("icon"))
					{
						score += 4;
					}
					if (both.Contains("furniture") || both.Contains("inventory") || both.Contains("storage") || both.Contains("box"))
					{
						score += 3;
					}
					if (both.Contains("bg") || both.Contains("background") || both.Contains("glow") || both.Contains("shadow") || both.Contains("frame") || both.Contains("outline") || both.Contains("fill") || both.Contains("radial"))
					{
						score -= 5;
					}
					if (score > bestScore)
					{
						bestScore = score;
						best = sprite;
					}
				}
			}
			Note("storage widget pictures: " + string.Join("; ", seen));
			return best;
		}
		catch (Exception ex)
		{
			Note("storage icon not found (" + ex.GetType().Name + ")");
			return null;
		}
	}

	private static void Fit(RectTransform? node, RectTransform? board)
	{
		if ((object)node == null || node == null || (object)board == null || board == null)
		{
			return;
		}
		Vector3[] corners = new Vector3[4];
		Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
		Vector2 max = new Vector2(float.MinValue, float.MinValue);
		foreach (RectTransform part in node.GetComponentsInChildren<RectTransform>(includeInactive: false))
		{
			if (!(part.rect.width <= 0f) && !(part.rect.width > 3000f))
			{
				part.GetWorldCorners(corners);
				Vector3[] array = corners;
				foreach (Vector3 corner in array)
				{
					Vector2 local = board.InverseTransformPoint(corner);
					min = Vector2.Min(min, local);
					max = Vector2.Max(max, local);
				}
			}
		}
		if (!(min.x > max.x))
		{
			Rect area = board.rect;
			Vector2 shift = Vector2.zero;
			if (min.x < area.xMin + 20f)
			{
				shift.x = area.xMin + 20f - min.x;
			}
			else if (max.x > area.xMax - 20f)
			{
				shift.x = area.xMax - 20f - max.x;
			}
			if (max.y > area.yMax - 20f)
			{
				shift.y = area.yMax - 20f - max.y;
			}
			else if (min.y < area.yMin + 20f)
			{
				shift.y = area.yMin + 20f - min.y;
			}
			if (shift.sqrMagnitude > 1f)
			{
				node.anchoredPosition += shift;
			}
		}
	}

	private void Find<T>(Borrowed slot) where T : Component
	{
		if ((object)slot.Node != null && slot.Node != null)
		{
			return;
		}
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> found = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<T>());
			if (found != null && found.Length != 0)
			{
				UnityEngine.Object obj = found[0];
				RectTransform rect = (((object)obj != null) ? obj.TryCast<T>() : null)?.transform.TryCast<RectTransform>();
				if ((object)rect != null)
				{
					slot.Node = rect;
					slot.Parent = rect.parent;
					slot.Sibling = rect.GetSiblingIndex();
					rect.GetLocalPositionAndRotation(out slot.Position, out slot.Rotation);
					slot.Scale = rect.localScale;
					slot.AnchorMin = rect.anchorMin;
					slot.AnchorMax = rect.anchorMax;
					slot.Pivot = rect.pivot;
					slot.Anchored = rect.anchoredPosition;
					Note($"\"{rect.name}\" ({rect.rect.width:0}x{rect.rect.height:0}) put on the clipboard");
				}
			}
		}
		catch (Exception ex)
		{
			Note(typeof(T).Name + " not found (" + ex.GetType().Name + ")");
		}
	}

	private static void Put(Borrowed slot, Transform board, Vector2 anchor, Vector2 offset, float width)
	{
		RectTransform node = slot.Node;
		if ((object)node != null && !(node == null))
		{
			if ((object)node.parent == null || node.parent.Pointer != board.Pointer)
			{
				node.SetParent(board, worldPositionStays: false);
			}
			Vector2 anchorMin = (node.anchorMax = anchor);
			node.anchorMin = anchorMin;
			node.pivot = new Vector2(anchor.x, anchor.y);
			node.anchoredPosition = offset;
			node.localRotation = Quaternion.identity;
			float size = Mathf.Max(1f, node.rect.width);
			float scale = width / size;
			if (Mathf.Abs(node.localScale.x - scale) > 0.0001f)
			{
				node.localScale = new Vector3(scale, scale, scale);
			}
		}
	}

	private void GiveBack()
	{
		if (onBoard)
		{
			onBoard = false;
			if ((object)button != null && button != null && button.activeSelf)
			{
				button.SetActive(value: false);
			}
			Borrowed slot = limit;
			RectTransform node = slot.Node;
			if ((object)node == null || node == null || (object)slot.Parent == null || slot.Parent == null)
			{
				slot.Node = null;
			}
			else if ((object)node.parent == null || node.parent.Pointer != slot.Parent.Pointer)
			{
				node.SetParent(slot.Parent, worldPositionStays: false);
				node.SetSiblingIndex(slot.Sibling);
				node.anchorMin = slot.AnchorMin;
				node.anchorMax = slot.AnchorMax;
				node.pivot = slot.Pivot;
				node.anchoredPosition = slot.Anchored;
				node.localRotation = slot.Rotation;
				node.localScale = slot.Scale;
			}
		}
	}
}
