using System;
using UnityEngine;

namespace VRD_TaskSystem
{
    public class TaskHolder : MonoBehaviour
    {
        public static event Action onTaskStart;

        [Header("Tasks Settings")]
        [SerializeReference, SubclassSelector]
        [Tooltip("List of all the tasks that the user has to go through in this scene.")]
        private Task[] taskList;
        
        private int _currentTaskIndex = -1;
        private Timer _timer;

        // Getters used for the Unity Editor Scripts.
        public Task CurrentTask => taskList[_currentTaskIndex];
        public int CurrentTaskIndex => _currentTaskIndex;

        /// <summary>
        /// Updates the tasks if their values are changed.
        /// </summary>
        private void OnValidate()
        {
            if (onTaskStart != null)
            {
                foreach (Task task in taskList)
                {
                    task.OnValidate();
                }
            }
        }
        
        private void Start()
        {
            if (taskList == null || taskList.Length == 0)
            {
                Debug.LogWarning("No tasks assigned, no tasks will be started.");
                return;
            }
            
            StartNextTask();
        }

        /// <summary>
        /// Validates the task in the task list.
        /// </summary>
        /// <param name="task">The task that gets picked out of an array.</param>
        /// <returns>True if the Task has been successfully verified.</returns>
        private bool IsTaskValid(Task task)
        {
            if (task == null)
            {
                Debug.LogError("<color=#FF0000>TaskHolder</color> Selected task is null.");
                return false;
            }

            if (task.TaskActive)
            {
                Debug.LogError("<color=#FF0000>TaskHolder</color> Selected task is already active.");
                return false;
            }
            
            return true;
        }
        
        /// <summary>
        /// Starts the next task out of the Task array.
        /// </summary>
        private void StartNextTask()
        {
            // Remove the method from the current task for unnecessary calls.
            if (_currentTaskIndex != -1)
                CurrentTask.onTaskEnd -= StartNextTask;
            
            // Tries to get the next task.
            _currentTaskIndex++;
            if (IsTaskValid(CurrentTask))
            {
                // If starting the task is successful, Continue!
                // Otherwise, prevent any potential Exception by returning the method.
                if (!StartTask()) return;
                
                onTaskStart?.Invoke();
                CurrentTask.onTaskEnd += StartNextTask;
            }
        }

        /// <summary>
        /// Starts the current task. Add the proper values to a task if needed.
        /// </summary>
        /// <returns>True on success.</returns>
        private bool StartTask()
        {
            try
            {
                switch (CurrentTask)
                {
                    case TimerTask timerTask:
                        if (_timer == null) _timer = gameObject.AddComponent<Timer>();
                        timerTask.StartTask(_timer);
                        return true;
                    
                    default:
                        CurrentTask.StartTask();
                        return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("An Exception occured when trying to start a task:\n" + e);
                return false;
            }
        }

        /// <summary>
        /// Calls the current task Update method.
        /// </summary>
        private void Update()
        {
            CurrentTask?.Update();
        }
    }

}
