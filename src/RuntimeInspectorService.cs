using System;

namespace RuntimeInspector
{
	public static class RuntimeInspectorService
	{
		public static InspectorSnapshot LastSnapshot { get; private set; }

		public static event Action<InspectorSnapshot> SnapshotUpdated;

		internal static void Publish(InspectorSnapshot snapshot)
		{
			RuntimeInspectorService.LastSnapshot = snapshot;
			Action<InspectorSnapshot> snapshotUpdated = RuntimeInspectorService.SnapshotUpdated;
			if (snapshotUpdated != null)
			{
				snapshotUpdated(snapshot);
			}
		}
	}
}
