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
        EnsureSingleEventSystem();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    public void SuspendInputDuringLoad(AsyncOperation load)
    {
        // A destination may register its EventSystem before sceneLoaded can
        // remove duplicates. Only release input once a load has started.
        if (load == null || load.isDone) return;
        var input = persistentRoot.GetComponentInChildren<EventSystem>(true);
        if (input == null || !input.isActiveAndEnabled) return;
        input.enabled = false;
        load.completed += _ =>
        {
            if (input != null) input.enabled = true;
        };
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSingleEventSystem();
        if (scene.name.StartsWith("LV6") && inventoryUI != null) inventoryUI.SetActive(false);
    }

    private void EnsureSingleEventSystem()
    {
        EventSystem keeper = persistentRoot.GetComponentInChildren<EventSystem>(true);
        if (keeper == null)
        {
            GameObject input = new GameObject("Inventory EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            input.transform.SetParent(persistentRoot.transform, false);
            keeper = input.GetComponent<EventSystem>();
        }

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
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Instance = null;
    }

    void Start()
    {

        if (inventoryUI != null)
        {
            inventoryUI.SetActive(false);
        }
    }

    void Update()
    {

        if (Input.GetKeyDown(inventoryKey))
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
