using System;

/// <summary>
/// A short explanation of what a story action does, shown in grey at the top of the action
/// in the inspector (StoryActionDrawer). Hover it to see the same text as a tooltip.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class ActionDescriptionAttribute : Attribute
{
    public string Text { get; }

    public ActionDescriptionAttribute(string text) { Text = text; }
}
