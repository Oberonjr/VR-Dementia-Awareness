using System;
using System.Collections;
using UnityEngine;

[Serializable, AddTypeMenu("Flow/Wait", 0)]
[ActionDescription("Pauses the list before the next action.")]
public class WaitAction : StoryAction
{
    [Tooltip("Seconds to wait. 0 = no pause.")]
    [Min(0)]
    [SerializeField] private float seconds = 1f;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        if (seconds > 0f) yield return new WaitForSeconds(seconds);
    }
}

[Serializable, AddTypeMenu("Flow/Only If On Beat", 10)]
[ActionDescription("Checks the current beat. If the check fails, the rest of the list is skipped.")]
public class OnlyIfOnBeatAction : StoryAction
{
    private enum Check { StoryIsOn, StoryIsNotOn }

    [Tooltip("Stops the rest of the list when the check fails.")]
    [SerializeField] private Check check = Check.StoryIsOn;
    [Tooltip("The beat to check against.")]
    [SerializeField] private StoryBeat beat;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        bool isOn = Story.IsOn(beat);
        if ((check == Check.StoryIsOn) != isOn) ctx.Stop();
        yield break;
    }
}
