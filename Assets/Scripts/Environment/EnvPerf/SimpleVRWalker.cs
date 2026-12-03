using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Minimal VR walk-around for environment performance tests.
/// Left stick = walk (in the direction you look), right stick = snap turn.
/// Uses Unity's generic XR input, so it has no dependency on team scripts.
/// Needs a CharacterController on the same object and colliders on the ground.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class SimpleVRWalker : MonoBehaviour
{
    [Tooltip("The headset camera (CenterEyeAnchor). Walking follows where it looks.")]
    public Transform head;

    [Header("Walk")]
    public float walkSpeed = 1.6f;
    public float gravity = 9.81f;
    [Range(0f, 0.5f)] public float stickDeadzone = 0.15f;

    [Header("Snap turn")]
    public float snapAngle = 30f;
    [Range(0.3f, 0.95f)] public float snapThreshold = 0.7f;

    [Header("Safety")]
    [Tooltip("If you fall this far below the start point (no ground collider), you are put back at the start.")]
    public float fallResetDistance = 20f;

    CharacterController _cc;
    float _verticalSpeed;
    bool _turnReady = true;
    Vector3 _startPos;
    Quaternion _startRot;
    readonly List<InputDevice> _devices = new List<InputDevice>();

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _startPos = transform.position;
        _startRot = transform.rotation;
    }

    void Update()
    {
        Vector2 move = ReadStick(XRNode.LeftHand);
        Vector2 turn = ReadStick(XRNode.RightHand);

        // --- Walk, relative to where the head looks (flattened to the ground) ---
        Vector3 velocity = Vector3.zero;
        if (move.magnitude > stickDeadzone)
        {
            Transform reference = head != null ? head : transform;
            Vector3 fwd = Vector3.ProjectOnPlane(reference.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(reference.right, Vector3.up).normalized;
            velocity = (fwd * move.y + right * move.x) * walkSpeed;
        }

        // --- Gravity ---
        if (_cc.isGrounded) _verticalSpeed = -1f;           // small push keeps us glued to slopes
        else _verticalSpeed -= gravity * Time.deltaTime;
        velocity.y = _verticalSpeed;

        _cc.Move(velocity * Time.deltaTime);

        // --- Snap turn around the head, so the view doesn't swing sideways ---
        if (Mathf.Abs(turn.x) > snapThreshold)
        {
            if (_turnReady)
            {
                Vector3 pivot = head != null ? head.position : transform.position;
                transform.RotateAround(pivot, Vector3.up, Mathf.Sign(turn.x) * snapAngle);
                _turnReady = false;
            }
        }
        else if (Mathf.Abs(turn.x) < snapThreshold * 0.5f)
        {
            _turnReady = true;
        }

        // --- Fell through the world? Put us back. ---
        if (transform.position.y < _startPos.y - fallResetDistance)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(_startPos, _startRot);
            _verticalSpeed = 0f;
            _cc.enabled = true;
        }
    }

    Vector2 ReadStick(XRNode node)
    {
        _devices.Clear();
        InputDevices.GetDevicesAtXRNode(node, _devices);
        foreach (var d in _devices)
            if (d.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v))
                return v;
        return Vector2.zero;
    }
}
