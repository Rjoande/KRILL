using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace KRILL
{
	/// <summary>
	/// Player-chosen names for single inputs and combinations ("Lasers" for
	/// VKBsim.B10), global like the keymaps. A name belongs to the INPUT, not to
	/// what it is bound to: recapturing a group onto a named key shows that name.
	///
	/// Keys are in the form shared with ELK (notes: elk-integration-design.md):
	/// one element per key, modifiers sorted as strings (ordinal) then the primary;
	/// a key is its KeyCode name, a button of a joystick known by name is
	/// "B&lt;n&gt;@&lt;device name&gt;" (n 0-based). In memory the elements are joined
	/// by '\n'; in the cfg each one is its own "key =" value. A removed name stays
	/// as an empty entry with its date, so the newest change keeps winning.
	/// </summary>
	public static class KrillInputNames
	{
		public const int MaxNameLength = 20;

		private const string RootNodeName = "KRILL_INPUT_NAMES";
		private const string EntryNodeName = "NAME";
		private const char Separator = '\n';

		private static readonly string FilePath =
			KSPUtil.ApplicationRootPath + "GameData/KRILL/PluginData/inputnames.cfg";

		private class Entry
		{
			public string name;
			public long date;
		}

		private static Dictionary<string, Entry> entries;

		// ------------------------------------------------------------- shared form

		/// <summary>One element in shared form, or null when it has none: a button of a joystick not known by name (bound by number only) or of "any joystick".</summary>
		public static string Element(KeyCode logical)
		{
			if (logical == KeyCode.None)
			{
				return null;
			}
			if (KrillJoysticks.IsSpecificButton(logical))
			{
				KrillJoysticks.Device d = KrillJoysticks.ByIndex(KrillJoysticks.JoystickOf(logical));
				return d != null ? "B" + KrillJoysticks.ButtonOf(logical) + "@" + d.name : null;
			}
			if (logical >= KeyCode.JoystickButton0 && logical < KeyCode.Joystick1Button0)
			{
				return null;
			}
			return logical.ToString();
		}

		/// <summary>Key of a whole bind in shared form, or null when any element has none.</summary>
		public static string KeyOf(KrillBind bind)
		{
			if (bind == null || bind.IsNone)
			{
				return null;
			}
			List<string> mods = new List<string>();
			foreach (KeyCode m in bind.modifiers)
			{
				string e = Element(m);
				if (e == null)
				{
					return null;
				}
				mods.Add(e);
			}
			string primary = Element(bind.primary);
			if (primary == null)
			{
				return null;
			}
			mods.Sort(StringComparer.Ordinal);
			mods.Add(primary);
			return string.Join(Separator.ToString(), mods.ToArray());
		}

		/// <summary>A bind of one key, for the stock KeyBindings (groups 1-10, stock axis keys).</summary>
		public static KrillBind Single(KeyCode logical)
		{
			return new KrillBind { primary = logical };
		}

		// ---------------------------------------------------------------- names

		/// <summary>The trimmed name if it is allowed (empty included: it removes the name), null if not.</summary>
		public static string Normalize(string name)
		{
			name = (name ?? "").Trim();
			if (name.Length > MaxNameLength || name.Contains("{") || name.Contains("}") || name.Contains("//"))
			{
				return null;
			}
			foreach (char c in name)
			{
				if (char.IsControl(c))
				{
					return null;
				}
			}
			return name;
		}

		/// <summary>The name given to this exact key (shared form), or null.</summary>
		public static string NameOf(string key)
		{
			EnsureLoaded();
			return key != null && entries.TryGetValue(key, out Entry e) && e.name.Length > 0 ? e.name : null;
		}

		/// <summary>Sets or removes (empty) the name of a key and saves, dated now. False, nothing written, when the name is not allowed.</summary>
		public static bool SetName(string key, string name)
		{
			string clean = Normalize(name);
			if (key == null || clean == null)
			{
				return false;
			}
			EnsureLoaded();
			if (entries.TryGetValue(key, out Entry e) && e.name == clean)
			{
				return true;
			}
			if (e == null && clean.Length == 0)
			{
				return true;
			}
			entries[key] = new Entry { name = clean, date = DateTime.UtcNow.Ticks };
			Save();
			return true;
		}

		// -------------------------------------------------------------- display

		/// <summary>
		/// The bind as the player names it: the combination's own name if it has one,
		/// else each key by its own name or as KrillBind.Describe writes it
		/// ("LeftShift+Lasers"). Modifiers keep their stored order, as Describe does.
		/// </summary>
		public static string Display(KrillBind bind)
		{
			if (bind == null || bind.IsNone)
			{
				return "-";
			}
			string own = NameOf(KeyOf(bind));
			if (own != null)
			{
				return own;
			}
			StringBuilder sb = new StringBuilder();
			foreach (KeyCode m in bind.modifiers)
			{
				sb.Append(DisplayKey(m)).Append('+');
			}
			sb.Append(DisplayKey(bind.primary));
			return sb.ToString();
		}

		/// <summary>Display() with the real keys in brackets when a name is involved: "Lasers (VKBsim.B10)". Where there is room: footer, messages, warnings.</summary>
		public static string DisplayWithRaw(KrillBind bind)
		{
			if (bind == null || bind.IsNone)
			{
				return "-";
			}
			string shown = Display(bind);
			string raw = bind.Describe();
			return shown == raw ? raw : shown + " (" + raw + ")";
		}

		private static string DisplayKey(KeyCode logical)
		{
			return NameOf(Element(logical)) ?? KrillJoysticks.Describe(logical);
		}

		// ---------------------------------------------------------- persistence

		private static void EnsureLoaded()
		{
			if (entries != null)
			{
				return;
			}
			entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
			if (!File.Exists(FilePath))
			{
				return;
			}
			ConfigNode root = ConfigNode.Load(FilePath)?.GetNode(RootNodeName);
			if (root == null)
			{
				return;
			}
			foreach (ConfigNode node in root.GetNodes(EntryNodeName))
			{
				string[] parts = node.GetValues("key");
				string name = Normalize(node.GetValue("name"));
				long date = 0;
				if (parts.Length == 0 || name == null || !long.TryParse(node.GetValue("date"), out date))
				{
					Debug.LogWarning("[KRILL] dropping malformed input name entry (key, a valid name and a date are required): " + node);
					continue;
				}
				entries[string.Join(Separator.ToString(), parts)] = new Entry { name = name, date = date };
			}
			Debug.Log("[KRILL] input names: " + entries.Count + " loaded from " + FilePath);
		}

		private static void Save()
		{
			ConfigNode root = new ConfigNode();
			ConfigNode node = root.AddNode(RootNodeName);
			foreach (KeyValuePair<string, Entry> kv in entries)
			{
				ConfigNode entry = node.AddNode(EntryNodeName);
				foreach (string part in kv.Key.Split(Separator))
				{
					entry.AddValue("key", part);
				}
				entry.AddValue("name", kv.Value.name);
				entry.AddValue("date", kv.Value.date.ToString(System.Globalization.CultureInfo.InvariantCulture));
			}
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
			root.Save(FilePath);
		}
	}
}
