using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws an expanded story action: its [ActionDescription] in grey, then its fields as usual.
/// SubclassSelector keeps drawing the type dropdown and foldout; it hands the body to this drawer
/// because it looks up a custom drawer for the action's type (useForChildren covers every subclass).
/// </summary>
[CustomPropertyDrawer(typeof(StoryAction), true)]
public class StoryActionDrawer : PropertyDrawer
{
    private const float DescriptionSpacing = 2f;

    private static readonly Dictionary<string, GUIContent> descriptions = new Dictionary<string, GUIContent>();
    private static GUIStyle descriptionStyle;

    // SubclassSelector shares one drawer per type, and GetPropertyHeight doesn't get the width,
    // so the wrapped height uses the width of the last draw (corrects itself on the next repaint).
    private float lastWidth = -1f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = 0f;

        GUIContent description = GetDescription(property);
        if (description != null)
        {
            float width = lastWidth > 0f ? lastWidth : EditorGUIUtility.currentViewWidth - 60f;
            height += DescriptionStyle.CalcHeight(description, width) + DescriptionSpacing;
        }

        bool first = true;
        foreach (SerializedProperty child in GetChildren(property))
        {
            if (!first) height += EditorGUIUtility.standardVerticalSpacing;
            first = false;
            height += EditorGUI.GetPropertyHeight(child, true);
        }
        return height;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect row = position;

        GUIContent description = GetDescription(property);
        if (description != null)
        {
            Rect textRect = EditorGUI.IndentedRect(position);
            lastWidth = textRect.width;
            textRect.height = DescriptionStyle.CalcHeight(description, textRect.width);
            GUI.Label(textRect, description, DescriptionStyle);
            row.y += textRect.height + DescriptionSpacing;
        }

        foreach (SerializedProperty child in GetChildren(property))
        {
            row.height = EditorGUI.GetPropertyHeight(child, true);
            EditorGUI.PropertyField(row, child, true);
            row.y += row.height + EditorGUIUtility.standardVerticalSpacing;
        }
    }

    private static GUIStyle DescriptionStyle
    {
        get
        {
            if (descriptionStyle == null)
            {
                descriptionStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { fontStyle = FontStyle.Italic };
                descriptionStyle.normal.textColor = EditorGUIUtility.isProSkin
                    ? new Color(0.65f, 0.65f, 0.65f)
                    : new Color(0.35f, 0.35f, 0.35f);
            }
            return descriptionStyle;
        }
    }

    // Cached per action type. Null when the type has no [ActionDescription].
    private static GUIContent GetDescription(SerializedProperty property)
    {
        string typeName = property.managedReferenceFullTypename;
        if (string.IsNullOrEmpty(typeName)) return null;
        if (descriptions.TryGetValue(typeName, out GUIContent cached)) return cached;

        GUIContent result = null;
        Type type = GetManagedType(typeName);
        ActionDescriptionAttribute attribute = type?.GetCustomAttribute<ActionDescriptionAttribute>();
        if (attribute != null && !string.IsNullOrWhiteSpace(attribute.Text))
            result = new GUIContent(attribute.Text, attribute.Text);

        descriptions.Add(typeName, result);
        return result;
    }

    // managedReferenceFullTypename is "AssemblyName ClassName".
    private static Type GetManagedType(string fullTypename)
    {
        int split = fullTypename.IndexOf(' ');
        if (split < 0) return null;
        return Type.GetType($"{fullTypename.Substring(split + 1)}, {fullTypename.Substring(0, split)}");
    }

    // The action's own visible fields, one level down.
    private static IEnumerable<SerializedProperty> GetChildren(SerializedProperty property)
    {
        SerializedProperty child = property.Copy();
        SerializedProperty end = property.GetEndProperty();
        if (!child.NextVisible(true)) yield break;

        while (!SerializedProperty.EqualContents(child, end))
        {
            yield return child.Copy();
            if (!child.NextVisible(false)) yield break;
        }
    }
}
