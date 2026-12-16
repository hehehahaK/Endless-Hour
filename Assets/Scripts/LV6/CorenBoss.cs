using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CorenBoss : MonoBehaviour
{
    public Transform playerTransform;
    public int maxHealth = 100;
    public int currentHealth;
    public float phase2Threshold = 0.35f;
    public Animator anim;
    public Rigidbody2D rb;
    public CorenStateMachine stateMachine;

    private bool transitioning;
    private bool phaseTwo;
    private CorenMovement movement;
    private Vector3 startPosition;
    private GameObject[] transfer;

    void Awake()
    {
        currentHealth = maxHealth;
        startPosition = transform.position;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        movement = GetComponent<CorenMovement>();
        stateMachine = GetComponent<CorenStateMachine>();
    }

    // Only the body counts. A sword trigger extending into a hazard is safe.
    public bool TryHitPlayer(Vector2 center, float radius, int damage)
    {
        var player = playerTransform.GetComponent<Atreus6PlayerSuperclassa>();
        if (player.isImmune) return false;
        var body = player.GetComponent<BoxCollider2D>();
        if ((body.ClosestPoint(center) - center).sqrMagnitude > radius * radius)
            return false;
        player.TakeDamage(damage);
        return true;
    }

    public void SizeWarning(SpriteRenderer warning, float radius)
    {
        if (!warning.sprite) return;
        Vector2 size = warning.sprite.bounds.size;
        warning.transform.localScale = new Vector3(2f * radius / size.x, 2f * radius / size.y, 1f);
        warning.sortingLayerID = GetComponent<SpriteRenderer>().sortingLayerID;
        warning.sortingOrder = GetComponent<SpriteRenderer>().sortingOrder - 1;
    }

    public void TakeDamage(int damage)
    {
        if (transitioning || currentHealth <= 0 || damage <= 0) return;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (currentHealth == 0)
        {
            StopCombat();
            GetComponent<Collider2D>().enabled = false;
            anim.SetTrigger("Death");
            StartCoroutine(DeathSequence());
        }
        else if (!phaseTwo && currentHealth <= maxHealth * phase2Threshold)
        {
            transitioning = true;
            StopCombat();
            StartCoroutine(TransitionToPhase2());
        }
    }

    private void StopCombat()
    {
        stateMachine.ChangeState(null);
        movement.enabled = false;
        rb.velocity = Vector2.zero;
    }

    private IEnumerator TransitionToPhase2()
    {
        // The connecting hit starts hit-stop after TakeDamage returns.
        yield return null;
        while (Time.timeScale == 0f) yield return null;

        var player = playerTransform.GetComponent<Atreus6PlayerSuperclassa>();
        var manager = FindObjectOfType<LevelManager>();
        var hitStop = FindObjectOfType<HitStop6>();
        transfer = new GameObject[] {
            gameObject, player.gameObject, manager.gameObject,
            player.healthBarUI.transform.root.gameObject, hitStop.gameObject
        };
        foreach (var root in transfer) DontDestroyOnLoad(root);
        SceneManager.sceneLoaded += OnArenaLoaded;
        SceneManager.LoadScene("LV6Scene2");
    }

    private void OnArenaLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnArenaLoaded;
        // Return ownership to the arena so replay and scene exits clean up normally.
        foreach (var root in transfer) SceneManager.MoveGameObjectToScene(root, scene);
        transfer = null;
        var spawn = FindObjectOfType<PlayerSpawn>();
        spawn.Place(playerTransform.GetComponent<Atreus6PlayerSuperclassa>());
        transform.position = startPosition;
        movement.enabled = true;
        stateMachine.phase2State.clockHandPrefab = spawn.clockHandPrefab;
        phaseTwo = true;
        transitioning = false;
        stateMachine.ChangeState(stateMachine.phase2State);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnArenaLoaded;
    }

    private IEnumerator DeathSequence()
    {
        yield return new WaitForSeconds(2f);
        gameObject.SetActive(false);
    }
}
