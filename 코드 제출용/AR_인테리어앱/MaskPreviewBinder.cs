using UnityEngine;
using UnityEngine.UI;

public class MaskPreviewBinder : MonoBehaviour
{
    public MultiViewBackgroundManager multiView; // Inspector에서 연결
    public RawImage maskOverlayImage;            // Canvas 안 RawImage

    void Start()
    {
        if (multiView == null || maskOverlayImage == null)
        {
            Debug.LogError("MaskPreviewBinder: multiView 또는 maskOverlayImage가 비었습니다.");
            return;
        }

        maskOverlayImage.texture = multiView.maskRT;
        Debug.Log("MaskPreviewBinder: maskRT를 RawImage에 연결");
    }
}
