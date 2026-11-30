using System.Collections;
using UnityEngine;

/// <summary>
/// Makes the NPC speak without the player starting the turn: on start (NPC talks first),
/// or from any UnityEvent (trigger volume, task completion, beat hook) via Play().
/// Never runs the classifier and never changes the current beat.
/// If the NPC is busy (player recording, a reply processing or playing) the line is skipped and the trigger stays armed.
/// </summary>
public class NpcLineTrigger : MonoBehaviour
{
    private enum LineSource { FixedText, Generated }

    [SerializeField] private VoiceInteractionManager voiceManager;

    [Header("Line")]
    [Tooltip("FixedText: spoken exactly as written (emotion tags allowed).\nGenerated: the text is an instruction for the LLM, e.g. \"Greet the player and ask who they are.\"")]
    [SerializeField] private LineSource source = LineSource.FixedText;
    [TextArea(2, 6)]
    [SerializeField] private string text;
    [Tooltip("Add the line to the conversation history so the NPC remembers saying it.")]
    [SerializeField] private bool addToHistory = true;

    [Header("When")]
    [Tooltip("Play as soon as the dialogue system is ready, so the NPC talks first.")]
    [SerializeField] private bool playOnStart = false;
    [Tooltip("Only play while the story is on this beat. Empty = any beat.")]
    [SerializeField] private StoryBeat onlyOnBeat;
    [Tooltip("After the line has played once, further Play() calls are ignored.")]
    [SerializeField] private bool playOnce = true;

    private bool played;

    public bool HasPlayed => played;

    /// <summary>
    /// True if TryPlay would start the line right now. No logging, so it's safe to poll every frame
    /// (PlayerTriggerZone uses it to retry while the player is inside).
    /// </summary>
    public bool CanPlayNow
    {
        get
        {
            if (playOnce && played) return false;
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (voiceManager == null || !voiceManager.IsReady || voiceManager.IsBusy) return false;
            if (onlyOnBeat != null)
            {
                StoryBeatManager beats = StoryBeatManager.Instance;
                if (beats == null || beats.CurrentStoryBeat != onlyOnBeat) return false;
            }
            return true;
        }
    }

    private IEnumerator Start()
    {
        if (!playOnStart) yield break;
        if (voiceManager == null)
        {
            Debug.LogError("[NpcLineTrigger] No VoiceInteractionManager assigned.", this);
            yield break;
        }

        while (!voiceManager.IsReady) yield return null;
        Play();
    }

    /// <summary>For UnityEvents (they can't pick methods that return a value).</summary>
    public void Play() => TryPlay();

    /// <summary>Returns true if the line started. False if already played, wrong beat, or the NPC is busy.</summary>
    public bool TryPlay()
    {
        if (playOnce && played) return false;
        if (voiceManager == null)
        {
            Debug.LogError("[NpcLineTrigger] No VoiceInteractionManager assigned.", this);
            return false;
        }

        if (onlyOnBeat != null)
        {
            StoryBeatManager beats = StoryBeatManager.Instance;
            if (beats == null || beats.CurrentStoryBeat != onlyOnBeat)
            {
                Debug.Log($"[NpcLineTrigger] '{name}' skipped: story is not on beat '{onlyOnBeat.BeatId}'.", this);
                return false;
            }
        }

        bool started = source == LineSource.FixedText
            ? voiceManager.SpeakLine(text, addToHistory)
            : voiceManager.SpeakFromDirective(text, addToHistory);

        if (started) played = true;
        return started;
    }
}
