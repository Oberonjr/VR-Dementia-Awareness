using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace VRD_TaskSystem
{
    
    /// <summary>
    /// This class is used to make task based on the other classes you make.
    /// If a task requires specific instructions, you can easily assign this class.
    /// </summary>
    [Serializable]
    public class ScriptingTask : Task
    {
        [FormerlySerializedAs("taskCaller")]
        [FormerlySerializedAs("target")]
        [Header("Assigning Script/Object settings")]
        [SerializeField, Tooltip("Assign an game object with a Task Caller component to link the object with this task.")]
        private TaskCaller targetObjectTaskCaller;
        [SerializeField, Tooltip("Enables the object once the task starts")]
        private bool enableObjectOnStart;
        [SerializeField]
        [Tooltip("Disable the object once the task ends.")]
        private bool DisableObjectOnEnd;
    
        public override void StartTask(object argument = null)
        {
            if (targetObjectTaskCaller == null) return;
        
            if (enableObjectOnStart) targetObjectTaskCaller.gameObject.SetActive(true);
        
            targetObjectTaskCaller.SetTask(this);
        
            base.StartTask(argument);
        }

        public override void EndTask()
        {
            base.EndTask();
            if (DisableObjectOnEnd) targetObjectTaskCaller.gameObject.SetActive(false);
        }
    }
}
