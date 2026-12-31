using UnityEngine;
using UnityEngine.EventSystems;

public class MaskDrawer : MonoBehaviour
{
    [Header("Refs")]
    public MultiViewBackgroundManager multiView;
    public Camera arCamera;

    public int brushRadius = 40;
    public Color maskColor = Color.white;

    private Texture2D _brushTex;
    private Material _blitMat;

    private bool _isEnabled = false;
    private Vector2 _lastPos;
    private bool _hasLastPos = false;

    public void EnableDrawing(bool enable)
    {
        _isEnabled = enable;
        _hasLastPos = false;
    }

    private void Start()
    {
        if (multiView == null)
        {
            Debug.LogError("MaskDrawer: multiView가 비어 있습니다(Inspector에서 연결 필요).");
            return;
        }

        if (arCamera == null)
            arCamera = multiView.arCamera;

        _brushTex = GenerateCircleBrush(brushRadius);
        _blitMat = new Material(Shader.Find("Unlit/Transparent"));
    }

    private void Update()
    {
        if (!_isEnabled) return;

        // 항상 최신 maskRT를 가져온다
        var rt = multiView.maskRT;
        if (rt == null) return;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return;

#if UNITY_EDITOR
        bool isDown = Input.GetMouseButton(0);
        bool began = Input.GetMouseButtonDown(0);
        bool ended = Input.GetMouseButtonUp(0);
        Vector2 screenPos = Input.mousePosition;
#else
        if (Input.touchCount == 0) { _hasLastPos = false; return; }
        Touch t = Input.GetTouch(0);
        bool began = t.phase == TouchPhase.Began;
        bool isDown = t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary;
        bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
        Vector2 screenPos = t.position;
#endif

        if (began)
        {
            DrawCircleMask(rt, screenPos);
            _lastPos = screenPos;
            _hasLastPos = true;
        }
        else if (isDown && _hasLastPos)
        {
            DrawLineMask(rt, _lastPos, screenPos);
            _lastPos = screenPos;
        }

        if (ended)
        {
            _hasLastPos = false;
        }
    }

    private void DrawCircleMask(RenderTexture rt, Vector2 screenPos)
    {
        if (rt == null) return;

        Vector2 uv = new Vector2(
            screenPos.x / Screen.width,
            screenPos.y / Screen.height);

        int px = Mathf.RoundToInt(uv.x * rt.width);
        int py = Mathf.RoundToInt(uv.y * rt.height);

        int size = brushRadius * 2;
        Rect r = new Rect(px - brushRadius, py - brushRadius, size, size);

        Graphics.SetRenderTarget(rt);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, rt.width, 0, rt.height);

        Graphics.DrawTexture(r, _brushTex, _blitMat);

        GL.PopMatrix();
        Graphics.SetRenderTarget(null);
    }

    private void DrawLineMask(RenderTexture rt, Vector2 from, Vector2 to)
    {
        float dist = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (brushRadius * 0.5f)));

        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
            DrawCircleMask(rt, p);
        }
    }

    private Texture2D GenerateCircleBrush(int r)
    {
        int size = r * 2;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - r;
                float dy = y - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                if (d <= r)
                    tex.SetPixel(x, y, maskColor);
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }

        tex.Apply();
        return tex;
    }
}
