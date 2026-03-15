using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RuntimeInspector
{
	internal class RuntimeInspectorBehaviour : MonoBehaviour
	{
		public void Initialise(InspectorConfig config)
		{
			this._config = config;
		}

		private void Update()
		{
			if (this._config == null)
			{
				return;
			}
			if (this._config.ToggleOverlayShortcut.Value.IsDown())
			{
				this._overlayVisible = !this._overlayVisible;
			}
			if (this._config.InspectShortcut.Value.IsDown())
			{
				this.TryInspectUnderCursor();
			}
		}

		private void TryInspectUnderCursor()
		{
			GameObject gameObject = this.TryRaycastUI();
			if (gameObject != null)
			{
				this.BuildSnapshot(gameObject.transform, true);
				return;
			}
			if (this._config.SkipWhenPointerOverUi.Value && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
			{
				return;
			}
			Camera camera = Camera.main;
			if (camera == null)
			{
				camera = Camera.current;
			}
			if (camera == null && Camera.allCamerasCount > 0)
			{
				camera = Camera.allCameras[0];
			}
			if (camera == null)
			{
				RuntimeInspectorPlugin.Log.LogWarning("RuntimeInspector: no camera available for raycast.");
				return;
			}
			Ray ray = camera.ScreenPointToRay(Input.mousePosition);
			RaycastHit raycastHit;
			if (Physics.Raycast(ray, out raycastHit, 100000f))
			{
				this.BuildSnapshot(raycastHit.collider.transform, true);
			}
		}

		private GameObject TryRaycastUI()
		{
			EventSystem current = EventSystem.current;
			if (current == null)
			{
				return null;
			}
			PointerEventData pointerEventData = new PointerEventData(current);
			pointerEventData.position = Input.mousePosition;
			List<RaycastResult> list = new List<RaycastResult>();
			foreach (GraphicRaycaster graphicRaycaster in Object.FindObjectsOfType<GraphicRaycaster>())
			{
				if (!(graphicRaycaster == null) && graphicRaycaster.isActiveAndEnabled)
				{
					list.Clear();
					graphicRaycaster.Raycast(pointerEventData, list);
					RaycastResult raycastResult = default(RaycastResult);
					bool flag = false;
					for (int j = 0; j < list.Count; j++)
					{
						RaycastResult raycastResult2 = list[j];
						if (!flag)
						{
							raycastResult = raycastResult2;
							flag = true;
						}
						else if (raycastResult2.sortingOrder > raycastResult.sortingOrder)
						{
							raycastResult = raycastResult2;
						}
						else if (raycastResult2.sortingOrder == raycastResult.sortingOrder && raycastResult2.depth > raycastResult.depth)
						{
							raycastResult = raycastResult2;
						}
						else if (raycastResult2.sortingOrder == raycastResult.sortingOrder && raycastResult2.depth == raycastResult.depth && raycastResult2.distance < raycastResult.distance)
						{
							raycastResult = raycastResult2;
						}
					}
					if (flag && raycastResult.gameObject != null)
					{
						return raycastResult.gameObject;
					}
				}
			}
			return null;
		}

		private void BuildSnapshot(Transform target, bool pushHistory)
		{
			if (target == null)
			{
				return;
			}
			if (pushHistory && this._current != null && this._current != target)
			{
				this._backStack.Push(this._current);
			}
			this._current = target;
			GameObject gameObject = target.gameObject;
			InspectorSnapshot inspectorSnapshot = new InspectorSnapshot();
			inspectorSnapshot.Root = gameObject;
			inspectorSnapshot.SceneName = gameObject.scene.name;
			inspectorSnapshot.Path = this.BuildTransformPath(gameObject.transform);
			inspectorSnapshot.TimestampUtc = DateTime.UtcNow;
			inspectorSnapshot.Nodes = new List<InspectorNode>();
			inspectorSnapshot.RenderedLines = new List<string>();
			this.AppendTransform(inspectorSnapshot.Nodes, inspectorSnapshot.RenderedLines, gameObject.transform, 0);
			this._snapshot = inspectorSnapshot;
			RuntimeInspectorService.Publish(inspectorSnapshot);
			RuntimeInspectorPlugin.Log.LogInfo(string.Concat(new string[] { "Inspected ", inspectorSnapshot.Path, " (scene: ", inspectorSnapshot.SceneName, ")" }));
		}

		private void AppendTransform(List<InspectorNode> nodes, List<string> lines, Transform transform, int depth)
		{
			if (transform == null)
			{
				return;
			}
			InspectorNode inspectorNode = new InspectorNode();
			inspectorNode.Path = this.BuildTransformPath(transform);
			inspectorNode.Kind = "GameObject";
			inspectorNode.TypeName = "GameObject";
			this.AddTransformMembers(inspectorNode, transform);
			nodes.Add(inspectorNode);
			this.AddLinesForNode(lines, inspectorNode, depth);
			Component[] components = transform.GetComponents<Component>();
			for (int i = 0; i < components.Length; i++)
			{
				InspectorNode inspectorNode2 = this.BuildComponentNode(components[i]);
				inspectorNode.Children.Add(inspectorNode2);
				this.AddLinesForNode(lines, inspectorNode2, depth + 1);
			}
			if (depth >= this._config.MaxHierarchyDepth.Value)
			{
				return;
			}
			int childCount = transform.childCount;
			int num = Mathf.Clamp(this._config.MaxChildrenPerNode.Value, 0, childCount);
			int num2 = 0;
			int num3 = 0;
			while (num3 < childCount && num2 < num)
			{
				Transform child = transform.GetChild(num3);
				if (!(child == null) && (this._config.IncludeInactiveChildren.Value || child.gameObject.activeInHierarchy))
				{
					this.AppendTransform(inspectorNode.Children, lines, child, depth + 1);
					num2++;
				}
				num3++;
			}
		}

		private InspectorNode BuildComponentNode(Component component)
		{
			InspectorNode inspectorNode = new InspectorNode();
			if (component == null)
			{
				inspectorNode.Kind = "Component";
				inspectorNode.TypeName = "<missing>";
				return inspectorNode;
			}
			Type type = component.GetType();
			inspectorNode.Kind = "Component";
			inspectorNode.TypeName = type.FullName;
			inspectorNode.Path = this.BuildComponentPath(component);
			this.AddComponentAugmentations(component, inspectorNode);
			BindingFlags bindingFlags = BindingFlags.Instance | BindingFlags.Public;
			if (this._config.IncludeNonPublicMembers.Value)
			{
				bindingFlags |= BindingFlags.NonPublic;
			}
			FieldInfo[] fields = type.GetFields(bindingFlags);
			for (int i = 0; i < fields.Length; i++)
			{
				FieldInfo field = fields[i];
				InspectorMember inspectorMember = new InspectorMember();
				inspectorMember.Name = field.Name;
				inspectorMember.DeclaringType = ((field.DeclaringType != null) ? field.DeclaringType.FullName : "");
				inspectorMember.MemberType = "Field";
				inspectorMember.Value = this.SafeRead(() => field.GetValue(component));
				inspectorNode.Members.Add(inspectorMember);
			}
			PropertyInfo[] properties = type.GetProperties(bindingFlags);
			for (int j = 0; j < properties.Length; j++)
			{
				PropertyInfo propertyInfo = properties[j];
				if (propertyInfo.CanRead && propertyInfo.GetIndexParameters().Length <= 0)
				{
					MethodInfo getter = propertyInfo.GetGetMethod(this._config.IncludeNonPublicMembers.Value);
					if (getter != null)
					{
						InspectorMember inspectorMember2 = new InspectorMember();
						inspectorMember2.Name = propertyInfo.Name;
						inspectorMember2.DeclaringType = ((propertyInfo.DeclaringType != null) ? propertyInfo.DeclaringType.FullName : "");
						inspectorMember2.MemberType = "Property";
						inspectorMember2.Value = this.SafeRead(() => getter.Invoke(component, null));
						inspectorNode.Members.Add(inspectorMember2);
					}
				}
			}
			return inspectorNode;
		}

		private void AddTransformMembers(InspectorNode node, Transform transform)
		{
			InspectorMember inspectorMember = new InspectorMember();
			inspectorMember.Name = "position";
			inspectorMember.MemberType = "Property";
			inspectorMember.DeclaringType = "Transform";
			inspectorMember.Value = this.FormatValue(transform.position);
			node.Members.Add(inspectorMember);
			InspectorMember inspectorMember2 = new InspectorMember();
			inspectorMember2.Name = "localPosition";
			inspectorMember2.MemberType = "Property";
			inspectorMember2.DeclaringType = "Transform";
			inspectorMember2.Value = this.FormatValue(transform.localPosition);
			node.Members.Add(inspectorMember2);
			InspectorMember inspectorMember3 = new InspectorMember();
			inspectorMember3.Name = "rotation";
			inspectorMember3.MemberType = "Property";
			inspectorMember3.DeclaringType = "Transform";
			inspectorMember3.Value = this.FormatValue(transform.rotation.eulerAngles);
			node.Members.Add(inspectorMember3);
			InspectorMember inspectorMember4 = new InspectorMember();
			inspectorMember4.Name = "localRotation";
			inspectorMember4.MemberType = "Property";
			inspectorMember4.DeclaringType = "Transform";
			inspectorMember4.Value = this.FormatValue(transform.localRotation.eulerAngles);
			node.Members.Add(inspectorMember4);
			InspectorMember inspectorMember5 = new InspectorMember();
			inspectorMember5.Name = "localScale";
			inspectorMember5.MemberType = "Property";
			inspectorMember5.DeclaringType = "Transform";
			inspectorMember5.Value = this.FormatValue(transform.localScale);
			node.Members.Add(inspectorMember5);
			InspectorMember inspectorMember6 = new InspectorMember();
			inspectorMember6.Name = "activeSelf";
			inspectorMember6.MemberType = "Property";
			inspectorMember6.DeclaringType = "GameObject";
			inspectorMember6.Value = (transform.gameObject.activeSelf ? "true" : "false");
			node.Members.Add(inspectorMember6);
			InspectorMember inspectorMember7 = new InspectorMember();
			inspectorMember7.Name = "activeInHierarchy";
			inspectorMember7.MemberType = "Property";
			inspectorMember7.DeclaringType = "GameObject";
			inspectorMember7.Value = (transform.gameObject.activeInHierarchy ? "true" : "false");
			node.Members.Add(inspectorMember7);
			InspectorMember inspectorMember8 = new InspectorMember();
			inspectorMember8.Name = "tag";
			inspectorMember8.MemberType = "Property";
			inspectorMember8.DeclaringType = "GameObject";
			inspectorMember8.Value = transform.gameObject.tag;
			node.Members.Add(inspectorMember8);
			InspectorMember inspectorMember9 = new InspectorMember();
			inspectorMember9.Name = "layer";
			inspectorMember9.MemberType = "Property";
			inspectorMember9.DeclaringType = "GameObject";
			inspectorMember9.Value = transform.gameObject.layer.ToString();
			node.Members.Add(inspectorMember9);
			InspectorMember inspectorMember10 = new InspectorMember();
			inspectorMember10.Name = "isStatic";
			inspectorMember10.MemberType = "Property";
			inspectorMember10.DeclaringType = "GameObject";
			inspectorMember10.Value = (transform.gameObject.isStatic ? "true" : "false");
			node.Members.Add(inspectorMember10);
		}

		private void AddLinesForNode(List<string> lines, InspectorNode node, int depth)
		{
			string text = new string(' ', depth * 2);
			this._builder.Length = 0;
			this._builder.Append(text);
			this._builder.Append(node.Kind);
			this._builder.Append(" | ");
			this._builder.Append(node.TypeName);
			if (!string.IsNullOrEmpty(node.Path))
			{
				this._builder.Append(" | ");
				this._builder.Append(node.Path);
			}
			lines.Add(this._builder.ToString());
			for (int i = 0; i < node.Members.Count; i++)
			{
				InspectorMember inspectorMember = node.Members[i];
				this._builder.Length = 0;
				this._builder.Append(text);
				this._builder.Append("  - ");
				this._builder.Append(inspectorMember.Name);
				this._builder.Append(" = ");
				this._builder.Append(inspectorMember.Value);
				lines.Add(this._builder.ToString());
			}
		}

		private string SafeRead(Func<object> reader)
		{
			string text;
			try
			{
				text = this.FormatValue(reader());
			}
			catch (Exception ex)
			{
				text = "<error: " + ex.GetType().Name + ">";
			}
			return text;
		}

		private string FormatValue(object value)
		{
			if (value == null)
			{
				return "null";
			}
			Object @object = value as Object;
			if (@object != null)
			{
				return @object.GetType().Name + " '" + @object.name + "'";
			}
			string text = value as string;
			if (text != null)
			{
				return this.Truncate(text);
			}
			if (value is Vector3)
			{
				return ((Vector3)value).ToString("F3");
			}
			if (value is Vector2)
			{
				return ((Vector2)value).ToString("F3");
			}
			if (value is Quaternion)
			{
				Quaternion quaternion = (Quaternion)value;
				return string.Format(CultureInfo.InvariantCulture, "({0:F3},{1:F3},{2:F3},{3:F3})", new object[] { quaternion.x, quaternion.y, quaternion.z, quaternion.w });
			}
			IEnumerable enumerable = value as IEnumerable;
			if (enumerable != null)
			{
				return this.FormatEnumerable(enumerable);
			}
			return this.Truncate(Convert.ToString(value, CultureInfo.InvariantCulture));
		}

		private string FormatEnumerable(IEnumerable enumerable)
		{
			this._builder.Length = 0;
			this._builder.Append("[");
			int num = 0;
			foreach (object obj in enumerable)
			{
				if (num > 0)
				{
					this._builder.Append(", ");
				}
				if (num >= this._config.MaxCollectionPreview.Value)
				{
					this._builder.Append("...");
					break;
				}
				this._builder.Append(this.FormatSimple(obj));
				num++;
			}
			this._builder.Append("]");
			return this._builder.ToString();
		}

		private string FormatSimple(object value)
		{
			if (value == null)
			{
				return "null";
			}
			Object @object = value as Object;
			if (@object != null)
			{
				return @object.name;
			}
			if (value is string)
			{
				return this.Truncate((string)value);
			}
			return this.Truncate(value.ToString());
		}

		private string Truncate(string input)
		{
			if (input == null)
			{
				return "";
			}
			int value = this._config.MaxStringLength.Value;
			if (value > 0 && input.Length > value)
			{
				return input.Substring(0, value) + "...";
			}
			return input;
		}

		private void AddComponentAugmentations(Component component, InspectorNode node)
		{
			Behaviour behaviour = component as Behaviour;
			if (behaviour != null)
			{
				this.AddSimpleMember(node, "enabled", behaviour.enabled ? "true" : "false", behaviour.GetType().Name);
			}
			RectTransform rectTransform = component as RectTransform;
			if (rectTransform != null)
			{
				this.AddSimpleMember(node, "anchoredPosition", this.FormatValue(rectTransform.anchoredPosition), "RectTransform");
				this.AddSimpleMember(node, "sizeDelta", this.FormatValue(rectTransform.sizeDelta), "RectTransform");
				this.AddSimpleMember(node, "pivot", this.FormatValue(rectTransform.pivot), "RectTransform");
				this.AddSimpleMember(node, "anchorMin", this.FormatValue(rectTransform.anchorMin), "RectTransform");
				this.AddSimpleMember(node, "anchorMax", this.FormatValue(rectTransform.anchorMax), "RectTransform");
				this.AddSimpleMember(node, "offsetMin", this.FormatValue(rectTransform.offsetMin), "RectTransform");
				this.AddSimpleMember(node, "offsetMax", this.FormatValue(rectTransform.offsetMax), "RectTransform");
			}
			Graphic graphic = component as Graphic;
			if (graphic != null)
			{
				this.AddSimpleMember(node, "color", this.FormatValue(graphic.color), graphic.GetType().Name);
				this.AddSimpleMember(node, "raycastTarget", graphic.raycastTarget ? "true" : "false", graphic.GetType().Name);
				if (graphic.mainTexture != null)
				{
					this.AddSimpleMember(node, "mainTexture", graphic.mainTexture.name, graphic.GetType().Name);
				}
				if (graphic.material != null)
				{
					this.AddSimpleMember(node, "material", graphic.material.name, graphic.GetType().Name);
				}
			}
			Image image = component as Image;
			if (image != null)
			{
				if (image.sprite != null)
				{
					this.AddSimpleMember(node, "sprite", image.sprite.name, "Image");
				}
				this.AddSimpleMember(node, "type", image.type.ToString(), "Image");
				this.AddSimpleMember(node, "preserveAspect", image.preserveAspect ? "true" : "false", "Image");
				this.AddSimpleMember(node, "fillAmount", image.fillAmount.ToString(CultureInfo.InvariantCulture), "Image");
			}
			Selectable selectable = component as Selectable;
			if (selectable != null)
			{
				this.AddSimpleMember(node, "interactable", selectable.interactable ? "true" : "false", "Selectable");
				this.AddSimpleMember(node, "transition", selectable.transition.ToString(), "Selectable");
				this.AddSimpleMember(node, "navigation", selectable.navigation.mode.ToString(), "Selectable");
				if (selectable.targetGraphic != null)
				{
					this.AddSimpleMember(node, "targetGraphic", selectable.targetGraphic.name, "Selectable");
				}
			}
			Button button = component as Button;
			if (button != null)
			{
				this.AddSimpleMember(node, "onClick.persistentCount", button.onClick.GetPersistentEventCount().ToString(), "Button");
				int persistentEventCount = button.onClick.GetPersistentEventCount();
				for (int i = 0; i < persistentEventCount; i++)
				{
					string text = ((button.onClick.GetPersistentTarget(i) != null) ? button.onClick.GetPersistentTarget(i).name : "<null>");
					string persistentMethodName = button.onClick.GetPersistentMethodName(i);
					this.AddSimpleMember(node, "onClick[" + i + "]", text + ":" + persistentMethodName, "Button");
				}
			}
		}

		private void AddSimpleMember(InspectorNode node, string name, string value, string declaringType)
		{
			InspectorMember inspectorMember = new InspectorMember();
			inspectorMember.Name = name;
			inspectorMember.Value = value;
			inspectorMember.DeclaringType = declaringType;
			inspectorMember.MemberType = "Property";
			node.Members.Add(inspectorMember);
		}

		private string BuildTransformPath(Transform transform)
		{
			if (transform == null)
			{
				return string.Empty;
			}
			this._builder.Length = 0;
			this.BuildPathRecursive(transform);
			return this._builder.ToString();
		}

		private void BuildPathRecursive(Transform current)
		{
			if (current.parent != null)
			{
				this.BuildPathRecursive(current.parent);
				this._builder.Append("/");
			}
			this._builder.Append(current.name);
		}

		private string BuildComponentPath(Component component)
		{
			if (component == null || component.transform == null)
			{
				return string.Empty;
			}
			string text = this.BuildTransformPath(component.transform);
			return text + ":" + component.GetType().Name;
		}

		private void OnGUI()
		{
			if (!this._overlayVisible || this._snapshot == null)
			{
				return;
			}
			float num = Mathf.Min((float)Screen.width * 0.45f, 720f);
			float num2 = Mathf.Min((float)Screen.height * 0.7f, 720f);
			Rect rect = new Rect(12f, 12f, num, num2);
			GUILayout.BeginArea(rect, GUI.skin.box);
			GUILayout.Label(string.Concat(new object[]
			{
				"Runtime Inspector (0.1.0) - Toggle: ",
				this._config.ToggleOverlayShortcut.Value,
				" Inspect: ",
				this._config.InspectShortcut.Value
			}), new GUILayoutOption[0]);
			GUILayout.Label(string.Concat(new string[]
			{
				"Selected: ",
				this._snapshot.Path,
				" | Scene: ",
				this._snapshot.SceneName,
				" | ",
				this._snapshot.TimestampUtc.ToLongTimeString()
			}), new GUILayoutOption[0]);
			GUILayout.BeginHorizontal(new GUILayoutOption[0]);
			GUI.enabled = this._backStack.Count > 0;
			if (GUILayout.Button("Back", new GUILayoutOption[]
			{
				GUILayout.Width(70f),
				GUILayout.Height(24f)
			}))
			{
				this.GoBack();
			}
			GUI.enabled = this._current != null && this._current.parent != null;
			if (GUILayout.Button("Go Parent", new GUILayoutOption[]
			{
				GUILayout.Width(90f),
				GUILayout.Height(24f)
			}))
			{
				this.GoParent();
			}
			GUI.enabled = true;
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("Export JSON", new GUILayoutOption[]
			{
				GUILayout.Width(110f),
				GUILayout.Height(24f)
			}))
			{
				this.ExportSnapshotToJson();
			}
			GUILayout.EndHorizontal();
			this._scroll = GUILayout.BeginScrollView(this._scroll, new GUILayoutOption[] { GUILayout.ExpandHeight(true) });
			for (int i = 0; i < this._snapshot.RenderedLines.Count; i++)
			{
				GUILayout.Label(this._snapshot.RenderedLines[i], new GUILayoutOption[0]);
			}
			GUILayout.EndScrollView();
			GUILayout.EndArea();
		}

		private void GoParent()
		{
			if (this._current == null || this._current.parent == null)
			{
				return;
			}
			this.BuildSnapshot(this._current.parent, true);
		}

		private void GoBack()
		{
			if (this._backStack.Count == 0)
			{
				return;
			}
			Transform transform = this._backStack.Pop();
			this.BuildSnapshot(transform, false);
		}

		private void ExportSnapshotToJson()
		{
			if (this._snapshot == null)
			{
				return;
			}
			string bepInExRootPath = Paths.BepInExRootPath;
			string value = this._config.ExportRelativePath.Value;
			string text = Path.Combine(bepInExRootPath, value);
			string directoryName = Path.GetDirectoryName(text);
			if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			this._jsonBuilder.Length = 0;
			this.WriteSnapshotJson(this._snapshot, this._jsonBuilder);
			try
			{
				File.WriteAllText(text, this._jsonBuilder.ToString());
				RuntimeInspectorPlugin.Log.LogInfo("Snapshot exported to " + text);
			}
			catch (Exception ex)
			{
				RuntimeInspectorPlugin.Log.LogError("Failed to export snapshot: " + ex.Message);
			}
			try
			{
				this.ExportSnapshotModular(this._snapshot);
			}
			catch (Exception ex2)
			{
				RuntimeInspectorPlugin.Log.LogError("Failed modular export: " + ex2.Message);
			}
		}

		private void WriteSnapshotJson(InspectorSnapshot snapshot, StringBuilder sb)
		{
			sb.Append('{');
			sb.Append("\"scene\":\"");
			sb.Append(this.Escape(snapshot.SceneName));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"path\":\"");
			sb.Append(this.Escape(snapshot.Path));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"timestampUtc\":\"");
			sb.Append(this.Escape(snapshot.TimestampUtc.ToString("o", CultureInfo.InvariantCulture)));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"nodes\":");
			this.WriteNodesJson(snapshot.Nodes, sb);
			sb.Append(',');
			sb.Append("\"renderedLines\":");
			this.WriteStringArray(snapshot.RenderedLines, sb);
			sb.Append('}');
		}

		private void WriteNodesJson(List<InspectorNode> nodes, StringBuilder sb)
		{
			sb.Append('[');
			if (nodes != null)
			{
				for (int i = 0; i < nodes.Count; i++)
				{
					if (i > 0)
					{
						sb.Append(',');
					}
					this.WriteNodeJson(nodes[i], sb);
				}
			}
			sb.Append(']');
		}

		private void WriteNodeJson(InspectorNode node, StringBuilder sb)
		{
			sb.Append('{');
			sb.Append("\"path\":\"");
			sb.Append(this.Escape(node.Path));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"kind\":\"");
			sb.Append(this.Escape(node.Kind));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"type\":\"");
			sb.Append(this.Escape(node.TypeName));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"members\":");
			this.WriteMembersJson(node.Members, sb);
			sb.Append(',');
			sb.Append("\"children\":");
			this.WriteNodesJson(node.Children, sb);
			sb.Append('}');
		}

		private void WriteMembersJson(List<InspectorMember> members, StringBuilder sb)
		{
			sb.Append('[');
			if (members != null)
			{
				for (int i = 0; i < members.Count; i++)
				{
					InspectorMember inspectorMember = members[i];
					if (i > 0)
					{
						sb.Append(',');
					}
					sb.Append('{');
					sb.Append("\"name\":\"");
					sb.Append(this.Escape(inspectorMember.Name));
					sb.Append('"');
					sb.Append(',');
					sb.Append("\"value\":\"");
					sb.Append(this.Escape(inspectorMember.Value));
					sb.Append('"');
					sb.Append(',');
					sb.Append("\"declaringType\":\"");
					sb.Append(this.Escape(inspectorMember.DeclaringType));
					sb.Append('"');
					sb.Append(',');
					sb.Append("\"memberType\":\"");
					sb.Append(this.Escape(inspectorMember.MemberType));
					sb.Append('"');
					sb.Append('}');
				}
			}
			sb.Append(']');
		}

		private void WriteStringArray(List<string> list, StringBuilder sb)
		{
			sb.Append('[');
			if (list != null)
			{
				for (int i = 0; i < list.Count; i++)
				{
					if (i > 0)
					{
						sb.Append(',');
					}
					sb.Append('"');
					sb.Append(this.Escape(list[i]));
					sb.Append('"');
				}
			}
			sb.Append(']');
		}

		private string Escape(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}
			this._builder.Length = 0;
			int i = 0;
			while (i < value.Length)
			{
				char c = value[i];
				char c2 = c;
				switch (c2)
				{
				case '\t':
					this._builder.Append("\\t");
					break;
				case '\n':
					this._builder.Append("\\n");
					break;
				case '\v':
				case '\f':
					goto IL_00B4;
				case '\r':
					this._builder.Append("\\r");
					break;
				default:
					if (c2 != '"')
					{
						if (c2 != '\\')
						{
							goto IL_00B4;
						}
						this._builder.Append("\\\\");
					}
					else
					{
						this._builder.Append("\\\"");
					}
					break;
				}
				IL_00F3:
				i++;
				continue;
				IL_00B4:
				if (c < ' ')
				{
					this._builder.Append("\\u");
					StringBuilder builder = this._builder;
					int num = (int)c;
					builder.Append(num.ToString("X4"));
					goto IL_00F3;
				}
				this._builder.Append(c);
				goto IL_00F3;
			}
			return this._builder.ToString();
		}

		private void ExportSnapshotModular(InspectorSnapshot snapshot)
		{
			if (snapshot == null)
			{
				return;
			}
			string bepInExRootPath = Paths.BepInExRootPath;
			string text = Path.Combine(bepInExRootPath, this._config.ExportDirectoryRoot.Value);
			string text2 = snapshot.TimestampUtc.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);
			string text3 = Path.Combine(text, "snapshot_" + text2);
			string text4 = Path.Combine(text3, "nodes");
			Directory.CreateDirectory(text4);
			this._flatNodes.Clear();
			this.FlattenNodes(snapshot.Nodes, this._flatNodes);
			for (int i = 0; i < this._flatNodes.Count; i++)
			{
				InspectorNode inspectorNode = this._flatNodes[i];
				string text5 = this.SafeFileName(inspectorNode.Path);
				string text6 = Path.Combine(text4, text5 + ".json");
				this._jsonBuilder.Length = 0;
				this.WriteNodeFile(inspectorNode, this._jsonBuilder);
				File.WriteAllText(text6, this._jsonBuilder.ToString());
			}
			string text7 = Path.Combine(text3, "tree.md");
			this._jsonBuilder.Length = 0;
			this.WriteTreeMarkdown(snapshot.Nodes, this._jsonBuilder);
			File.WriteAllText(text7, this._jsonBuilder.ToString());
			string text8 = Path.Combine(text3, "index.md");
			this._jsonBuilder.Length = 0;
			this._jsonBuilder.AppendLine("# Runtime Inspector Snapshot");
			this._jsonBuilder.AppendLine();
			this._jsonBuilder.AppendLine("- Scene: " + snapshot.SceneName);
			this._jsonBuilder.AppendLine("- Root: " + snapshot.Path);
			this._jsonBuilder.AppendLine("- Timestamp (UTC): " + snapshot.TimestampUtc.ToString("o", CultureInfo.InvariantCulture));
			this._jsonBuilder.AppendLine("- Nodes: " + this._flatNodes.Count);
			this._jsonBuilder.AppendLine();
			this._jsonBuilder.AppendLine("## Files");
			this._jsonBuilder.AppendLine("- `tree.md` — hierarchy with links to node JSON files");
			this._jsonBuilder.AppendLine("- `nodes/` — one JSON per node with members and child paths");
			this._jsonBuilder.AppendLine("- `..` (optional) `last_snapshot.json` — flat export for compatibility");
			File.WriteAllText(text8, this._jsonBuilder.ToString());
		}

		private void FlattenNodes(List<InspectorNode> nodes, List<InspectorNode> output)
		{
			if (nodes == null)
			{
				return;
			}
			for (int i = 0; i < nodes.Count; i++)
			{
				InspectorNode inspectorNode = nodes[i];
				output.Add(inspectorNode);
				if (inspectorNode.Children != null && inspectorNode.Children.Count > 0)
				{
					this.FlattenNodes(inspectorNode.Children, output);
				}
			}
		}

		private void WriteNodeFile(InspectorNode node, StringBuilder sb)
		{
			sb.Append('{');
			sb.Append("\"path\":\"");
			sb.Append(this.Escape(node.Path));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"kind\":\"");
			sb.Append(this.Escape(node.Kind));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"type\":\"");
			sb.Append(this.Escape(node.TypeName));
			sb.Append('"');
			sb.Append(',');
			sb.Append("\"members\":");
			this.WriteMembersJson(node.Members, sb);
			sb.Append(',');
			sb.Append("\"children\":");
			sb.Append('[');
			if (node.Children != null)
			{
				for (int i = 0; i < node.Children.Count; i++)
				{
					if (i > 0)
					{
						sb.Append(',');
					}
					sb.Append('"');
					sb.Append(this.Escape(node.Children[i].Path));
					sb.Append('"');
				}
			}
			sb.Append(']');
			sb.Append('}');
		}

		private void WriteTreeMarkdown(List<InspectorNode> roots, StringBuilder sb)
		{
			sb.AppendLine("# Hierarchy");
			this.AppendTreeLines(roots, sb, 0);
		}

		private void AppendTreeLines(List<InspectorNode> nodes, StringBuilder sb, int depth)
		{
			if (nodes == null)
			{
				return;
			}
			string text = new string(' ', depth * 2);
			for (int i = 0; i < nodes.Count; i++)
			{
				InspectorNode inspectorNode = nodes[i];
				string text2 = this.SafeFileName(inspectorNode.Path) + ".json";
				sb.Append(text);
				sb.Append("- ");
				sb.Append('[');
				sb.Append(inspectorNode.Path);
				sb.Append("](");
				sb.Append("nodes/");
				sb.Append(text2);
				sb.Append(") ");
				sb.Append('(');
				sb.Append(inspectorNode.Kind);
				sb.Append(" | ");
				sb.Append(inspectorNode.TypeName);
				sb.Append(')');
				sb.AppendLine();
				if (inspectorNode.Children != null && inspectorNode.Children.Count > 0)
				{
					this.AppendTreeLines(inspectorNode.Children, sb, depth + 1);
				}
			}
		}

		private string SafeFileName(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return "node";
			}
			this._builder.Length = 0;
			foreach (char c in path)
			{
				if (c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
				{
					this._builder.Append('_');
				}
				else
				{
					this._builder.Append(c);
				}
			}
			string text = this._builder.ToString();
			if (string.IsNullOrEmpty(text))
			{
				return "node";
			}
			return text;
		}

		private InspectorConfig _config;

		private InspectorSnapshot _snapshot;

		private Vector2 _scroll;

		private bool _overlayVisible = true;

		private readonly StringBuilder _builder = new StringBuilder(512);

		private readonly StringBuilder _jsonBuilder = new StringBuilder(2048);

		private readonly List<InspectorNode> _flatNodes = new List<InspectorNode>(256);

		private Transform _current;

		private readonly Stack<Transform> _backStack = new Stack<Transform>(32);
	}
}
