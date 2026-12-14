using System;

/// <summary>
/// Marks a component that needs a trigger collider on its GameObject.
/// In the editor, adding the component opens a collider-type picker, and its inspector can swap the collider type.
/// Used instead of [RequireComponent(typeof(Collider))], which can't add the abstract Collider.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class RequiresTriggerColliderAttribute : Attribute { }
