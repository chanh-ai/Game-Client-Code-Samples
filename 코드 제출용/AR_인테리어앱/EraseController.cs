using UnityEngine;

public class EraseController : MonoBehaviour
{
    public MaskDrawer maskDrawer;

    private bool _eraseMode = false;

    public void OnEraseButtonClicked()
    {
        _eraseMode = !_eraseMode;
        maskDrawer.EnableDrawing(_eraseMode);
        Debug.Log("Erase mode: " + _eraseMode);
    }
}
