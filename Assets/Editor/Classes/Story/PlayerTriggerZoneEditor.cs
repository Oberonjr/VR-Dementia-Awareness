using UnityEditor;

[CustomEditor(typeof(PlayerTriggerZone))]
public class PlayerTriggerZoneEditor : Editor
{
    public override void OnInspectorGUI()
    {
        TriggerColliderTools.DrawSection((PlayerTriggerZone)target);
        DrawDefaultInspector();
    }
}
