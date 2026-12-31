using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ARPlacementManager : MonoBehaviour
{
    [Header("Common")]
    [Tooltip("AR Ä«¸Þ¶ó (¿¡µðÅÍ/¸ð¹ÙÀÏ °ø¿ë)")]
    public Camera arCamera;

    [Tooltip("¸ð¹ÙÀÏ AR¿¡¼­ Plane ·¹ÀÌÄ³½ºÆ®¿¡ »ç¿ëÇÒ ARRaycastManager")]
    public ARRaycastManager raycastManager;

    [Header("Erase Mode (»èÁ¦ ¸ðµå ¿¬µ¿)")]
    [Tooltip("»èÁ¦ ¸ðµå »óÅÂ¸¦ ¾Ë·ÁÁÙ ARInpaintEraser")]
    public ARInpaintEraser inpaintEraser;

#if UNITY_EDITOR
    [Header("Editor Only")]
    [Tooltip("¿¡µðÅÍ¿¡¼­ Ray¸¦ ¸ÂÃâ ¹Ù´Ú ·¹ÀÌ¾î (Plane µî)")]
    public LayerMask editorGroundLayer;
#endif

    [Header("UI - Reset & Rotate")]
    [Tooltip("ÃÊ±âÈ­ ¹öÆ° (°¡±¸ + Äõµå ÀüºÎ »èÁ¦)")]
    public Button resetButton;

    [Tooltip("¼±ÅÃµÈ °¡±¸¸¦ ¿ÞÂÊÀ¸·Î È¸Àü½ÃÅ°´Â ¹öÆ°")]
    public Button rotateLeftButton;

    [Tooltip("¼±ÅÃµÈ °¡±¸¸¦ ¿À¸¥ÂÊÀ¸·Î È¸Àü½ÃÅ°´Â ¹öÆ°")]
    public Button rotateRightButton;

    // Firestore+GLB·Î ·ÎµåµÈ ¿øº»(ºñÈ°¼º ÇÁ¸®ÆÕÃ³·³ »ç¿ë)
    private GameObject glbPrefab;

    // Áö±Ý±îÁö ¹èÄ¡µÈ ¸ðµç °¡±¸
    private readonly List<GameObject> spawnedObjects = new();

    // ÇöÀç ¼±ÅÃµÈ(µå·¡±× Å¸°Ù) °¡±¸
    private GameObject selectedObj;

    // µå·¡±× ÁßÀÎÁö ¿©ºÎ
    private bool isDragging = false;

    // ¸ð¹ÙÀÏ AR¿ë Raycast hit ¸®½ºÆ®
    private readonly List<ARRaycastHit> hits = new();

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  ARModelController¿¡¼­ È£Ãâ: ¹èÄ¡ÇÒ ¸ðµ¨ µî·Ï
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    public void SetModel(GameObject prefab)
    {
        glbPrefab = prefab;

        if (glbPrefab == null)
        {
            Debug.LogError("[ARPlacementManager] SetModel()¿¡ null ÇÁ¸®ÆÕÀÌ Àü´ÞµÇ¾ú½À´Ï´Ù.");
            return;
        }

        if (glbPrefab.activeSelf)
            glbPrefab.SetActive(false);

        Debug.Log($"[ARPlacementManager] SetModel(): glbPrefab ¼¼ÆÃ ¿Ï·á - {glbPrefab.name}");
    }

    private void Start()
    {
        if (arCamera == null)
            arCamera = Camera.main;

#if UNITY_EDITOR
        if (arCamera == null)
            Debug.LogError("[ARPlacementManager] arCamera°¡ ¾ø½À´Ï´Ù. ÀÎ½ºÆåÅÍ¿¡¼­ Ä«¸Þ¶ó¸¦ ¿¬°áÇÏ¼¼¿ä.");

        if (editorGroundLayer.value == 0)
            Debug.LogWarning("[ARPlacementManager] editorGroundLayer°¡ ¼³Á¤µÇÁö ¾Ê¾Ò½À´Ï´Ù. ¿¡µðÅÍ¿¡¼­ ¹Ù´Ú Raycast°¡ ¾È µÉ ¼ö ÀÖ½À´Ï´Ù.");
#endif

        //  ÃÊ±âÈ­ ¹öÆ° ¿¬°á
        if (resetButton != null)
            resetButton.onClick.AddListener(ResetAll);

        //  È¸Àü ¹öÆ° ¿¬°á
        if (rotateLeftButton != null)
            rotateLeftButton.onClick.AddListener(RotateSelectedLeft);

        if (rotateRightButton != null)
            rotateRightButton.onClick.AddListener(RotateSelectedRight);
    }

    private void Update()
    {
        // »èÁ¦ ¸ðµåÀÏ ¶§´Â »ý¼º/µå·¡±× ¿ÏÀü Àá±Ý
        if (inpaintEraser != null && inpaintEraser.IsErasing)
            return;

        // ¾ÆÁ÷ ·ÎµåµÈ ¸ðµ¨ÀÌ ¾ø´Â °æ¿ì
        if (glbPrefab == null)
            return;

#if UNITY_EDITOR
        HandleEditorInput();
#else
        HandleMobileInput();
#endif
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  UI À§ ÅÍÄ¡/Å¬¸¯ ÆÇÁ¤ (È­¸é ÁÂÇ¥ ±â¹Ý)
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private bool IsPointerOverUI(Vector2 screenPos)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current);
        eventData.position = screenPos;

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        return results.Count > 0;
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  ¸ð¹ÙÀÏ(½Ç±â±â AR) ÀÔ·Â Ã³¸®
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private void HandleMobileInput()
    {
        if (Input.touchCount == 0)
            return;

        Touch touch = Input.GetTouch(0);
        Vector2 pos = touch.position;

        //  UI À§ ÅÍÄ¡´Â AR ¹èÄ¡/µå·¡±×¿¡¼­ ¿ÏÀüÈ÷ ¹«½Ã
        if (IsPointerOverUI(pos))
            return;

        switch (touch.phase)
        {
            case TouchPhase.Began:
                OnTouchBegan(pos);
                break;

            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                OnTouchMoved(pos);
                break;

            case TouchPhase.Ended:
            case TouchPhase.Canceled:
                isDragging = false;
                //  selectedObj¸¦ null·Î ¸¸µéÁö ¾Ê´Â´Ù. (¼±ÅÃ À¯Áö)
                break;
        }
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  ¿¡µðÅÍ ÀÔ·Â Ã³¸® (¸¶¿ì½º)
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
#if UNITY_EDITOR
    private void HandleEditorInput()
    {
        if (!Input.GetMouseButton(0) &&
            !Input.GetMouseButtonDown(0) &&
            !Input.GetMouseButtonUp(0))
            return;

        Vector2 pos = Input.mousePosition;

        //  UI À§ Å¬¸¯ÀÌ¸é AR ¹èÄ¡/µå·¡±× ¹«½Ã
        if (IsPointerOverUI(pos))
            return;

        if (Input.GetMouseButtonDown(0))
        {
            OnTouchBegan(pos);
        }
        else if (Input.GetMouseButton(0))
        {
            OnTouchMoved(pos);
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
            //  selectedObj¸¦ null·Î ¸¸µéÁö ¾Ê´Â´Ù. (¼±ÅÃ À¯Áö)
        }
    }
#endif

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  ÅÍÄ¡/Å¬¸¯ ½ÃÀÛ: °¡±¸ Àâ±â or »õ ¹èÄ¡(¿©·¯ °³ »ý¼º)
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private void OnTouchBegan(Vector2 screenPos)
    {
        isDragging = false;
        selectedObj = null;   // »õ·Î ¼±ÅÃ ½Ã ÀÌÀü ¼±ÅÃÀº ÇØÁ¦

        // 1) ¸ÕÀú ÀÌ¹Ì ¹èÄ¡µÈ °¡±¸¸¦ ÅÍÄ¡Çß´ÂÁö Ã¼Å© (µå·¡±× ½ÃÀÛ)
        if (arCamera != null)
        {
            Ray ray = arCamera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
                GameObject root = FindSpawnedRoot(hit.transform);
                if (root != null)
                {
                    // ±âÁ¸ °¡±¸¸¦ ÅÍÄ¡ ¡æ ±× °¡±¸ µå·¡±× ¸ðµå ÁøÀÔ + ¼±ÅÃ
                    selectedObj = root;
                    isDragging = true;

                    Debug.Log($"[ARPlacementManager] ¼±ÅÃµÈ ¿ÀºêÁ§Æ®: {selectedObj.name}");
                    return;
                }
            }
        }

        // 2) °¡±¸¸¦ ¾È Àâ¾ÒÀ¸¸é ¡æ ±× ÀÚ¸®¿¡ "»õ·Î¿î" °¡±¸ ¿ÀºêÁ§Æ® ¼³Ä¡
        if (TryGetPlacementPose(screenPos, out Pose pose))
        {
            SpawnNewAtPose(pose.position, pose.rotation);
        }
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  µå·¡±× Áß: Plane(¶Ç´Â ¹Ù´Ú) µû¶ó selectedObj ÀÌµ¿
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private void OnTouchMoved(Vector2 screenPos)
    {
        if (!isDragging || selectedObj == null)
            return;

        if (TryGetPlacementPose(screenPos, out Pose pose))
        {
            selectedObj.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  »õ °¡±¸ »ý¼º¸¸ ´ã´ç (±âÁ¸ °Í ÀÌµ¿ X)
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private void SpawnNewAtPose(Vector3 position, Quaternion rotation)
    {
        GameObject obj = Instantiate(glbPrefab, position, rotation);
        obj.SetActive(true);
        AddCollidersToModel(obj);   // µå·¡±×¿ë Collider Ãß°¡
        spawnedObjects.Add(obj);

        Debug.Log($"[ARPlacementManager] »õ °¡±¸ »ý¼º: {obj.name}");
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  È­¸é ÁÂÇ¥ ¡æ Pose (¸ð¹ÙÀÏ/¿¡µðÅÍ ºÐ±â)
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private bool TryGetPlacementPose(Vector2 screenPos, out Pose pose)
    {
#if UNITY_EDITOR
        // ¿¡µðÅÍ: Ä«¸Þ¶ó¿¡¼­ Ray ½÷¼­ editorGroundLayer¿Í Ãæµ¹
        Ray ray = arCamera.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, editorGroundLayer))
        {
            Vector3 point = hit.point;
            Vector3 normal = hit.normal;

            // Ä«¸Þ¶ó¸¦ ÇâÇÏµµ·Ï È¸Àü ¸ÂÃß±â (À§ ¹æÇâÀº Ç¥¸é ³ë¸Ö)
            Vector3 forward = Vector3.ProjectOnPlane(arCamera.transform.forward, normal);
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.ProjectOnPlane(Vector3.forward, normal);

            Quaternion rot = Quaternion.LookRotation(forward, normal);
            pose = new Pose(point, rot);
            return true;
        }

        pose = default;
        return false;
#else
        // ¸ð¹ÙÀÏ: ARRaycastManager·Î ARPlane hit
        if (raycastManager != null &&
            raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
        {
            pose = hits[0].pose;
            return true;
        }

        pose = default;
        return false;
#endif
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  »ý¼ºµÈ GLB ¸ðµ¨¿¡ Collider ÀÚµ¿ Ãß°¡
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private void AddCollidersToModel(GameObject root)
    {
        // ÀÌ¹Ì ÄÝ¶óÀÌ´õ°¡ ÀÖÀ¸¸é Ãß°¡ ¾È ÇÔ
        if (root.GetComponentInChildren<Collider>() != null)
            return;

        var renderers = root.GetComponentsInChildren<MeshRenderer>();
        foreach (var rend in renderers)
        {
            if (rend.gameObject.GetComponent<Collider>() == null)
            {
                rend.gameObject.AddComponent<BoxCollider>();
            }
        }
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  Raycast·Î ¸ÂÀº Transform¿¡¼­ ¿ì¸®°¡ »ý¼ºÇÑ ·çÆ® °¡±¸ Ã£±â
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    private GameObject FindSpawnedRoot(Transform hitTransform)
    {
        if (hitTransform == null)
            return null;

        // ÃÖ»óÀ§ ºÎ¸ð±îÁö ¿Ã¶ó°¡¼­ spawnedObjects¿¡ ÀÖ´ÂÁö È®ÀÎ
        Transform t = hitTransform;
        while (t.parent != null)
        {
            t = t.parent;
        }

        GameObject root = t.gameObject;
        return spawnedObjects.Contains(root) ? root : null;
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //   ÃÊ±âÈ­: °¡±¸ + ÀÎÆäÀÎÆ® Äõµå ÀüºÎ »èÁ¦
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    public void ResetAll()
    {
        // 1) °¡±¸ »èÁ¦
        foreach (var obj in spawnedObjects)
        {
            if (obj != null)
                Destroy(obj);
        }
        spawnedObjects.Clear();

        // 2) ÀÎÆäÀÎÆ® Äõµå »èÁ¦
        if (inpaintEraser != null)
        {
            inpaintEraser.ClearAllQuads();
        }

        // 3) »èÁ¦ ¸ðµå °­Á¦ Á¾·á & UI Á¤¸® (È¤½Ã ÄÑÁ® ÀÖÀ¸¸é)
        if (inpaintEraser != null && inpaintEraser.IsErasing)
        {
            inpaintEraser.CancelErase();
        }

        // 4) ¼±ÅÃ/µå·¡±× »óÅÂ ÃÊ±âÈ­
        selectedObj = null;
        isDragging = false;

        Debug.Log("[ARPlacementManager] ResetAll: °¡±¸ + Äõµå ÃÊ±âÈ­ ¿Ï·á");
    }

    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡
    //  UI ¹öÆ°À» ÀÌ¿ëÇÑ °¡±¸ È¸Àü ±â´É
    // ¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡¦¡

    // ¿ÞÂÊ(¹Ý½Ã°è ¹æÇâ) È¸Àü
    public void RotateSelectedLeft()
    {
        if (selectedObj != null)
        {
            Debug.Log($"[Rotate] {selectedObj.name} ¿ÞÂÊ È¸Àü");
            selectedObj.transform.Rotate(0f, -15f, 0f, Space.World);
        }
        else
        {
            Debug.Log("[Rotate] È¸ÀüÇÒ ¼±ÅÃµÈ ¿ÀºêÁ§Æ®°¡ ¾øÀ½");
        }
    }

    // ¿À¸¥ÂÊ(½Ã°è ¹æÇâ) È¸Àü
    public void RotateSelectedRight()
    {
        if (selectedObj != null)
        {
            Debug.Log($"[Rotate] {selectedObj.name} ¿À¸¥ÂÊ È¸Àü");
            selectedObj.transform.Rotate(0f, 15f, 0f, Space.World);
        }
        else
        {
            Debug.Log("[Rotate] È¸ÀüÇÒ ¼±ÅÃµÈ ¿ÀºêÁ§Æ®°¡ ¾øÀ½");
        }
    }
}
