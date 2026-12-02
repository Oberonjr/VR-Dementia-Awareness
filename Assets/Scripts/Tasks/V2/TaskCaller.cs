using UnityEngine;

namespace VRD_TaskSystem
{
    
    /// <summary>
    /// This class is used to be assigned to your own scripts.
    /// You can assign a scripting task by assigning the object holding this class to a scripting class.
    /// Finishing the scripting task can be done by calling FinishTask() in this class.
    /// </summary>
    public class TaskCaller : MonoBehaviour
    {
        private Task _task = null;
        private bool _taskOnGoing = false;
        
        // Made a public getter for editor scripting.
        public Task Task => _task;

        public void SetTask(Task task)
        {
            _task = task;
            _taskOnGoing = true;
        }

        public void FinishTask()
        {
            if (CallerValid())
            {
                _task.EndTask();
                _taskOnGoing = false;
                _task = null;
            }
        }

        public bool CallerValid()
        {
            if (!_taskOnGoing)
            {
                Debug.Log("<color=#FF0000>[TaskCaller]</color>Task is currently not active.");
                return false;
            }

            bool taskExists = _task != null;
            if (!taskExists)
            {
                Debug.Log("<color=#FF0000>[TaskCaller]</color>Caller could not find any assigned task.");
                return false;
            }
            
            return true;
        }
    }

}
