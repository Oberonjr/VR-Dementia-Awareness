using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Passed to every action of one run. An action calls Stop() to skip the rest of the list.</summary>
public class StoryActionContext
{
    public MonoBehaviour Host { get; }
    public bool IsStopped { get; private set; }

    public StoryActionContext(MonoBehaviour host) { Host = host; }

    public void Stop() => IsStopped = true;
}

[Serializable]
public class NpcLineSettings
{
    [Tooltip("Add the line to the conversation history so the NPC remembers saying it.")]
    public bool addToHistory = true;
    [Tooltip("Seconds to wait for the NPC to be free (player recording, a reply playing). The line is skipped after that.")]
    [Min(0)] public float waitIfBusy = 5f;
    [Tooltip("Hold the rest of the list until the NPC has finished the line (or the player starts talking).")]
    public bool waitUntilFinished;
    [Tooltip("Empty = the GameManager's NPC.")]
    public VoiceInteractionManager npc;
}

/// <summary>
/// One step of a story action list (PlayerTriggerZone, StoryActionRunner).
/// Pick subclasses in the inspector with [SerializeReference, SubclassSelector].
/// </summary>
[Serializable]
public abstract class StoryAction
{
    public abstract IEnumerator Run(StoryActionContext ctx);

    public static IEnumerator RunAll(IReadOnlyList<StoryAction> actions, MonoBehaviour host)
    {
        if (actions == null) yield break;
        StoryActionContext ctx = new StoryActionContext(host);

        for (int i = 0; i < actions.Count; i++)
        {
            if (ctx.IsStopped) yield break;
            StoryAction action = actions[i];
            if (action == null) continue;

            IEnumerator step = action.Run(ctx);
            while (step.MoveNext()) yield return step.Current;
        }
    }

    protected static IEnumerator SpeakRoutine(NpcLineSource source, string text, StoryBeat requiredBeat,
                                              NpcLineSettings settings, Action onStarted = null)
    {
        if (settings == null) settings = new NpcLineSettings();
        VoiceInteractionManager npc = Story.ResolveNpc(settings.npc);
        if (npc == null)
        {
            Debug.LogWarning("[Story] No NPC (VoiceInteractionManager) to speak the line.");
            yield break;
        }

        float waited = 0f;
        while ((!npc.IsReady || npc.IsBusy) && waited < settings.waitIfBusy)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        if (requiredBeat != null && !Story.IsOn(requiredBeat))
        {
            Debug.Log($"[Story] Line skipped: story is not on beat '{requiredBeat.BeatId}'.");
            yield break;
        }

        if (!Story.Speak(source, text, settings.addToHistory, npc)) yield break;
        onStarted?.Invoke();

        if (!settings.waitUntilFinished) yield break;
        // Let the speech start before polling, then stop waiting if the player starts recording.
        yield return null;
        while (npc.IsBusy && !npc.IsRecording) yield return null;
    }
}
