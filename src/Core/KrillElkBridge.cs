using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace KRILL
{
	/// <summary>
	/// KRILL's side of the calls to ELK (same author; contract in notes:
	/// elk-integration-design.md): ELK.ElkShared by reflection, no compile-time
	/// reference. Looked up once per session; a missing ELK, class or method just
	/// turns that feature off, and an exception in ELK costs one warning.
	/// </summary>
	internal static class KrillElkBridge
	{
		private const string DllName = "ELK";
		private const string SharedType = "ELK.ElkShared";

		private static bool resolved;
		private static MethodInfo describeBindsOn;
		private static MethodInfo exportBinds;
		private static MethodInfo exportNames;

		private static void Resolve()
		{
			if (resolved)
			{
				return;
			}
			resolved = true;
			try
			{
				Assembly assembly = null;
				foreach (AssemblyLoader.LoadedAssembly la in AssemblyLoader.loadedAssemblies)
				{
					if (la != null && (la.name == DllName || la.dllName == DllName))
					{
						assembly = la.assembly;
						break;
					}
				}
				if (assembly == null)
				{
					return;
				}
				Type type = assembly.GetType(SharedType, false);
				if (type == null)
				{
					Debug.Log("[KRILL] ELK has no " + SharedType + " (older version): names and conflict warnings are not shared");
					return;
				}
				BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
				describeBindsOn = Returning<List<string>>(type.GetMethod("DescribeBindsOn", flags, null, new[] { typeof(KeyCode), typeof(KeyCode[]) }, null));
				exportBinds = Returning<List<string[]>>(type.GetMethod("ExportBinds", flags, null, Type.EmptyTypes, null));
				exportNames = Returning<List<string[]>>(type.GetMethod("ExportNames", flags, null, Type.EmptyTypes, null));
				Debug.Log("[KRILL] ELK shared methods: DescribeBindsOn " + Found(describeBindsOn) + ", ExportBinds " + Found(exportBinds)
					+ ", ExportNames " + Found(exportNames));
			}
			catch (Exception e)
			{
				Debug.LogWarning("[KRILL] ELK shared methods lookup failed: " + e.Message);
				describeBindsOn = exportBinds = exportNames = null;
			}
		}

		private static MethodInfo Returning<T>(MethodInfo m)
		{
			return m != null && m.ReturnType == typeof(T) ? m : null;
		}

		private static string Found(MethodInfo m)
		{
			return m != null ? "found" : "missing";
		}

		private static T Call<T>(MethodInfo m, object[] args, string what) where T : class
		{
			if (m == null)
			{
				return null;
			}
			try
			{
				return m.Invoke(null, args) as T;
			}
			catch (Exception e)
			{
				TargetInvocationException tie = e as TargetInvocationException;
				Debug.LogWarning("[KRILL] ELK " + what + " failed: " + (tie != null && tie.InnerException != null ? tie.InnerException.Message : e.Message));
				return null;
			}
		}

		/// <summary>True when an installed ELK lists its slots (ExportBinds), so the keys section shows them.</summary>
		public static bool ListsElkBinds
		{
			get { Resolve(); return exportBinds != null; }
		}

		/// <summary>ELK's slots that fire with this bind, as ready labels; empty when ELK is missing or a key of the bind is on a joystick not connected.</summary>
		public static List<string> DescribeBindsOn(KrillBind logical)
		{
			Resolve();
			List<string> hits = new List<string>();
			KrillBind physical = describeBindsOn != null && logical != null ? logical.ToPhysical() : null;
			if (physical == null)
			{
				return hits;
			}
			List<string> answer = Call<List<string>>(describeBindsOn, new object[] { physical.primary, physical.modifiers.ToArray() }, "DescribeBindsOn");
			if (answer != null)
			{
				hits.AddRange(answer);
			}
			return hits;
		}

		/// <summary>
		/// ELK's slots with a bind, {key, use}, well-formed entries only. Registers in
		/// devices.cfg the controllers that only ELK knows, so their label can be
		/// chosen here and their buttons get the "label.Bn" form.
		/// </summary>
		public static List<string[]> ExportBinds()
		{
			Resolve();
			List<string[]> list = new List<string[]>();
			List<string[]> answer = Call<List<string[]>>(exportBinds, null, "ExportBinds");
			if (answer == null)
			{
				return list;
			}
			foreach (string[] entry in answer)
			{
				if (entry == null || entry.Length < 2 || string.IsNullOrEmpty(entry[0]) || entry[1] == null)
				{
					continue;
				}
				foreach (string element in entry[0].Split('\n'))
				{
					string device = KrillInputNames.DeviceOf(element);
					if (device != null)
					{
						KrillJoysticks.Register(device);
					}
				}
				list.Add(entry);
			}
			return list;
		}

		/// <summary>
		/// ELK -> KRILL import, on entering every KRILL scene: names given in ELK
		/// (also before KRILL was installed) are taken where they are newer than
		/// KRILL's, with their own date, so a repeat changes nothing. ELK's
		/// controllers are registered first, so their labels can land.
		/// </summary>
		public static void ImportNames()
		{
			Resolve();
			if (exportNames == null)
			{
				return;
			}
			ExportBinds();
			List<string[]> received = Call<List<string[]>>(exportNames, null, "ExportNames");
			if (received == null)
			{
				return;
			}
			int labels = 0, names = 0;
			foreach (string[] entry in received)
			{
				if (entry == null || entry.Length < 4 || entry[1] == null
					|| !long.TryParse(entry[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long date) || date < 0)
				{
					continue;
				}
				if (entry[0] == "device" && KrillJoysticks.ImportLabel(entry[1], entry[2], date))
				{
					labels++;
				}
				else if (entry[0] == "input" && KrillInputNames.Apply(entry[1], entry[2], date))
				{
					names++;
				}
			}
			if (names > 0)
			{
				KrillInputNames.SaveImported();
			}
			if (labels > 0 || names > 0)
			{
				Debug.Log("[KRILL] names imported from ELK: " + names + " key name(s), " + labels + " joystick label(s)");
			}
		}
	}

	/// <summary>Runs the ELK -> KRILL name import on entering the editor, flight or the Space Center.</summary>
	[KSPAddon(KSPAddon.Startup.FlightEditorAndKSC, false)]
	public class KrillElkImport : MonoBehaviour
	{
		public void Start()
		{
			KrillElkBridge.ImportNames();
		}
	}
}
