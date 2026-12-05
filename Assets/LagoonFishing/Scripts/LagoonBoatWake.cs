using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TrailRenderer))]
public sealed class LagoonBoatWake : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Transform boat;
    [SerializeField, Min(0f)] private float minSpeedToShow = 0.12f;
    [SerializeField, Min(0.1f)] private float fullWakeSpeed = 4.5f;
    [SerializeField, Min(0.2f)] private float maxTrailTime = 0.62f;
    [SerializeField, Min(0.03f)] private float maxTrailWidth = 0.16f;
    [SerializeField, Min(0.1f)] private float speedResponse = 6f;
    [SerializeField, Range(0f, 0.25f)] private float outwardSpread = 0.11f;

    private TrailRenderer trail;
    private Vector3 lastBoatPosition;
    private float speed;
    private MaterialPropertyBlock wakeProperties;
    private Color wakeColor;
    private float opacity;
    private float side;

    private void Awake()
    {
        trail = GetComponent<TrailRenderer>();
        if (boat == null)
        {
            var controller = GetComponentInParent<LagoonBoatController>();
            boat = controller != null ? controller.transform : transform.root;
        }
        side = Mathf.Sign(boat.InverseTransformPoint(transform.position).x);
        Material material = trail.sharedMaterial;
        if (material != null && material.HasProperty(BaseColorId))
        {
            wakeColor = material.GetColor(BaseColorId);
            wakeProperties = new MaterialPropertyBlock();
            trail.GetPropertyBlock(wakeProperties);
        }
    }

    private void OnEnable()
    {
        lastBoatPosition = boat.position;
        speed = 0f;
        SetOpacity(0f);
        trail.emitting = false;
        trail.Clear();
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 movement = boat.position - lastBoatPosition;
        lastBoatPosition = boat.position;
        movement.y = 0f;
        if (dt <= 0f)
            return;

        float distance = movement.magnitude;
        if (distance > Mathf.Max(1.5f, fullWakeSpeed * dt * 2f))
        {
            speed = 0f;
            SetOpacity(0f);
            trail.emitting = false;
            trail.Clear();
            return;
        }

        float measuredSpeed = distance / dt;
        speed = Mathf.Lerp(speed, measuredSpeed, 1f - Mathf.Exp(-speedResponse * dt));
        trail.emitting = measuredSpeed > minSpeedToShow && speed > minSpeedToShow;
        if (!trail.emitting)
        {
            // Leave the current trail lifetime and taper in place as its points age out.
            SetOpacity(Mathf.MoveTowards(opacity, 0f, dt / Mathf.Max(0.01f, trail.time)));
            return;
        }

        SetOpacity(Mathf.MoveTowards(opacity, 1f, dt * 10f));
        float strength = Mathf.InverseLerp(minSpeedToShow,
            Mathf.Max(minSpeedToShow + 0.01f, fullWakeSpeed), speed);
        trail.time = Mathf.Lerp(0.20f, maxTrailTime, strength);
        trail.widthMultiplier = Mathf.Lerp(0.03f, maxTrailWidth, strength);
        SpreadOlderPoints(distance);
    }

    private void SetOpacity(float value)
    {
        if (opacity == value)
            return;

        opacity = value;
        if (wakeProperties == null)
            return;

        Color tint = wakeColor;
        tint.a *= opacity;
        wakeProperties.SetColor(BaseColorId, tint);
        trail.SetPropertyBlock(wakeProperties);
    }

    private void SpreadOlderPoints(float distance)
    {
        int last = trail.positionCount - 1;
        if (last < 1 || outwardSpread == 0f)
            return;

        Vector3 source = transform.position;
        int head = (trail.GetPosition(0) - source).sqrMagnitude <
            (trail.GetPosition(last) - source).sqrMagnitude ? 0 : last;
        Vector3 outward = Vector3.ProjectOnPlane(boat.right, Vector3.up).normalized;
        Vector3 drift = outward * (side * distance * outwardSpread);
        for (int i = 0; i <= last; i++)
        {
            if (i != head)
                trail.SetPosition(i, trail.GetPosition(i) + drift);
        }
    }

    private void OnDisable()
    {
        trail.emitting = false;
        trail.Clear();
    }
}
