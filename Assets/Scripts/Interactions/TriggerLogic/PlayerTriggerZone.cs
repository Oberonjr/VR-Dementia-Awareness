using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs story action lists when the player enters / leaves this trigger collider.
/// </summary>
[RequiresTriggerCollider]
public class PlayerTriggerZone : MonoBehaviour
{
    private enum FireMode { EveryTime, Once }

    [SerializeField] private string playerTag = "Player";
    [Tooltip("Every Time: runs on every visit.\nOnce: only the first visit runs its enter and exit actions.")]
    [SerializeField] private FireMode fireMode = FireMode.EveryTime;
    [Tooltip("When the player leaves, stop enter actions that are still running (e.g. waiting for the NPC to be free).")]
    [SerializeField] private bool stopEnterActionsOnExit = true;

    [Header("On Player Enter")]
    [SerializeReference, SubclassSelector]
    private List<StoryAction> onEnter = new List<StoryAction>();

    [Header("On Player Exit")]
    [SerializeReference, SubclassSelector]
    private List<StoryAction> onExit = new List<StoryAction>();

    // A VR rig can have several colliders with the Player tag (body, head, hands): count them,
    // so enter/exit fire once per visit instead of once per collider.
    private int playerCollidersInside;
    private bool visitCounts;
    private bool hasFired;
    private Coroutine enterRoutine;

    public bool PlayerInside => playerCollidersInside > 0;

    private void Awake()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null) Debug.LogError($"[PlayerTriggerZone] '{name}' has no collider, so it can never fire.", this);
        else if (!zone.isTrigger) Debug.LogWarning($"[PlayerTriggerZone] '{name}' collider is not a trigger.", this);
    }

    private void OnDisable()
    {
        // Unity sends no OnTriggerExit for a zone that gets disabled, and its coroutines stop with it.
        playerCollidersInside = 0;
        visitCounts = false;
        enterRoutine = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        playerCollidersInside++;
        if (playerCollidersInside > 1) return;

        visitCounts = fireMode == FireMode.EveryTime || !hasFired;
        if (!visitCounts) return;

        hasFired = true;
        enterRoutine = StartCoroutine(RunEnter());
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag) || playerCollidersInside == 0) return;

        playerCollidersInside--;
        if (playerCollidersInside > 0) return;
        if (!visitCounts) return;
        visitCounts = false;

        if (stopEnterActionsOnExit && enterRoutine != null)
        {
            StopCoroutine(enterRoutine);
            enterRoutine = null;
        }
        StartCoroutine(StoryAction.RunAll(onExit, this));
    }

    private IEnumerator RunEnter()
    {
        yield return StoryAction.RunAll(onEnter, this);
        enterRoutine = null;
    }
}
