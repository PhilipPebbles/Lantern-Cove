
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class LagoonCameraFollow : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform target;

    [Header("Dead Zone")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float deadZoneWidth = 0.6f;

    [Range(0.1f, 0.9f)]
    [SerializeField] private float deadZoneHeight = 0.55f;

    [Header("Camera Movement")]
    [SerializeField] private float followSpeed = 6f;

    [Header("Map Boundaries")]
    [SerializeField] private Vector2 mapMin =
        new Vector2(-54f, -39f);

    [SerializeField] private Vector2 mapMax =
        new Vector2(54f, 39f);

    [SerializeField] private float waterHeight = 0f;

    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void LateUpdate()
    {
        if (target != null)
        {
            FollowTarget();
        }

        ClampCameraToMap();
    }

    private void FollowTarget()
    {
        Vector3 viewport =
            cam.WorldToViewportPoint(target.position);

        float left = 0.5f - deadZoneWidth / 2f;
        float right = 0.5f + deadZoneWidth / 2f;
        float bottom = 0.5f - deadZoneHeight / 2f;
        float top = 0.5f + deadZoneHeight / 2f;

        Vector3 clampedViewport = new Vector3(
            Mathf.Clamp(viewport.x, left, right),
            Mathf.Clamp(viewport.y, bottom, top),
            viewport.z
        );

        if (Mathf.Abs(viewport.x - clampedViewport.x) < 0.0001f &&
            Mathf.Abs(viewport.y - clampedViewport.y) < 0.0001f)
            return;

        Plane movementPlane = new Plane(
            Vector3.up, target.position
        );

        Ray ray = cam.ViewportPointToRay(clampedViewport);

        if (movementPlane.Raycast(ray, out float distance))
        {
            Vector3 desiredPoint = ray.GetPoint(distance);
            Vector3 offset = target.position - desiredPoint;

            offset.y = 0f;

            Vector3 desiredPosition =
                transform.position + offset;

            transform.position = Vector3.Lerp(
                transform.position,
                desiredPosition,
                1f - Mathf.Exp(-followSpeed * Time.deltaTime)
            );
        }
    }

    private void ClampCameraToMap()
    {
        Plane waterPlane = new Plane(
            Vector3.up,
            new Vector3(0f, waterHeight, 0f)
        );

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minZ = float.PositiveInfinity;
        float maxZ = float.NegativeInfinity;

        // Find where each screen corner intersects the water.
        for (int x = 0; x <= 1; x++)
        {
            for (int y = 0; y <= 1; y++)
            {
                Ray ray = cam.ViewportPointToRay(
                    new Vector3(x, y, 0f)
                );

                if (!waterPlane.Raycast(ray, out float distance))
                    return;

                Vector3 point = ray.GetPoint(distance);

                minX = Mathf.Min(minX, point.x);
                maxX = Mathf.Max(maxX, point.x);
                minZ = Mathf.Min(minZ, point.z);
                maxZ = Mathf.Max(maxZ, point.z);
            }
        }

        float correctionX = GetCorrection(
            minX, maxX, mapMin.x, mapMax.x
        );

        float correctionZ = GetCorrection(
            minZ, maxZ, mapMin.y, mapMax.y
        );

        transform.position += new Vector3(
            correctionX, 0f, correctionZ
        );
    }

    private float GetCorrection(
        float visibleMin,
        float visibleMax,
        float allowedMin,
        float allowedMax)
    {
        float minimumOffset = allowedMin - visibleMin;
        float maximumOffset = allowedMax - visibleMax;

        // Center the view if it is larger than the map.
        if (minimumOffset > maximumOffset)
            return (minimumOffset + maximumOffset) / 2f;

        return Mathf.Clamp(
            0f, minimumOffset, maximumOffset
        );
    }
}
