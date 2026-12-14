using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs a story action list on Start, or whenever Run() is called (UnityEvent, beat hook, task, button).
/// </summary>
public class StoryActionRunner : MonoBehaviour
{
    [Tooltip("Run as soon as the scene starts, e.g. so the NPC talks first.")]
    [SerializeField] private bool runOnStart;
    [Tooltip("On start, wait until the NPC's dialogue system is ready before running.")]
    [SerializeField] private bool waitForNpcReady = true;
    [Tooltip("Run() while the list is still running: off = ignored, on = starts another run alongside it.")]
    [SerializeField] private bool allowOverlap;

    [SerializeReference, SubclassSelector]
    private List<StoryAction> actions = new List<StoryAction>();

    private int runningCount;

    public bool IsRunning => runningCount > 0;

    private IEnumerator Start()
    {
        if (!runOnStart) yield break;

        if (waitForNpcReady)
        {
            VoiceInteractionManager npc = Story.DefaultNpc;
            while (npc != null && !npc.IsReady) yield return null;
        }
        Run();
    }

    private void OnDisable() => runningCount = 0;

    public void Run()
    {
        if (!isActiveAndEnabled)
        {
            Debug.LogWarning($"[StoryActionRunner] '{name}' is disabled - run skipped.", this);
            return;
        }
        if (IsRunning && !allowOverlap)
        {
            Debug.Log($"[StoryActionRunner] '{name}' is still running - run skipped.", this);
            return;
        }
        StartCoroutine(RunRoutine());
    }

    public void StopAll()
    {
        StopAllCoroutines();
        runningCount = 0;
    }

    private IEnumerator RunRoutine()
    {
        runningCount++;
        yield return StoryAction.RunAll(actions, this);
        runningCount = Mathf.Max(0, runningCount - 1);
    }
}
