using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// In-headset performance switches for the environment test scene.
/// Watch App T in OVR Metrics while pressing:
///   A  = grass (GrassScatter)          B  = trees (Cypress*, PF_TreeIt*)
///   X  = bushes (Bush_*, P_Bush*)      Y  = interior shader (swapped for plain Unlit)
///   Left stick click  = foveated rendering (Off / High)
///   Right stick click = main light shadows
///   Hold both grips 1 s = hide/show the status text
/// Everything is found by name at start, so nothing needs wiring up.
/// </summary>
public class EnvPerfToggles : MonoBehaviour
{
    [Header("Start state")]
    public bool foveationOnAtStart = true;
    public OVRManager.FoveatedRenderingLevel foveationLevel = OVRManager.FoveatedRenderingLevel.High;

    [Header("Name matching (root objects)")]
    public string[] treePrefixes = { "Cypress", "PF_TreeIt" };
    public string[] bushPrefixes = { "Bush_", "P_Bush" };
    public string interiorShaderName = "Custom/URP/InteriorMapping";

    [Tooltip("Plain material used in place of the interior shader when Y turns it off. Set by the menu tool.")]
    public Material interiorStandIn;

    [Header("Status text")]
    public bool showStatus = true;

    // groups
    readonly List<GameObject> _trees = new List<GameObject>();
    readonly List<GameObject> _bushes = new List<GameObject>();
    readonly List<Behaviour> _grass = new List<Behaviour>();
    readonly List<(Renderer r, int slot, Material original)> _interior = new List<(Renderer, int, Material)>();
    Light _sun;
    LightShadows _sunShadows;

    bool _grassOn = true, _treesOn = true, _bushesOn = true, _interiorOn = true, _shadowsOn = true, _foveationOn;
    TextMeshPro _text;

    // Render counters (per frame, both eyes together with single-pass instanced).
    ProfilerRecorder _drawCalls, _batches, _setPass, _tris;
    float _statsTimer;
    string _statsLine = "";
    float _gripHold;
    Transform _head;

    void Start()
    {
        foreach (var go in gameObject.scene.GetRootGameObjects())
        {
            if (StartsWithAny(go.name, treePrefixes)) _trees.Add(go);
            else if (StartsWithAny(go.name, bushPrefixes)) _bushes.Add(go);
        }

        foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (b.GetType().Name == "GrassScatter") _grass.Add(b);

        // Interior shader slots (any renderer, any slot).
        if (interiorStandIn != null)
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].shader != null && mats[i].shader.name == interiorShaderName)
                        _interior.Add((r, i, mats[i]));
            }
        }

        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { _sun = l; _sunShadows = l.shadows; break; }

        _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        _batches   = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        _setPass   = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        _tris      = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

        OVRManager.useDynamicFoveatedRendering = false;
        SetFoveation(foveationOnAtStart);

        var cam = Camera.main;
        _head = cam != null ? cam.transform : null;
        if (_head != null) CreateStatusText();

        Debug.Log($"[EnvPerf] Found: grass {_grass.Count}, trees {_trees.Count}, bushes {_bushes.Count}, " +
                  $"interior slots {_interior.Count}, sun {(_sun ? _sun.name : "none")}");
        RefreshStatus();
    }

    void Update()
    {
        bool changed = false;
        if (OVRInput.GetDown(OVRInput.Button.One))   { _grassOn = !_grassOn; foreach (var g in _grass) g.enabled = _grassOn; changed = true; }
        if (OVRInput.GetDown(OVRInput.Button.Two))   { _treesOn = !_treesOn; foreach (var t in _trees) t.SetActive(_treesOn); changed = true; }
        if (OVRInput.GetDown(OVRInput.Button.Three)) { _bushesOn = !_bushesOn; foreach (var b in _bushes) b.SetActive(_bushesOn); changed = true; }
        if (OVRInput.GetDown(OVRInput.Button.Four))  { SetInterior(!_interiorOn); changed = true; }
        if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick))   { SetFoveation(!_foveationOn); changed = true; }
        if (OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick))
        {
            _shadowsOn = !_shadowsOn;
            if (_sun) _sun.shadows = _shadowsOn ? _sunShadows : LightShadows.None;
            changed = true;
        }

        // Hold both grips for 1 second to hide/show the text.
        bool grips = OVRInput.Get(OVRInput.Button.PrimaryHandTrigger) && OVRInput.Get(OVRInput.Button.SecondaryHandTrigger);
        _gripHold = grips ? _gripHold + Time.unscaledDeltaTime : 0f;
        if (_gripHold > 1f && _gripHold - Time.unscaledDeltaTime <= 1f)
        {
            showStatus = !showStatus;
            changed = true;
        }

        bool buttonPressed = changed;

        // Refresh the draw-call line twice a second.
        _statsTimer += Time.unscaledDeltaTime;
        if (_statsTimer > 0.5f)
        {
            _statsTimer = 0f;
            _statsLine = _drawCalls.Valid && _drawCalls.LastValue > 0
                ? $"Draw calls {_drawCalls.LastValue}   Batches {_batches.LastValue}   SetPass {_setPass.LastValue}   Tris {_tris.LastValue / 1000}k"
                : "Draw calls: not available (tick Development Build)";
            changed = true;
        }

        if (changed) RefreshStatus(statsOnly: !buttonPressed);
    }

    void OnDestroy()
    {
        _drawCalls.Dispose(); _batches.Dispose(); _setPass.Dispose(); _tris.Dispose();
    }

    void SetInterior(bool on)
    {
        _interiorOn = on;
        // Group by renderer so each renderer's array is written once.
        var byRenderer = new Dictionary<Renderer, Material[]>();
        foreach (var (r, slot, original) in _interior)
        {
            if (!byRenderer.TryGetValue(r, out var mats)) byRenderer[r] = mats = r.sharedMaterials;
            mats[slot] = on ? original : interiorStandIn;
        }
        foreach (var kv in byRenderer) kv.Key.sharedMaterials = kv.Value;
    }

    void SetFoveation(bool on)
    {
        _foveationOn = on;
        OVRManager.foveatedRenderingLevel = on ? foveationLevel : OVRManager.FoveatedRenderingLevel.Off;
    }

    void CreateStatusText()
    {
        var go = new GameObject("EnvPerfStatus");
        go.transform.SetParent(_head, false);
        go.transform.localPosition = new Vector3(0f, -0.28f, 0.9f);   // low in the view, out of the way
        go.transform.localRotation = Quaternion.identity;
        _text = go.AddComponent<TextMeshPro>();
        _text.fontSize = 0.25f;
        _text.alignment = TextAlignmentOptions.Center;
        _text.rectTransform.sizeDelta = new Vector2(1.4f, 0.2f);
        _text.color = new Color(1f, 1f, 0.6f);
    }

    void RefreshStatus(bool statsOnly = false)
    {
        var sb = new StringBuilder();
        sb.Append("A Grass ").Append(OnOff(_grassOn))
          .Append("   B Trees ").Append(OnOff(_treesOn))
          .Append("   X Bushes ").Append(OnOff(_bushesOn))
          .Append("   Y Interior ").Append(OnOff(_interiorOn)).Append('\n')
          .Append("L-stick Foveation ").Append(OVRManager.foveatedRenderingLevel)
          .Append("   R-stick Shadows ").Append(OnOff(_shadowsOn));
        if (!statsOnly) Debug.Log("[EnvPerf] " + sb.ToString().Replace('\n', '|'));
        if (_statsLine.Length > 0) sb.Append('\n').Append(_statsLine);
        if (_text != null)
        {
            _text.text = sb.ToString();
            _text.gameObject.SetActive(showStatus);
        }
    }

    static string OnOff(bool b) => b ? "ON" : "off";

    static bool StartsWithAny(string s, string[] prefixes)
    {
        foreach (var p in prefixes) if (s.StartsWith(p)) return true;
        return false;
    }
}
