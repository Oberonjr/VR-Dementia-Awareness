using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Collider helpers for components marked [RequiresTriggerCollider]: create, swap and fix their trigger collider (all undoable).
/// </summary>
public static class TriggerColliderTools
{
    public enum ColliderKind { Box, Sphere, Capsule, Mesh }

    private static readonly string[] KindNames = { "Box", "Sphere", "Capsule", "Mesh (convex)" };

    public static bool Requires(Type type) =>
        type != null && type.GetCustomAttribute<RequiresTriggerColliderAttribute>(true) != null;

    public static ColliderKind? KindOf(Collider collider)
    {
        switch (collider)
        {
            case BoxCollider _: return ColliderKind.Box;
            case SphereCollider _: return ColliderKind.Sphere;
            case CapsuleCollider _: return ColliderKind.Capsule;
            case MeshCollider _: return ColliderKind.Mesh;
            default: return null;
        }
    }

    public static Type TypeOf(ColliderKind kind)
    {
        switch (kind)
        {
            case ColliderKind.Sphere: return typeof(SphereCollider);
            case ColliderKind.Capsule: return typeof(CapsuleCollider);
            case ColliderKind.Mesh: return typeof(MeshCollider);
            default: return typeof(BoxCollider);
        }
    }

    public static Collider Add(GameObject go, ColliderKind kind)
    {
        Collider collider = (Collider)Undo.AddComponent(go, TypeOf(kind));
        if (collider is MeshCollider mesh)
        {
            MeshFilter filter = go.GetComponent<MeshFilter>();
            if (filter != null) mesh.sharedMesh = filter.sharedMesh;
            mesh.convex = true;
        }
        collider.isTrigger = true;
        return collider;
    }

    /// <summary>Replaces the collider with another type, keeping roughly the same local box.</summary>
    public static Collider Swap(Collider old, ColliderKind kind)
    {
        GameObject go = old.gameObject;
        GetLocalBox(old, out Vector3 center, out Vector3 size);

        Undo.SetCurrentGroupName($"Change collider to {kind}");
        int group = Undo.GetCurrentGroup();

        Undo.DestroyObjectImmediate(old);
        Collider created = Add(go, kind);
        Undo.RecordObject(created, "Fit collider");
        Fit(created, center, size);

        Undo.CollapseUndoOperations(group);
        return created;
    }

    public static void MakeTrigger(Collider collider)
    {
        Undo.RecordObject(collider, "Make collider a trigger");
        if (collider is MeshCollider mesh) mesh.convex = true;
        collider.isTrigger = true;
    }

    public static void MakeConvex(MeshCollider mesh)
    {
        Undo.RecordObject(mesh, "Make mesh collider convex");
        mesh.convex = true;
    }

    /// <summary>
    /// Inspector section: collider type dropdown, plus warnings with fix buttons.
    /// Call from the custom editor of a [RequiresTriggerCollider] component.
    /// </summary>
    public static void DrawSection(Component owner)
    {
        GameObject go = owner.gameObject;
        Collider collider = go.GetComponent<Collider>();

        EditorGUILayout.Space(2);
        EditorGUILayout.LabelField("Trigger Collider", EditorStyles.boldLabel);

        if (collider == null)
        {
            EditorGUILayout.HelpBox("No collider: this component can never fire. Add one:", MessageType.Error);
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < KindNames.Length; i++)
            {
                if (GUILayout.Button(KindNames[i])) Add(go, (ColliderKind)i);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4);
            return;
        }

        ColliderKind? kind = KindOf(collider);
        if (kind.HasValue)
        {
            int picked = EditorGUILayout.Popup("Collider Type", (int)kind.Value, KindNames);
            if (picked != (int)kind.Value)
            {
                Swap(collider, (ColliderKind)picked);
                GUIUtility.ExitGUI();
            }
        }
        else
        {
            EditorGUILayout.LabelField("Collider Type", collider.GetType().Name);
        }

        if (!collider.isTrigger)
        {
            EditorGUILayout.HelpBox("The collider is not a trigger, so the player bumps into it instead of entering it.", MessageType.Warning);
            if (GUILayout.Button("Make Trigger")) MakeTrigger(collider);
        }
        if (collider is MeshCollider mesh && !mesh.convex)
        {
            EditorGUILayout.HelpBox("Trigger mesh colliders must be convex.", MessageType.Warning);
            if (GUILayout.Button("Make Convex")) MakeConvex(mesh);
        }
        if (go.GetComponents<Collider>().Length > 1)
        {
            EditorGUILayout.HelpBox("Several colliders on this object: every one of them counts for enter/exit.", MessageType.Info);
        }
        EditorGUILayout.Space(4);
    }

    private static void GetLocalBox(Collider collider, out Vector3 center, out Vector3 size)
    {
        switch (collider)
        {
            case BoxCollider box:
                center = box.center; size = box.size; return;
            case SphereCollider sphere:
                center = sphere.center; size = Vector3.one * sphere.radius * 2f; return;
            case CapsuleCollider capsule:
                center = capsule.center;
                float diameter = capsule.radius * 2f;
                size = new Vector3(diameter, diameter, diameter);
                size[capsule.direction] = Mathf.Max(capsule.height, diameter);
                return;
            case MeshCollider mesh when mesh.sharedMesh != null:
                center = mesh.sharedMesh.bounds.center; size = mesh.sharedMesh.bounds.size; return;
            default:
                center = Vector3.zero; size = Vector3.one; return;
        }
    }

    private static void Fit(Collider collider, Vector3 center, Vector3 size)
    {
        switch (collider)
        {
            case BoxCollider box:
                box.center = center; box.size = size; break;
            case SphereCollider sphere:
                sphere.center = center; sphere.radius = Mathf.Max(size.x, size.y, size.z) * 0.5f; break;
            case CapsuleCollider capsule:
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                capsule.center = center;
                capsule.direction = axis;
                capsule.height = size[axis];
                capsule.radius = Mathf.Max(size[(axis + 1) % 3], size[(axis + 2) % 3]) * 0.5f;
                break;
        }
    }
}

/// <summary>
/// When a [RequiresTriggerCollider] component is added to an object without a collider, asks which collider to add.
/// </summary>
[InitializeOnLoad]
public static class RequiresTriggerColliderHook
{
    static RequiresTriggerColliderHook()
    {
        ObjectFactory.componentWasAdded -= OnComponentAdded;
        ObjectFactory.componentWasAdded += OnComponentAdded;
    }

    private static void OnComponentAdded(Component component)
    {
        if (component == null || !TriggerColliderTools.Requires(component.GetType())) return;

        // Adding a component while Unity is still adding this one is not allowed, so wait a tick.
        EditorApplication.delayCall += () =>
        {
            if (component == null || component.GetComponent<Collider>() != null) return;
            TriggerColliderPicker.Open(component.gameObject);
        };
    }
}

public class TriggerColliderPicker : EditorWindow
{
    private GameObject target;

    public static void Open(GameObject target)
    {
        TriggerColliderPicker window = CreateInstance<TriggerColliderPicker>();
        window.target = target;
        window.titleContent = new GUIContent("Add Trigger Collider");
        window.minSize = window.maxSize = new Vector2(300, 150);
        window.ShowUtility();
    }

    private void OnGUI()
    {
        if (target == null) { Close(); return; }

        EditorGUILayout.LabelField($"'{target.name}' needs a trigger collider.", EditorStyles.wordWrappedLabel);
        EditorGUILayout.Space(6);

        foreach (TriggerColliderTools.ColliderKind kind in Enum.GetValues(typeof(TriggerColliderTools.ColliderKind)))
        {
            if (GUILayout.Button(kind == TriggerColliderTools.ColliderKind.Mesh ? "Mesh (convex)" : kind.ToString()))
            {
                TriggerColliderTools.Add(target, kind);
                Close();
                GUIUtility.ExitGUI();
            }
        }
        if (GUILayout.Button("Skip")) Close();
    }
}
