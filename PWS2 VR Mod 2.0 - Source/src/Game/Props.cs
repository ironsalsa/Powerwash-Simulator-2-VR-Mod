using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PowerWashVR.Game;

internal static class Props
{
	internal sealed class Card
	{
		internal readonly GameObject Root;

		internal readonly Image Panel;

		internal readonly TextMeshProUGUI? Text;

		private string shown = "";

		private Color tint;

		internal Card(string name, Transform? parent, Vector2 size, float pixelsPerMetre = 1000f)
		{
			Root = new GameObject(name);
			Root.layer = UiLayer;
			if ((object)parent != null)
			{
				Root.transform.SetParent(parent, worldPositionStays: false);
			}
			Root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
			Root.GetComponent<RectTransform>().sizeDelta = size * pixelsPerMetre;
			Root.transform.localScale = Vector3.one / pixelsPerMetre;
			GameObject panelObject = new GameObject("Panel");
			panelObject.layer = UiLayer;
			panelObject.transform.SetParent(Root.transform, worldPositionStays: false);
			Panel = panelObject.AddComponent<Image>();
			Stretch(panelObject.GetComponent<RectTransform>());
			GameObject textObject = new GameObject("Text");
			textObject.layer = UiLayer;
			textObject.transform.SetParent(Root.transform, worldPositionStays: false);
			try
			{
				Text = textObject.AddComponent<TextMeshProUGUI>();
				TMP_FontAsset gameFont = Font();
				if ((object)gameFont != null)
				{
					Text.font = gameFont;
				}
				Text.alignment = TextAlignmentOptions.Center;
				Text.fontSize = size.y * pixelsPerMetre * 0.45f;
				Text.enableAutoSizing = true;
				Text.fontSizeMin = 8f;
				Text.fontSizeMax = size.y * pixelsPerMetre * 0.5f;
				Text.color = Color.white;
				Text.raycastTarget = false;
				RectTransform component = textObject.GetComponent<RectTransform>();
				Stretch(component);
				component.offsetMin = new Vector2(6f, 2f);
				component.offsetMax = new Vector2(-6f, -2f);
			}
			catch
			{
				Text = null;
			}
			Panel.raycastTarget = false;
			SetTint(new Color(0.08f, 0.1f, 0.14f, 0.85f));
		}

		internal void SetText(string value)
		{
			if ((object)Text != null && !string.Equals(value, shown, StringComparison.Ordinal))
			{
				shown = value;
				Text.text = value;
			}
		}

		internal void SetTint(Color color)
		{
			if (!(color == tint))
			{
				tint = color;
				Panel.color = color;
			}
		}

		internal void SetActive(bool active)
		{
			if (Root.activeSelf != active)
			{
				Root.SetActive(active);
			}
		}

		private static void Stretch(RectTransform rect)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
		}
	}

	private static Shader? unlit;

	private static Shader? lit;

	private static TMP_FontAsset? font;

	private static bool fontSearched;

	private static float nextFontSearch;

	internal static int UiLayer = 5;

	internal static bool HideHints;

	private static Shader? FindShader(ref Shader? cache, params string[] names)
	{
		if ((object)cache != null && cache != null)
		{
			return cache;
		}
		for (int i = 0; i < names.Length; i++)
		{
			Shader shader = Shader.Find(names[i]);
			if ((object)shader != null && shader != null)
			{
				cache = shader;
				return shader;
			}
		}
		return null;
	}

	internal static Material Unlit(Color color)
	{
		Shader shader = FindShader(ref unlit, "Universal Render Pipeline/Unlit", "UI/Default", "Sprites/Default") ?? FindShader(ref lit, "Universal Render Pipeline/Lit");
		Material material = (((object)shader == null) ? new Material(Canvas.GetDefaultCanvasMaterial()) : new Material(shader));
		SetColor(material, color);
		return material;
	}

	internal static Material Transparent(Color color)
	{
		Shader shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
		Material obj = (((object)shader == null) ? Unlit(color) : new Material(shader));
		SetColor(obj, color);
		obj.renderQueue = 3000;
		return obj;
	}

	internal static Material Overlay(Color color)
	{
		Material material = Transparent(color);
		material.renderQueue = 4900;
		if (material.HasProperty("unity_GUIZTestMode"))
		{
			material.SetInt("unity_GUIZTestMode", 8);
		}
		material.SetInt("unity_GUIZTestMode", 8);
		return material;
	}

	internal static Material Lit(Color color)
	{
		Shader shader = FindShader(ref lit, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit");
		if ((object)shader == null)
		{
			return Unlit(color);
		}
		Material material = new Material(shader);
		SetColor(material, color);
		return material;
	}

	internal static void SetColor(Material material, Color color)
	{
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", color);
		}
		if (material.HasProperty("_Color"))
		{
			material.SetColor("_Color", color);
		}
	}

	internal static GameObject Primitive(PrimitiveType type, string name, Transform? parent, Material material)
	{
		GameObject shape = GameObject.CreatePrimitive(type);
		shape.name = name;
		Collider collider = shape.GetComponent<Collider>();
		if ((object)collider != null && collider != null)
		{
			UnityEngine.Object.Destroy(collider);
		}
		if ((object)parent != null)
		{
			shape.transform.SetParent(parent, worldPositionStays: false);
		}
		MeshRenderer component = shape.GetComponent<MeshRenderer>();
		component.sharedMaterial = material;
		component.shadowCastingMode = ShadowCastingMode.Off;
		component.receiveShadows = false;
		return shape;
	}

	internal static TMP_FontAsset? Font()
	{
		if ((object)font != null && font != null)
		{
			return font;
		}
		if (fontSearched && Time.unscaledTime < nextFontSearch)
		{
			return null;
		}
		fontSearched = true;
		nextFontSearch = Time.unscaledTime + 3f;
		Il2CppArrayBase<TextMeshProUGUI> texts = UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
		if (texts == null)
		{
			return null;
		}
		for (int index = 0; index < texts.Length; index++)
		{
			TMP_FontAsset candidate = texts[index]?.font;
			if ((object)candidate != null && candidate != null)
			{
				font = candidate;
				break;
			}
		}
		return font;
	}

	internal static void SetActive(GameObject? target, bool active)
	{
		if ((object)target != null && target != null && target.activeSelf != active)
		{
			target.SetActive(active);
		}
	}
}
