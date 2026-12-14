using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VRD_AIProviders
{
    /// <summary>
    /// Turns player talk requests into VIM calls.
    /// </summary>
    public class DialogueTalkManager : MonoBehaviour
    {
        private enum TalkState { Idle, Recording, Processing, Speaking }
        
        [Header("References")]
        [SerializeField] private VoiceInteractionManager voiceManager;

        [Header("Input")]
        [Tooltip("Optional hold-to-talk action (e.g. keyboard key for PC). VR uses the OnRequestTalk event.")]
        [SerializeField]
        private InputActionReference holdToTalk;

        [Header("Startup")] 
        [SerializeField] private bool activeOnStart = true;

        [Header("Story")]
        [Tooltip("Turn talking off when the StoryBeats reach the end of the story.")]
        [SerializeField] private bool disableOnStoryEnd = false;
        private StoryBeatManager storyBeatManager;
        private bool disablePending = false;
        private bool blockedByBeat = false;
        private TalkState state = TalkState.Idle;
        private bool isActive = false;

        public bool IsActive => isActive;

        // One per scene: every instance would answer the same global OnRequestTalk event anyway.
        // Not DontDestroyOnLoad, since it holds the scene's VoiceInteractionManager.
        public static DialogueTalkManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[DialogueTalk] A DialogueTalkManager already exists on '{Instance.name}'. Destroying the extra one on '{name}'.", this);
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (Instance != this) return;
            if (voiceManager == null)
            {
                Debug.LogError("[DialogueTalk] No VoiceInteractionManager found! Drag the AI object into the slot.", this);
                return;
                
            }
            storyBeatManager = StoryBeatManager.Instance;
            if (storyBeatManager != null)
            {
                storyBeatManager.OnBeatChanged += HandleBeatChanged;
                if(disableOnStoryEnd) storyBeatManager.OnStoryEnded += HandleStoryEnded;
            }
            if (activeOnStart)
            {
                SetActive(true);
                if(storyBeatManager != null && storyBeatManager.CurrentStoryBeat != null)
                    ApplyBeatTalkRule(storyBeatManager.CurrentStoryBeat);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (storyBeatManager != null)
            {
                storyBeatManager.OnBeatChanged -= HandleBeatChanged;
                storyBeatManager.OnStoryEnded -= HandleStoryEnded;
            }
            SetActive(false);
        }

        public void SetActive(bool active)
        {
            if (active == isActive) { return; }
            if (active && voiceManager == null) { return; }

            isActive = active;

            if (active)
            {
                disablePending = false;
                EventBus<OnRequestTalk>.OnEvent += HandleRequestTalk;
                EventBus<OnNPCFinishedTalk>.OnEvent += HandleSpeechFinished;
                voiceManager.OnProcessingStarted += HandleProcessingStarted;
                voiceManager.OnProcessingFinished += HandleProcessingFinished;

                if (holdToTalk != null)
                {
                    holdToTalk.action.started += HandleHoldStarted;
                    holdToTalk.action.canceled += HandleHoldCanceled;
                    holdToTalk.action.Enable();
                }

                if (GameManager.Instance != null) { GameManager.Instance.conversationActive = true; }

                // The HUD only shows the talk prompt when the player is "seated". There's no sit gate anymore, so unlock it.
                EventBus<OnPlayerSitDown>.Publish(new OnPlayerSitDown(true));
            }
            else
            {
                EventBus<OnRequestTalk>.OnEvent -= HandleRequestTalk;
                EventBus<OnNPCFinishedTalk>.OnEvent -= HandleSpeechFinished;

                if (voiceManager != null)
                {
                    voiceManager.OnProcessingStarted -= HandleProcessingStarted;
                    voiceManager.OnProcessingFinished -= HandleProcessingFinished;

                    if (state == TalkState.Recording) { voiceManager.DiscardRecording(); }
                }

                if (holdToTalk != null)
                {
                    holdToTalk.action.started -= HandleHoldStarted;
                    holdToTalk.action.canceled -= HandleHoldCanceled;
                    holdToTalk.action.Disable();
                }

                if (GameManager.Instance != null) { GameManager.Instance.conversationActive = false; }

                state = TalkState.Idle;
                EventBus<OnHideTalk>.Publish(new OnHideTalk());
            }
        }

        /// <summary>Toggle for buttons / UnityEvents: starts recording when idle, sends when recording.</summary>
        public void RequestToggle()
        {
            if (!isActive) { return; }

            if (state == TalkState.Idle) { BeginRecording(); }
            else if (state == TalkState.Recording) { EndRecording(); }
            // Processing / Speaking: ignore
        }

        private void HandleRequestTalk(OnRequestTalk evt) => RequestToggle();

        private void HandleHoldStarted(InputAction.CallbackContext ctx)
        {
            if (state == TalkState.Idle)
            {
                BeginRecording();
            }
        }

        private void HandleHoldCanceled(InputAction.CallbackContext ctx)
        {
            if (state == TalkState.Recording)
            {
                EndRecording();
            }
        }
        // Also fires when VIM auto-stops at the max recording time, so state follows VIM, not our own calls.
        private void HandleProcessingStarted()
        {
            state = TalkState.Processing;
            EventBus<OnShowProcessing>.Publish(new OnShowProcessing());
        }

        // Normal turn: speech is already playing here, so wait for OnNPCFinishedTalk.
        // Early exits (no audio / empty transcript / TTS failed): nothing is playing, so release now.
        // Otherwise those paths soft-lock, because OnNPCFinishedTalk never comes.
        private void HandleProcessingFinished()
        {
            if (voiceManager.IsSpeaking) { state = TalkState.Speaking; }
            else { Release(); }
        }

        private void HandleSpeechFinished(OnNPCFinishedTalk evt) => Release();

        private void BeginRecording()
        {
            voiceManager.StartRecording();
            state = TalkState.Recording;
            EventBus<OnShowMicrophonePickup>.Publish(new OnShowMicrophonePickup());
        }

        private void EndRecording()
        {
            // State and HUD switch to Processing in HandleProcessingStarted.
            voiceManager.StopRecordingAndProcess();
        }

        // Only releases from Processing/Speaking. A late OnNPCFinishedTalk (TTS-failure path, or a PlayVoice line)
        // must not reset a recording the player has already started.
        private void Release()
        {
            if (state != TalkState.Processing && state != TalkState.Speaking) { return; }

            state = TalkState.Idle;
            if (disablePending)
            {
                disablePending = false;
                SetActive(false);
                return;
            }
            EventBus<OnShowAfterDiscard>.Publish(new OnShowAfterDiscard());
        }

        private void HandleBeatChanged(StoryBeat previous, StoryBeat next, BeatTransitionReason reason)
        {
            if (next == null)
            {
                //End of story allows talking, unless disableOnStoryEnd turns it off
                //(HandleStoryEnded runs right after this).
                if (!disableOnStoryEnd) Unblock();
                return;
            }

            ApplyBeatTalkRule(next);
        }

        private void ApplyBeatTalkRule(StoryBeat beat)
        {
            if (beat.AllowTalking)
            {
                Unblock();
            }
            else if (isActive)
            {
                blockedByBeat = true;
                RequestDisable();
            }
        }

        private void Unblock()
        {
            if (!blockedByBeat) return;
            blockedByBeat = false;
            
            //Currently mid-reply; we didn't get turned off, so just cancel the pending disable.
            if (disablePending)
            {
                disablePending = false;
            }
            else
            {
                SetActive(true);
            }
        }

        /// <summary>
        /// Waits for the NPC's current line to finish before hiding the HUD; turns off at once otherwise.
        /// </summary>
        private void RequestDisable()
        {
            if (state == TalkState.Processing || state == TalkState.Speaking)
            {
                disablePending = true;
                return;
            }
            SetActive(false);
        }
        private void HandleStoryEnded()
        {
            blockedByBeat = false;
            RequestDisable();
        }
    }
}

