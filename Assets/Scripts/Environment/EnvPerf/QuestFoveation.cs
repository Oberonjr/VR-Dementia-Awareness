using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Quest display settings for this scene: foveated rendering + eye resolution.
/// (Meta has no inspector setting for foveation, so it has to be set from a script.)
/// Measured on 2026-11-30: foveation High saves about 4-5 ms per frame on Quest 3.
///
/// Resolution: URP renders each eye at (headset default x Render Scale). Above 1.0 =
/// supersampling: sharper, less jagged distant edges, but GPU cost grows with the
/// square (1.2 = ~44% more pixels). The URP asset's own value is put back when the
/// scene ends, so the project settings file is not changed.
///
/// Test mode (allowControllerCycle):
///   left grip  + left stick click  = foveation  Off -> Low -> Medium -> High -> HighTop
///   right grip + right stick click = resolution 1.0 -> 1.1 -> 1.2 -> 1.3 -> 1.4
///   right grip + B                 = realtime sun shadows on / off (needs sun; baked shadows stay)
/// The current values show in front of you for 2 seconds.
/// Turn allowControllerCycle off once you've picked.
/// </summary>
public class QuestFoveation : MonoBehaviour
{
    public OVRManager.FoveatedRenderingLevel level = OVRManager.FoveatedRenderingLevel.High;
    [Tooltip("Dynamic lowers foveation when the GPU has headroom. Off = always use the level above.")]
    public bool dynamic = false;

    [Tooltip("Eye resolution multiplier. 1 = headset default. Higher = sharper but slower.")]
    [Range(0.5f, 2f)] public float renderScale = 1f;

    [Tooltip("The sun. Its shadows are baked into the lightmaps; this only switches the REALTIME shadow pass. Right grip + B toggles.")]
    public Light sun;
    public bool realtimeSunShadows = false;

    [Tooltip("Testing only: grip + stick click cycles the values in the headset.")]
    public bool allowControllerCycle = true;

    static readonly float[] ScaleSteps = { 1.0f, 1.1f, 1.2f, 1.3f, 1.4f };

    UniversalRenderPipelineAsset _urp;
    float _originalScale = -1f;
    TextMeshPro _label;
    float _hideAt;

    void Start()
    {
        OVRManager.useDynamicFoveatedRendering = dynamic;
        _urp = UniversalRenderPipeline.asset;
        if (_urp != null) _originalScale = _urp.renderScale;
        ApplyFoveation();
        ApplyScale();
        ApplyShadows();
    }

    void OnDestroy()
    {
        // Put the URP asset back the way it was (matters in the Editor, where it's the real file).
        if (_urp != null && _originalScale > 0f) _urp.renderScale = _originalScale;
    }

    void Update()
    {
        if (allowControllerCycle)
        {
            if (OVRInput.Get(OVRInput.Button.PrimaryHandTrigger) &&
                OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick))
            {
                level = level == OVRManager.FoveatedRenderingLevel.HighTop
                    ? OVRManager.FoveatedRenderingLevel.Off
                    : level + 1;
                ApplyFoveation();
                ShowLabel();
            }

            if (OVRInput.Get(OVRInput.Button.SecondaryHandTrigger) &&
                OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick))
            {
                int i = System.Array.FindIndex(ScaleSteps, s => s > renderScale + 0.01f);
                renderScale = i < 0 ? ScaleSteps[0] : ScaleSteps[i];
                ApplyScale();
                ShowLabel();
            }

            if (sun != null &&
                OVRInput.Get(OVRInput.Button.SecondaryHandTrigger) &&
                OVRInput.GetDown(OVRInput.Button.Two))
            {
                realtimeSunShadows = !realtimeSunShadows;
                ApplyShadows();
                ShowLabel();
            }
        }

        if (_label != null && _label.gameObject.activeSelf && Time.time > _hideAt)
            _label.gameObject.SetActive(false);
    }

    void ApplyFoveation()
    {
        OVRManager.foveatedRenderingLevel = level;
        Debug.Log($"[QuestFoveation] Foveated rendering = {level}, dynamic = {dynamic}");
    }

    void ApplyScale()
    {
        if (_urp == null) return;
        _urp.renderScale = renderScale;
        Debug.Log($"[QuestFoveation] Render scale = {renderScale:0.0}");
    }

    // Baked shadows stay in the lightmaps either way; this only adds/removes the realtime shadow pass.
    void ApplyShadows()
    {
        if (sun == null) return;
        sun.shadows = realtimeSunShadows ? LightShadows.Soft : LightShadows.None;
        Debug.Log($"[QuestFoveation] Realtime sun shadows = {realtimeSunShadows}");
    }

    void ShowLabel()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (_label == null)
        {
            var go = new GameObject("FoveationLabel");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, -0.1f, 0.8f);
            _label = go.AddComponent<TextMeshPro>();
            _label.fontSize = 0.6f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.yellow;
            _label.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
        }
        _label.text = $"Foveation: {level}\nResolution: {renderScale:0.0}x" +
                      (sun != null ? $"\nRealtime shadows: {(realtimeSunShadows ? "On" : "Off")}" : "");
        _label.gameObject.SetActive(true);
        _hideAt = Time.time + 2f;
    }
}
