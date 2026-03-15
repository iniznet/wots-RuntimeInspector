using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuntimeInspector
{
	public class InspectorSnapshot
	{
		public GameObject Root;

		public string SceneName;

		public string Path;

		public DateTime TimestampUtc;

		public List<InspectorNode> Nodes;

		public List<string> RenderedLines;
	}
}
