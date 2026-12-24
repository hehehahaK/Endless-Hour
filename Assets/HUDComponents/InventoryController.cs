using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class InventoryController : MonoBehaviour
{
    public static InventoryController Instance { get; private set; }
    public GameObject inventoryUI;
    public KeyCode inventoryKey = KeyCode.I;

    private GameObject persistentRoot;

    void Awake()
    {
        persistentRoot = transform.root.gameObject;

        if (Instance != null && Instance != this)
        {
            Destroy(persistentRoot);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(persistentRoot);
        // The keeper stays inactive until Start, after every scene object has
        // enabled, so the scene's own EventSystem never meets an active one.
        GetOrCreateKeeper();
        SceneManager.sceneLoaded += HandleSceneLoaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    public void SuspendInputDuringLoad(AsyncOperation load)
    {
        // A destination may enable its EventSystem before sceneLoaded can
        // remove duplicates. Only release input once a load has started.
        if (load == null || load.isDone) return;
        SuspendInput();
        load.completed += _ => { if (this != null) EnsureSingleEventSystem(); };
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSingleEventSystem();
        if (scene.name.StartsWith("LV6") && inventoryUI != null) inventoryUI.SetActive(false);
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        // Covers loads that don't call SuspendInputDuringLoad. The persistent
        // EventSystem goes quiet before the next scene enables its own, and is
        // restored by sceneLoaded; the coroutine covers additive unloads that
        // never raise sceneLoaded.
        SuspendInput();
        if (isActiveAndEnabled) StartCoroutine(RestoreNextFrame());
    }

    private IEnumerator RestoreNextFrame()
    {
        yield return null;
        EnsureSingleEventSystem();
    }

    private void SuspendInput()
    {
        EventSystem keeper = GetOrCreateKeeper();
        if (keeper.enabled) keeper.enabled = false;
    }

    private EventSystem GetOrCreateKeeper()
    {
        EventSystem keeper = persistentRoot.GetComponentInChildren<EventSystem>(true);
        if (keeper != null) return keeper;
        GameObject input = new GameObject("Inventory EventSystem");
        input.SetActive(false);
        input.AddComponent<EventSystem>();
        input.AddComponent<StandaloneInputModule>();
        input.transform.SetParent(persistentRoot.transform, false);
        return input.GetComponent<EventSystem>();
    }

    private void EnsureSingleEventSystem()
    {
        EventSystem keeper = GetOrCreateKeeper();

        foreach (EventSystem system in FindObjectsOfType<EventSystem>())
        {
            if (system == keeper) continue;
            // Destroy is deferred until the end of the frame, so disable the
            // duplicate immediately to prevent repeated EventSystem warnings.
            system.enabled = false;
            // An EventSystem can share an object with a canvas or scene logic.
            // Remove only its input components, never the hosting hierarchy.
            foreach (BaseInputModule input in system.GetComponents<BaseInputModule>())
            {
                input.enabled = false;
                Destroy(input);
            }
            Destroy(system);
        }

        // Enable last so the keeper is never active beside a duplicate.
        if (!keeper.gameObject.activeSelf) keeper.gameObject.SetActive(true);
        keeper.enabled = true;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        Instance = null;
    }

    void Start()
    {
        // Every scene object has enabled by now; drop the scene's duplicate
        // EventSystem and activate the persistent one.
        if (Instance == this) EnsureSingleEventSystem();

        if (inventoryUI != null)
        {
            inventoryUI.SetActive(false);
        }
    }

    void Update()
    {

        if (!LevelFiveRun.Showing && Input.GetKeyDown(inventoryKey))
        {
            ToggleInventory();
        }
    }

    public void ToggleInventory()
    {
        // The Still Atrium owns its own map, pause menu and item progression.
        if (inventoryUI != null && !SceneManager.GetActiveScene().name.StartsWith("LV6"))
        {
            inventoryUI.SetActive(!inventoryUI.activeSelf);
        }
    }
}
