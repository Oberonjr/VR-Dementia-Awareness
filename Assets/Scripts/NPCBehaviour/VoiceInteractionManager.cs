using FMODUnity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;
using VRD_AIProviders;

/// <summary>
/// Orchestrates one conversation turn with the NPC: mic recording -> STT -> StoryBeat judgement -> LLM reply -> TTS playback.
/// The actual work is done by the helpers in NPCBehaviour/Dialogue; this class owns their inspector settings
/// and exposes the state other scripts read (recording, speaking, emotion timeline).
/// It was made FMOD compatible, and also localization settings compatible.
/// </summary>
public class VoiceInteractionManager : MonoBehaviour
{
    [Header("Language")]
    public CurrentLanguage currentLanguage;

    [Header("LLM Setup")]
    [FormerlySerializedAs("dialogueModel")] [SerializeField] private ChatModelDefinition dialogueChatModel;
    [FormerlySerializedAs("classifierModel")] [SerializeField] private ChatModelDefinition classifierChatModel; //Model used to quickly classify if the given beat is a Success or Failure
    private ILLMService dialogueLLM;
    private ILLMService classifierLLM;
    [FormerlySerializedAs("STTModelName")][SerializeField] private STTModelDefinition sttModel;
    private ISTTService stt;
    [SerializeField] private float chatLLMTemp = 0.7f;
    [SerializeField] private int chatLLMMaxTokens = 1024;
    [Tooltip("Most player/NPC messages sent to the LLM (the system prompt is always sent). 0 = no limit.")]
    [Min(0)] [SerializeField] private int maxHistoryMessages = 12;
    [Tooltip("Log every LLM request body and any reasoning text. Off by default: it is spam and writes the player's conversation into the device log.")]
    [SerializeField] private bool logLLMTraffic = false;
    
    
    [Header("SCENARIO")] [TextArea(5, 20)]
    [SerializeField] private string scenarioDescription = "";

    [Header("CHARACTER")]
    [TextArea(5, 20)]
    [SerializeField] private string characterDescription = "Name: \n Age: \n Description:";

    [Header("SYSTEM RULES")]
    [TextArea(5, 20)]
    [SerializeField] private string systemRules = "Output format: \n Response Constraints: \n Guardrails: ";
    [SerializeField] private CoreRules coreRules = null;

    // Stores the current language code for STT and TTS
    private string sttLanguage => currentLanguage switch
    {
        CurrentLanguage.English => "en",
        CurrentLanguage.Dutch => "nl",
        _ => "en"
    };
    private CurrentLanguage lastLanguage;

    [Header("Setup")] [SerializeField] private TTSModelDefinition ttsModel;
    [SerializeField] private LipSyncController lipSyncController;
    private ITTSService tts;
    
    [Header("FMOD Playback Setup")]
    [SerializeField] private EventReference fmodDialogueEvent;

    private readonly MicRecorder mic = new MicRecorder();
    private readonly ConversationHistory history = new ConversationHistory();
    private BeatJudge beatJudge;
    private SpeechPlayer speechPlayer;

    public List<EmotionTimelineEvent> CurrentEmotionTimeline => speechPlayer?.Timeline ?? new List<EmotionTimelineEvent>();

    // For showing off progress during processing
    public event Action OnProcessingStarted;
    public event Action OnProcessingFinished;

    public bool IsRecording => mic.IsRecording;

    public bool IsSpeaking => speechPlayer != null && speechPlayer.IsSpeaking;

    public float GetCurrentDialogueTime() => speechPlayer?.CurrentTime ?? 0f;

    private StoryBeatManager storyBeatManager;

    // True from the moment a turn starts processing (player or NPC-initiated) until OnProcessingFinished.
    private bool isProcessing;
    private bool isReady;

    /// <summary>Adapters, localization and mic are initialized. NPC lines are refused before this.</summary>
    public bool IsReady => isReady;

    /// <summary>A turn is recording, processing or playing. NPC-initiated lines are skipped while busy.</summary>
    public bool IsBusy => isProcessing || IsRecording || IsSpeaking;

    private IEnumerator Start()
    {
        if (coreRules == null || coreRules.Rules == null || coreRules.Rules == string.Empty || string.IsNullOrEmpty(coreRules.OutcomeClassifierPrompt))
        {
            throw new SystemException("Core rules not assigned or the rules were empty. Please assign a valid core rules.");
        }
        lastLanguage = currentLanguage;
        history.MaxMessages = maxHistoryMessages;
        OpenAICompatChatAdapter.LogTraffic = logLLMTraffic;
        storyBeatManager = StoryBeatManager.Instance;
        if (storyBeatManager != null) storyBeatManager.OnBeatChanged += HandleBeatChanged;
        //Concatenate the multiple sections into one prompt for the LLM
        RebuildSystemPrompt();

        dialogueLLM = new OpenAICompatChatAdapter(dialogueChatModel);
        classifierLLM = new OpenAICompatChatAdapter(classifierChatModel);
        stt = new OpenAICompatTranscriptionAdapter(sttModel);
        tts = new InWorldTTSAdapter(ttsModel);
        beatJudge = new BeatJudge(classifierLLM, coreRules, storyBeatManager, history);
        speechPlayer = new SpeechPlayer(fmodDialogueEvent, lipSyncController);
#if UNITY_ANDROID
        // Request microphone permission on Android (Meta Quest) devices
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
        {
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
        }

        // Give the OS a brief moment in case a permission popup appears
        yield return new WaitForSeconds(0.5f);
#endif

        // Wait for the Unity Localization system to finish initializing
        yield return LocalizationSettings.InitializationOperation;

        // Subscribe to the built-in Unity Localization change event
        LocalizationSettings.SelectedLocaleChanged += HandleLocalizationChanged;

        // Sync with the currently active language at startup
        if (LocalizationSettings.SelectedLocale != null)
        {
            HandleLocalizationChanged(LocalizationSettings.SelectedLocale);
        }

        // Initialize the microphone in the background during startup to prevent frame drops later
        if (!mic.IsInitialized)
        {
            mic.Init();
        }

        isReady = true;
    }

    private void Update()
    {
        // Automatically stop and process if the maximum recording time is reached
        if (mic.IsRecording)
        {
            float currentTime = mic.Elapsed;
            float currentProgress = Mathf.InverseLerp(MicRecorder.MAX_RECORDING_SECONDS, 0, currentTime);
            EventBus<OnUpdateTalkTimer>.Publish(new OnUpdateTalkTimer(currentProgress));

            if(currentTime >= MicRecorder.MAX_RECORDING_SECONDS)
            {
                Debug.Log($"Maximum recording duration of {MicRecorder.MAX_RECORDING_SECONDS} seconds reached. Auto-stopping...");
                StopRecordingAndProcess();
            }
        }
    }

    public void DiscardRecording() => mic.DiscardRecording();

    public void StartRecording() => mic.StartRecording();

    public async void StopRecordingAndProcess()
    {
        if (!mic.IsRecording) { return; }

        byte[] pcmData = mic.StopRecording();
        BeginProcessing();

        if (pcmData == null || pcmData.Length == 0)
        {
            Debug.LogError("Failed to extract audio data from FMOD.");
            EndProcessing();
            return;
        }

        System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();

        stopwatch.Start();
        // Process Speech-To-Text
        string userText = await TranscribeAudio(pcmData);
        stopwatch.Stop();
        Debug.Log($"[MEASURE] STT: {stopwatch.ElapsedMilliseconds} ms | User: {userText}");
        if (string.IsNullOrWhiteSpace(userText))
        {
            Debug.LogWarning("[STT] Empty transcript - skipping this turn.");
            EndProcessing();
            EventBus<OnHideTalk>.Publish(new OnHideTalk());
            return;
        }

        stopwatch.Restart();
        await beatJudge.ResolveAsync(userText);
        stopwatch.Stop();
        Debug.Log($"[MEASURE] Beat resolve: {stopwatch.ElapsedMilliseconds} ms");
        // Generate AI Text Response
        stopwatch.Restart();
        string aiResponseText = await GetAIResponse(userText);
        stopwatch.Stop();
        Debug.Log($"[MEASURE] LLM: {stopwatch.ElapsedMilliseconds} ms | AI Response: {aiResponseText}");

        stopwatch.Restart();
        await PlaySpeech(aiResponseText);
        stopwatch.Stop();
        Debug.Log($"[MEASURE] TTS: {stopwatch.ElapsedMilliseconds} ms | TTS Finished.");

        EndProcessing();
        EventBus<OnHideTalk>.Publish(new OnHideTalk());
        StartCoroutine(WaitForSpeechToFinish());

    }

    /// <summary>
    /// The NPC speaks this exact text (emotion tags allowed) without a player turn.
    /// No classifier, no MaxMessages count. If added to history on a judged beat, the player's reply to it is judged.
    /// Returns false and does nothing if not ready or busy.
    /// </summary>
    public bool SpeakLine(string text, bool addToHistory = true)
    {
        if (string.IsNullOrWhiteSpace(text) || !TryBeginNpcLine()) return false;
        RunNpcLine(text.Trim(), null, addToHistory);
        return true;
    }

    /// <summary>
    /// The NPC speaks a line the LLM writes from this one-off instruction (e.g. "Greet the player and ask who they are."),
    /// without a player turn. The character, rules and current beat directive still apply through the system prompt.
    /// No classifier, no MaxMessages count. If added to history on a judged beat, the player's reply to it is judged.
    /// Returns false and does nothing if not ready or busy.
    /// </summary>
    public bool SpeakFromDirective(string directive, bool addToHistory = true)
    {
        if (string.IsNullOrWhiteSpace(directive) || !TryBeginNpcLine()) return false;
        RunNpcLine(null, directive.Trim(), addToHistory);
        return true;
    }

    private bool TryBeginNpcLine()
    {
        if (!isReady)
        {
            Debug.LogWarning("[NPC line] Dialogue system not ready yet - line skipped.");
            return false;
        }
        if (IsBusy)
        {
            Debug.Log("[NPC line] Busy (recording, processing or speaking) - line skipped.");
            return false;
        }
        BeginProcessing();
        return true;
    }

    // Same tail as a player turn (OnProcessingFinished -> OnHideTalk -> OnNPCFinishedTalk),
    // so DialogueTalkManager and the HUD/expression flow treat it like any other NPC reply.
    private async void RunNpcLine(string text, string directive, bool addToHistory)
    {
        if (text == null) text = await GenerateNpcLine(directive);

        if (string.IsNullOrWhiteSpace(text))
        {
            EndProcessing();
            return;
        }

        Debug.Log($"[NPC line] {text}");
        if (addToHistory)
        {
            history.AddAssistant(text);
            // Lets the judge run on the player's reply to this line: NeedsClassification wants one NPC turn on the beat.
            // Only on judged beats (MaxMessages 0), so NPC-initiated lines don't use up a timed beat's MaxMessages.
            if (storyBeatManager != null && storyBeatManager.CurrentStoryBeat != null &&
                storyBeatManager.CurrentStoryBeat.MaxMessages == 0)
                storyBeatManager.RegisterNpcTurn();
        }
        await PlaySpeech(text);

        EndProcessing();
        EventBus<OnHideTalk>.Publish(new OnHideTalk());
        StartCoroutine(WaitForSpeechToFinish());
    }

    private async Task<string> GenerateNpcLine(string directive)
    {
        var outgoing = new List<ChatMessage>(history.Messages);
        outgoing.Add(new ChatMessage("system",
            "Your character speaks now, on their own initiative - the player has not said anything new. Write the line following this instruction:\n" + directive));

        ChatResponse res = await dialogueLLM.CompleteAsync(new ChatRequest
        {
            Messages = outgoing,
            Temperature = chatLLMTemp,
            MaxTokens = chatLLMMaxTokens
        });
        if (!res.Success)
        {
            Debug.LogError($"[NPC line] {res.Error}");
            return null;
        }
        return res.Text?.Trim();
    }

    private void BeginProcessing()
    {
        isProcessing = true;
        OnProcessingStarted?.Invoke();
    }

    private void EndProcessing()
    {
        isProcessing = false;
        OnProcessingFinished?.Invoke();
    }

    private void HandleLocalizationChanged(Locale newLocale)
    {
        // We use StartsWith to catch all variations of english language
        if (newLocale.Identifier.Code.StartsWith("en"))
        {
            currentLanguage = CurrentLanguage.English;
            Debug.Log($"Language switched to English (Code: {newLocale.Identifier.Code}).");
        }
        else if (newLocale.Identifier.Code.StartsWith("nl"))
        {
            currentLanguage = CurrentLanguage.Dutch;
            Debug.Log($"Language switched to Dutch (Code: {newLocale.Identifier.Code}).");
        }
        // Also applies the newly translated system prompt to the active history
        RebuildSystemPrompt();
        lastLanguage = currentLanguage;
    }

    private async Task<string> TranscribeAudio(byte[] pcmData)
    {
        TranscriptionResponse res = await stt.TranscribeAsync(new TranscriptionRequest
        {
            Pcm16 = pcmData,
            SampleRate = mic.SampleRate,
            Channels = mic.Channels,
            Language = sttLanguage
        });
        if (!res.Success)
        {
            Debug.LogError($"[STT] {res.Error}");
            return null;
        }

        return res.Text;
    }

    private async Task<string> GetAIResponse(string prompt)
    {
        
        
        history.AddUser(prompt);
        var outgoing = new List<ChatMessage>(history.Messages);
        string directive = storyBeatManager != null ? storyBeatManager.GetDirective() : string.Empty;
        if (!string.IsNullOrWhiteSpace(directive))
        {
            outgoing.Add(new ChatMessage("system", "Directive for your character's next reply. It has NOT been carried out yet. Do it now, even if the conversation already touched on it:\n" + directive));
        }
        ChatResponse res = await dialogueLLM.CompleteAsync(new ChatRequest
        {
            Messages = outgoing,
            Temperature = chatLLMTemp,
            MaxTokens = chatLLMMaxTokens
        });
        if (!res.Success)
        {
            Debug.LogError($"[LLM] {res.Error}");
            return "Error: No response generated";
        }

        string content = res.Text.Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            Debug.LogError($"[LLM] Empty reply (finish: {res.FinishReason}).");
            return string.Empty;
        }
        if(storyBeatManager != null) storyBeatManager.RegisterNpcTurn();
        history.AddAssistant(content);
        return content;
    }

    private async Task PlaySpeech(string aiResponseText)
    {
        Debug.Log("Parsing emotions and sending parallel TTS requests...");
        var chunks = EmotionChunker.Parse(aiResponseText);

        // Fire all requests simultaneously and wait until all of them have returned their audio bytes
        TTSResponse[] results = await Task.WhenAll(chunks.Select(c => tts.SynthesizeAsync(new TTSRequest
        {
            Text = c.text,
            Emotion = c.timelineEvent.emotion,
            Language = sttLanguage
        })));
        foreach(TTSResponse failed in results.Where(r => !r.Success)) Debug.LogError($"[TTS] {failed.Error}");
        TTSResponse first = results.FirstOrDefault(r => r.Success);
        if (first == null)
        {
            Debug.LogWarning($"[TTS] No audio produced for response: '{aiResponseText}'. Skipping playback.");
            return;
        }

        await speechPlayer.PlayAsync(chunks.Select(c => c.timelineEvent).ToList(),
            results.Select(r => r.Success ? r.Pcm16 : null).ToArray(), first.SampleRate);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocalizationChanged;
        if(storyBeatManager != null) storyBeatManager.OnBeatChanged -= HandleBeatChanged;
        // Ensure the FMOD recording sound buffer is released when the object is destroyed
        mic.Dispose();
    }

    private IEnumerator WaitForSpeechToFinish()
    {
        yield return new WaitForSeconds(0.5f);

        while (IsSpeaking) { yield return null; }

        EventBus<OnNPCFinishedTalk>.Publish(new OnNPCFinishedTalk());
    }

    private void HandleBeatChanged(StoryBeat previous, StoryBeat next, BeatTransitionReason reason) =>
        RebuildSystemPrompt();
    
    private void RebuildSystemPrompt()
    {
        string currentDirective = storyBeatManager != null ? storyBeatManager.GetDirective() : string.Empty;
        history.SetSystem(PromptBuilder.Build(scenarioDescription, characterDescription, systemRules, coreRules, currentLanguage, currentDirective));
    }

    //Ensure that a language change in the inspector during playmode actually notifies the systems
    private void OnValidate()
    {
        if (currentLanguage != lastLanguage)
        {
            lastLanguage = currentLanguage;
            //if (!Application.isPlaying) { return; }
            RebuildSystemPrompt();
        }
    }
}
