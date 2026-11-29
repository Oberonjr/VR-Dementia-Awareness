using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRD_TaskSystem;

/// <summary>
/// This editor is mainly used to add explain the class itself.
/// </summary>
[CustomEditor(typeof(SpectatorFPSCharacter))]
public class SpectatorFPSCharacterEditor : Editor
{
    private SpectatorFPSCharacter _script;

    private GUIStyle _boldWrappedStyle;

    private GUIStyle _wrappedStyle;
    
    
    private void OnEnable()
    {
        _script = (SpectatorFPSCharacter)target;
        
        _boldWrappedStyle = new GUIStyle(EditorStyles.label)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = true
        }; 
        _wrappedStyle = new GUIStyle(EditorStyles.label)
        {
            wordWrap = true
        };
    }

    public override void OnInspectorGUI()
    {
        
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        
        GUILayout.Label("Enabling this component will disable the FPS Character component on this object" +
                        " due to them being not compatible with each other.", _boldWrappedStyle);
        GUILayout.Label("This component should be used to explore the scene and test the FPS and assets of the scene.", _wrappedStyle);
        
        GUILayout.Space(10);
        
        GUILayout.Label("Controls are:",  _boldWrappedStyle);
        GUILayout.Label("WASD: Movement relative to the camera view.", _wrappedStyle);
        GUILayout.Label("Mouse: Rotates the camera.", _wrappedStyle);
        GUILayout.Label("Q: Moves you downwards NOT relative to the camera view.", _wrappedStyle);
        GUILayout.Label("E: Moves you upwards NOT relative to the camera view.", _wrappedStyle);
        GUILayout.Label("Shift: Doubles your speed.", _wrappedStyle);
        
        EditorGUILayout.EndVertical();
        
        base.OnInspectorGUI();
    }
}