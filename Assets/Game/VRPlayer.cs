using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// Feeds headset tracking to GorillaLocomotion.Player (runs before it).
[DefaultExecutionOrder(-100)]
public class VRPlayer : MonoBehaviour
{
    public Transform head, body, leftController, rightController;
    public Transform[] hands;
    public Vector3[] HandVelocity { get; } = new Vector3[2];
    readonly Vector3[] last = new Vector3[2];
    bool turned;
    GorillaLocomotion.Player loco;

    public InputDevice Device(int i) => InputDevices.GetDeviceAtXRNode(i == 0 ? XRNode.LeftHand : XRNode.RightHand);

    void Start()
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        Teleport(Vector3.zero);
    }

    // A fresh Player component forgets old hand positions, so a teleport cannot drag you back.
    public void Teleport(Vector3 position)
    {
        gameObject.SetActive(false);
        if (loco) DestroyImmediate(loco);
        transform.position = position;
        var rb = GetComponent<Rigidbody>();
        rb.position = position;
        FitBody();
        foreach (var h in hands) h.position = head.position;
        loco = gameObject.AddComponent<GorillaLocomotion.Player>();
        loco.headCollider = head.GetComponent<SphereCollider>();
        loco.bodyCollider = body.GetComponent<CapsuleCollider>();
        loco.leftHandTransform = leftController;
        loco.rightHandTransform = rightController;
        loco.leftHandFollower = hands[0];
        loco.rightHandFollower = hands[1];
        loco.velocityHistorySize = 8;
        loco.velocityLimit = 0.4f;
        loco.maxJumpSpeed = 6.5f;
        loco.jumpMultiplier = 1.1f;
        loco.locomotionEnabledLayers = Physics.DefaultRaycastLayers;
        gameObject.SetActive(true);
        if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
    }

    void Update()
    {
        Track(XRNode.Head, head);
        Track(XRNode.LeftHand, leftController);
        Track(XRNode.RightHand, rightController);
        FitBody();
        for (int i = 0; i < 2; i++)
        {
            var p = (i == 0 ? leftController : rightController).position;
            HandVelocity[i] = Vector3.Lerp(HandVelocity[i], (p - last[i]) / Mathf.Max(Time.deltaTime, 0.001f), 0.4f);
            last[i] = p;
        }
        Device(1).TryGetFeatureValue(CommonUsages.primary2DAxis, out var stick);
        if (!turned && Mathf.Abs(stick.x) > 0.7f) loco.Turn(Mathf.Sign(stick.x) * 45f);
        turned = Mathf.Abs(stick.x) > 0.5f;
    }

    // The collider reaches from your feet to just under your head, so you cannot sink into the floor.
    void FitBody()
    {
        var capsule = body.GetComponent<CapsuleCollider>();
        float height = Mathf.Max(0.36f, head.localPosition.y - 0.1f);
        body.position = new Vector3(head.position.x, transform.position.y, head.position.z);
        capsule.height = height;
        capsule.center = Vector3.up * height / 2f;
    }

    static void Track(XRNode node, Transform t)
    {
        var d = InputDevices.GetDeviceAtXRNode(node);
        if (d.TryGetFeatureValue(CommonUsages.devicePosition, out var p)) t.localPosition = p;
        if (d.TryGetFeatureValue(CommonUsages.deviceRotation, out var r)) t.localRotation = r;
    }
}
