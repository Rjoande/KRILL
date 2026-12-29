using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace KRILL.UI
{
	/// <summary>
	/// "Name a key…" in the keys and controllers section: captures any key or
	/// combination, bound or not, and puts its row first in the list with the name
	/// field focused. A key nothing uses stays listed for as long as it has a name.
	/// </summary>
	public partial class KrillWindow
	{
		/// <summary>The last key captured for naming, pinned first in the list until the next one or until the window closes.</summary>
		private KrillBind namingBind;

		/// <summary>The pinned row's name field while it still has to receive the focus, else null.</summary>
		private InputField namingFieldToFocus;
		private bool focusNamingField;

		private void BuildKeysHeader(Transform parent, string text)
		{
			GameObject row = KrillUi.Go("KeysHeader", parent);
			KrillUi.Horizontal(row, 0, 8f);
			KrillUi.Size(row, -1f, 18f);
			Text head = KrillUi.Label(row.transform, text, 10, KrillUi.Faint, TextAnchor.MiddleLeft, FontStyle.Bold);
			KrillUi.Size(head.gameObject, 0f, 18f, 1f);
			KrillUi.TextButton(row.transform, Loc("#LOC_KRILL_ui_nameKey"), StartNamingCapture, KrillUi.Panel2, KrillUi.GreenHi, 10, 0f, 18f);
		}

		private void StartNamingCapture()
		{
			pendingRemovePart = false;
			ScreenMessages.PostScreenMessage(Loc("#LOC_KRILL_ui_nameKeyStart"), 3f, ScreenMessageStyle.UPPER_CENTER);
			// There is no bind to clear here, so Delete ends the capture like Escape.
			KrillCapture.Begin(OnNamingCaptured, OnNamingCancelled, OnNamingCancelled);
		}

		private static void OnNamingCancelled()
		{
			ScreenMessages.PostScreenMessage(Loc("#LOC_KRILL_ui_captureCancelled"), 3f, ScreenMessageStyle.UPPER_CENTER);
		}

		private void OnNamingCaptured(KrillBind bind)
		{
			namingBind = bind;
			focusNamingField = true;
			RebuildContent();
		}

		/// <summary>Appends the keys that have a name but no use in the list.</summary>
		private static void AddNamedRows(List<InputRow> rows)
		{
			List<InputRow> named = new List<InputRow>();
			foreach (string key in KrillInputNames.NamedKeys())
			{
				if (rows.Exists(r => r.key == key))
				{
					continue;
				}
				// No bind when the key's controller has been forgotten: still nameable.
				KrillBind bind = KrillInputNames.BindOf(key);
				InputRow row = new InputRow { bind = bind, key = key, raw = bind != null ? bind.Describe() : KrillInputNames.RawOf(key) };
				row.uses.Add(Loc("#LOC_KRILL_ui_inputUseNamed"));
				named.Add(row);
			}
			named.Sort((x, y) => string.CompareOrdinal(x.raw, y.raw));
			rows.AddRange(named);
		}

		/// <summary>Moves the row of the key captured for naming to the top, or creates it when nothing uses the key and it has no name yet.</summary>
		private void PinNamingRow(List<InputRow> rows)
		{
			if (namingBind == null)
			{
				return;
			}
			string key = KrillInputNames.KeyOf(namingBind);
			string raw = namingBind.Describe();
			InputRow row = rows.Find(r => key != null ? r.key == key : r.key == null && r.raw == raw);
			if (row == null)
			{
				row = new InputRow { bind = namingBind, key = key, raw = raw };
				if (key != null)
				{
					row.uses.Add(Loc("#LOC_KRILL_ui_inputUseNew"));
				}
			}
			else
			{
				rows.Remove(row);
			}
			row.pinned = true;
			rows.Insert(0, row);
		}

		/// <summary>Called once no capture holds the keyboard any more, i.e. with the captured key released: focused earlier, the field would be typed into by the key itself.</summary>
		private void FocusNamingField()
		{
			if (!focusNamingField)
			{
				return;
			}
			focusNamingField = false;
			if (namingFieldToFocus != null)
			{
				namingFieldToFocus.ActivateInputField();
			}
			namingFieldToFocus = null;
		}
	}
}
