using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    [Header("Move Settings")]
    public float moveSpeed = 5f;
    public float slowMoveSpeed = 2.5f;

    [Header("Move Limit")]
    public float minX = -7.5f;
    public float maxX = 7.5f;
    public float minY = -4.2f;
    public float maxY = 4.2f;

    [Header("Player Sprites")]
    public Sprite idleSprite;
    public Sprite leftSprite;
    public Sprite rightSprite;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");

        moveInput = new Vector2(x, y).normalized;

        ChangePlayerSprite(x);
    }

    void FixedUpdate()
    {
        float currentSpeed = Input.GetKey(KeyCode.LeftShift) ? slowMoveSpeed : moveSpeed;

        Vector2 nextPosition = rb.position + moveInput * currentSpeed * Time.fixedDeltaTime;

        nextPosition.x = Mathf.Clamp(nextPosition.x, minX, maxX);
        nextPosition.y = Mathf.Clamp(nextPosition.y, minY, maxY);

        rb.MovePosition(nextPosition);
    }

    void ChangePlayerSprite(float x)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (x < 0)
        {
            spriteRenderer.sprite = leftSprite;
        }
        else if (x > 0)
        {
            spriteRenderer.sprite = rightSprite;
        }
        else
        {
            spriteRenderer.sprite = idleSprite;
        }
    }
}