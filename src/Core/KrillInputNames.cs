using System;
using System.Collections.Generic;
using System.Globalization;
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

		/// <summary>
		/// The bind a shared-form key stands for, in KRILL's logical codes: for keys
		/// that come from ELK. Null when an element is malformed or names a device
		/// KRILL does not know (register it first: KrillJoysticks.Register).
		/// </summary>
		public static KrillBind BindOf(string key)
		{
			if (string.IsNullOrEmpty(key))
			{
				return null;
			}
			string[] parts = key.Split(Separator);
			KrillBind bind = new KrillBind();
			for (int i = 0; i < parts.Length; i++)
			{
				KeyCode code = CodeOf(parts[i]);
				if (code == KeyCode.None)
				{
					return null;
				}
				if (i == parts.Length - 1)
				{
					bind.primary = code;
				}
				else
				{
					bind.modifiers.Add(code);
				}
			}
			return bind;
		}

		/// <summary>Device name of a "B&lt;n&gt;@&lt;device name&gt;" element, null for any other element.</summary>
		public static string DeviceOf(string element)
		{
			int at = element != null ? element.IndexOf('@') : -1;
			return at > 1 && element[0] == 'B' ? element.Substring(at + 1) : null;
		}

		/// <summary>Readable text of a key whose bind cannot be built: "Name.Bn" for a button, the element as is otherwise.</summary>
		public static string RawOf(string key)
		{
			string[] parts = (key ?? "").Split(Separator);
			for (int i = 0; i < parts.Length; i++)
			{
				string device = DeviceOf(parts[i]);
				if (device != null)
				{
					parts[i] = device + "." + parts[i].Substring(0, parts[i].IndexOf('@'));
				}
			}
			return string.Join("+", parts);
		}

		private static KeyCode CodeOf(string element)
		{
			string device = DeviceOf(element);
			if (device != null)
			{
				KrillJoysticks.Device d = KrillJoysticks.ByName(device);
				string number = element.Substring(1, element.IndexOf('@') - 1);
				if (d == null || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int button)
					|| button >= KrillJoysticks.ButtonsPerJoystick)
				{
					return KeyCode.None;
				}
				return KrillJoysticks.Code(d.index, button);
			}
			// Enum.TryParse also takes numbers: only names are a key in the shared form.
			if (string.IsNullOrEmpty(element) || !char.IsLetter(element[0]) || !Enum.TryParse(element, out KeyCode code))
			{
				return KeyCode.None;
			}
			return code;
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

		/// <summary>Every key (shared form) that has a name now, removed names excluded.</summary>
		public static List<string> NamedKeys()
		{
			EnsureLoaded();
			List<string> keys = new List<string>();
			foreach (KeyValuePair<string, Entry> kv in entries)
			{
				if (kv.Value.name.Length > 0)
				{
					keys.Add(kv.Key);
				}
			}
			return keys;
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

		// ------------------------------------------------------ shared with ELK

		/// <summary>Every saved entry, removed names included (empty name): {"input", key, name, date} for KrillShared.ExportNames.</summary>
		internal static List<string[]> Export()
		{
			EnsureLoaded();
			List<string[]> list = new List<string[]>();
			foreach (KeyValuePair<string, Entry> kv in entries)
			{
				list.Add(new[] { "input", kv.Key, kv.Value.name, kv.Value.date.ToString(CultureInfo.InvariantCulture) });
			}
			return list;
		}

		/// <summary>
		/// Import of one name from ELK: applied only if strictly newer than the entry
		/// here (none = oldest of all), kept with the received date, an empty name
		/// removes. Not saved: the caller saves once with SaveImported.
		/// </summary>
		internal static bool Apply(string key, string name, long date)
		{
			string clean = Normalize(name);
			if (string.IsNullOrEmpty(key) || key.Contains("{") || key.Contains("}") || Array.IndexOf(key.Split(Separator), "") >= 0)
			{
				return false;
			}
			if (clean == null)
			{
				Debug.LogWarning("[KRILL] name from ELK ignored, not a valid name: '" + name + "' for " + key.Replace(Separator, '+'));
				return false;
			}
			EnsureLoaded();
			if (entries.TryGetValue(key, out Entry e) && date <= e.date)
			{
				return false;
			}
			entries[key] = new Entry { name = clean, date = date };
			return true;
		}

		internal static void SaveImported()
		{
			EnsureLoaded();
			Save();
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
				if (parts.Length == 0 || name == null || !long.TryParse(node.GetValue("date"), NumberStyles.Integer, CultureInfo.InvariantCulture, out date))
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
				entry.AddValue("date", kv.Value.date.ToString(CultureInfo.InvariantCulture));
			}
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
			root.Save(FilePath);
		}
	}
}
