using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[Serializable, AddTypeMenu("Scene/Set Active", 0)]
[ActionDescription("Turns GameObjects on or off, or flips each one.")]
public class SetActiveAction : StoryAction
{
    private enum Mode { Enable, Disable, Toggle }

    [Tooltip("Enable: turn on. Disable: turn off. Toggle: flip each target (on becomes off, off becomes on).")]
    [SerializeField] private Mode mode = Mode.Enable;
    [Tooltip("The GameObjects to change. Empty slots are skipped.")]
    [SerializeField] private GameObject[] targets = Array.Empty<GameObject>();

    public override IEnumerator Run(StoryActionContext ctx)
    {
        foreach (GameObject target in targets)
        {
            if (target == null) continue;
            bool active = mode == Mode.Enable || (mode == Mode.Toggle && !target.activeSelf);
            target.SetActive(active);
        }
        yield break;
    }
}

[Serializable, AddTypeMenu("Advanced/Unity Event", 100)]
[ActionDescription("Calls the methods wired up below. Use it when no other action fits.")]
public class UnityEventAction : StoryAction
{
    [Tooltip("Runs instantly; the list doesn't wait for anything these methods start.")]
    [SerializeField] private UnityEvent onRun = new UnityEvent();

    public override IEnumerator Run(StoryActionContext ctx)
    {
        onRun?.Invoke();
        yield break;
    }
}
