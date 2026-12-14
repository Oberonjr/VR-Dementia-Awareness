using System;
using System.Collections;
using UnityEngine;

[Serializable, AddTypeMenu("Story/Trigger Story Beat", 0)]
[ActionDescription("Moves the story to a beat: resets its counters, fires its hooks, applies its Allow Talking rule and gives the NPC its directive. Tick NPC Opens Beat to have the NPC start it. If the jump fails, the rest of the list is skipped.")]
public class TriggerStoryBeatAction : StoryAction
{
    [Tooltip("The beat the story moves to.")]
    [SerializeField] private StoryBeat beat;
    [Tooltip("Only jump if the beat is in the StoryBeatManager's list.")]
    [SerializeField] private bool requireInStory = true;
    [Tooltip("Do nothing if the story is already on this beat (a jump would reset its counters and refire its hooks).")]
    [SerializeField] private bool skipIfAlreadyOn = true;

    [Header("NPC")]
    [Tooltip("The NPC starts the beat by itself, following the beat's directive.")]
    [SerializeField] private bool npcOpensBeat;
    [Tooltip("How the NPC's opening line is played. Only used with NPC Opens Beat.")]
    [SerializeField] private NpcLineSettings lineSettings = new NpcLineSettings();

    public override IEnumerator Run(StoryActionContext ctx)
    {
        if (beat == null)
        {
            Debug.LogWarning("[Story] Trigger Story Beat has no beat assigned.", ctx.Host);
            ctx.Stop();
            yield break;
        }
        if (skipIfAlreadyOn && Story.IsOn(beat)) yield break;
        if (!Story.GoTo(beat, requireInStory))
        {
            ctx.Stop();
            yield break;
        }

        if (!npcOpensBeat) yield break;
        IEnumerator speak = SpeakRoutine(NpcLineSource.FromBeatDirective, null, beat, lineSettings);
        while (speak.MoveNext()) yield return speak.Current;
    }
}

[Serializable, AddTypeMenu("Story/Set Outcome", 10)]
[ActionDescription("Gives the current beat a verdict, as if the judge had: Success moves on, Failure counts toward the beat's Failure Threshold, Continue stays.")]
public class SetOutcomeAction : StoryAction
{
    [Tooltip("Success: go to the beat's success transition.\nFailure: count a failure; at the Failure Threshold go to the Failure Beat.\nContinue: stay on the beat.")]
    [SerializeField] private StoryProgressResult result = StoryProgressResult.Success;
    [Tooltip("Only set the outcome if the story is on this beat. Empty = any beat.")]
    [SerializeField] private StoryBeat onlyIfOnBeat;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        Story.SetOutcome(result, onlyIfOnBeat);
        yield break;
    }
}

[Serializable, AddTypeMenu("Story/End Story", 20)]
[ActionDescription("Ends the story: no beat is current any more and the story-ended event fires (Dialogue Talk Manager may turn talking off).")]
public class EndStoryAction : StoryAction
{
    public override IEnumerator Run(StoryActionContext ctx)
    {
        Story.End();
        yield break;
    }
}
