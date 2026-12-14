using UnityEngine;
using VRD_AIProviders;

/// <summary>
/// One place for scene code and story actions to drive the story and the NPC.
/// Stateless and null-safe: it only forwards to the StoryBeatManager / VoiceInteractionManager in the scene.
/// </summary>
public static class Story
{
    public const string BeatOpeningInstruction =
        "Start this part of the conversation yourself, following your current story directive.";

    private static StoryBeatManager Beats => StoryBeatManager.Instance;

    public static bool IsRunning => Beats != null;
    public static StoryBeat Current => Beats != null ? Beats.CurrentStoryBeat : null;
    public static bool IsOn(StoryBeat beat) => beat != null && Current == beat;
    public static bool Contains(StoryBeat beat) => Beats != null && Beats.Contains(beat);

    public static bool GoTo(StoryBeat beat, bool requireInStory = true)
    {
        if (beat == null) { Debug.LogWarning("[Story] GoTo called without a beat."); return false; }
        if (Beats == null) { Debug.LogWarning($"[Story] No StoryBeatManager in the scene, can't go to '{beat.BeatId}'."); return false; }
        if (requireInStory && !Beats.Contains(beat)) { Debug.LogWarning($"[Story] '{beat.BeatId}' is not in the StoryBeatManager's list - jump skipped."); return false; }
        Beats.GoToBeat(beat);
        return true;
    }

    public static void SetOutcome(StoryProgressResult result, StoryBeat expected = null)
    {
        if (Beats == null) { Debug.LogWarning($"[Story] No StoryBeatManager in the scene, {result} not set."); return; }
        Beats.ReportOutcome(result, expected);
    }

    public static void End()
    {
        if (Beats != null) Beats.EndStory();
    }

    public static VoiceInteractionManager DefaultNpc =>
        GameManager.Instance != null ? GameManager.Instance.VoiceInterManager : null;

    public static VoiceInteractionManager ResolveNpc(VoiceInteractionManager npc) => npc != null ? npc : DefaultNpc;

    public static bool CanSpeak(VoiceInteractionManager npc = null)
    {
        VoiceInteractionManager voice = ResolveNpc(npc);
        return voice != null && voice.IsReady && !voice.IsBusy;
    }

    public static bool Speak(NpcLineSource source, string text, bool addToHistory = true, VoiceInteractionManager npc = null)
    {
        VoiceInteractionManager voice = ResolveNpc(npc);
        if (voice == null) { Debug.LogWarning("[Story] No NPC (VoiceInteractionManager) to speak the line."); return false; }

        switch (source)
        {
            case NpcLineSource.FixedText:
            case NpcLineSource.Generated:
                if (string.IsNullOrWhiteSpace(text)) { Debug.LogWarning($"[Story] {source} line has no text - skipped."); return false; }
                return source == NpcLineSource.FixedText
                    ? voice.SpeakLine(text, addToHistory)
                    : voice.SpeakFromDirective(text, addToHistory);
            case NpcLineSource.FromBeatDirective:
                if (Current == null) { Debug.LogWarning("[Story] No current beat to open - line skipped."); return false; }
                return voice.SpeakFromDirective(BeatOpeningInstruction, addToHistory);
            default:
                return false;
        }
    }

    public static void SetTalking(bool allowed)
    {
        DialogueTalkManager talk = DialogueTalkManager.Instance;
        if (talk == null) { Debug.LogWarning("[Story] No DialogueTalkManager in the scene."); return; }
        talk.SetActive(allowed);
    }
}
