using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRD_TaskSystem;

/// <summary>
/// This editor is mainly used to add a button to end the scripting task through the Task Caller class.
/// This is used to test the scripting task.
/// </summary>
[CustomEditor(typeof(TaskCaller))]
public class TaskCallerEditor : Editor
{
    private TaskCaller _script;

    private void OnEnable()
    {
        _script = (TaskCaller)target;
    }

    public override void OnInspectorGUI()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("This component is used to link the object with a scripting task.");
        GUILayout.Label("Call FinishTask() method in this class to finish the scripting task.");
        
        if (_script.CallerValid())
        {
            GUILayout.Space(10);
            GUILayout.Label("Task Linked: " + _script.Task);
            GUILayout.Space(5);
            if (GUILayout.Button("Finish Task"))
            {
                _script.FinishTask();
            }
        }
        EditorGUILayout.EndVertical();
    }
}