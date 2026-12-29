using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KRILL.UI
{
	/// <summary>
	/// Code-built UGUI factory, ported verbatim from KRAB's KrabUi: palette,
	/// metrics and behavior are identical on purpose, so keep the two in sync if
	/// the shared look ever changes.
	/// </summary>
	public static class KrillUi
	{
		// Palette
		public static readonly Color Win = FromHex("262a30");
		public static readonly Color Panel = FromHex("2f343b");
		public static readonly Color Panel2 = FromHex("363c44");
		public static readonly Color Inset = FromHex("1b1e23");
		public static readonly Color Line = FromHex("454c56");
		public static readonly Color HeadA = FromHex("3b424c");
		public static readonly Color Tan = FromHex("d7ddc4");
		public static readonly Color TanDim = FromHex("a3ab8f");
		public static readonly Color Text = FromHex("ccd0d5");
		public static readonly Color Muted = FromHex("aeb3ba");
		public static readonly Color Faint = FromHex("90959c");
		public static readonly Color Green = FromHex("9dc23e");
		public static readonly Color GreenHi = FromHex("b9e34f");
		public static readonly Color Malachite = FromHex("c3ea54");
		public static readonly Color Warn = FromHex("d9a441");
		public static readonly Color Danger = FromHex("c8724c");

		private static Font font;

		public static Font Font
		{
			get
			{
				if (font == null)
				{
					font = UnityEngine.Font.CreateDynamicFontFromOSFont(
						new[] { "Segoe UI", "Verdana", "Arial" }, 14);
				}
				return font;
			}
		}

		private static Color FromHex(string hex)
		{
			byte r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
			byte g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
			byte b = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
			return new Color32(r, g, b, 255);
		}

		public static GameObject Go(string name, Transform parent)
		{
			GameObject go = new GameObject(name, typeof(RectTransform));
			go.transform.SetParent(parent, false);
			return go;
		}

		/// <summary>
		/// Moves a root canvas out of the overlay and into KSP's UI camera stack,
		/// <paramref name="depthBehind"/> units behind the stock dialog canvas: above
		/// the game UI but under the pause menu and every stock popup (an overlay
		/// canvas is drawn after every camera, so always on top). Camera, sorting
		/// layer, order and GameObject layer are copied from the dialog canvas at
		/// runtime, since they live in the prefab. Returns false, leaving the canvas
		/// an overlay, if that canvas is missing or not camera-space.
		/// Same helper as Situational Awareness's SaUi.PlaceBehindDialogs.
		/// </summary>
		public static bool PlaceBehindDialogs(Canvas canvas, float depthBehind)
		{
			KSP.UI.UIMasterController master = KSP.UI.UIMasterController.Instance;
			Canvas dialogs = master != null ? master.dialogCanvas : null;
			if (dialogs == null) return false;
			Canvas root = dialogs.rootCanvas != null ? dialogs.rootCanvas : dialogs;
			Camera camera = root.worldCamera;
			if (root.renderMode != RenderMode.ScreenSpaceCamera || camera == null) return false;

			canvas.renderMode = RenderMode.ScreenSpaceCamera;
			canvas.worldCamera = camera;
			canvas.sortingLayerID = dialogs.sortingLayerID;
			float distance = root.planeDistance + depthBehind;
			if (distance < camera.farClipPlane)
			{
				canvas.sortingOrder = dialogs.sortingOrder;
				canvas.planeDistance = distance;
			}
			else
			{
				// No room behind the dialogs: fall back on the sort order alone.
				canvas.sortingOrder = dialogs.sortingOrder - 1;
				canvas.planeDistance = root.planeDistance;
			}
			canvas.gameObject.layer = dialogs.gameObject.layer;
			return true;
		}

		public static Image Panel_(string name, Transform parent, Color color)
		{
			Image image = Go(name, parent).AddComponent<Image>();
			image.color = color;
			return image;
		}

		/// <summary>Panel with a 1px border: border-colored back + inset front. The fill child ignores layout groups so a layout can live on the panel itself.</summary>
		public static RectTransform Bordered(string name, Transform parent, Color fill, Color border)
		{
			Image back = Panel_(name, parent, border);
			Image front = Panel_("Fill", back.transform, fill);
			Stretch(front.rectTransform, 1f);
			front.raycastTarget = false;
			front.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			return back.rectTransform;
		}

		public static void Stretch(RectTransform rect, float margin = 0f)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = new Vector2(margin, margin);
			rect.offsetMax = new Vector2(-margin, -margin);
		}

		public static Text Label(Transform parent, string text, int size, Color color,
			TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
		{
			Text label = Go("Label", parent).AddComponent<Text>();
			label.font = Font;
			label.fontSize = size;
			label.fontStyle = style;
			label.color = color;
			label.alignment = anchor;
			label.horizontalOverflow = HorizontalWrapMode.Overflow;
			label.verticalOverflow = VerticalWrapMode.Overflow;
			label.text = text;
			label.raycastTarget = false;
			return label;
		}

		public static Button TextButton(Transform parent, string text, UnityAction onClick,
			Color background, Color textColor, int fontSize = 13, float width = 0f, float height = 24f)
		{
			Image image = Panel_("Button", parent, background);
			Button button = image.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			ColorBlock colors = button.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
			colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
			button.colors = colors;
			button.onClick.AddListener(onClick);
			HorizontalLayoutGroup inner = image.gameObject.AddComponent<HorizontalLayoutGroup>();
			inner.padding = new RectOffset(10, 10, 3, 3);
			inner.childAlignment = TextAnchor.MiddleCenter;
			inner.childForceExpandWidth = false;
			inner.childForceExpandHeight = false;
			inner.childControlWidth = true;
			inner.childControlHeight = true;
			Label(image.transform, text, fontSize, textColor, TextAnchor.MiddleCenter);
			LayoutElement le = image.gameObject.AddComponent<LayoutElement>();
			le.preferredHeight = height;
			if (width > 0f)
			{
				le.preferredWidth = width;
			}
			return button;
		}

		/// <summary>
		/// Same visual as TextButton but with separate press/release callbacks, for
		/// controls that track "held". The release is also guaranteed by the button's
		/// own lifecycle, so a rebuild mid-press can never orphan it.
		/// </summary>
		public static void HoldButton(Transform parent, string text, UnityAction onPress, UnityAction onRelease,
			Color background, Color textColor, int fontSize = 13, float width = 0f, float height = 24f)
		{
			Image image = Panel_("Button", parent, background);
			Button button = image.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			ColorBlock colors = button.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
			colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
			button.colors = colors;
			HorizontalLayoutGroup inner = image.gameObject.AddComponent<HorizontalLayoutGroup>();
			inner.padding = new RectOffset(10, 10, 3, 3);
			inner.childAlignment = TextAnchor.MiddleCenter;
			inner.childForceExpandWidth = false;
			inner.childForceExpandHeight = false;
			inner.childControlWidth = true;
			inner.childControlHeight = true;
			Label(image.transform, text, fontSize, textColor, TextAnchor.MiddleCenter);
			LayoutElement le = image.gameObject.AddComponent<LayoutElement>();
			le.preferredHeight = height;
			if (width > 0f)
			{
				le.preferredWidth = width;
			}

			HoldTracker tracker = image.gameObject.AddComponent<HoldTracker>();
			tracker.onPress = onPress;
			tracker.onRelease = onRelease;
		}

		/// <summary>Press/release tracker for HoldButton. Left button only, matching Selectable's own press handling on the same object.</summary>
		private class HoldTracker : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
		{
			public UnityAction onPress;
			public UnityAction onRelease;
			private bool pressed;

			public void OnPointerDown(PointerEventData eventData)
			{
				if (eventData.button != PointerEventData.InputButton.Left || pressed)
				{
					return;
				}
				pressed = true;
				onPress?.Invoke();
			}

			public void OnPointerUp(PointerEventData eventData)
			{
				if (eventData.button == PointerEventData.InputButton.Left)
				{
					Release();
				}
			}

			private void OnDisable()
			{
				Release();
			}

			private void Release()
			{
				if (!pressed)
				{
					return;
				}
				pressed = false;
				onRelease?.Invoke();
			}
		}

		/// <summary>
		/// Horizontal slider in the shared skin. `onChanged` fires on every
		/// player-driven change, never on SetValueWithoutNotify; `onPress`/`onRelease`
		/// track the mouse so a Spring axis can start its return ramp on release.
		/// </summary>
		public static Slider Slider(Transform parent, float min, float max, float value, float width, float height,
			UnityAction<float> onChanged, UnityAction onPress = null, UnityAction onRelease = null, bool readOnly = false)
		{
			RectTransform root = Bordered("Slider", parent, Inset, Line);
			Size(root.gameObject, width, height);

			GameObject fillArea = Go("FillArea", root);
			RectTransform fillAreaRect = (RectTransform)fillArea.transform;
			Stretch(fillAreaRect, 2f);
			// A read-only slider is drawn in the muted greys of the rest of the skin:
			// Selectable's disabledColor only tints the handle and leaves the fill live.
			Image fill = Panel_("Fill", fillArea.transform, readOnly ? Faint : Green);
			fill.raycastTarget = false;
			Stretch(fill.rectTransform);

			GameObject handleArea = Go("HandleArea", root);
			RectTransform handleAreaRect = (RectTransform)handleArea.transform;
			handleAreaRect.anchorMin = Vector2.zero;
			handleAreaRect.anchorMax = Vector2.one;
			handleAreaRect.offsetMin = new Vector2(4f, 1f);
			handleAreaRect.offsetMax = new Vector2(-4f, -1f);
			Image handle = Panel_("Handle", handleArea.transform, readOnly ? Muted : Tan);
			handle.rectTransform.sizeDelta = new Vector2(8f, 0f);

			Slider slider = root.gameObject.AddComponent<Slider>();
			slider.targetGraphic = handle;
			slider.fillRect = fill.rectTransform;
			slider.handleRect = handle.rectTransform;
			slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
			slider.minValue = min;
			slider.maxValue = max;
			slider.wholeNumbers = false;
			slider.value = value;
			slider.interactable = !readOnly;
			ColorBlock colors = slider.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
			colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
			colors.disabledColor = new Color(0.7f, 0.7f, 0.7f);
			slider.colors = colors;
			slider.onValueChanged.AddListener(onChanged);

			if (onPress != null || onRelease != null)
			{
				HoldTracker tracker = root.gameObject.AddComponent<HoldTracker>();
				tracker.onPress = onPress;
				tracker.onRelease = onRelease;
			}
			return slider;
		}

		public static VerticalLayoutGroup Vertical(GameObject go, int padding, float spacing,
			bool childForceExpandWidth = true)
		{
			VerticalLayoutGroup group = go.AddComponent<VerticalLayoutGroup>();
			group.padding = new RectOffset(padding, padding, padding, padding);
			group.spacing = spacing;
			group.childForceExpandWidth = childForceExpandWidth;
			group.childForceExpandHeight = false;
			group.childControlWidth = true;
			group.childControlHeight = true;
			return group;
		}

		public static HorizontalLayoutGroup Horizontal(GameObject go, int padding, float spacing)
		{
			HorizontalLayoutGroup group = go.AddComponent<HorizontalLayoutGroup>();
			group.padding = new RectOffset(padding, padding, padding, padding);
			group.spacing = spacing;
			group.childForceExpandWidth = false;
			group.childForceExpandHeight = false;
			group.childControlWidth = true;
			group.childControlHeight = true;
			group.childAlignment = TextAnchor.MiddleLeft;
			return group;
		}

		/// <summary>
		/// Keeps a label inside the rect the layout gives it. Pair it with a
		/// LayoutElement whose preferredWidth is 0: a Text reports its full unwrapped
		/// width as preferred, and the layout would shrink its siblings to fit it.
		/// </summary>
		public static void ClipText(Text label)
		{
			label.horizontalOverflow = HorizontalWrapMode.Wrap;
			label.verticalOverflow = VerticalWrapMode.Truncate;
		}

		public static LayoutElement Size(GameObject go, float width = -1f, float height = -1f, float flexibleWidth = -1f)
		{
			LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
			if (width >= 0f)
			{
				le.preferredWidth = width;
			}
			if (height >= 0f)
			{
				le.preferredHeight = height;
			}
			if (flexibleWidth >= 0f)
			{
				le.flexibleWidth = flexibleWidth;
			}
			return le;
		}

		public static GameObject Spacer(Transform parent, float flexible = 1f)
		{
			GameObject go = Go("Spacer", parent);
			LayoutElement le = go.AddComponent<LayoutElement>();
			le.flexibleWidth = flexible;
			return go;
		}

		/// <summary>Vertical scroll area of fixed height; returns the content transform to fill. Mouse wheel scrolls.</summary>
		public static RectTransform ScrollList(Transform parent, float height)
		{
			RectTransform outer = Bordered("Scroll", parent, Inset, Line);
			Size(outer.gameObject, -1f, height);

			GameObject viewportGo = Go("Viewport", outer);
			RectTransform viewport = (RectTransform)viewportGo.transform;
			Stretch(viewport, 1f);
			viewportGo.AddComponent<RectMask2D>();
			Image viewportImage = viewportGo.AddComponent<Image>();
			viewportImage.color = Color.clear;

			GameObject contentGo = Go("Content", viewport);
			RectTransform content = (RectTransform)contentGo.transform;
			content.anchorMin = new Vector2(0f, 1f);
			content.anchorMax = new Vector2(1f, 1f);
			content.pivot = new Vector2(0.5f, 1f);
			content.offsetMin = new Vector2(4f, 0f);
			content.offsetMax = new Vector2(-4f, 0f);
			Vertical(contentGo, 4, 3f);
			ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
			fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

			ScrollRect scroll = outer.gameObject.AddComponent<ScrollRect>();
			scroll.viewport = viewport;
			scroll.content = content;
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 22f;
			return content;
		}

		/// <summary>Small single-line text field, inset style. Locks keyboard input away from scene shortcuts while focused.</summary>
		public static InputField Field(Transform parent, string text, float width,
			UnityAction<string> onEndEdit)
		{
			RectTransform rect = Bordered("Field", parent, Inset, Line);
			Size(rect.gameObject, width, 19f);
			Text textComponent = Label(rect, text, 12, Text, TextAnchor.MiddleCenter);
			Stretch(textComponent.rectTransform, 3f);
			textComponent.supportRichText = false;
			InputField field = rect.gameObject.AddComponent<InputField>();
			field.targetGraphic = rect.GetComponent<Image>();
			field.textComponent = textComponent;
			field.text = text;
			field.lineType = InputField.LineType.SingleLine;
			field.caretWidth = 1;
			field.selectionColor = new Color(Green.r, Green.g, Green.b, 0.35f);
			field.onEndEdit.AddListener(value =>
			{
				InputLockManager.RemoveControlLock(TypingLock.LockId);
				onEndEdit(value);
			});
			rect.gameObject.AddComponent<TypingLock>();
			return field;
		}

		/// <summary>Grey italic text an empty field shows in place of its value.</summary>
		public static void Placeholder(InputField field, string text)
		{
			Text ph = Label(field.transform, text, 12, Faint, TextAnchor.MiddleCenter, FontStyle.Italic);
			Stretch(ph.rectTransform, 3f);
			ph.supportRichText = false;
			// Born in the state InputField would give it: switching it off later happens
			// inside the canvas layout pass, which Unity reports as an error.
			ph.enabled = string.IsNullOrEmpty(field.text);
			field.placeholder = ph;
		}

		/// <summary>Tiny square icon button. Stick to core Arrows (U+2190-21FF) or Dingbats: the dynamic OS font has no Supplemental Arrows-A.</summary>
		public static Button IconButton(Transform parent, string glyph, UnityAction onClick,
			Color textColor, float size = 20f)
		{
			Image image = Panel_("Icon", parent, Panel2);
			Button button = image.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			button.onClick.AddListener(onClick);
			int glyphSize = Mathf.Max(13, Mathf.RoundToInt(size * 0.8f));
			Text label = Label(image.transform, glyph, glyphSize, textColor, TextAnchor.MiddleCenter);
			Stretch(label.rectTransform);
			LayoutElement le = image.gameObject.AddComponent<LayoutElement>();
			le.preferredWidth = size;
			le.preferredHeight = size;
			return button;
		}

		private class TypingLock : MonoBehaviour, UnityEngine.EventSystems.ISelectHandler,
			UnityEngine.EventSystems.IDeselectHandler
		{
			public const string LockId = KrillLocks.TypingLockId;

			public void OnSelect(UnityEngine.EventSystems.BaseEventData eventData)
			{
				InputLockManager.SetControlLock(ControlTypes.KEYBOARDINPUT, LockId);
			}

			public void OnDeselect(UnityEngine.EventSystems.BaseEventData eventData)
			{
				InputLockManager.RemoveControlLock(LockId);
			}

			private void OnDisable()
			{
				InputLockManager.RemoveControlLock(LockId);
			}
		}
	}
}
