using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Generic zone: fires UnityEvents when the player enters / leaves this trigger collider,
/// and can play NPC lines on entry, retrying them while the player stays inside
/// (NPC busy, or the story not yet on the line's beat).
/// </summary>
[RequireComponent(typeof(Collider))]
public class PlayerTriggerZone : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";

    [Header("Events")]
    [SerializeField] private UnityEvent onPlayerEnter;
    [SerializeField] private UnityEvent onPlayerExit;

    [Header("NPC lines - optional")]
    [Tooltip("Tried when the player enters. A line that can't play yet (NPC busy, or the story isn't on its beat) is retried " +
             "while the player stays inside, at most once per visit. Several ready lines play one after another, in list order.\n" +
             "Don't also wire these into On Player Enter.")]
    [SerializeField] private NpcLineTrigger[] npcLines = Array.Empty<NpcLineTrigger>();
    [Tooltip("Seconds between retries while the player is inside.")]
    [SerializeField] private float retryInterval = 0.25f;

    // A VR rig can have several colliders with the Player tag (body, head, hands): count them,
    // so enter/exit fire once per visit instead of once per collider.
    private int playerCollidersInside;
    private bool[] pending;
    private float nextRetryTime;

    public bool PlayerInside => playerCollidersInside > 0;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void Awake() => pending = new bool[npcLines.Length];

    private void OnDisable()
    {
        // Unity sends no OnTriggerExit for a zone that gets disabled, so forget who was inside.
        playerCollidersInside = 0;
        Array.Clear(pending, 0, pending.Length);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        playerCollidersInside++;
        if (playerCollidersInside > 1) return;

        onPlayerEnter?.Invoke();
        for (int i = 0; i < npcLines.Length; i++) pending[i] = npcLines[i] != null;
        TryPendingLines();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag) || playerCollidersInside == 0) return;

        playerCollidersInside--;
        if (playerCollidersInside > 0) return;

        Array.Clear(pending, 0, pending.Length);
        onPlayerExit?.Invoke();
    }

    // Polled from Update rather than OnTriggerStay: Stay stops firing once the rigidbodies fall asleep
    // (player standing still), which is exactly when the retry is needed.
    private void Update()
    {
        if (!PlayerInside || Time.time < nextRetryTime) return;
        nextRetryTime = Time.time + retryInterval;
        TryPendingLines();
    }

    private void TryPendingLines()
    {
        for (int i = 0; i < npcLines.Length; i++)
        {
            if (!pending[i]) continue;
            if (npcLines[i].CanPlayNow && npcLines[i].TryPlay()) pending[i] = false;
        }
    }
}
