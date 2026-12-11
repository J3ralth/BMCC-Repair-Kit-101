using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody2D))]
public class TopDownPlayerController : MonoBehaviour
{
    [Tooltip("Tiles per second")]
    public float moveSpeed = 4f;
    public bool flipSpriteWithDirection = true;
    [Tooltip("Check if the original art faces right")]
    public bool spriteFacesRight = true;
    [Tooltip("Set to false to freeze the player (quiz, dialogue)")]
    public bool canMove = true;

    [Header("Talk to NPCs")]
#if ENABLE_INPUT_SYSTEM
    [Tooltip("Default: X")]
    public InputAction TalkAction = new InputAction("Talk", InputActionType.Button, "<Keyboard>/x");
#endif
    [Tooltip("Tiles")]
    public float talkDistance = 1.5f;

    Rigidbody2D rb;
    Animator anim;
    Transform visual;
    Vector2 input;
    Vector2 lastDir = Vector2.down;

    // Last movement direction snapped to up, down, left or right
    public Vector2 FacingDirection =>
        Mathf.Abs(lastDir.x) >= Mathf.Abs(lastDir.y) ? new Vector2(Mathf.Sign(lastDir.x), 0f) : new Vector2(0f, Mathf.Sign(lastDir.y));

    static readonly string[] FloatSpeed = { "Speed", "speed", "MoveSpeed" };
    static readonly string[] FloatX = { "Horizontal", "MoveX", "moveX", "X" };
    static readonly string[] FloatY = { "Vertical", "MoveY", "moveY", "Y" };
    static readonly string[] BoolMove = { "isWalking", "IsWalking", "isMoving", "IsMoving", "Walk", "walk", "isRunning", "IsRunning", "Run" };

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        anim = GetComponentInChildren<Animator>();
        // The character is a bone rig made of many sprites, so flip the whole rig with scale
        visual = anim != null ? anim.transform : transform;
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>()) sr.flipX = false;
        if (PlayerStats.FeatureEnabled && GetComponent<PlayerStats>() == null) gameObject.AddComponent<PlayerStats>();
        if (GetComponent<PlayerCombat>() == null) gameObject.AddComponent<PlayerCombat>();
        MoneyManager.Get();
        if (FindAnyObjectByType<ControlsIntro>() == null) new GameObject("ControlsIntro").AddComponent<ControlsIntro>();
        if (FindAnyObjectByType<RepairKitManager>() == null)
        {
            gameObject.AddComponent<RepairKitManager>();
            gameObject.AddComponent<RepairKitHUD>();
        }
    }

#if ENABLE_INPUT_SYSTEM
    void OnEnable() { TalkAction.Enable(); }
    void OnDisable() { TalkAction.Disable(); }
#endif

    void Update()
    {
        input = canMove ? RK_InputUtil.ReadMove() : Vector2.zero;
        if (input.sqrMagnitude > 1f) input.Normalize();
        if (input.sqrMagnitude > 0.01f) lastDir = input;

        if (flipSpriteWithDirection && Mathf.Abs(input.x) > 0.01f)
        {
            bool flip = spriteFacesRight ? input.x < 0f : input.x > 0f;
            Vector3 s = visual.localScale;
            s.x = Mathf.Abs(s.x) * (flip ? -1f : 1f);
            visual.localScale = s;
        }
        UpdateAnimator();

        RaycastHit2D hit = RaycastForNpc();
        if (hit.collider != null) FindFriend(hit);
    }

    void FixedUpdate()
    {
        Vector2 v = input * moveSpeed;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    void UpdateAnimator()
    {
        if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return;
        float speed = input.magnitude;
        foreach (var p in anim.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Float)
            {
                if (System.Array.IndexOf(FloatSpeed, p.name) >= 0) anim.SetFloat(p.name, speed);
                else if (System.Array.IndexOf(FloatX, p.name) >= 0) anim.SetFloat(p.name, lastDir.x);
                else if (System.Array.IndexOf(FloatY, p.name) >= 0) anim.SetFloat(p.name, lastDir.y);
            }
            else if (p.type == AnimatorControllerParameterType.Bool && System.Array.IndexOf(BoolMove, p.name) >= 0)
            {
                anim.SetBool(p.name, speed > 0.01f);
            }
        }
    }

    RaycastHit2D RaycastForNpc()
    {
        Vector2 origin = rb.position;
        var myCols = GetComponents<Collider2D>();
        foreach (var c in myCols) if (c.enabled && !c.isTrigger) { origin = c.bounds.center; break; }
        foreach (var h in Physics2D.CircleCastAll(origin, 0.3f, lastDir.normalized, talkDistance))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.attachedRigidbody == rb) continue; // ignore the player itself
            if (h.collider.GetComponentInParent<NonPlayerCharacter>() != null) return h;
        }
        return default;
    }

    void FindFriend(RaycastHit2D hit)
    {
        if (TalkAction.WasPressedThisFrame())
        {
            NonPlayerCharacter npc =
                hit.collider.GetComponentInParent<NonPlayerCharacter>();

            if (npc != null)
            {
                UIHandler.instance.DisplayDialogue(npc);
            }
        }
    }
}
