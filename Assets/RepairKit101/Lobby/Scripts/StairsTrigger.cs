using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Stairs: moves the player to another spot in this scene (destination) with a fade, or loads another scene.
[RequireComponent(typeof(Collider2D))]
public class StairsTrigger : MonoBehaviour
{
    [Tooltip("Spot in this scene to move the player to (used first)")]
    public Transform destination;
    [Tooltip("Scene name (must be in Build Settings)")]
    public string targetScene = "";
    public string playerTag = "Player";

    static bool travelling;

    void OnTriggerEnter2D(Collider2D other)
    {
        GameObject who = other.attachedRigidbody ? other.attachedRigidbody.gameObject : other.gameObject;
        if (!who.CompareTag(playerTag)) return;

        if (destination != null) { if (!travelling) StartCoroutine(Travel(who)); return; }
        if (!string.IsNullOrEmpty(targetScene) && Application.CanStreamedLevelBeLoaded(targetScene))
            SceneManager.LoadScene(targetScene);
        else
            Debug.Log($"[Stairs] Scene '{targetScene}' not found in Build Settings.");
    }

    IEnumerator Travel(GameObject player)
    {
        travelling = true;
        var ctrl = player.GetComponent<TopDownPlayerController>();
        if (ctrl != null) ctrl.canMove = false;
        yield return ScreenFade.To(1f, 0.3f);

        Vector3 to = destination.position;
        player.transform.position = to;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = to;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector2.zero;
#else
            rb.velocity = Vector2.zero;
#endif
        }
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(to.x, to.y, cam.transform.position.z);

        yield return new WaitForSecondsRealtime(0.15f);
        if (ctrl != null) ctrl.canMove = true;
        yield return ScreenFade.To(0f, 0.3f);
        travelling = false;
    }
}
