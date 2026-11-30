using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Handles queuing and execution of character animations, synchronized with position adjustments and event-driven triggers
/// Would be better to have the animations work smoothly (with no manual position adjustments), but this will do for the moment
/// </summary>
public class NPCAnimationHandler : MonoBehaviour
{
    [Header("Animation Setup")]
    [FormerlySerializedAs("julietteAnimInfo")]
    [SerializeField] private NPCAnimationInfo[] npcAnimInfo;
    [SerializeField] private Animator doorAnim;

    private Dictionary<NPCAnimations, GameObject> animInfo = new Dictionary<NPCAnimations, GameObject>();
    private Animator npcAnimator;
    private Queue<AnimationQueueItem> animationQueue = new Queue<AnimationQueueItem>();
    private bool isPlayingQueue;

    private void Start()
    {
        npcAnimator = GetComponent<Animator>();

        EventBus<OnOpenDoorAnim>.OnEvent += OpenDoorAnim;
        EventBus<OnWalkAnim>.OnEvent += WalkAnim;
        EventBus<OnSitAnim>.OnEvent += SitAnim;
        EventBus<OnIdleAnim>.OnEvent += IdleAnim;

        // Map animation types to their respective start positions
        if (npcAnimInfo != null)
        {
            for (int i = 0; i < npcAnimInfo.Length; i++)
            {
                if (npcAnimInfo[i].startPosition != null)
                {
                    animInfo.Add(npcAnimInfo[i].animationType, npcAnimInfo[i].startPosition);
                }
            }
        }
    }

    private void OnDestroy()
    {
        EventBus<OnOpenDoorAnim>.OnEvent -= OpenDoorAnim;
        EventBus<OnWalkAnim>.OnEvent -= WalkAnim;
        EventBus<OnSitAnim>.OnEvent -= SitAnim;
        EventBus<OnIdleAnim>.OnEvent -= IdleAnim;
    }

    private void OpenDoorAnim(OnOpenDoorAnim evt)
    {
        QueueAnimation("OpenDoor", NPCAnimations.OpenDoor);
    }

    private void WalkAnim(OnWalkAnim evt)
    {
        QueueAnimation("Walk", NPCAnimations.Walk);
    }

    private void SitAnim(OnSitAnim evt)
    {
        QueueAnimation("SitDown", NPCAnimations.Sit);
    }

    private void IdleAnim(OnIdleAnim evt)
    {
        QueueAnimation("Idle", NPCAnimations.IdleStand);
    }

    private void QueueAnimation(string triggerName, NPCAnimations animType)
    {
        animationQueue.Enqueue(new AnimationQueueItem(triggerName, animType));

        if (!isPlayingQueue) { StartCoroutine(ExecuteQueue()); }
    }

    private IEnumerator ExecuteQueue()
    {
        isPlayingQueue = true;

        while (animationQueue.Count > 0)
        {
            AnimationQueueItem current = animationQueue.Dequeue();

            // Snap character to the predefined start position if available
            if (animInfo.ContainsKey(current.animType) && animInfo[current.animType] != null)
            {
                transform.position = animInfo[current.animType].transform.position;
                transform.rotation = animInfo[current.animType].transform.rotation;
            }

            if (npcAnimator != null)
            {
                yield return StartCoroutine(WaitForCurrentAnimation(current.animType, current.triggerName));
            }
        }

        isPlayingQueue = false;
    }

    private IEnumerator WaitForCurrentAnimation(NPCAnimations animType, string triggerName)
    {
        if (npcAnimator == null) { yield break; }

        AnimatorStateInfo initialState = npcAnimator.GetCurrentAnimatorStateInfo(0);
        npcAnimator.SetTrigger(triggerName);

        if (triggerName == "OpenDoor") { doorAnim.SetTrigger(triggerName); }

        // Wait until the transition to the new animation state begins
        while (npcAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == initialState.fullPathHash && !npcAnimator.IsInTransition(0))
        {
            yield return null;
        }

        // Wait for the transition to complete
        while (npcAnimator.IsInTransition(0))
        {
            yield return null;
        }

        // Wait until the animation reaches its final phase
        while (npcAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.95f)
        {
            yield return null;
        }

        EventBus<OnNPCAnimFinished>.Publish(new OnNPCAnimFinished(animType));
    }
}