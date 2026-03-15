using System;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RuntimeInspector
{
	[BepInProcess("WarOnTheSea.exe")]
	[BepInPlugin("iniznet.runtimeinspector", "Runtime Inspector", "0.1.0")]
	public class RuntimeInspectorPlugin : BaseUnityPlugin
	{
		private void Awake()
		{
			RuntimeInspectorPlugin.Log = base.Logger;
			RuntimeInspectorPlugin.ConfigValues = new InspectorConfig(base.Config);
			GameObject gameObject = new GameObject("RuntimeInspectorBehaviour");
			Object.DontDestroyOnLoad(gameObject);
			this._behaviour = gameObject.AddComponent<RuntimeInspectorBehaviour>();
			this._behaviour.Initialise(RuntimeInspectorPlugin.ConfigValues);
			base.Logger.LogInfo("Runtime Inspector 0.1.0 loaded. Alt+Click to inspect, F8 to toggle overlay by default.");
		}

		public const string Guid = "iniznet.runtimeinspector";

		public const string Name = "Runtime Inspector";

		public const string Version = "0.1.0";

		internal static ManualLogSource Log;

		internal static InspectorConfig ConfigValues;

		private RuntimeInspectorBehaviour _behaviour;
	}
}
