using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CorenMovement : MonoBehaviour
{
    public Transform playerTransform;
    public float followDistance = 5f;
    public float followHeight = 2f;
    public float followSpeed = 3f;
    public float hoverRange = 2f;
    public float hoverSpeed = 2f;
    public float groundedDuration = 6f;
    public float airborneDuration = 8f;

    private float groundedTime = 0f;
    private float airborneTime = 0f;

    public bool isAirborne = false;
    private Animator anim;

    public GameObject diveBombMarkerPrefab;
    public float diveBombDamage = 20f;
    public float diveBombRadius = 2f;
    private GameObject diveBombMarker;

    private float leftLimit, rightLimit, floorY;

    public void SetArena(float left, float right, float surface)
    {
        float inset = Mathf.Max(GetComponent<BoxCollider2D>().bounds.extents.x,
            GetComponent<SpriteRenderer>().bounds.extents.x) + 0.5f;
        leftLimit = left + inset;
        rightLimit = right - inset;
        floorY = surface;
    }

    void OnEnable()
    {
        anim = GetComponent<Animator>();
        isAirborne = true;
        airborneTime = groundedTime = 0f;
    }

    void OnDisable()
    {
        if (diveBombMarker != null) Destroy(diveBombMarker);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        UpdateMovement();
        UpdateAirborneState();
        Vector3 position = transform.position;
        position.x = Mathf.Clamp(position.x, leftLimit, rightLimit);
        transform.position = position;
    }

    private void UpdateMovement()
    {
        if (!isAirborne) return;

        Vector3 playerPos = playerTransform.position;
        float hoverOffset = Mathf.Sin(Time.time * hoverSpeed) * hoverRange;
        Vector3 newPos = transform.position;
        newPos.x = Mathf.Lerp(newPos.x, playerPos.x + hoverOffset, followSpeed * Time.deltaTime);
        transform.position = newPos;

        if (playerPos.x > transform.position.x)
        {
            transform.localScale = new Vector3(4, 3, 1);
        }
        else
        {
            transform.localScale = new Vector3(-4, 3, 1);
        }
    }

    private void UpdateAirborneState()
    {
        if (isAirborne)
        {
            airborneTime += Time.deltaTime;
            Vector3 newPos = transform.position;
            newPos.y = Mathf.Lerp(newPos.y, 3f, 2f * Time.deltaTime);
            transform.position = newPos;
            anim.SetBool("CorenGrounded", false);

            if (airborneTime >= airborneDuration)
            {
                isAirborne = false;
                airborneTime = 0f;
                groundedTime = 0f;
                SpawnDiveBombMarker();
            }
        }
        else
        {
            groundedTime += Time.deltaTime;
            Vector3 newPos = transform.position;
            newPos.y = Mathf.Lerp(newPos.y, -0.5f, 2f * Time.deltaTime);
            if (diveBombMarker != null)
                newPos.x = Mathf.Lerp(newPos.x, diveBombMarker.transform.position.x, 4f * Time.deltaTime);
            transform.position = newPos;
            anim.SetBool("CorenGrounded", true);

            if (newPos.y <= -0.1f && diveBombMarker != null)
            {
                DealDiveBombDamage();
            }
            if (groundedTime >= groundedDuration)
            {
                isAirborne = true;
                groundedTime = 0f;
                airborneTime = 0f;
            }
        }
    }

    private void SpawnDiveBombMarker()
    {
        Vector3 playerPos = playerTransform.position;
        Vector3 markerPos = new Vector3(Mathf.Clamp(playerPos.x, leftLimit, rightLimit), floorY + 0.2f, 0);
        diveBombMarker = Instantiate(diveBombMarkerPrefab, markerPos, Quaternion.identity);
        var warning = diveBombMarker.GetComponent<SpriteRenderer>();
        float size = 2f * diveBombRadius / warning.sprite.bounds.size.x;
        Vector3 scale = warning.transform.localScale;
        warning.transform.localScale = new Vector3(size, scale.y, scale.z);
        diveBombMarker.SetActive(true);
    }

    private void DealDiveBombDamage()
    {
        if (diveBombMarker != null)
        {
            Vector3 markerPos = diveBombMarker.transform.position;
            GetComponent<CorenBoss>().TryHitPlayer(markerPos, diveBombRadius, (int)diveBombDamage);
            Destroy(diveBombMarker);
            diveBombMarker = null;
        }
    }
}
