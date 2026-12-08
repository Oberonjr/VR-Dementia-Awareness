using System;
using UnityEngine;

namespace VRD_TaskSystem
{
    [Serializable]
    public class Task
    {
        [Header("Task Information")]
        [SerializeField, Tooltip("Name of the task. Can be used for UI integration.")]
        protected string name;
        [SerializeField, Tooltip("Description of the task. Can be used for UI integration.")]
        protected string description;

        // These getters are used for the Unity Editor scripts and potential UI elements.
        public string Name => name;
        public string Description => description;
        
        protected bool taskActive = false;
        public bool TaskActive => taskActive;
    
        public event Action onTaskStart, onTaskEnd;

        /// <param name="argument">Optional argument that can be used for inherited classes.</param>
        public virtual void StartTask(object argument = null)
        {
            onTaskStart?.Invoke();
            taskActive = true;
        }
    
        public virtual void EndTask()
        {
            Debug.Log("Task has ended. This task is called: " + name);
            onTaskEnd?.Invoke();
            taskActive = false;
        }
    
    
        public virtual void OnValidate() {}
        public virtual void Update() {}
    }
}
