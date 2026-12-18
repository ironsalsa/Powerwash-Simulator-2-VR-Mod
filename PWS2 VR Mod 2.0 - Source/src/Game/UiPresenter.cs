using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppFuturLab;
using Il2CppFuturLab.PW2.UI;
using Il2CppFuturLab.PW2.UI.RadialMenu;
using Il2CppFuturLab.PW2.UI.Widgets.HUD;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal sealed class UiPresenter
{
	private const float ReferenceWidth = 1920f;

	private const float ReferenceHeight = 1080f;

	private const int ZTestAlways = 8;

	private readonly MelonLogger.Instance log;

	private Canvas? root;

	private System.IntPtr convertedRoot;

	private System.IntPtr appliedCamera;

	private bool shown;

	private float nextSearch;

	private float nextCheck;

	private float nextDepthWalk;

	private float turnedAwaySince = -1f;

	private Vector3 menuPosition;

	private Quaternion menuRotation = Quaternion.identity;

	private readonly System.Collections.Generic.HashSet<System.IntPtr> depthTouched = new System.Collections.Generic.HashSet<System.IntPtr>();

	private readonly List<Canvas> others = new List<Canvas>();

	private readonly List<GraphicRaycaster?> otherRaycasters = new List<GraphicRaycaster>();

	private GraphicRaycaster? rootRaycaster;

	private static readonly string[] ZTestProperties = new string[3] { "unity_GUIZTestMode", "_ZTestMode", "_ZTest" };

	private string? classifiedState;

	private bool stSplash;

	private bool stLoading;

	private bool stVoid;

	private bool stJobComplete;

	private bool stPackSelection;

	private float panelWidth = 1920f;

	private float panelHeight = 1080f;

	private float nextSpinnerScan;

	private float firstArrivalAt = -1f;

	internal static readonly Color VoidBlue = new Color(13f / 255f, 26f / 255f, 49f / 255f, 1f);

	private Camera? voidCamera;

	private int voidMask;

	private CameraClearFlags voidClear;

	private Color voidColor;

	private bool voidLogged;

	private float nextTutorialHide;

	private Transform? tutorialToast;

	private float nextTutorialSearch;

	private readonly List<Transform> tutorialWidgets = new List<Transform>();

	private bool prebootHidden;

	private bool loadingNow;

	private int loadingScreens;

	private GameObject? spinner;

	private int layoutLogs;

	private float nextLayoutLog;

	private float packLogAt = -1f;

	private int packLogs;

	private bool needsPlacing = true;

	private bool wasLoading;

	private int placeLogs;

	private GameInput? input;

	private bool atHand;

	private bool seenGameplay;

	private bool taskList;

	private float menuWidth = 1.7f;

	private const float WheelPanelWidth = 0.475f;

	private readonly Dictionary<System.IntPtr, List<(Transform Node, Vector3 Scale)>> otherScales = new Dictionary<System.IntPtr, List<(Transform, Vector3)>>();

	private readonly List<(Transform Node, CanvasGroup? Group)> bannerWidgets = new List<(Transform, CanvasGroup)>();

	private float nextBannerPoll;

	private Transform[]? bannerShown;

	private float nextBannerSearch;

	private int bannerLogs;

	private float bannerSince = -1f;

	private float nextReticleCheck;

	private float nextOthersScan;

	private float nextPromptHide;

	private float nextWheelPromptHide;

	private bool wheelPromptsLogged;

	private readonly List<Transform> tooltips = new List<Transform>();

	private readonly System.Collections.Generic.HashSet<System.IntPtr> tooltipKnown = new System.Collections.Generic.HashSet<System.IntPtr>();

	private int tooltipHierarchy = -1;

	private System.IntPtr tooltipRoot;

	private float nextTooltipScan;

	private int tooltipLogs;

	private bool wheelTreeLogged;

	private int raycastersMuted;

	private float nextMute;

	private bool promptsLogged;

	private readonly List<Transform> hiddenBars = new List<Transform>();

	private readonly List<(Transform Node, Vector3 Scale)> isolated = new List<(Transform, Vector3)>();

	private System.IntPtr isolatedFor;

	private Il2CppArrayBase<Graphic>? pending;

	private int pendingIndex;

	internal Canvas? Root
	{
		get
		{
			if (!PlayerRig.Alive(root))
			{
				return null;
			}
			return root;
		}
	}

	internal GraphicRaycaster? RootRaycaster
	{
		get
		{
			if (!PlayerRig.Alive(rootRaycaster))
			{
				return null;
			}
			return rootRaycaster;
		}
	}

	internal bool Shown
	{
		get
		{
			if (shown)
			{
				return (object)Root != null;
			}
			return false;
		}
	}

	internal IReadOnlyList<Canvas> Others => others;

	internal IReadOnlyList<GraphicRaycaster?> OtherRaycasters => otherRaycasters;

	internal static bool VoidActive { get; private set; }

	internal UiPresenter(MelonLogger.Instance log)
	{
		this.log = log;
	}

	private void ClassifyState(string stateName)
	{
		if ((object)stateName != classifiedState)
		{
			classifiedState = stateName;
			stSplash = stateName.Contains("Splash", System.StringComparison.Ordinal);
			stLoading = stateName.Contains("Loading", System.StringComparison.Ordinal);
			stVoid = stLoading || stSplash || stateName.Contains("Quitting", System.StringComparison.Ordinal) || stateName.Contains("Connecting", System.StringComparison.Ordinal) || stateName.Contains("StartPlaying", System.StringComparison.Ordinal);
			stJobComplete = stateName.Contains("JobComplete", System.StringComparison.Ordinal);
			stPackSelection = stateName.Contains("JobPackSelection", System.StringComparison.Ordinal);
		}
	}

	internal void Update(PlayerRig rig, Settings settings, UiMode mode, GameInput input, string stateName)
	{
		ClassifyState(stateName);
		this.input = input;
		atHand = mode == UiMode.Radial && input.WheelAtHand != GameInput.Side.None;
		if (stateName.Length == 0 || stSplash)
		{
			_ = 1;
		}
		else if (stLoading)
		{
			_ = !seenGameplay;
		}
		else
			_ = 0;
		if (mode == UiMode.Gameplay)
		{
			seenGameplay = true;
		}
		menuWidth = settings.MenuWidth;
		taskList = Clipboard.Open;
		Camera camera = rig.Camera;
		if ((object)camera == null)
		{
			return;
		}
		float now = Time.unscaledTime;
		LoadingVoid(camera, stVoid || (mode == UiMode.Gameplay && !PlayerRig.FirstRecenterApplied && FirstArrival(now)));
		if (now >= nextTutorialHide)
		{
			nextTutorialHide = now + 2f;
			HideTutorials();
		}
		if ((loadingScreens == 0 || loadingNow) && loadingScreens <= 3)
		{
			if (now >= nextSpinnerScan)
			{
				nextSpinnerScan = now + 0.1f;
				HidePrebootSpinner();
			}
		}
		else if ((object)spinner != null && loadingScreens >= 3 && !loadingNow)
		{
			if (spinner != null)
			{
				spinner.SetActive(value: true);
			}
			spinner = null;
			log.Msg("ui: the boot loading ring (Preboot/Spinner) switched back on");
		}
		if ((object)Root == null && now >= nextSearch)
		{
			nextSearch = now + 2f;
			FindCanvases();
		}
		Canvas canvas = Root;
		if ((object)canvas == null)
		{
			if (now >= nextCheck)
			{
				nextCheck = now + 0.5f;
				ConvertOthers(camera, settings);
			}
			return;
		}
		if (now >= nextOthersScan)
		{
			nextOthersScan = now + ((mode == UiMode.Menu) ? 1f : 3f);
			RescanOthers();
		}
		if (now >= nextCheck)
		{
			nextCheck = now + 0.5f;
			if (canvas.renderMode != RenderMode.WorldSpace)
			{
				convertedRoot = System.IntPtr.Zero;
			}
			ConvertOthers(camera, settings);
			MuteRaycasters();
		}
		if (convertedRoot != canvas.Pointer || appliedCamera != camera.Pointer)
		{
			ConvertRoot(canvas, camera, settings);
			convertedRoot = canvas.Pointer;
			appliedCamera = camera.Pointer;
			shown = false;
			canvas.transform.localScale = Vector3.zero;
		}
		if (now >= nextReticleCheck)
		{
			nextReticleCheck = now + 10f;
			HideReticles(canvas);
		}
		Transform[] banner = ((mode == UiMode.Gameplay) ? JobBanner(now) : null);
		bool wantShown = mode != UiMode.Gameplay || banner != null;
		if (banner != null)
		{
			menuWidth = settings.MenuWidth;
		}
		if (wantShown != shown)
		{
			shown = wantShown;
			if (shown)
			{
				PlaceInFront(rig, settings);
				needsPlacing = !HeadReal(rig);
				float scale = menuWidth / panelWidth;
				canvas.transform.localScale = new Vector3(scale, scale, scale);
				nextDepthWalk = 0f;
			}
			else
			{
				canvas.transform.localScale = Vector3.zero;
			}
		}
		if (!shown)
		{
			nextWheelPromptHide = 0f;
			Isolate((Transform?)null, false);
			return;
		}
		if (banner != null)
		{
			Isolate(banner);
		}
		else
		{
			if (taskList)
			{
				ScrollRect list = Clipboard.List;
				if ((object)list != null && list != null)
				{
					Isolate(list.transform, toRoot: true);
					goto IL_0373;
				}
			}
			Isolate((mode == UiMode.Radial) ? input.WheelRoot : null);
		}
		goto IL_0373;
		IL_0373:
		if (mode == UiMode.Radial && now >= nextWheelPromptHide)
		{
			nextWheelPromptHide = now + 1f;
			HideWheelPrompts();
		}
		if (mode != UiMode.Menu)
		{
			HideTooltips((mode == UiMode.Radial) ? input.WheelRoot : null, now);
		}
		if (mode == UiMode.Menu && now >= nextPromptHide)
		{
			nextPromptHide = now + 1f;
			if (stJobComplete)
			{
				ShowPromptBars();
			}
			else
			{
				HidePromptBars();
			}
		}
		bool loading = stLoading || stSplash;
		if (loading && !wasLoading)
		{
			needsPlacing = true;
			loadingScreens++;
		}
		loadingNow = loading;
		wasLoading = loading;
		if (needsPlacing && !atHand && !taskList && HeadReal(rig))
		{
			needsPlacing = false;
			PlaceInFront(rig, settings);
			if (placeLogs++ < 6)
			{
				log.Msg($"ui: panel placed in front ({stateName}, head {rig.HeadPosition.y:0.00} m up)");
			}
		}
		if (loading && layoutLogs < 3 && now >= nextLayoutLog)
		{
			nextLayoutLog = now + 2f;
			layoutLogs++;
			LogLayout(canvas, stateName);
		}
		if (stPackSelection)
		{
			if (packLogAt < 0f)
			{
				packLogAt = now + 1.5f;
			}
			else if (packLogAt > 0f && now >= packLogAt && packLogs < 3)
			{
				packLogAt = 0f;
				packLogs++;
				LogPacks(canvas);
			}
		}
		else
		{
			packLogAt = -1f;
		}
		if (!atHand && !taskList)
		{
			FollowIfTurnedAway(rig, settings, now);
		}
		Place(rig);
		if (pending == null && now >= nextDepthWalk)
		{
			nextDepthWalk = now + 6f;
			pending = canvas.GetComponentsInChildren<Graphic>(includeInactive: false);
			pendingIndex = 0;
		}
		if (pending != null)
		{
			ForceDepthStep();
		}
	}

	internal void Reapply(PlayerRig rig)
	{
		if (shown)
		{
			Place(rig);
		}
	}

	private void FindCanvases()
	{
		root = null;
		rootRaycaster = null;
		depthTouched.Clear();
		others.Clear();
		otherRaycasters.Clear();
		pending = null;
		convertedRoot = System.IntPtr.Zero;
		Il2CppArrayBase<Canvas> all = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
		if (all == null)
		{
			return;
		}
		for (int index = 0; index < all.Length; index++)
		{
			Canvas canvas = all[index];
			if ((object)canvas == null || canvas == null || !canvas.isRootCanvas)
			{
				continue;
			}
			string name = canvas.name;
			if (!name.StartsWith("PowerWashVR", System.StringComparison.Ordinal))
			{
				if ((object)root == null && name.StartsWith("UIRoot", System.StringComparison.Ordinal))
				{
					root = canvas;
					rootRaycaster = canvas.GetComponent<GraphicRaycaster>();
					Props.UiLayer = canvas.gameObject.layer;
					log.Msg($"ui: root canvas \"{name}\" ({canvas.renderMode}), raycaster {(((object)rootRaycaster == null) ? "none" : "found")}");
				}
				else if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
				{
					others.Add(canvas);
					otherRaycasters.Add(canvas.GetComponent<GraphicRaycaster>());
				}
			}
		}
	}

	private void ConvertRoot(Canvas canvas, Camera camera, Settings settings)
	{
		try
		{
			CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
			if ((object)scaler != null && scaler != null)
			{
				Vector2 reference = scaler.referenceResolution;
				if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && reference.x > 100f && reference.y > 100f)
				{
					float match = Mathf.Clamp01(scaler.matchWidthOrHeight);
					float aspect = 1.7777778f;
					float height = Mathf.Pow(reference.x / aspect, 1f - match) * Mathf.Pow(reference.y, match);
					if (scaler.screenMatchMode != CanvasScaler.ScreenMatchMode.MatchWidthOrHeight)
					{
						height = ((scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand) ? Mathf.Max(reference.y, reference.x / aspect) : Mathf.Min(reference.y, reference.x / aspect));
					}
					panelHeight = height;
					panelWidth = height * 1920f / 1080f;
				}
				log.Msg($"ui: root canvas scaler {scaler.uiScaleMode}, reference {reference.x:0}x{reference.y:0}, match {scaler.matchWidthOrHeight:0.##}, screen match {scaler.screenMatchMode}; panel laid out at {panelWidth:0}x{panelHeight:0}");
			}
		}
		catch (System.Exception ex)
		{
			log.Msg("ui: canvas scaler not read (" + ex.GetType().Name + ")");
		}
		ShowLayer(camera, canvas.gameObject.layer);
		canvas.renderMode = RenderMode.WorldSpace;
		canvas.worldCamera = camera;
		RectTransform rect = canvas.transform.TryCast<RectTransform>();
		if ((object)rect != null)
		{
			rect.sizeDelta = new Vector2(panelWidth, panelHeight);
			rect.pivot = new Vector2(0.5f, 0.5f);
		}
		for (int index = 0; index < canvas.transform.childCount; index++)
		{
			Transform child = canvas.transform.GetChild(index);
			if ((object)child != null && child != null)
			{
				child.localScale = Vector3.one;
			}
		}
	}

	private void PlaceInFront(PlayerRig rig, Settings settings)
	{
		Quaternion facing = Quaternion.Euler(0f, PlayerRig.Yaw(rig.HeadRotation), 0f);
		menuPosition = rig.HeadPosition + facing * new Vector3(0f, -0.12f, settings.MenuDistance);
		menuRotation = facing;
		turnedAwaySince = -1f;
	}

	private void FollowIfTurnedAway(PlayerRig rig, Settings settings, float now)
	{
		float current = PlayerRig.Yaw(rig.HeadRotation);
		float panelYaw = PlayerRig.Yaw(menuRotation);
		if (Mathf.Abs(Mathf.DeltaAngle(current, panelYaw)) < 70f)
		{
			turnedAwaySince = -1f;
		}
		else if (turnedAwaySince < 0f)
		{
			turnedAwaySince = now;
		}
		else if (now - turnedAwaySince > 1f)
		{
			PlaceInFront(rig, settings);
		}
	}

	private bool FirstArrival(float now)
	{
		if (firstArrivalAt < 0f)
		{
			firstArrivalAt = now;
		}
		return now - firstArrivalAt < 5f;
	}

	private void LoadingVoid(Camera camera, bool loading)
	{
		if ((object)voidCamera != null && (!loading || voidCamera == null || voidCamera.Pointer != camera.Pointer))
		{
			if (voidCamera != null)
			{
				int restored = voidMask | (1 << Props.UiLayer);
				foreach (Canvas other in others)
				{
					if ((object)other != null && other != null)
					{
						restored |= 1 << other.gameObject.layer;
					}
				}
				voidCamera.cullingMask = restored;
				voidCamera.clearFlags = voidClear;
				voidCamera.backgroundColor = voidColor;
			}
			voidCamera = null;
		}
		VoidActive = loading;
		if (!loading)
		{
			return;
		}
		int mask = 1 << Props.UiLayer;
		if ((object)voidCamera == null)
		{
			voidCamera = camera;
			voidMask = camera.cullingMask;
			voidClear = camera.clearFlags;
			voidColor = camera.backgroundColor;
			if (!voidLogged)
			{
				voidLogged = true;
				log.Msg("ui: loading - only the loading screen is drawn, on blue");
			}
		}
		if (camera.cullingMask != mask)
		{
			camera.cullingMask = mask;
		}
		if (camera.clearFlags != CameraClearFlags.Color)
		{
			camera.clearFlags = CameraClearFlags.Color;
		}
		if (camera.backgroundColor != VoidBlue)
		{
			camera.backgroundColor = VoidBlue;
		}
	}

	private void HideTutorials()
	{
		try
		{
			if (Time.unscaledTime >= nextTutorialSearch)
			{
				nextTutorialSearch = Time.unscaledTime + 10f;
				tutorialWidgets.Clear();
				Il2CppReferenceArray<UnityEngine.Object> widgets = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<TutorialWidget>());
				int index = 0;
				while (widgets != null && index < widgets.Length)
				{
					TutorialWidget widget = widgets[index]?.TryCast<TutorialWidget>();
					if ((object)widget != null && widget != null)
					{
						tutorialWidgets.Add(widget.transform);
					}
					index++;
				}
				if ((object)tutorialToast == null || tutorialToast == null)
				{
					Canvas canvas = Root;
					if ((object)canvas != null)
					{
						tutorialToast = Deep(canvas.transform, "NotificationBox_Tutorial");
					}
				}
			}
			foreach (Transform widget2 in tutorialWidgets)
			{
				if ((object)widget2 != null && widget2 != null && widget2.localScale != Vector3.zero)
				{
					widget2.localScale = Vector3.zero;
				}
			}
			if ((object)tutorialToast != null && tutorialToast != null && tutorialToast.localScale != Vector3.zero)
			{
				tutorialToast.localScale = Vector3.zero;
			}
		}
		catch
		{
		}
	}

	private static Transform? Deep(Transform node, string name)
	{
		if (node.name == name)
		{
			return node;
		}
		for (int index = 0; index < node.childCount; index++)
		{
			Transform found = Deep(node.GetChild(index), name);
			if ((object)found != null)
			{
				return found;
			}
		}
		return null;
	}

	private void HidePrebootSpinner()
	{
		try
		{
			GameObject found = GameObject.Find("Preboot/Spinner");
			if ((object)found != null && !(found == null) && found.activeSelf)
			{
				found.SetActive(value: false);
				spinner = found;
				if (!prebootHidden)
				{
					prebootHidden = true;
					log.Msg("ui: the boot loading ring (Preboot/Spinner) switched off");
				}
			}
		}
		catch
		{
		}
	}

	private void LogLayout(Canvas canvas, string stateName)
	{
		try
		{
			List<string> parts = new List<string>();
			Il2CppArrayBase<RectTransform> rects = canvas.GetComponentsInChildren<RectTransform>(includeInactive: false);
			int index = 0;
			while (rects != null && index < rects.Length && parts.Count < 40)
			{
				RectTransform rect = rects[index];
				if ((object)rect != null && !(rect == null) && !(rect.Pointer == canvas.transform.Pointer))
				{
					Vector2 size = rect.rect.size;
					float scale = rect.lossyScale.x / Mathf.Max(1E-09f, canvas.transform.lossyScale.x);
					if (!(size.x * scale < 300f) || !(size.y * scale < 300f))
					{
						parts.Add($"{rect.name} {size.x * scale:0}x{size.y * scale:0}");
					}
				}
				index++;
			}
			log.Msg($"ui: {stateName} layout (panel {panelWidth:0}x{panelHeight:0}): {string.Join(", ", parts)}");
		}
		catch
		{
		}
	}

	private void LogPacks(Canvas canvas)
	{
		try
		{
			List<string> parts = new List<string>();
			float scale = Mathf.Max(1E-09f, canvas.transform.lossyScale.x);
			foreach (FuturButton button in canvas.GetComponentsInChildren<FuturButton>(includeInactive: true))
			{
				if ((object)button == null || button == null || !button.name.Contains("Pack", System.StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				RectTransform rect = button.transform.TryCast<RectTransform>();
				float alpha = 1f;
				Transform node = button.transform;
				while ((object)node != null && node != null)
				{
					CanvasGroup group = node.GetComponent<CanvasGroup>();
					if ((object)group != null && group != null)
					{
						alpha *= group.alpha;
					}
					node = node.parent;
				}
				Vector3 at = canvas.transform.InverseTransformPoint(button.transform.position);
				Vector2 size = (((object)rect == null) ? Vector2.zero : (rect.rect.size * (rect.lossyScale.x / scale)));
				Il2CppArrayBase<Graphic> graphics = button.GetComponentsInChildren<Graphic>(includeInactive: false);
				int visible = 0;
				int index = 0;
				while (graphics != null && index < graphics.Length)
				{
					Graphic graphic = graphics[index];
					if ((object)graphic != null && graphic != null && graphic.enabled && graphic.color.a > 0.01f && !graphic.canvasRenderer.cull)
					{
						visible++;
					}
					index++;
				}
				parts.Add($"{button.name}[{(button.gameObject.activeInHierarchy ? "on" : "off")} at {at.x:0},{at.y:0},{at.z:0} {size.x:0}x{size.y:0} alpha {alpha:0.00} {visible} graphic(s)]");
			}
			log.Msg("ui: pack select: " + ((parts.Count == 0) ? "no pack buttons" : string.Join(", ", parts.Take(12))));
		}
		catch (System.Exception ex)
		{
			log.Msg("ui: pack select not read (" + ex.GetType().Name + ")");
		}
	}

	private static bool HeadReal(PlayerRig rig)
	{
		if (rig.HasPose)
		{
			return rig.HeadPosition.y > 0.4f;
		}
		return false;
	}

	private void Place(PlayerRig rig)
	{
		Canvas canvas = Root;
		if ((object)canvas == null || !rig.HasPose)
		{
			return;
		}
		Transform transform = canvas.transform;
		Transform wheel = input?.WheelTransform;
		if (atHand && input.WheelTargetValid && (object)wheel != null)
		{
			float scale = 0.00024739583f;
			transform.localScale = new Vector3(scale, scale, scale);
			Vector3 local = transform.InverseTransformPoint(wheel.position);
			Quaternion rotation = input.WheelTargetRotation;
			transform.SetPositionAndRotation(input.WheelTargetPosition - rotation * (local * scale), rotation);
			return;
		}
		if (taskList)
		{
			ScrollRect list = Clipboard.List;
			if ((object)list != null && list != null)
			{
				RectTransform view = (((object)list.viewport != null && list.viewport != null) ? list.viewport : list.transform.TryCast<RectTransform>());
				if ((object)view != null)
				{
					Rect rect = view.rect;
					Vector3 centre = transform.InverseTransformPoint(view.TransformPoint(rect.center));
					float width = transform.InverseTransformVector(view.TransformVector(new Vector3(rect.width, 0f, 0f))).magnitude;
					float height = transform.InverseTransformVector(view.TransformVector(new Vector3(0f, rect.height, 0f))).magnitude;
					if (width > 1f && height > 1f)
					{
						float scale2 = Mathf.Min(0.27f / width, 0.328f / height);
						transform.localScale = new Vector3(scale2, scale2, scale2);
						Quaternion rotation2 = Clipboard.BoardRotation;
						Vector3 target = Clipboard.BoardPosition - rotation2 * new Vector3(0f, 0.02f, 0f);
						transform.SetPositionAndRotation(target - rotation2 * (centre * scale2), rotation2);
						return;
					}
				}
			}
		}
		float menuScale = menuWidth / panelWidth;
		if (Mathf.Abs(transform.localScale.x - menuScale) > 1E-06f)
		{
			transform.localScale = new Vector3(menuScale, menuScale, menuScale);
		}
		Quaternion toWorld = rig.TrackingToWorldRotation;
		canvas.transform.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * menuPosition, toWorld * menuRotation);
	}

	private void ConvertOthers(Camera camera, Settings settings)
	{
		for (int index = others.Count - 1; index >= 0; index--)
		{
			Canvas canvas = others[index];
			if ((object)canvas != null && !(canvas == null))
			{
				if (!canvas.isRootCanvas || UnderRoot(canvas))
				{
					Release(canvas);
					others.RemoveAt(index);
					otherRaycasters.RemoveAt(index);
				}
				else if (canvas.renderMode != RenderMode.ScreenSpaceCamera || (object)canvas.worldCamera == null || !(canvas.worldCamera.Pointer == camera.Pointer))
				{
					ShowLayer(camera, canvas.gameObject.layer);
					canvas.renderMode = RenderMode.ScreenSpaceCamera;
					canvas.worldCamera = camera;
					canvas.planeDistance = settings.MenuDistance * 0.9f;
					if (!otherScales.TryGetValue(canvas.Pointer, out List<(Transform, Vector3)> saved))
					{
						saved = new List<(Transform, Vector3)>();
						otherScales[canvas.Pointer] = saved;
						for (int child = 0; child < canvas.transform.childCount; child++)
						{
							Transform node = canvas.transform.GetChild(child);
							if ((object)node != null && node != null)
							{
								saved.Add((node, node.localScale));
							}
						}
					}
					foreach (var item in saved)
					{
						Transform node2 = item.Item1;
						if ((object)node2 != null && node2 != null)
						{
							node2.localScale = new Vector3(0.6f, 0.6f, 1f);
						}
					}
				}
			}
		}
	}

	private bool UnderRoot(Canvas canvas)
	{
		Canvas main = Root;
		if ((object)main == null)
		{
			return false;
		}
		Transform top = canvas.transform.root;
		if ((object)top != null && top != null)
		{
			return top.Pointer == main.transform.Pointer;
		}
		return false;
	}

	private void Release(Canvas canvas)
	{
		if (!otherScales.Remove(canvas.Pointer, out List<(Transform, Vector3)> saved))
		{
			return;
		}
		foreach (var (node, scale) in saved)
		{
			if ((object)node != null && node != null)
			{
				node.localScale = scale;
			}
		}
		log.Msg("ui: \"" + canvas.name + "\" is part of the main UI again; left as it was");
	}

	private Transform[]? JobBanner(float now)
	{
		if (now < nextBannerPoll)
		{
			return bannerShown;
		}
		nextBannerPoll = now + 0.25f;
		bannerWidgets.RemoveAll(((Transform Node, CanvasGroup? Group) entry) => (object)entry.Node == null || entry.Node == null);
		if (bannerWidgets.Count == 0 && now >= nextBannerSearch)
		{
			nextBannerSearch = now + 3f;
			try
			{
				Il2CppReferenceArray<UnityEngine.Object> banners = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<JobCompletionBannerWidget>());
				int index = 0;
				while (banners != null && index < banners.Length)
				{
					JobCompletionBannerWidget widget = banners[index]?.TryCast<JobCompletionBannerWidget>();
					if ((object)widget != null && widget != null)
					{
						bannerWidgets.Add((widget.transform, widget.m_canvasGroup));
					}
					index++;
				}
			}
			catch
			{
			}
		}
		List<Transform> up = null;
		foreach (var (node, group) in bannerWidgets)
		{
			if (node.gameObject.activeInHierarchy && (((object)group != null && group != null) ? group.alpha : 1f) > 0.02f)
			{
				(up ?? (up = new List<Transform>())).Add(node);
			}
		}
		bool was = bannerShown != null;
		if (up == null)
		{
			bannerSince = -1f;
		}
		else
		{
			if (bannerSince < 0f)
			{
				bannerSince = now;
			}
			if (now - bannerSince > 15f)
			{
				up = null;
			}
		}
		bannerShown = up?.ToArray();
		if (bannerShown != null && !was && bannerLogs++ < 5)
		{
			log.Msg("ui: job complete banner up, shown in front (" + string.Join(", ", bannerShown.Select((Transform part) => part.name)) + ")");
		}
		return bannerShown;
	}

	private void RescanOthers()
	{
		try
		{
			Il2CppArrayBase<Canvas> all = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
			int index = 0;
			while (all != null && index < all.Length)
			{
				Canvas canvas = all[index];
				if ((object)canvas != null && !(canvas == null) && canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay && !canvas.name.StartsWith("PowerWashVR", System.StringComparison.Ordinal) && ((object)root == null || !(canvas.Pointer == root.Pointer)) && !UnderRoot(canvas) && (object)canvas.transform.parent == null && !others.Any((Canvas known) => (object)known != null && known != null && known.Pointer == canvas.Pointer))
				{
					others.Add(canvas);
					otherRaycasters.Add(canvas.GetComponent<GraphicRaycaster>());
					log.Msg("ui: new screen canvas \"" + canvas.name + "\" brought into view");
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private void HideWheelPrompts()
	{
		int count = 0;
		try
		{
			Il2CppSystem.Type[] array = new Il2CppSystem.Type[2]
			{
				Il2CppType.Of<RadialMenuSelectPrompt>(),
				Il2CppType.Of<RadialMenuSubOptionPrompt>()
			};
			for (int i = 0; i < array.Length; i++)
			{
				Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(array[i]);
				int index = 0;
				while (all != null && index < all.Length)
				{
					Component component = all[index]?.TryCast<Component>();
					if ((object)component != null && !(component == null) && !(component.transform.localScale == Vector3.zero))
					{
						component.transform.localScale = Vector3.zero;
						count++;
					}
					index++;
				}
			}
		}
		catch
		{
		}
		if (count > 0 && !wheelPromptsLogged)
		{
			wheelPromptsLogged = true;
			log.Msg($"ui: {count} wheel prompt(s) hidden");
		}
	}

	private static bool TooltipName(string name)
	{
		if (!name.Contains("tooltip", System.StringComparison.OrdinalIgnoreCase) && !name.Contains("tool_tip", System.StringComparison.OrdinalIgnoreCase) && !name.Contains("infobox", System.StringComparison.OrdinalIgnoreCase) && !name.Contains("info_box", System.StringComparison.OrdinalIgnoreCase) && !name.Contains("infopanel", System.StringComparison.OrdinalIgnoreCase) && !name.Contains("info panel", System.StringComparison.OrdinalIgnoreCase))
		{
			return name.Contains("hintbox", System.StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private void AddTooltip(Transform node, string why)
	{
		if (tooltipKnown.Add(node.Pointer))
		{
			tooltips.Add(node);
			if (tooltipLogs++ < 20)
			{
				log.Msg($"ui: tooltip \"{node.name}\" hidden ({why})");
			}
		}
	}

	private void HideTooltips(Transform? wheel, float now)
	{
		try
		{
			if ((object)wheel != null && wheel != null)
			{
				int size = wheel.hierarchyCount;
				if (size != tooltipHierarchy || wheel.Pointer != tooltipRoot)
				{
					tooltipHierarchy = size;
					tooltipRoot = wheel.Pointer;
					Il2CppArrayBase<Transform> nodes = wheel.GetComponentsInChildren<Transform>(includeInactive: true);
					if (!wheelTreeLogged && nodes != null)
					{
						wheelTreeLogged = true;
						List<string> names = new List<string>();
						for (int index = 0; index < nodes.Length; index++)
						{
							if (names.Count >= 150)
							{
								break;
							}
							Transform n = nodes[index];
							if ((object)n != null && n != null)
							{
								names.Add(n.name);
							}
						}
						log.Msg("ui: wheel parts: " + string.Join(", ", names.Distinct()));
					}
					int index2 = 0;
					while (nodes != null && index2 < nodes.Length)
					{
						Transform node = nodes[index2];
						if ((object)node != null && node != null && TooltipName(node.name))
						{
							AddTooltip(node, "wheel");
						}
						index2++;
					}
				}
			}
			if (now >= nextTooltipScan)
			{
				nextTooltipScan = now + 1f;
				Il2CppReferenceArray<UnityEngine.Object> boxes = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<InfoBoxWidget>());
				int index3 = 0;
				while (boxes != null && index3 < boxes.Length)
				{
					Component box = boxes[index3]?.TryCast<Component>();
					if ((object)box != null && box != null)
					{
						AddTooltip(box.transform, "info box");
					}
					index3++;
				}
				tooltips.RemoveAll((Transform transform) => (object)transform == null || transform == null);
			}
			for (int index4 = 0; index4 < tooltips.Count; index4++)
			{
				Transform node2 = tooltips[index4];
				if ((object)node2 != null && node2 != null && node2.localScale != Vector3.zero)
				{
					node2.localScale = Vector3.zero;
				}
			}
		}
		catch
		{
		}
	}

	private void MuteRaycasters()
	{
		if (Time.unscaledTime < nextMute)
		{
			return;
		}
		nextMute = Time.unscaledTime + 2f;
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<GraphicRaycaster>());
			int muted = 0;
			int index = 0;
			while (all != null && index < all.Length)
			{
				GraphicRaycaster raycaster = all[index]?.TryCast<GraphicRaycaster>();
				if ((object)raycaster != null && !(raycaster == null) && raycaster.enabled)
				{
					raycaster.enabled = false;
					muted++;
				}
				index++;
			}
			if (muted > 0 && raycastersMuted++ < 5)
			{
				log.Msg($"ui: {muted} game UI raycaster(s) switched off (the head no longer hovers menus)");
			}
		}
		catch
		{
		}
	}

	private void ShowPromptBars()
	{
		foreach (Transform bar in hiddenBars)
		{
			if ((object)bar != null && bar != null && bar.localScale == Vector3.zero)
			{
				bar.localScale = Vector3.one;
			}
		}
		hiddenBars.Clear();
	}

	private void HidePromptBars()
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> bars = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<CommonContextButtonWidget>());
			int count = 0;
			int index = 0;
			while (bars != null && index < bars.Length)
			{
				Component bar = bars[index]?.TryCast<Component>();
				if ((object)bar != null && !(bar == null) && !(bar.transform.localScale == Vector3.zero))
				{
					bar.transform.localScale = Vector3.zero;
					hiddenBars.Add(bar.transform);
					count++;
				}
				index++;
			}
			if (count > 0 && !promptsLogged)
			{
				promptsLogged = true;
				log.Msg($"ui: {count} menu prompt bar(s) hidden");
			}
		}
		catch
		{
		}
	}

	private void Isolate(Transform? wheel, bool toRoot = false)
	{
		Isolate(((object)wheel == null || wheel == null) ? System.Array.Empty<Transform>() : new Transform[1] { wheel }, toRoot);
	}

	private void Isolate(Transform[] keep, bool toRoot = false)
	{
		System.IntPtr pointer = System.IntPtr.Zero;
		Transform[] array = keep;
		foreach (Transform node in array)
		{
			pointer = (System.IntPtr)((long)pointer * 31 + (long)node.Pointer);
		}
		if (pointer == isolatedFor)
		{
			return;
		}
		foreach (var (node2, scale) in isolated)
		{
			if ((object)node2 != null && node2 != null)
			{
				node2.localScale = scale;
			}
		}
		isolated.Clear();
		isolatedFor = pointer;
		if (pointer == System.IntPtr.Zero)
		{
			return;
		}
		System.Collections.Generic.HashSet<System.IntPtr> path = new System.Collections.Generic.HashSet<System.IntPtr>();
		List<(Transform, Transform)> tops = new List<(Transform, Transform)>();
		array = keep;
		foreach (Transform start in array)
		{
			for (Transform node3 = start; (object)node3 != null && node3 != null; node3 = node3.parent)
			{
				path.Add(node3.Pointer);
				bool num;
				if (!toRoot)
				{
					num = node3.name.StartsWith("Screen_GameplayHUD", System.StringComparison.Ordinal);
				}
				else
				{
					if ((object)node3.parent == null || node3.parent == null)
					{
						goto IL_0154;
					}
					Canvas canvasRoot = Root;
					if ((object)canvasRoot == null)
					{
						continue;
					}
					num = node3.Pointer == canvasRoot.transform.Pointer;
				}
				if (!num)
				{
					continue;
				}
				goto IL_0154;
				IL_0154:
				tops.Add((start, node3));
				break;
			}
		}
		System.Collections.Generic.HashSet<System.IntPtr> done = new System.Collections.Generic.HashSet<System.IntPtr>();
		foreach (var item in tops)
		{
			Transform start2 = item.Item1;
			Transform top = item.Item2;
			Transform node4 = start2.parent;
			while ((object)node4 != null && node4 != null)
			{
				if (done.Add(node4.Pointer))
				{
					for (int index = 0; index < node4.childCount; index++)
					{
						Transform child = node4.GetChild(index);
						if ((object)child != null && !(child == null) && !path.Contains(child.Pointer) && !child.name.Contains("Radial", System.StringComparison.OrdinalIgnoreCase))
						{
							isolated.Add((child, child.localScale));
							child.localScale = Vector3.zero;
						}
					}
				}
				if (node4.Pointer == top.Pointer)
				{
					break;
				}
				node4 = node4.parent;
			}
		}
	}

	private void HideReticles(Canvas canvas)
	{
		try
		{
			Il2CppReferenceArray<UnityEngine.Object> widgets = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<ReticleWidget>());
			if (widgets != null)
			{
				for (int index = 0; index < widgets.Length; index++)
				{
					Component widget = widgets[index]?.TryCast<Component>();
					if ((object)widget != null && widget != null && widget.transform.localScale != Vector3.zero)
					{
						widget.transform.localScale = Vector3.zero;
					}
				}
			}
		}
		catch
		{
		}
		HideNamed(canvas.transform, 0);
		foreach (Canvas other in others)
		{
			if ((object)other != null && other != null)
			{
				HideNamed(other.transform, 0);
			}
		}
	}

	private static void HideNamed(Transform node, int depth)
	{
		if (depth > 10)
		{
			return;
		}
		for (int index = 0; index < node.childCount; index++)
		{
			Transform child = node.GetChild(index);
			if ((object)child == null || child == null)
			{
				continue;
			}
			string name = child.name;
			if (name.Contains("Reticle", System.StringComparison.OrdinalIgnoreCase) || name.Contains("Crosshair", System.StringComparison.OrdinalIgnoreCase))
			{
				if (child.localScale != Vector3.zero)
				{
					child.localScale = Vector3.zero;
				}
			}
			else
			{
				HideNamed(child, depth + 1);
			}
		}
	}

	private static void ShowLayer(Camera camera, int layer)
	{
		int bit = 1 << layer;
		int mask = camera.cullingMask;
		if ((mask & bit) == 0)
		{
			camera.cullingMask = mask | bit;
		}
	}

	private void ForceDepthStep()
	{
		Il2CppArrayBase<Graphic> graphics = pending;
		int end = System.Math.Min(pendingIndex + 40, graphics.Length);
		for (int index = pendingIndex; index < end; index++)
		{
			Graphic graphic = graphics[index];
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
			if ((object)material == null || material == null || !depthTouched.Add(material.Pointer))
			{
				continue;
			}
			for (int property = 0; property < ZTestProperties.Length; property++)
			{
				try
				{
					if (material.HasProperty(ZTestProperties[property]))
					{
						material.SetInt(ZTestProperties[property], 8);
					}
				}
				catch
				{
				}
			}
		}
		pendingIndex = end;
		if (pendingIndex >= graphics.Length)
		{
			pending = null;
		}
	}
}
