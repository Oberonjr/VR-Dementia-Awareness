using System;
using UnityEngine;

namespace VRD_TaskSystem
{
    
    /// <summary>
    /// A timer task is used to force the player to wait a few seconds before continuing.
    /// </summary>
    [Serializable]
    public class TimerTask : Task
    {
        [Header("Timer Settings")]
        [SerializeField, Min(0)]
        [Tooltip("The amount of seconds to wait before the task is finished.")]
        private float endTime = 5;
        
        private Timer _timer;

        /// <summary>
        /// Updates the timer when changing the values.
        /// </summary>
        public override void OnValidate()
        {
            if (_timer != null)
            {
                _timer.SetWaitTime(endTime);
            }
        }

        public override void StartTask(object argument = null)
        {
            // Task cannot start if the timer cannot be assigned.
            if (TryGetTimer(out Timer timer, argument))
            {
                _timer = timer;
                base.StartTask(argument);

                _timer.Setup(endTime, false, true);
                _timer.OnTimerFinished += this.EndTask;
            }
        }

        public override void EndTask()
        {
            if (_timer != null)
                _timer.OnTimerFinished -= this.EndTask;
        
            base.EndTask();
        }

        private bool TryGetTimer(out Timer timer, object argument)
        {
            if (argument != null && argument is Timer argTimer)
            {
                timer = argTimer;
                return true;
            }

            timer = null;
            return false;
        }
    }
}
