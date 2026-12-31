using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// ==== OpenCV for Unity ====
using OpenCVForUnity.CoreModule;
using OpenCVForUnity.ImgprocModule;
using OpenCVForUnity.PhotoModule;
using OpenCVForUnity.UnityUtils;

// AR 인페인트 + 3D 패치 생성
public class ARInpaintEraser : MonoBehaviour
{
    [Header("AR")]
    [SerializeField] private ARCameraManager cameraManager;
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("UI")]
    [SerializeField] private RawImage drawOverlay;   // 화면 전체에 띄우는 미리보기 (Raycast Target 꺼두기)
    [SerializeField] private Button eraseButton;     // 삭제 모드 시작
    [SerializeField] private Button applyButton;     // 인페인트 적용
    [SerializeField] private Button cancelButton;    // 취소

    [Header("Brush")]
    [Tooltip("브러시 반경 (픽셀 기준)")]
    [SerializeField] private float brushRadius = 40f;

    [Header("Patch Material")]
    [Tooltip("Unlit/Transparent 같은 머티리얼 템플릿 (쿼드용)")]
    [SerializeField] private Material patchMaterialTemplate;

    [Header("Editor Mock (에디터 테스트용, 선택)")]
    [SerializeField] private bool useEditorMock = true;
    [SerializeField] private Texture2D editorMockTexture;

    [Header("Camera")]
    [SerializeField] private Camera arCamera;

    // 상태
    private bool _isErasing = false;
    public bool IsErasing => _isErasing;

    // 텍스처들
    private Texture2D _frameTex;    // 캡처된 원본 프레임 (RGBA32)
    private Texture2D _maskTex;     // 마스크 (검정=유지, 흰색=지울 영역)
    private Texture2D _previewTex;  // 드래그 중 미리보기

    private Vector2Int _frameSize;

    private static readonly List<ARRaycastHit> _hits = new();

    // 인페인트로 생성된 패치 쿼드들
    private readonly List<GameObject> _patchQuads = new();

    private void Awake()
    {
        if (!cameraManager)
            cameraManager = FindFirstObjectByType<ARCameraManager>();
        if (!raycastManager)
            raycastManager = FindFirstObjectByType<ARRaycastManager>();
        if (!arCamera)
            arCamera = Camera.main;   // AR Camera 연결

        if (drawOverlay)
        {
            drawOverlay.enabled = false;
            drawOverlay.raycastTarget = false; // UI 입력 막기
        }

        if (applyButton)
            applyButton.interactable = false;

        // 버튼 연결
        if (eraseButton) eraseButton.onClick.AddListener(StartEraseMode);
        if (applyButton) applyButton.onClick.AddListener(ApplyErase);
        if (cancelButton) cancelButton.onClick.AddListener(CancelErase);
    }

    private void Update()
    {
        if (!_isErasing) return;

        // ───────── 모바일 터치 드래그 ─────────
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                PaintAt(t.position);
            }
        }

#if UNITY_EDITOR
        // ───────── 에디터 마우스 드래그 ─────────
        if (Input.GetMouseButton(0))
        {
            PaintAt(Input.mousePosition);
        }
#endif
    }

    /// <summary>
    /// 삭제 버튼 눌렀을 때: 카메라 프레임 캡처 + 지우기 모드 시작
    /// </summary>
    public void StartEraseMode()
    {
        if (_isErasing) return;

        StartCoroutine(StartEraseModeRoutine());
    }

    private System.Collections.IEnumerator StartEraseModeRoutine()
    {
        // 현재 프레임 렌더링이 끝날 때까지 기다림
        yield return new WaitForEndOfFrame();

        if (!TryCaptureFrame(out _frameTex, out _frameSize))
        {
            Debug.LogWarning("카메라 프레임 캡처 실패");
            yield break;
        }

        // 미리보기 텍스처 준비 (원본 복사)
        if (_previewTex == null || _previewTex.width != _frameSize.x || _previewTex.height != _frameSize.y)
        {
            _previewTex = new Texture2D(_frameSize.x, _frameSize.y, TextureFormat.RGBA32, false);
        }
        Graphics.CopyTexture(_frameTex, _previewTex);

        // 마스크 텍스처 준비 (처음엔 모두 검정 = 지울 곳 없음)
        if (_maskTex == null || _maskTex.width != _frameSize.x || _maskTex.height != _frameSize.y)
        {
            _maskTex = new Texture2D(_frameSize.x, _frameSize.y, TextureFormat.RGBA32, false);
        }
        ClearMask(_maskTex);

        // UI에 미리보기 표시
        if (drawOverlay)
        {
            drawOverlay.texture = _previewTex;
            drawOverlay.enabled = true;
            drawOverlay.rectTransform.sizeDelta = Vector2.zero; // 전체 화면 Stretch일 때
        }

        _isErasing = true;
        if (applyButton) applyButton.interactable = true;
    }

    /// <summary>
    /// 취소: 오버레이 끄고 AR 라이브 뷰로 복귀
    /// </summary>
    public void CancelErase()
    {
        _isErasing = false;
        if (drawOverlay)
            drawOverlay.enabled = false;
        if (applyButton)
            applyButton.interactable = false;
    }

    /// <summary>
    /// 적용: **드래그한 bounds 영역만** 인페인트 후, 그 패치를 월드 쿼드로 생성
    /// </summary>
    public void ApplyErase()
    {
        Debug.Log("[Inpaint-ROI] ApplyErase() 호출");

        if (_frameTex == null || _maskTex == null)
        {
            Debug.LogWarning("[Inpaint-ROI] frameTex 또는 maskTex가 null");
            return;
        }

        // 1) 마스크에서 지운 영역 bounds 찾기
        RectInt bounds = GetMaskBounds();
        Debug.Log($"[Inpaint-ROI] Mask bounds = {bounds}");

        if (bounds.width <= 0 || bounds.height <= 0)
        {
            Debug.LogWarning("[Inpaint-ROI] 마스크 영역이 없음");
            return;
        }

        // 2) frameTex / maskTex에서 bounds 영역만 잘라서 작은 패치 텍스처로 사용
        Texture2D srcPatch = CropPatch(_frameTex, _frameTex, bounds);   // 소스 패치
        Texture2D maskPatch = CropPatch(_maskTex, _maskTex, bounds);   // 마스크 패치

        Texture2D resultPatch = new Texture2D(bounds.width, bounds.height, TextureFormat.RGBA32, false);

        // 3) OpenCV for Unity로 **이 패치 영역만 인페인트**
        try
        {
            Debug.Log("[Inpaint-ROI] InpaintPatchWithOpenCV 호출 시작");
            InpaintPatchWithOpenCV(srcPatch, maskPatch, resultPatch);
            Debug.Log("[Inpaint-ROI] InpaintPatchWithOpenCV 호출 완료");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Inpaint-ROI] InpaintPatchWithOpenCV 예외: " + e);
            return;
        }

        // 4) 인페인트된 패치 텍스처를 사용해 드래그한 영역 자리에 쿼드 생성
        CreateEraseQuad(bounds, resultPatch);
        Debug.Log("[Inpaint-ROI] CreateEraseQuad 완료");

        // 5) 모드 종료
        _isErasing = false;
        if (drawOverlay)
            drawOverlay.enabled = false;
        if (applyButton)
            applyButton.interactable = false;
    }

    // 외부에서 호출: 생성된 인페인트 쿼드 전부 삭제
    public void ClearAllQuads()
    {
        foreach (var q in _patchQuads)
        {
            if (q != null)
                Destroy(q);
        }
        _patchQuads.Clear();

        Debug.Log("[ARInpaintEraser] ClearAllQuads: 모든 인페인트 쿼드 삭제");
    }

    private void RegisterPatchQuad(GameObject quad)
    {
        if (quad != null)
            _patchQuads.Add(quad);
    }

    // ─────────────────────────────────────
    //  카메라 프레임 캡처 (에디터/디바이스)
    // ─────────────────────────────────────

    private bool TryCaptureFrame(out Texture2D tex, out Vector2Int size)
    {
        tex = null;
        size = default;

#if UNITY_EDITOR
        // Editor Mock이 있으면 그걸 사용 (선택 사항)
        if (useEditorMock && editorMockTexture != null)
        {
            tex = new Texture2D(editorMockTexture.width, editorMockTexture.height, TextureFormat.RGBA32, false);
            Graphics.CopyTexture(editorMockTexture, tex);
            size = new Vector2Int(tex.width, tex.height);
            return true;
        }
#endif

        RenderTexture activeRT = RenderTexture.active;

        int w, h;

        if (activeRT != null)
        {
            w = activeRT.width;
            h = activeRT.height;
        }
        else
        {
            w = Screen.width;
            h = Screen.height;
        }

        tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

        UnityEngine.Rect rect = new UnityEngine.Rect(0, 0, w, h);
        tex.ReadPixels(rect, 0, 0);
        tex.Apply();

        size = new Vector2Int(w, h);
        return true;
    }

    // ─────────────────────────────────────
    //  좌표 변환 / 마스크 / 드로잉
    // ─────────────────────────────────────

    private Vector2Int ScreenToFramePixel(Vector2 screenPos, Vector2Int frameSize)
    {
        float sx = screenPos.x / Screen.width;
        float sy = screenPos.y / Screen.height;

        int px = Mathf.Clamp(Mathf.RoundToInt(sx * (frameSize.x - 1)), 0, frameSize.x - 1);
        int py = Mathf.Clamp(Mathf.RoundToInt(sy * (frameSize.y - 1)), 0, frameSize.y - 1);

        return new Vector2Int(px, py);
    }

    private Vector2 FrameToScreen(Vector2Int framePos, Vector2Int frameSize)
    {
        float sx = (float)framePos.x / (frameSize.x - 1);
        float sy = (float)framePos.y / (frameSize.y - 1);
        float screenX = sx * Screen.width;
        float screenY = sy * Screen.height;
        return new Vector2(screenX, screenY);
    }

    private void ClearMask(Texture2D mask)
    {
        Color32[] pixels = new Color32[mask.width * mask.height];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(0, 0, 0, 255); // 검정
        mask.SetPixels32(pixels);
        mask.Apply(false);
    }

    private void PaintAt(Vector2 screenPos)
    {
        if (_maskTex == null || _previewTex == null) return;

        Vector2Int p = ScreenToFramePixel(screenPos, _frameSize);

        int w = _maskTex.width;
        int h = _maskTex.height;
        int r = Mathf.RoundToInt(brushRadius);
        int r2 = r * r;

        Color32[] maskPixels = _maskTex.GetPixels32();
        Color32[] previewPixels = _previewTex.GetPixels32();

        for (int y = p.y - r; y <= p.y + r; y++)
        {
            if (y < 0 || y >= h) continue;
            int baseIdx = y * w;

            for (int x = p.x - r; x <= p.x + r; x++)
            {
                if (x < 0 || x >= w) continue;

                int dx = x - p.x;
                int dy = y - p.y;
                if (dx * dx + dy * dy > r2) continue;

                int idx = baseIdx + x;

                // 마스크: 흰색(255) = 지울 영역
                maskPixels[idx] = new Color32(255, 255, 255, 255);

                // 미리보기: 빨간색 오버레이
                Color32 src = previewPixels[idx];
                previewPixels[idx] = new Color32(255, 0, 0, src.a);
            }
        }

        _maskTex.SetPixels32(maskPixels);
        _maskTex.Apply(false);

        _previewTex.SetPixels32(previewPixels);
        _previewTex.Apply(false);
    }

    private RectInt GetMaskBounds()
    {
        int w = _maskTex.width;
        int h = _maskTex.height;
        Color32[] pixels = _maskTex.GetPixels32();

        int minX = w, maxX = -1, minY = h, maxY = -1;

        for (int y = 0; y < h; y++)
        {
            int baseIdx = y * w;
            for (int x = 0; x < w; x++)
            {
                int idx = baseIdx + x;
                if (pixels[idx].r > 0) // 마스크가 칠해진 픽셀
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
            return new RectInt(0, 0, 0, 0);

        return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private Texture2D CropPatch(Texture2D srcTexFull, Texture2D srcTex, RectInt rect)
    {
        Texture2D patch = new Texture2D(rect.width, rect.height, TextureFormat.RGBA32, false);
        Color[] colors = srcTex.GetPixels(rect.x, rect.y, rect.width, rect.height);
        patch.SetPixels(colors);
        patch.Apply();
        return patch;
    }

    // ─────────────────────────────────────
    //  쿼드 생성 (항상 카메라 정면 billboard, 드래그 영역과 동일 크기)
    // ─────────────────────────────────────

    private void CreateEraseQuad(RectInt bounds, Texture2D patchTex)
    {
        Debug.Log($"[Inpaint-ROI] CreateEraseQuad 호출, bounds={bounds}, tex={patchTex?.width}x{patchTex?.height}");

        if (arCamera == null)
        {
            Debug.LogWarning("[Inpaint-ROI] AR Camera가 설정되지 않았습니다.");
            return;
        }

        // 드래그 영역 중심 (프레임 좌표 → 화면 좌표)
        Vector2Int pCenter = new Vector2Int(
            bounds.x + bounds.width / 2,
            bounds.y + bounds.height / 2
        );
        Vector2 sCenter = FrameToScreen(pCenter, _frameSize);

        // 화면 상에서의 절반 크기(픽셀 단위)
        float halfWidthPx = bounds.width * 0.5f;
        float halfHeightPx = bounds.height * 0.5f;

        // 기본 깊이
        float depth = 1.5f;

#if !UNITY_EDITOR
        // 모바일에서는 ARPlane를 한 번 찍어서 "대략적인 깊이"만 얻어옴
        if (raycastManager != null &&
            raycastManager.Raycast(sCenter, _hits, TrackableType.PlaneWithinPolygon))
        {
            Vector3 hitPos   = _hits[0].pose.position;
            Vector3 camToHit = hitPos - arCamera.transform.position;
            // 카메라 forward 방향으로의 투영 거리
            depth = Vector3.Dot(camToHit, arCamera.transform.forward);
            if (depth < 0.5f) depth = 0.5f;
        }
#endif

        // 네 모서리의 화면 좌표
        Vector3 spBL = new Vector3(sCenter.x - halfWidthPx, sCenter.y - halfHeightPx, depth); // bottom-left
        Vector3 spBR = new Vector3(sCenter.x + halfWidthPx, sCenter.y - halfHeightPx, depth); // bottom-right
        Vector3 spTR = new Vector3(sCenter.x + halfWidthPx, sCenter.y + halfHeightPx, depth); // top-right
        Vector3 spTL = new Vector3(sCenter.x - halfWidthPx, sCenter.y + halfHeightPx, depth); // top-left

        // 화면 → 월드
        Vector3 wBL = arCamera.ScreenToWorldPoint(spBL);
        Vector3 wBR = arCamera.ScreenToWorldPoint(spBR);
        Vector3 wTR = arCamera.ScreenToWorldPoint(spTR);
        Vector3 wTL = arCamera.ScreenToWorldPoint(spTL);

        // 중심점
        Vector3 worldCenter = (wBL + wBR + wTR + wTL) * 0.25f;

        // 쿼드 오브젝트 생성
        GameObject quadGO = new GameObject("ErasePatchQuad_Billboard");
        quadGO.transform.position = worldCenter;

        // 항상 카메라를 정면으로 바라보게
        Vector3 forward = arCamera.transform.forward;
        Vector3 up = arCamera.transform.up;
        quadGO.transform.rotation = Quaternion.LookRotation(forward, up);

        // (필요시 180도 보정, 현재 텍스처가 뒤집혀 보이면 이 줄 유지)
        quadGO.transform.rotation *= Quaternion.AngleAxis(180f, Vector3.forward);

        var mf = quadGO.AddComponent<MeshFilter>();
        var mr = quadGO.AddComponent<MeshRenderer>();

        // 월드 모서리를 로컬 좌표로 변환
        Vector3[] vertsWorld = new Vector3[4] { wTL, wTR, wBR, wBL }; // CCW
        Vector3[] vertsLocal = new Vector3[4];
        for (int i = 0; i < 4; i++)
            vertsLocal[i] = quadGO.transform.InverseTransformPoint(vertsWorld[i]);

        Mesh mesh = new Mesh();
        mesh.vertices = vertsLocal;
        mesh.uv = new Vector2[]
        {
            new Vector2(0, 1), // TL
            new Vector2(1, 1), // TR
            new Vector2(1, 0), // BR
            new Vector2(0, 0)  // BL
        };
        mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mf.mesh = mesh;

        Material mat;
        if (patchMaterialTemplate != null)
            mat = new Material(patchMaterialTemplate);
        else
            mat = new Material(Shader.Find("Unlit/Texture"));

        mat.mainTexture = patchTex;
        SetupEraseQuadMaterial(mat);
        mr.material = mat;

        RegisterPatchQuad(quadGO);

        Debug.Log("[Inpaint-ROI] Billboard Quad 생성 완료");
    }

    private void SetupEraseQuadMaterial(Material mat)
    {
        // 알파 블렌딩
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

        // 깊이 버퍼에는 기록 안 함 (가구를 가리지 않게)
        mat.SetInt("_ZWrite", 0);

        // 항상 그려지게
        mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);

        // 가구보다 먼저 그리도록 렌더 큐를 낮게 설정
        // (일반 Opaque는 2000이므로 1990으로 설정)
        mat.renderQueue = 1990;
    }

    // ─────────────────────────────────────
    //  OpenCV for Unity Inpaint (드래그 영역 패치만 인페인트)
    // ─────────────────────────────────────

    private void InpaintPatchWithOpenCV(Texture2D srcPatch, Texture2D maskPatch, Texture2D dstPatch)
    {
        int w = srcPatch.width;
        int h = srcPatch.height;

        // 안전 체크: 마스크 패치와 크기 동일한지
        if (maskPatch.width != w || maskPatch.height != h)
        {
            Debug.LogError($"[Inpaint-ROI] srcPatch({w}x{h}) / maskPatch({maskPatch.width}x{maskPatch.height}) 크기가 다릅니다.");
            return;
        }

        // 1) Texture2D(패치) → Mat (RGBA)
        Mat srcRgba = new Mat(h, w, CvType.CV_8UC4);
        Utils.texture2DToMat(srcPatch, srcRgba);

        // RGBA → BGR (Inpaint는 보통 3채널 BGR 기준)
        Mat srcBgr = new Mat();
        Imgproc.cvtColor(srcRgba, srcBgr, Imgproc.COLOR_RGBA2BGR);

        // 2) 마스크 Texture2D → GRAY (1채널)
        Mat maskRgba = new Mat(h, w, CvType.CV_8UC4);
        Utils.texture2DToMat(maskPatch, maskRgba);

        Mat maskGray = new Mat();
        Imgproc.cvtColor(maskRgba, maskGray, Imgproc.COLOR_RGBA2GRAY);

        // 필요하면 이진화
        // Imgproc.threshold(maskGray, maskGray, 127, 255, Imgproc.THRESH_BINARY);

        // 3) Inpaint 실행 (패치 크기만 처리)
        Mat dstBgr = new Mat();
        double radius = 3.0;
        Photo.inpaint(srcBgr, maskGray, dstBgr, radius, Photo.INPAINT_TELEA);

        // 4) BGR → RGBA 후 Unity Texture로 되돌리기
        Mat dstRgba = new Mat();
        Imgproc.cvtColor(dstBgr, dstRgba, Imgproc.COLOR_BGR2RGBA);

        if (dstPatch.width != dstRgba.cols() || dstPatch.height != dstRgba.rows())
        {
            dstPatch.Reinitialize(dstRgba.cols(), dstRgba.rows(), TextureFormat.RGBA32, false);
        }

        Utils.matToTexture2D(dstRgba, dstPatch);

        // 5) 리소스 해제
        srcRgba.Dispose();
        srcBgr.Dispose();
        maskRgba.Dispose();
        maskGray.Dispose();
        dstBgr.Dispose();
        dstRgba.Dispose();
    }
}
