using System;
using Il2CppFuturLab.PW2.TexturePainter;
using Il2CppFuturLab.PW2.UI.Widgets.HUD;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class TaskMarker
{
	private readonly MelonLogger.Instance log;

	private TaskFinderWidget? widget;

	private float nextSearch;

	private GameObject? root;

	private Transform? rootTransform;

	private Image? image;

	private IntPtr targetFor;

	private IntPtr spriteFor;

	private Vector3 targetCentre;

	private bool shown;

	private int logs;

	internal TaskMarker(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Update(PlayerRig rig, GameState state)
	{
		Transform target = Target(state);
		if ((object)target == null || (object)rig.CameraTransform == null)
		{
			Show(show: false);
			return;
		}
		if (target.Pointer != targetFor)
		{
			targetFor = target.Pointer;
			targetCentre = Centre(target);
			if (logs++ < 10)
			{
				log.Msg("task marker: on \"" + target.name + "\"");
			}
		}
		Ensure();
		Sprite();
		Show(show: true);
		Face(rig);
	}

	internal void Reapply(PlayerRig rig)
	{
		if (shown)
		{
			Face(rig);
		}
	}

	private Transform? Target(GameState state)
	{
		if (state.Mode != UiMode.Gameplay)
		{
			return null;
		}
		try
		{
			if (((object)widget == null || widget == null) && Time.unscaledTime >= nextSearch)
			{
				nextSearch = Time.unscaledTime + 1f;
				widget = UnityEngine.Object.FindObjectOfType<TaskFinderWidget>();
			}
			if ((object)widget == null || widget == null)
			{
				return null;
			}
			CanvasGroup group = widget.m_canvasGroup;
			if ((object)group != null && group != null && group.alpha < 0.01f)
			{
				return null;
			}
			TaskFinderMarker marker = widget.m_marker;
			WashTarget washTarget = (((object)marker == null || marker == null) ? null : marker.m_target);
			if ((object)washTarget == null || washTarget == null || !washTarget.gameObject.activeInHierarchy)
			{
				return null;
			}
			return washTarget.transform;
		}
		catch
		{
			return null;
		}
	}

	private static Vector3 Centre(Transform target)
	{
		try
		{
			Il2CppArrayBase<Renderer> renderers = target.GetComponentsInChildren<Renderer>(includeInactive: false);
			bool any = false;
			Bounds bounds = default;
			int index = 0;
			while (renderers != null && index < renderers.Length)
			{
				Renderer renderer = renderers[index];
				if ((object)renderer != null && !(renderer == null) && renderer.enabled)
				{
					if (!any)
					{
						bounds = renderer.bounds;
						any = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
				index++;
			}
			if (any)
			{
				return bounds.center;
			}
		}
		catch
		{
		}
		return target.position;
	}

	private void Ensure()
	{
		if ((object)root == null || !(root != null))
		{
			root = new GameObject("PowerWashVR Task Marker");
			root.layer = Props.UiLayer;
			UnityEngine.Object.DontDestroyOnLoad(root);
			Canvas canvas = root.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.WorldSpace;
			canvas.sortingOrder = 20;
			root.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 100f);
			rootTransform = root.transform;
			GameObject icon = new GameObject("Icon");
			icon.layer = Props.UiLayer;
			icon.transform.SetParent(rootTransform, worldPositionStays: false);
			image = icon.AddComponent<Image>();
			image.raycastTarget = false;
			image.preserveAspect = true;
			image.color = new Color(1f, 0.55f, 0.1f, 1f);
			icon.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 100f);
			try
			{
				Material material = new Material(Graphic.defaultGraphicMaterial);
				material.SetInt("unity_GUIZTestMode", 8);
				image.material = material;
			}
			catch
			{
			}
			root.SetActive(value: false);
		}
	}

	private void Sprite()
	{
		try
		{
			Image source = widget?.m_marker?.m_markerIcon;
			Sprite sprite = (((object)source == null || source == null) ? null : source.sprite);
			if ((object)image != null && (object)sprite != null && !(sprite == null) && !(sprite.Pointer == spriteFor))
			{
				spriteFor = sprite.Pointer;
				image.sprite = sprite;
				image.color = ((source.color.a > 0.01f) ? new Color(source.color.r, source.color.g, source.color.b, 1f) : Color.white);
			}
		}
		catch
		{
		}
	}

	private void Face(PlayerRig rig)
	{
		Transform head = rig.CameraTransform;
		if ((object)rootTransform != null && (object)head != null)
		{
			Vector3 position = targetCentre;
			Vector3 toHead = head.position - position;
			float size = Mathf.Max(0.3f, toHead.magnitude) * 0.055f;
			rootTransform.SetPositionAndRotation(position, Quaternion.LookRotation(-toHead.normalized, Vector3.up));
			rootTransform.localScale = Vector3.one * (size / 100f);
		}
	}

	private void Show(bool show)
	{
		if (show != shown)
		{
			shown = show;
			if ((object)root != null && root != null)
			{
				root.SetActive(show);
			}
			if (!show)
			{
				targetFor = IntPtr.Zero;
			}
		}
	}
}
