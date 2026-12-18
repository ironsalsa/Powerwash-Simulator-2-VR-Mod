using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Il2CppFuturLab.PW2;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using MelonLoader;
using PowerWashVR.Input;
using UnityEngine;

namespace PowerWashVR.Game;

internal sealed class Belt
{
	private sealed class Slot
	{
		internal NozzleData Data;

		internal int Id;

		internal GameObject Token;

		internal Transform TokenTransform;

		internal Props.Card Label;

		internal Vector3 HomeLocal;

		internal bool Equipped;

		internal Material Material;

		internal Color Color;

		internal bool HasModel;

		internal bool Thrown;

		internal float ThrownAt;

		internal Rigidbody? Body;

		internal Collider? Collider;
	}

	private const float GrabReach = 0.1f;

	private const float AttachReach = 0.1f;

	private bool strapShown = true;

	private bool namesShown = true;

	private const float ArcDegrees = 130f;

	private readonly MelonLogger.Instance log;

	private GameObject? root;

	private Transform? rootTransform;

	private readonly System.Collections.Generic.List<Slot> slots = new System.Collections.Generic.List<Slot>();

	private float nextRefresh;

	private string signature = "";

	private readonly int[] held = new int[2] { -1, -1 };

	private readonly int[] hover = new int[2] { -1, -1 };

	private const float ReturnAfter = 3f;

	private readonly Vector3[] lastHand = new Vector3[2];

	private readonly Vector3[] handVelocity = new Vector3[2];

	private readonly bool[] lastHandKnown = new bool[2];

	private PlayerRig? rigRef;

	private readonly NozzleModels models;

	private readonly GameObject?[] lines = new GameObject[2];

	private static readonly Quaternion HomeRotation = Quaternion.Euler(-90f, 0f, 0f);

	private readonly BodyFrame body;

	private int freeIndex;

	internal static bool CaseOut;

	internal Hands? hands;

	private GameObject? ring;

	private static readonly Regex DegreePattern = new Regex("(?<![0-9])(0|15|25|40)[ _-]?(DEGREE|DEG|°)", RegexOptions.IgnoreCase);

	private static readonly Regex TrailingDegree = new Regex("(?:^|_)(0|15|25|40)(?:_TITLE)?$", RegexOptions.IgnoreCase);

	private static readonly System.Collections.Generic.Dictionary<IntPtr, int> degrees = new System.Collections.Generic.Dictionary<IntPtr, int>();

	private static readonly int[] StandardDegrees = new int[4] { 0, 15, 25, 40 };

	private readonly System.Collections.Generic.HashSet<string> loggedSets = new System.Collections.Generic.HashSet<string>();

	private float SlotRadius
	{
		get
		{
			if (!strapShown)
			{
				return 0.3f;
			}
			return 0.24f;
		}
	}

	internal bool Holding
	{
		get
		{
			if (held[0] < 0)
			{
				return held[1] >= 0;
			}
			return true;
		}
	}

	internal int HeldId => SlotAt(First())?.Data.UniqueId ?? (-1);

	internal Transform? HeldToken => SlotAt(First())?.TokenTransform;

	internal int SecondId => SlotAt(Second())?.Data.UniqueId ?? (-1);

	internal Transform? SecondToken => SlotAt(Second())?.TokenTransform;

	internal bool Claims
	{
		get
		{
			if (hover[freeIndex] < 0)
			{
				return held[freeIndex] >= 0;
			}
			return true;
		}
	}

	internal bool HeldByWasherHand { get; private set; }

	internal bool HoldsLeft => held[0] >= 0;

	internal bool HoldsRight => held[1] >= 0;

	private void Throw(Slot slot, Vector3 velocity)
	{
		try
		{
			Transform token = slot.TokenTransform;
			Vector3 position = token.position;
			Quaternion rotation = token.rotation;
			token.SetParent(null, worldPositionStays: true);
			token.SetPositionAndRotation(position, rotation);
			UnityEngine.Object.DontDestroyOnLoad(token.gameObject);
			SphereCollider sphere = token.gameObject.AddComponent<SphereCollider>();
			sphere.radius = 0.035f / Mathf.Max(0.01f, token.lossyScale.x);
			slot.Collider = sphere;
			Rigidbody body = token.gameObject.AddComponent<Rigidbody>();
			body.mass = 0.3f;
			body.interpolation = RigidbodyInterpolation.Interpolate;
			body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			body.linearVelocity = velocity;
			slot.Body = body;
			IgnorePlayer(sphere);
			slot.Thrown = true;
			slot.ThrownAt = Time.unscaledTime;
		}
		catch (Exception ex)
		{
			log.Msg("belt: nozzle not thrown (" + ex.GetType().Name + "); back on the belt");
			Home(slot);
		}
	}

	private void IgnorePlayer(Collider collider)
	{
		try
		{
			PlayerCameraController character = rigRef?.Controller;
			if ((object)character == null || character == null)
			{
				return;
			}
			Il2CppArrayBase<Collider> own = character.transform.root.GetComponentsInChildren<Collider>(includeInactive: true);
			int index = 0;
			while (own != null && index < own.Length)
			{
				Collider other = own[index];
				if ((object)other != null && other != null)
				{
					Physics.IgnoreCollision(collider, other, ignore: true);
				}
				index++;
			}
		}
		catch
		{
		}
	}

	private void Home(Slot slot)
	{
		if ((object)slot.Body != null && slot.Body != null)
		{
			UnityEngine.Object.Destroy(slot.Body);
		}
		if ((object)slot.Collider != null && slot.Collider != null)
		{
			UnityEngine.Object.Destroy(slot.Collider);
		}
		slot.Body = null;
		slot.Collider = null;
		slot.Thrown = false;
		if ((object)rootTransform != null && rootTransform != null)
		{
			slot.TokenTransform.SetParent(rootTransform, worldPositionStays: false);
			slot.TokenTransform.SetLocalPositionAndRotation(slot.HomeLocal, HomeRotation);
		}
	}

	private void ReturnThrown()
	{
		float now = Time.unscaledTime;
		foreach (Slot slot in slots)
		{
			if (slot.Thrown && (object)slot.TokenTransform != null && !(slot.TokenTransform == null))
			{
				bool far = (object)rootTransform != null && rootTransform != null && (slot.TokenTransform.position - rootTransform.position).sqrMagnitude > 3600f;
				if (((now - slot.ThrownAt > 3f) | far) || slot.TokenTransform.position.y < -500f)
				{
					Home(slot);
				}
			}
		}
	}

	internal Belt(MelonLogger.Instance log, BodyFrame body)
	{
		this.log = log;
		this.body = body;
		models = new NozzleModels(log);
	}

	internal void NozzleIds(System.Collections.Generic.HashSet<int> into)
	{
		foreach (Slot slot in slots)
		{
			if ((object)slot.Data != null && slot.Data != null)
			{
				into.Add(slot.Data.UniqueId);
			}
		}
	}

	internal void Thrown(System.Collections.Generic.List<(int Id, Transform Token)> into)
	{
		into.Clear();
		foreach (Slot slot in slots)
		{
			if (slot.Thrown && (object)slot.TokenTransform != null && slot.TokenTransform != null && into.Count < 6)
			{
				into.Add((slot.Data.UniqueId, slot.TokenTransform));
			}
		}
	}

	private int First()
	{
		if (held[freeIndex] < 0)
		{
			return held[1 - freeIndex];
		}
		return held[freeIndex];
	}

	private int Second()
	{
		if (held[freeIndex] < 0)
		{
			return -1;
		}
		return held[1 - freeIndex];
	}

	private Slot? SlotAt(int index)
	{
		if (index < 0 || index >= slots.Count)
		{
			return null;
		}
		return slots[index];
	}

	internal void Update(PlayerRig rig, GameState state, Controllers controllers, GameInput input, Hands hands, Haptics haptics, Settings settings, float deltaTime)
	{
		if (!settings.Belt || !settings.BeltStrap || (state.Mode != UiMode.Gameplay && (state.Mode != UiMode.Radial || !CaseOut)) || !rig.IsPlayer || !rig.HasPose)
		{
			Drop();
			foreach (Slot slot in slots)
			{
				if (slot.Thrown && (object)slot.TokenTransform != null && slot.TokenTransform != null)
				{
					Home(slot);
				}
			}
			Props.SetActive(root, active: false);
			Props.SetActive(lines[0], active: false);
			Props.SetActive(lines[1], active: false);
			input.FreeHandBusy = false;
			hands.FreeHolding = false;
			HeldByWasherHand = false;
			return;
		}
		if (settings.BeltStrap != strapShown)
		{
			strapShown = settings.BeltStrap;
			signature = "";
			nextRefresh = 0f;
			if ((object)ring != null && ring != null)
			{
				UnityEngine.Object.Destroy(ring);
			}
			ring = null;
		}
		if (settings.NozzleNames != namesShown)
		{
			namesShown = settings.NozzleNames;
			foreach (Slot slot3 in slots)
			{
				Props.SetActive(slot3.Label.Root, namesShown);
			}
		}
		if (Time.unscaledTime >= nextRefresh)
		{
			nextRefresh = Time.unscaledTime + 1f;
			Refresh(state);
			UpgradeModels();
		}
		if (slots.Count == 0)
		{
			Props.SetActive(root, active: false);
			return;
		}
		Props.SetActive(root, active: true);
		Place(rig, settings);
		freeIndex = (settings.LeftHanded ? 1 : 0);
		rigRef = rig;
		ReturnThrown();
		Quaternion toWorld = rig.TrackingToWorldRotation;
		Vector3? tip = NozzleTip(rig);
		bool hoverChanged = false;
		for (int index = 0; index < 2; index++)
		{
			bool left = index == 0;
			bool flag = index == freeIndex;
			ref HandInput hand = ref left ? ref controllers.Left : ref controllers.Right;
			Edge grip = (flag ? input.FreeGrip : input.WasherGrip);
			if (lastHandKnown[index] && deltaTime > 0.0001f)
			{
				handVelocity[index] = Vector3.Lerp(handVelocity[index], (hand.GripPosition - lastHand[index]) / deltaTime, 0.5f);
			}
			lastHand[index] = hand.GripPosition;
			lastHandKnown[index] = hand.Tracked;
			bool mayUse = flag || PhysicalWasher.Away;
			Vector3 handPosition = rig.TrackingToWorldPosition + toWorld * hand.GripPosition;
			Quaternion handRotation = toWorld * hand.GripRotation;
			int nearest = -1;
			float nearestDistance = 0.1f;
			if (((held[index] < 0) & mayUse) && hand.Tracked)
			{
				for (int at = 0; at < slots.Count; at++)
				{
					Slot slot2 = slots[at];
					if (!slot2.Equipped && !slot2.Thrown && at != held[1 - index])
					{
						float distance = (slot2.TokenTransform.position - handPosition).magnitude;
						if (distance < nearestDistance)
						{
							nearest = at;
							nearestDistance = distance;
						}
					}
				}
			}
			if (nearest != hover[index])
			{
				if (nearest >= 0)
				{
					haptics.Pulse(!left, 0.15f, 0.02f);
				}
				hover[index] = nearest;
				hoverChanged = true;
			}
			if (grip.Pressed && nearest >= 0 && !PhysicalWasher.HandBusy[index])
			{
				held[index] = nearest;
				hover[index] = -1;
				hoverChanged = true;
				haptics.Pulse(!left, 0.5f, 0.04f);
			}
			if (held[index] < 0)
			{
				Props.SetActive(lines[index], active: false);
				continue;
			}
			Slot heldSlot = slots[held[index]];
			Hold(heldSlot, hands, handPosition, handRotation);
			DrawLine(index, heldSlot.TokenTransform.position, tip);
			if (tip.HasValue && ((heldSlot.TokenTransform.position - tip.Value).magnitude < 0.1f || (WasherFixes.GunEndValid && (heldSlot.TokenTransform.position - WasherFixes.GunEnd).magnitude < 0.1f)))
			{
				Fit(state, heldSlot, haptics, settings);
				Drop(index);
			}
			else if (!grip.Down)
			{
				Vector3 home = rootTransform.TransformPoint(heldSlot.HomeLocal);
				if ((heldSlot.TokenTransform.position - home).magnitude < 0.15f)
				{
					Drop(index);
				}
				else
				{
					held[index] = -1;
					Vector3 velocity = toWorld * handVelocity[index];
					if (velocity.sqrMagnitude > 225f)
					{
						velocity = velocity.normalized * 15f;
					}
					Throw(heldSlot, velocity);
				}
			}
			if (held[index] < 0)
			{
				Props.SetActive(lines[index], active: false);
			}
		}
		if (hoverChanged)
		{
			for (int i = 0; i < slots.Count; i++)
			{
				slots[i].Label.SetTint((i == hover[0] || i == hover[1]) ? new Color(0.15f, 0.45f, 0.75f, 0.9f) : new Color(0.08f, 0.1f, 0.14f, 0.8f));
			}
		}
		input.FreeHandBusy = held[freeIndex] >= 0;
		hands.FreeHolding = held[freeIndex] >= 0;
		HeldByWasherHand = held[1 - freeIndex] >= 0;
	}

	private static void Hold(Slot slot, Hands hands, Vector3 handPosition, Quaternion handRotation)
	{
		slot.TokenTransform.SetPositionAndRotation(handPosition + handRotation * new Vector3(0f, -0.01f, 0.03f), handRotation);
	}

	private void DrawLine(int index, Vector3 from, Vector3? to)
	{
		GameObject line = lines[index];
		if (!to.HasValue || Props.HideHints)
		{
			Props.SetActive(line, active: false);
			return;
		}
		if ((object)line == null || line == null)
		{
			line = Props.Primitive(PrimitiveType.Cube, "PowerWashVR Nozzle Guide", null, Props.Transparent(new Color(0.3f, 0.65f, 1f, 0.35f)));
			UnityEngine.Object.DontDestroyOnLoad(line);
			lines[index] = line;
		}
		Transform lineTransform = line.transform;
		Props.SetActive(line, active: true);
		Vector3 span = to.Value - from;
		float length = span.magnitude;
		if (!(length < 0.001f))
		{
			lineTransform.SetPositionAndRotation(from + span * 0.5f, Quaternion.LookRotation(span / length));
			lineTransform.localScale = new Vector3(0.004f, 0.004f, length);
		}
	}

	private void UpgradeModels()
	{
		foreach (Slot slot in slots)
		{
			if (slot.HasModel)
			{
				continue;
			}
			GameObject template = models.Get(slot.Data);
			if ((object)template != null)
			{
				for (int child = slot.TokenTransform.childCount - 1; child >= 0; child--)
				{
					UnityEngine.Object.Destroy(slot.TokenTransform.GetChild(child).gameObject);
				}
				GameObject gameObject = UnityEngine.Object.Instantiate(template, slot.TokenTransform, worldPositionStays: false);
				gameObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
				gameObject.SetActive(value: true);
				slot.HasModel = true;
			}
		}
	}

	internal void Reapply(PlayerRig rig, Controllers controllers, Settings settings)
	{
		if ((object)root == null || root == null || !root.activeSelf || !rig.HasPose)
		{
			return;
		}
		Place(rig, settings);
		for (int index = 0; index < 2; index++)
		{
			Slot slot = SlotAt(held[index]);
			if (slot != null)
			{
				ref HandInput hand = ref index == 0 ? ref controllers.Left : ref controllers.Right;
				Vector3 handPosition = rig.TrackingToWorldPosition + rig.TrackingToWorldRotation * hand.GripPosition;
				Quaternion handRotation = rig.TrackingToWorldRotation * hand.GripRotation;
				Hold(slot, hands, handPosition, handRotation);
				DrawLine(index, slot.TokenTransform.position, NozzleTip(rig));
			}
		}
	}

	private static Vector3? NozzleTip(PlayerRig rig)
	{
		if (WasherFixes.JetCount > 0)
		{
			return WasherFixes.JetOrigin[0];
		}
		if (rig.HasWasher)
		{
			return rig.WasherPosition + rig.WasherRotation * new Vector3(0f, 0f, 0.6f);
		}
		return null;
	}

	private void Fit(GameState state, Slot slot, Haptics haptics, Settings settings)
	{
		ConfigurationManager configuration = state.Configuration;
		if (configuration == null)
		{
			return;
		}
		try
		{
			configuration.UpdateNozzle(slot.Data);
			haptics.Pulse(rightHand: true, 0.8f, 0.06f);
			haptics.Pulse(rightHand: false, 0.8f, 0.06f);
			log.Msg("belt: fitted nozzle " + (slot.Label.Text?.text ?? slot.Id.ToString()));
			nextRefresh = 0f;
		}
		catch (Exception ex)
		{
			log.Warning($"belt: nozzle change failed ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private void Drop()
	{
		Drop(0);
		Drop(1);
	}

	private void Drop(int index)
	{
		Slot slot = SlotAt(held[index]);
		if (slot != null && (object)slot.TokenTransform != null && slot.TokenTransform != null)
		{
			slot.TokenTransform.SetParent(rootTransform, worldPositionStays: false);
			slot.TokenTransform.SetLocalPositionAndRotation(slot.HomeLocal, HomeRotation);
		}
		held[index] = -1;
	}

	private void Place(PlayerRig rig, Settings settings)
	{
		Quaternion facing = body.Rotation;
		Vector3 position = rig.HeadPosition + new Vector3(0f, 0f - settings.BeltDrop, 0f) + facing * new Vector3(0f, 0f, 0.04f);
		Quaternion toWorld = rig.TrackingToWorldRotation;
		rootTransform.SetPositionAndRotation(rig.TrackingToWorldPosition + toWorld * position, toWorld * facing);
		Vector3 head = rig.TrackingToWorldPosition + toWorld * rig.HeadPosition;
		foreach (Slot slot in slots)
		{
			Transform label = slot.Label.Root.transform;
			Vector3 away = label.position - head;
			if (away.sqrMagnitude > 1E-06f)
			{
				label.rotation = Quaternion.LookRotation(away, toWorld * Vector3.up);
			}
		}
	}

	private void BuildRing()
	{
		ring = new GameObject("Strap");
		ring.transform.SetParent(rootTransform, worldPositionStays: false);
		float radius = SlotRadius - 0.03f;
		Material strap = Props.Lit(new Color(0.12f, 0.09f, 0.07f, 1f));
		float length = 2f * Mathf.PI * radius / 32f * 1.08f;
		for (int index = 0; index < 32; index++)
		{
			float angle = 360f * (float)index / 32f;
			Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
			GameObject gameObject = Props.Primitive(PrimitiveType.Cube, "Segment", ring.transform, strap);
			gameObject.transform.SetLocalPositionAndRotation(rotation * new Vector3(0f, 0f, radius), rotation);
			gameObject.transform.localScale = new Vector3(length, 0.045f, 0.01f);
		}
		GameObject gameObject2 = Props.Primitive(PrimitiveType.Cube, "Buckle", ring.transform, Props.Lit(new Color(0.7f, 0.68f, 0.6f, 1f)));
		gameObject2.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, radius + 0.008f), Quaternion.identity);
		gameObject2.transform.localScale = new Vector3(0.05f, 0.04f, 0.008f);
	}

	private void Refresh(GameState state)
	{
		ConfigurationManager configuration = state.Configuration;
		WasherConfiguration current = configuration?.CurrentConfiguration;
		if (configuration == null || current == null)
		{
			return;
		}
		Il2CppSystem.Collections.Generic.List<NozzleData> compatible = current.CompatibleNozzles;
		if (compatible == null)
		{
			return;
		}
		int equippedId = current.Nozzle?.UniqueId ?? (-1);
		System.Collections.Generic.List<NozzleData> owned = new System.Collections.Generic.List<NozzleData>();
		System.Collections.Generic.HashSet<int> taken = new System.Collections.Generic.HashSet<int>();
		StringBuilder key = new StringBuilder();
		for (int index = 0; index < compatible.Count; index++)
		{
			NozzleData nozzle = compatible[index];
			if ((object)nozzle == null || nozzle == null)
			{
				continue;
			}
			bool isOwned;
			try
			{
				isOwned = configuration.IsOwned(nozzle);
			}
			catch
			{
				isOwned = true;
			}
			if (isOwned)
			{
				int degree = Degree(nozzle);
				if (degree >= 0 && !taken.Contains(degree))
				{
					taken.Add(degree);
					owned.Add(nozzle);
				}
			}
		}
		if (owned.Count == 0)
		{
			Fallback(configuration, compatible, owned);
		}
		owned.Sort((NozzleData a, NozzleData b) => Degree(a).CompareTo(Degree(b)));
		foreach (NozzleData nozzle2 in owned)
		{
			key.Append(nozzle2.UniqueId).Append(',');
		}
		key.Append('|').Append(equippedId);
		string now = key.ToString();
		if (!string.Equals(now, signature, StringComparison.Ordinal))
		{
			signature = now;
			Rebuild(owned, equippedId);
		}
	}

	private void Rebuild(System.Collections.Generic.List<NozzleData> nozzles, int equippedId)
	{
		int[] keep = new int[2]
		{
			SlotAt(held[0])?.Id ?? 0,
			SlotAt(held[1])?.Id ?? 0
		};
		bool[] kept = new bool[2]
		{
			held[0] >= 0,
			held[1] >= 0
		};
		Drop();
		try
		{
			RebuildSlots(nozzles, equippedId);
		}
		finally
		{
			int index;
			for (index = 0; index < 2; index++)
			{
				if (kept[index])
				{
					int at = slots.FindIndex((Slot slot) => slot.Id == keep[index] && !slot.Equipped);
					held[index] = at;
				}
			}
		}
	}

	private void RebuildSlots(System.Collections.Generic.List<NozzleData> nozzles, int equippedId)
	{
		foreach (Slot slot in slots)
		{
			if ((object)slot.Token != null && slot.Token != null)
			{
				UnityEngine.Object.Destroy(slot.Token);
			}
			if ((object)slot.Label.Root != null && slot.Label.Root != null)
			{
				UnityEngine.Object.Destroy(slot.Label.Root);
			}
		}
		slots.Clear();
		hover[0] = (hover[1] = -1);
		if ((object)root == null || root == null)
		{
			root = new GameObject("PowerWashVR Belt");
			UnityEngine.Object.DontDestroyOnLoad(root);
			rootTransform = root.transform;
		}
		if (strapShown && ((object)ring == null || ring == null))
		{
			BuildRing();
		}
		int count = nozzles.Count;
		for (int index = 0; index < count; index++)
		{
			NozzleData nozzle = nozzles[index];
			float angle = ((count == 1) ? 0f : (-65f + 130f * (float)index / (float)(count - 1)));
			Vector3 home = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * SlotRadius;
			int degree = Degree(nozzle);
			string name = $"{degree}°";
			Color color = DegreeColor(degree);
			Material material = Props.Lit(color);
			GameObject token = new GameObject("Nozzle " + name);
			token.transform.SetParent(rootTransform, worldPositionStays: false);
			token.transform.SetLocalPositionAndRotation(home, HomeRotation);
			Props.Card label = new Props.Card("PowerWashVR Label " + name, rootTransform, new Vector2(0.11f, 0.03f));
			label.Root.transform.localPosition = home + new Vector3(0f, 0.06f, 0f);
			label.SetText(name);
			Props.SetActive(label.Root, namesShown);
			bool equipped = nozzle.UniqueId == equippedId;
			token.SetActive(!equipped);
			label.SetTint(new Color(0.08f, 0.1f, 0.14f, 0.8f));
			if (equipped && (object)label.Text != null)
			{
				label.Text.color = new Color(1f, 1f, 1f, 0.45f);
			}
			slots.Add(new Slot
			{
				Data = nozzle,
				Id = nozzle.UniqueId,
				Token = token,
				TokenTransform = token.transform,
				Label = label,
				HomeLocal = home,
				Equipped = equipped,
				Material = material,
				Color = color
			});
		}
		log.Msg($"belt: {count} nozzle(s)");
	}

	internal static string NameOf(GameContent content)
	{
		try
		{
			string text = content.LocalizedName?.GetLocalizedString();
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
		}
		catch
		{
		}
		try
		{
			string unique = content.UniqueName;
			if (!string.IsNullOrWhiteSpace(unique))
			{
				return unique;
			}
		}
		catch
		{
		}
		return content.name;
	}

	private static int Degree(NozzleData nozzle)
	{
		if (degrees.TryGetValue(nozzle.Pointer, out var cached))
		{
			return cached;
		}
		int degree = -1;
		string[] array = new string[3]
		{
			SafeUnique(nozzle),
			NameOf(nozzle),
			nozzle.name
		};
		foreach (string text in array)
		{
			if (!string.IsNullOrEmpty(text) && !text.Contains("TURBO", StringComparison.OrdinalIgnoreCase) && !text.Contains("SOAP", StringComparison.OrdinalIgnoreCase))
			{
				Match match = DegreePattern.Match(text);
				if (!match.Success)
				{
					match = TrailingDegree.Match(text);
				}
				if (match.Success)
				{
					degree = int.Parse(match.Groups[1].Value);
					break;
				}
			}
		}
		degrees[nozzle.Pointer] = degree;
		return degree;
	}

	private void Fallback(ConfigurationManager configuration, Il2CppSystem.Collections.Generic.List<NozzleData> compatible, System.Collections.Generic.List<NozzleData> owned)
	{
		StringBuilder names = new StringBuilder();
		for (int index = 0; index < compatible.Count; index++)
		{
			NozzleData nozzle = compatible[index];
			if ((object)nozzle == null || nozzle == null)
			{
				continue;
			}
			string unique = SafeUnique(nozzle);
			names.Append(unique).Append(" / ").Append(NameOf(nozzle))
				.Append("; ");
			if (!unique.Contains("TURBO", StringComparison.OrdinalIgnoreCase) && !unique.Contains("SOAP", StringComparison.OrdinalIgnoreCase))
			{
				bool isOwned;
				try
				{
					isOwned = configuration.IsOwned(nozzle);
				}
				catch
				{
					isOwned = true;
				}
				if (isOwned && owned.Count < StandardDegrees.Length)
				{
					owned.Add(nozzle);
				}
			}
		}
		for (int i = 0; i < owned.Count; i++)
		{
			degrees[owned[i].Pointer] = StandardDegrees[i];
		}
		string all = names.ToString();
		if (loggedSets.Add(all))
		{
			log.Msg($"belt: no standard tip names, {owned.Count} tip(s) by position ({all})");
		}
	}

	private static string SafeUnique(GameContent content)
	{
		try
		{
			return content.UniqueName ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static Color DegreeColor(int degree)
	{
		return degree switch
		{
			0 => new Color(0.85f, 0.15f, 0.12f), 
			15 => new Color(0.95f, 0.8f, 0.15f), 
			25 => new Color(0.2f, 0.75f, 0.25f), 
			_ => new Color(0.92f, 0.92f, 0.92f), 
		};
	}

	private static Color ColorOf(string name, int id)
	{
		string lower = name.ToLowerInvariant();
		if (lower.Contains("soap"))
		{
			return new Color(0.15f, 0.15f, 0.9f);
		}
		if (lower.Contains("turbo"))
		{
			return new Color(0.3f, 0.3f, 0.3f);
		}
		if (lower.Contains("40"))
		{
			return new Color(0.92f, 0.92f, 0.92f);
		}
		if (lower.Contains("25"))
		{
			return new Color(0.2f, 0.75f, 0.25f);
		}
		if (lower.Contains("15"))
		{
			return new Color(0.95f, 0.8f, 0.15f);
		}
		if (lower.Contains("0"))
		{
			return new Color(0.85f, 0.15f, 0.12f);
		}
		float hue = (float)id * 0.618034f % 1f;
		return Color.HSVToRGB((hue < 0f) ? (hue + 1f) : hue, 0.6f, 0.9f);
	}
}
