using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace RuntimeInspector
{
	internal class InspectorConfig
	{
		public InspectorConfig(ConfigFile file)
		{
			this.InspectShortcut = file.Bind<KeyboardShortcut>("Input", "InspectShortcut", new KeyboardShortcut((KeyCode)323, new KeyCode[] { (KeyCode)308 }), "Hold modifier(s) and click to inspect the object under the cursor.");
			this.ToggleOverlayShortcut = file.Bind<KeyboardShortcut>("Input", "ToggleOverlayShortcut", new KeyboardShortcut((KeyCode)289, new KeyCode[0]), "Toggle the on-screen inspector overlay.");
			this.MaxHierarchyDepth = file.Bind<int>("Traversal", "MaxHierarchyDepth", 2, "How many levels of children to include (0 = selected object only).");
			this.MaxChildrenPerNode = file.Bind<int>("Traversal", "MaxChildrenPerNode", 32, "Maximum number of children processed per transform to avoid huge dumps.");
			this.IncludeInactiveChildren = file.Bind<bool>("Traversal", "IncludeInactiveChildren", true, "Whether to include inactive child objects.");
			this.IncludeNonPublicMembers = file.Bind<bool>("Members", "IncludeNonPublicMembers", false, "Read non-public fields/properties as well (may throw more often).");
			this.MaxCollectionPreview = file.Bind<int>("Members", "MaxCollectionPreview", 8, "Maximum items shown from enumerable values.");
			this.MaxStringLength = file.Bind<int>("Members", "MaxStringLength", 256, "Maximum number of characters kept when printing strings.");
			this.SkipWhenPointerOverUi = file.Bind<bool>("Input", "SkipWhenPointerOverUI", true, "Skip selection if the pointer is currently over a UI element.");
			this.ExportRelativePath = file.Bind<string>("Export", "ExportRelativePath", Path.Combine("RuntimeInspector", "last_snapshot.json"), "Relative path under BepInEx folder where snapshots are written.");
			this.ExportDirectoryRoot = file.Bind<string>("Export", "ExportDirectoryRoot", Path.Combine("RuntimeInspector", "exports"), "Root folder (under BepInEx) where modular snapshot exports are stored.");
		}

		public readonly ConfigEntry<KeyboardShortcut> InspectShortcut;

		public readonly ConfigEntry<KeyboardShortcut> ToggleOverlayShortcut;

		public readonly ConfigEntry<int> MaxHierarchyDepth;

		public readonly ConfigEntry<int> MaxChildrenPerNode;

		public readonly ConfigEntry<bool> IncludeInactiveChildren;

		public readonly ConfigEntry<bool> IncludeNonPublicMembers;

		public readonly ConfigEntry<int> MaxCollectionPreview;

		public readonly ConfigEntry<int> MaxStringLength;

		public readonly ConfigEntry<bool> SkipWhenPointerOverUi;

		public readonly ConfigEntry<string> ExportRelativePath;

		public readonly ConfigEntry<string> ExportDirectoryRoot;
	}
}
