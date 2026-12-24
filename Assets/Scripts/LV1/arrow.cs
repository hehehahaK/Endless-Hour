using UnityEngine;

public class arrow : MonoBehaviour
{
    public float moveSpeed = 3f;
    public Transform player;
    public int damage = 1;
    public float lifetime = 5f;

    private Rigidbody2D rb;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.gravityScale = 0f;
        if (lifetime > 0f) Destroy(gameObject, lifetime);
    }

    void FixedUpdate()
    {
        if (rb != null) rb.velocity = -transform.right * moveSpeed;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerSuperclass playerHealth = other.GetComponent<PlayerSuperclass>();
            if (playerHealth != null) playerHealth.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
