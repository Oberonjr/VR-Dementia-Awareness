using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRD_TaskSystem;

[CustomEditor(typeof(TaskHolder))]
public class TaskHolderEditor : Editor
{
    private TaskHolder _script;

    private void OnEnable()
    {
        _script = (TaskHolder)target;
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        if (!Application.isPlaying) return;
        
        // We create a debugging label to see which task is active.
        // Additionally, we also add a button to end the task early.
        Task currentTask = _script.CurrentTask;
        if (currentTask == null) return;
        
        if (currentTask.TaskActive)
        {
            EditorGUILayout.LabelField("Current Task: " + currentTask.Name + 
                                       " with an ID of: " + _script.CurrentTaskIndex,
                                        EditorStyles.boldLabel);
            
            if (GUILayout.Button("Finish Current Task"))
            {
                currentTask.EndTask();
            }
        }
    }
}