using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class LagoonBoatController : MonoBehaviour
{
    [SerializeField, Min(0f)] private float cruiseSpeed = 5f;
    [SerializeField, Min(0f)] private float acceleration = 8f;
    [SerializeField, Min(0f)] private float turnSpeed = 160f;
    [SerializeField] private Vector2 minimumWaterPosition = new Vector2(-16f, -10.5f);
    [SerializeField] private Vector2 maximumWaterPosition = new Vector2(16f, 8.2f);

    private CharacterController controller;
    private Vector3 velocity;
    private bool controlsLocked;
    private float speedMultiplier = 1f;

    public void SetControlsLocked(bool locked)
    {
        controlsLocked = locked;
        if (locked)
            velocity = Vector3.zero;
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Max(1f, multiplier);
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void OnDisable()
    {
        velocity = Vector3.zero;
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        if (controlsLocked || delta <= 0f)
            return;

        Keyboard keyboard = Keyboard.current;
        Vector3 input = Vector3.zero;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.z -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.z += 1f;
        }

        velocity = Vector3.MoveTowards(velocity, input.normalized * (cruiseSpeed * speedMultiplier), acceleration * delta);
        Vector3 position = transform.position;
        Vector3 next = position + velocity * delta;
        next.x = Mathf.Clamp(next.x, minimumWaterPosition.x, maximumWaterPosition.x);
        next.z = Mathf.Clamp(next.z, minimumWaterPosition.y, maximumWaterPosition.y);
        if (next != position)
            controller.Move(next - position);

        if (velocity.sqrMagnitude > 0.01f)
        {
            Quaternion heading = Quaternion.LookRotation(velocity, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, turnSpeed * delta);
        }
    }
}
