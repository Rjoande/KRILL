using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KRILL
{
	/// <summary>
	/// Public, read-only entry points for other mods, called by reflection: common
	/// types only, so no compile-time reference is needed. Contract shared with ELK
	/// (same author). Every method loads KRILL's own files first if no KRILL scene
	/// has, never calls another mod, and turns its own exceptions into one warning
	/// and an empty list. Signatures never change once released; methods may be added.
	/// </summary>
	public static class KrillShared
	{
		/// <summary>
		/// What in KRILL fires with this combination? primary and modifiers are
		/// physical codes (modifiers may be empty, never null). KRILL's own binds only
		/// (extended groups, set jumps while stock's action sets are on, axis +/- keys),
		/// compared on the codes their devices have now with the nested-modifiers rule;
		/// groups 1-10 are stock keys. Ready labels such as "KRILL group 15 (Lasers)";
		/// empty list = nothing.
		/// </summary>
		public static List<string> DescribeBindsOn(KeyCode primary, KeyCode[] modifiers)
		{
			List<string> hits = new List<string>();
			try
			{
				if (primary == KeyCode.None)
				{
					return hits;
				}
				KrillBind asked = new KrillBind { primary = primary };
				if (modifiers != null)
				{
					asked.modifiers.AddRange(modifiers);
				}
				foreach (KeyValuePair<int, KrillBind> kv in KrillKeymap.Binds)
				{
					AddHit(hits, asked, kv.Value, "KRILL group " + kv.Key);
				}
				if (GameSettings.ADDITIONAL_ACTION_GROUPS)
				{
					foreach (KeyValuePair<int, KrillBind> kv in KrillSetKeymap.Binds)
					{
						AddHit(hits, asked, kv.Value, "KRILL set-jump " + kv.Key);
					}
				}
				foreach (KeyValuePair<int, KrillAxisKeys.Pair> kv in KrillAxisKeys.Binds)
				{
					AddHit(hits, asked, kv.Value.plus, "KRILL axis " + kv.Key + " + key");
					AddHit(hits, asked, kv.Value.minus, "KRILL axis " + kv.Key + " - key");
				}
			}
			catch (Exception e)
			{
				Debug.LogWarning("[KRILL] KrillShared.DescribeBindsOn failed: " + e.Message);
				hits.Clear();
			}
			return hits;
		}

		private static void AddHit(List<string> hits, KrillBind asked, KrillBind own, string what)
		{
			KrillBind physical = own != null ? own.ToPhysical() : null;
			if (physical != null && asked.ConflictsWith(physical))
			{
				hits.Add(what + " (" + KrillInputNames.Display(own) + ")");
			}
		}

		/// <summary>
		/// Every name KRILL keeps, as {type, key, name, date}. "device": key = device
		/// name, name = label, date 0 = automatic label; every known controller.
		/// "input": key = combination in the shared form (elements joined by '\n'),
		/// name = the player's name, "" = removed. date = UTC ticks of the change,
		/// invariant text. Unknown types are for the reader to skip.
		/// </summary>
		public static List<string[]> ExportNames()
		{
			List<string[]> list = new List<string[]>();
			try
			{
				foreach (KrillJoysticks.Device d in KrillJoysticks.Devices)
				{
					list.Add(new[] { "device", d.name, d.label, d.date.ToString(CultureInfo.InvariantCulture) });
				}
				list.AddRange(KrillInputNames.Export());
			}
			catch (Exception e)
			{
				Debug.LogWarning("[KRILL] KrillShared.ExportNames failed: " + e.Message);
				list.Clear();
			}
			return list;
		}
	}
}
