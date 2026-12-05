using UnityEngine;

[DisallowMultipleComponent]
public sealed class LagoonBoatMotion : MonoBehaviour
{
    [Header("Visual Motion")]
    [SerializeField, Min(0f)] private float idleHeave = 0.045f;
    [SerializeField, Min(0f)] private float sailingHeave = 0.028f;
    [SerializeField, Min(0f)] private float sailingPitch = 1.2f;
    [SerializeField, Min(0f)] private float sailingRoll = 1.35f;
    [SerializeField, Min(0f)] private float turnBank = 3.7f;

    private const float FullSailingSpeed = 5f;
    private const float FullTurnRate = 120f;
    private const float MotionResponse = 5f;
    private const float WaveCycle = 2f * Mathf.PI;

    private Transform boat;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private Vector3 lastPosition;
    private float lastYaw;
    private float phase;
    private float sailing;
    private float bank;

    private void Awake()
    {
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        var controller = GetComponentInParent<LagoonBoatController>();
        boat = controller != null ? controller.transform : transform.parent;
        // The animated pivot must be separate from the gameplay root.
        if (boat == transform)
            boat = null;
    }

    private void OnEnable()
    {
        if (boat == null)
            return;

        lastPosition = boat.position;
        lastYaw = boat.eulerAngles.y;
        phase = 0f;
        sailing = 0f;
        bank = 0f;
    }

    private void LateUpdate()
    {
        if (boat == null)
            return;

        float dt = Time.deltaTime;
        Vector3 displacement = boat.position - lastPosition;
        float yaw = boat.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(lastYaw, yaw);
        lastPosition = boat.position;
        lastYaw = yaw;
        if (dt <= 0f)
            return;

        displacement.y = 0f;
        float distance = displacement.magnitude;
        bool repositioned = distance > Mathf.Max(1.5f, 2f * FullSailingSpeed * dt);
        float speed = repositioned ? 0f : distance / dt;
        float yawRate = repositioned || Mathf.Abs(yawDelta) > 45f ? 0f : yawDelta / dt;
        float response = 1f - Mathf.Exp(-MotionResponse * dt);
        sailing = Mathf.Lerp(sailing, Mathf.InverseLerp(0.12f, FullSailingSpeed, speed), response);

        // A positive yaw is a right turn. Negative local roll leans into it.
        float bankStrength = Mathf.InverseLerp(0.12f, 2f, speed);
        float targetBank = -turnBank * Mathf.Clamp(yawRate / FullTurnRate, -1f, 1f) * bankStrength;
        bank = Mathf.Lerp(bank, targetBank, response);

        phase = Mathf.Repeat(phase + dt * WaveCycle * Mathf.Lerp(0.3f, 0.4f, sailing), WaveCycle);
        float heave = Mathf.Sin(phase) * Mathf.Lerp(idleHeave, sailingHeave, sailing);
        float pitch = (Mathf.Sin(phase + 1.1f) * sailingPitch - 0.55f) * sailing;
        float rock = Mathf.Sin(phase + 2.2f) * sailingRoll * sailing;
        transform.SetLocalPositionAndRotation(
            restPosition + Vector3.up * heave,
            restRotation * Quaternion.Euler(pitch, 0f, rock + bank));
    }

    private void OnDisable()
    {
        if (boat != null)
            transform.SetLocalPositionAndRotation(restPosition, restRotation);
    }
}
