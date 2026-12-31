using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class MultiViewBackgroundManager : MonoBehaviour
{
    [Header("AR Refs")]
    [SerializeField] private ARCameraManager cameraManager;
    [SerializeField] private AROcclusionManager occlusionManager;
    public Camera arCamera;

    [Header("Compute Shader")]
    [SerializeField] private ComputeShader multiViewShader;
    [SerializeField] private int bufferWidth = 720;
    [SerializeField] private int bufferHeight = 1080;

    [Header("Mask & Outputs")]
    public RenderTexture maskRT;             // 삭제 영역 마스크(0~1)
    public RenderTexture cleanBackgroundRT;  // B: 멀티뷰 누적 배경
    public RenderTexture weightRT;           // W: 신뢰도/누적 가중치

    [Header("Params")]
    [SerializeField] private int maxFrames = 12;
    [SerializeField] private float zThreshold = 0.05f; // 깊이 허용 오차(m)
    [SerializeField] private float wMax = 12f;

    struct FrameInfo
    {
        public RenderTexture color;
        public RenderTexture depth;
        public Matrix4x4 K;
        public Matrix4x4 invK;
        public Matrix4x4 T;    // 카메라→월드
        public Matrix4x4 invT; // 월드→카메라
    }

    private Queue<FrameInfo> _frames = new Queue<FrameInfo>();

    private RenderTexture _currentColorRT;
    private RenderTexture _currentDepthRT;
    private Texture2D _cpuColorTex;

    // ComputeShader property IDs
    private int _kernelWarp;
    private int _propColorTex, _propDepthTex;
    private int _propB, _propW;
    private int _propK, _propInvK, _propT, _propInvT;
    private int _propKt, _propInvTt;
    private int _propMask, _propDepthCurrent;
    private int _propZThreshold, _propWMax, _propWidth, _propHeight;

    private XRCameraIntrinsics _intrinsics;
    private bool _hasIntrinsics;

    private void Awake()
    {
        //maskRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.ARGB32);
        //Debug.Log("maskRT created: " + maskRT);
        InitRenderTextures();
        //InitMaskRT();
        CacheShaderIDs();
    }

    private void OnEnable()
    {
        cameraManager.frameReceived += OnFrameReceived;
    }

    private void OnDisable()
    {
        cameraManager.frameReceived -= OnFrameReceived;
    }

    // ----------- RT 초기화 -----------

    private void InitRenderTextures()
    {
        cleanBackgroundRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.ARGBFloat);
        weightRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.RFloat);
        _currentColorRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.ARGB32);
        _currentDepthRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.RFloat);

        //여기서 maskRT도 같이 생성 (R8 대신 ARGB32 추천, 경고 없애기 위해)
        maskRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.ARGB32);

        ClearRT(cleanBackgroundRT, Color.black);
        ClearRT(weightRT, Color.black);
        ClearRT(maskRT, Color.black);
    }

    //private void InitMaskRT()
    //{
    //    if (maskRT == null)
    //    {
    //        maskRT = new RenderTexture(bufferWidth, bufferHeight, 0, RenderTextureFormat.R8);
    //        maskRT.enableRandomWrite = true;
    //        maskRT.Create();
    //    }
    //    ClearRT(maskRT, Color.black);
    //}

    private RenderTexture CreateRT(int w, int h, RenderTextureFormat fmt)
    {
        var rt = new RenderTexture(w, h, 0, fmt);
        rt.enableRandomWrite = true;
        rt.Create();
        return rt;
    }

    private void ClearRT(RenderTexture rt, Color c)
    {
        var active = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, c);
        RenderTexture.active = active;
    }

    // ----------- Shader ID 캐싱 -----------

    private void CacheShaderIDs()
    {
        _kernelWarp = multiViewShader.FindKernel("CSWarpAccumulate");
        _propColorTex = Shader.PropertyToID("_ColorTex");
        _propDepthTex = Shader.PropertyToID("_DepthTex");
        _propB = Shader.PropertyToID("_B");
        _propW = Shader.PropertyToID("_W");
        _propK = Shader.PropertyToID("_K");
        _propInvK = Shader.PropertyToID("_InvK");
        _propT = Shader.PropertyToID("_T");
        _propInvT = Shader.PropertyToID("_InvT");
        _propKt = Shader.PropertyToID("_Kt");
        _propInvTt = Shader.PropertyToID("_InvTt");
        _propMask = Shader.PropertyToID("_Mask");
        _propDepthCurrent = Shader.PropertyToID("_DepthCurrent");
        _propZThreshold = Shader.PropertyToID("_ZThreshold");
        _propWMax = Shader.PropertyToID("_WMax");
        _propWidth = Shader.PropertyToID("_Width");
        _propHeight = Shader.PropertyToID("_Height");
    }

    // ----------- 프레임 수신 -----------

    private void OnFrameReceived(ARCameraFrameEventArgs args)
    {
        // 내부 파라미터 1회 캐싱
        if (!_hasIntrinsics && cameraManager.TryGetIntrinsics(out _intrinsics))
            _hasIntrinsics = true;

        var colorRT = GetCurrentColorRT();
        var depthRT = GetCurrentDepthRT();
        if (colorRT == null || depthRT == null || !_hasIntrinsics)
            return;

        var K = BuildKMatrix(_intrinsics);
        var invK = K.inverse;
        var T = arCamera.transform.localToWorldMatrix;
        var invT = arCamera.transform.worldToLocalMatrix;

        FrameInfo fi = new FrameInfo
        {
            color = RenderTextureCopy(colorRT),
            depth = RenderTextureCopy(depthRT),
            K = K,
            invK = invK,
            T = T,
            invT = invT
        };

        _frames.Enqueue(fi);
        while (_frames.Count > maxFrames)
            _frames.Dequeue();

        RunMultiViewAccumulation();
    }

    // ----------- Color / Depth 캡처 -----------

    private bool _initializedFromCamera = false;

    private RenderTexture GetCurrentColorRT()
    {
        if (!cameraManager.TryAcquireLatestCpuImage(out XRCpuImage image))
            return null;

        // 1) 첫 프레임에서 카메라 해상도로 bufferWidth/Height 맞추기
        if (!_initializedFromCamera)
        {
            bufferWidth = image.width;   // 또는 image.width / 2 등으로 줄여도 됨
            bufferHeight = image.height;

            // 기존 RT들 전부 재초기화
            RecreateAllRenderTextures();

            _initializedFromCamera = true;
        }

        if (_cpuColorTex == null ||
            _cpuColorTex.width != bufferWidth ||
            _cpuColorTex.height != bufferHeight)
        {
            _cpuColorTex = new Texture2D(bufferWidth, bufferHeight, TextureFormat.RGBA32, false);
        }

        var conversionParams = new XRCpuImage.ConversionParams
        {
            inputRect = new RectInt(0, 0, image.width, image.height),
            outputDimensions = new Vector2Int(bufferWidth, bufferHeight), // 이제 항상 <= native
            outputFormat = TextureFormat.RGBA32,
            transformation = XRCpuImage.Transformation.MirrorY
        };

        int size = image.GetConvertedDataSize(conversionParams);
        var buffer = new Unity.Collections.NativeArray<byte>(size, Unity.Collections.Allocator.Temp);
        image.Convert(conversionParams, buffer);
        image.Dispose();

        _cpuColorTex.LoadRawTextureData(buffer);
        _cpuColorTex.Apply();
        buffer.Dispose();

        Graphics.Blit(_cpuColorTex, _currentColorRT);
        return _currentColorRT;
    }

    private void RecreateAllRenderTextures()
    {
        // 기존 RT 있으면 Release
        if (cleanBackgroundRT != null) cleanBackgroundRT.Release();
        if (weightRT != null) weightRT.Release();
        if (_currentColorRT != null) _currentColorRT.Release();
        if (_currentDepthRT != null) _currentDepthRT.Release();
        if (maskRT != null) maskRT.Release();

        // 새 해상도로 재생성
        InitRenderTextures();
    }

    private RenderTexture GetCurrentDepthRT()
    {
        // 1) OcclusionManager 자체가 없으면 안 씀
        if (occlusionManager == null)
            return null;

        // 2) 환경 깊이 모드가 아예 꺼져 있으면 안 씀
        if (occlusionManager.requestedEnvironmentDepthMode == EnvironmentDepthMode.Disabled)
            return null;

        // 3) 안전한 API 사용: TryGetEnvironmentDepthTexture
        Texture depthTex;
        try
        {
            if (!occlusionManager.TryGetEnvironmentDepthTexture(out depthTex))
                return null;
            if (depthTex == null)
                return null;
        }
        catch (System.ObjectDisposedException)
        {
            // XR Simulation에서 NativeArray가 이미 해제된 경우 등
            return null;
        }

        if (_currentDepthRT == null ||
            _currentDepthRT.width != bufferWidth ||
            _currentDepthRT.height != bufferHeight)
        {
            _currentDepthRT = CreateRT(bufferWidth, bufferHeight, RenderTextureFormat.RFloat);
        }

        Graphics.Blit(depthTex, _currentDepthRT);
        return _currentDepthRT;
    }


    // ----------- 유틸 -----------

    private RenderTexture RenderTextureCopy(RenderTexture src)
    {
        var rt = CreateRT(src.width, src.height, src.format);
        Graphics.Blit(src, rt);
        return rt;
    }

    private Matrix4x4 BuildKMatrix(XRCameraIntrinsics intr)
    {
        var fx = intr.focalLength.x;
        var fy = intr.focalLength.y;
        var cx = intr.principalPoint.x;
        var cy = intr.principalPoint.y;

        Matrix4x4 K = Matrix4x4.zero;
        K.m00 = fx; K.m02 = cx;
        K.m11 = fy; K.m12 = cy;
        K.m22 = 1f;
        K.m33 = 1f;
        return K;
    }

    // ----------- 멀티뷰 워핑 + 누적 -----------

    private void RunMultiViewAccumulation()
    {
        if (_frames.Count == 0 || maskRT == null)
            return;

        var Kt = BuildKMatrix(_intrinsics);
        var Tt = arCamera.transform.localToWorldMatrix;
        var invTt = arCamera.transform.worldToLocalMatrix;

        multiViewShader.SetMatrix(_propKt, Kt);
        multiViewShader.SetMatrix(_propInvTt, invTt);
        multiViewShader.SetTexture(_kernelWarp, _propB, cleanBackgroundRT);
        multiViewShader.SetTexture(_kernelWarp, _propW, weightRT);
        multiViewShader.SetTexture(_kernelWarp, _propMask, maskRT);
        multiViewShader.SetTexture(_kernelWarp, _propDepthCurrent, _currentDepthRT);
        multiViewShader.SetFloat(_propZThreshold, zThreshold);
        multiViewShader.SetFloat(_propWMax, wMax);
        multiViewShader.SetInt(_propWidth, bufferWidth);
        multiViewShader.SetInt(_propHeight, bufferHeight);

        int tx = Mathf.CeilToInt(bufferWidth / 8.0f);
        int ty = Mathf.CeilToInt(bufferHeight / 8.0f);

        foreach (var fi in _frames)
        {
            multiViewShader.SetTexture(_kernelWarp, _propColorTex, fi.color);
            multiViewShader.SetTexture(_kernelWarp, _propDepthTex, fi.depth);
            multiViewShader.SetMatrix(_propK, fi.K);
            multiViewShader.SetMatrix(_propInvK, fi.invK);
            multiViewShader.SetMatrix(_propT, fi.T);
            multiViewShader.SetMatrix(_propInvT, fi.invT);

            multiViewShader.Dispatch(_kernelWarp, tx, ty, 1);
        }
    }
}
