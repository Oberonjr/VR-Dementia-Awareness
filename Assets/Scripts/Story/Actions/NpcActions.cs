using System;
using System.Collections;
using UnityEngine;

[Serializable, AddTypeMenu("NPC/Say Line", 0)]
[ActionDescription("The NPC says this exact line. Doesn't change the beat.")]
public class SayLineAction : StoryAction
{
    [Tooltip("Spoken exactly as written. Emotion tags are allowed, e.g. \"[happy] Oh, hello dear!\"")]
    [TextArea(2, 6)]
    [SerializeField] private string text;
    [Tooltip("Only speak while the story is on this beat. Empty = any beat.")]
    [SerializeField] private StoryBeat onlyOnBeat;
    [Tooltip("After the line has played once, later runs skip it.")]
    [SerializeField] private bool playOnce = true;
    [Tooltip("How the line is played: history, waiting for the NPC to be free, holding the list until it ends.")]
    [SerializeField] private NpcLineSettings lineSettings = new NpcLineSettings();

    [NonSerialized] private bool played;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        if (playOnce && played) yield break;
        IEnumerator speak = SpeakRoutine(NpcLineSource.FixedText, text, onlyOnBeat, lineSettings, () => played = true);
        while (speak.MoveNext()) yield return speak.Current;
    }
}

[Serializable, AddTypeMenu("NPC/Say Generated", 10)]
[ActionDescription("The LLM writes a line in character from your instruction, and the NPC says it. Doesn't change the beat.")]
public class SayGeneratedAction : StoryAction
{
    [Tooltip("An instruction for the LLM, which writes the line in character, e.g. \"Greet the player and ask who they are.\"")]
    [TextArea(2, 6)]
    [SerializeField] private string instruction;
    [Tooltip("Only speak while the story is on this beat. Empty = any beat.")]
    [SerializeField] private StoryBeat onlyOnBeat;
    [Tooltip("After the line has played once, later runs skip it.")]
    [SerializeField] private bool playOnce = true;
    [Tooltip("How the line is played: history, waiting for the NPC to be free, holding the list until it ends.")]
    [SerializeField] private NpcLineSettings lineSettings = new NpcLineSettings();

    [NonSerialized] private bool played;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        if (playOnce && played) yield break;
        IEnumerator speak = SpeakRoutine(NpcLineSource.Generated, instruction, onlyOnBeat, lineSettings, () => played = true);
        while (speak.MoveNext()) yield return speak.Current;
    }
}

/// <summary>
/// The NPC starts the beat the story is on, following that beat's directive (already in its system prompt).
/// It can't open any other beat: to jump and open in one step, use Trigger Story Beat with NPC Opens Beat.
/// </summary>
[Serializable, AddTypeMenu("NPC/Open Beat", 20)]
[ActionDescription("The NPC starts the conversation for the beat the story is already on, using that beat's directive. Doesn't change the beat: use Trigger Story Beat for that.")]
public class OpenBeatAction : StoryAction
{
    [Tooltip("The beat the NPC opens. The line is skipped if the story is not on this beat once the NPC is free.")]
    [SerializeField] private StoryBeat beat;
    [Tooltip("After the beat has been opened once, later runs skip it.")]
    [SerializeField] private bool playOnce = true;
    [Tooltip("How the line is played: history, waiting for the NPC to be free, holding the list until it ends.")]
    [SerializeField] private NpcLineSettings lineSettings = new NpcLineSettings();

    [NonSerialized] private bool played;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        if (beat == null)
        {
            Debug.LogWarning("[Story] Open Beat has no beat assigned - skipped.", ctx.Host);
            yield break;
        }
        if (playOnce && played) yield break;
        IEnumerator speak = SpeakRoutine(NpcLineSource.FromBeatDirective, null, beat, lineSettings, () => played = true);
        while (speak.MoveNext()) yield return speak.Current;
    }
}

[Serializable, AddTypeMenu("NPC/Set Talking", 30)]
[ActionDescription("Turns the player's push-to-talk on or off. Lasts until the next beat change.")]
public class SetTalkingAction : StoryAction
{
    [Tooltip("Lets the player talk to the NPC, or not. Lasts until the next beat change, which applies that beat's Allow Talking.")]
    [SerializeField] private bool allowed = true;

    public override IEnumerator Run(StoryActionContext ctx)
    {
        Story.SetTalking(allowed);
        yield break;
    }
}
