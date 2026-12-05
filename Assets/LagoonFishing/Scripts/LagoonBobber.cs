using UnityEngine;

namespace LagoonFishing
{
    [DisallowMultipleComponent]
    public sealed class LagoonBobber : MonoBehaviour
    {
        private const float CastDuration = 0.45f;
        private const float CastArcHeight = 1.75f;
        private const float IdleBobHeight = 0.075f;
        private const float IdleBobSpeed = 4.2f;
        private const float BiteDuration = 0.62f;
        private const float BiteDepth = 0.34f;

        [SerializeField] private LineRenderer fishingLine;

        private Vector3 castOrigin;
        private Vector3 landingPosition;
        private float biteStartElapsed = -1f;
        private bool wasReeling;
        private bool landed;

        internal void Cast(Vector3 origin, Vector3 landing)
        {
            castOrigin = origin;
            landingPosition = landing;
            biteStartElapsed = -1f;
            wasReeling = false;
            landed = false;

            transform.SetPositionAndRotation(origin, Quaternion.identity);
            gameObject.SetActive(true);
            UpdateLine(origin);
        }

        internal bool Animate(Vector3 origin, bool reeling, float elapsed)
        {
            if (!gameObject.activeSelf)
                return false;

            float safeElapsed = Mathf.Max(0f, elapsed);
            bool landedThisFrame = !landed && safeElapsed >= CastDuration;
            landed |= landedThisFrame;
            if (reeling && !wasReeling)
                biteStartElapsed = Mathf.Max(safeElapsed, CastDuration);
            wasReeling = reeling;

            Vector3 position;
            if (safeElapsed < CastDuration)
            {
                float castT = Mathf.Clamp01(safeElapsed / CastDuration);
                float easedT = castT * castT * (3f - 2f * castT);
                position = Vector3.LerpUnclamped(castOrigin, landingPosition, easedT);
                position.y += Mathf.Sin(castT * Mathf.PI) * CastArcHeight;
                transform.rotation = Quaternion.Euler(
                    0f, castT * 300f, Mathf.Sin(castT * Mathf.PI) * 18f);
            }
            else
            {
                float restElapsed = safeElapsed - CastDuration;
                float idleWave = Mathf.Sin(restElapsed * IdleBobSpeed);
                float biteOffset = 0f;
                if (biteStartElapsed >= 0f && safeElapsed >= biteStartElapsed)
                {
                    float biteT = (safeElapsed - biteStartElapsed) / BiteDuration;
                    if (biteT < 1f)
                        biteOffset = -Mathf.Sin(Mathf.Clamp01(biteT) * Mathf.PI) * BiteDepth;
                }

                position = landingPosition;
                position.y += idleWave * IdleBobHeight + biteOffset;
                transform.rotation = Quaternion.Euler(idleWave * 2.5f, 0f, idleWave * 3.5f);
            }

            transform.position = position;
            UpdateLine(origin);
            return landedThisFrame;
        }

        internal void Hide() => gameObject.SetActive(false);

        private void UpdateLine(Vector3 origin)
        {
            if (fishingLine == null)
                return;

            fishingLine.SetPosition(0, origin);
            fishingLine.SetPosition(1, transform.position + Vector3.up * 0.70f);
        }
    }
}
