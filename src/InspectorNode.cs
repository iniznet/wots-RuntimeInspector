using System;
using System.Collections.Generic;

namespace RuntimeInspector
{
	public class InspectorNode
	{
		public string Path;

		public string Kind;

		public string TypeName;

		public List<InspectorMember> Members = new List<InspectorMember>();

		public List<InspectorNode> Children = new List<InspectorNode>();
	}
}
