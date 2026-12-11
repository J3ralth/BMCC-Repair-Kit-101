using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    public Transform target;
    [Tooltip("0 = instant")]
    public float smoothTime = 0.12f;
    public bool clampToBounds = true;
    public Vector2 boundsMin;
    public Vector2 boundsMax;

    // Separate places in the same scene (lobby, library). The camera uses the one the target is in.
    [System.Serializable] public struct Area { public string name; public Vector2 min, max; }
    public Area[] areas = new Area[0];

    Camera cam;
    Vector3 velocity, steady;
    bool hasSteady;

    void Awake() { cam = GetComponent<Camera>(); }

    void LateUpdate()
    {
        if (target == null) return;
        Vector3 goal = new Vector3(target.position.x, target.position.y, transform.position.z);
        // Teleports move the camera directly, so pick that up instead of the old steady point
        if (!hasSteady || (transform.position - GameFeel.ShakeOffset - steady).sqrMagnitude > 1f) steady = transform.position;
        hasSteady = true;
        Vector3 pos = smoothTime > 0f ? Vector3.SmoothDamp(steady, goal, ref velocity, smoothTime) : goal;

        if (clampToBounds && cam.orthographic)
        {
            Vector2 min = boundsMin, max = boundsMax;
            foreach (var a in areas)
            {
                Vector2 t = target.position;
                if (t.x >= a.min.x && t.x <= a.max.x && t.y >= a.min.y && t.y <= a.max.y) { min = a.min; max = a.max; break; }
            }
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            pos.x = ClampAxis(pos.x, min.x + halfW, max.x - halfW);
            pos.y = ClampAxis(pos.y, min.y + halfH, max.y - halfH);
        }
        steady = pos;
        transform.position = pos + GameFeel.ShakeOffset;
    }

    static float ClampAxis(float v, float min, float max)
    {
        return min > max ? (min + max) * 0.5f : Mathf.Clamp(v, min, max);
    }
}
