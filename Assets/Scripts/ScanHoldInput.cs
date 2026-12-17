using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ScanHoldInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private readonly HashSet<int> pressedPointers = new HashSet<int>();
    private GhostScannerGame game;
    private Button button;

    public void Initialize(GhostScannerGame scannerGame)
    {
        game = scannerGame;
        button = GetComponent<Button>();
    }

    public void SetInteractable(bool interactable)
    {
        if (button.interactable == interactable)
        {
            return;
        }

        button.interactable = interactable;
        if (!interactable)
        {
            ClearHold();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !button.IsInteractable())
        {
            return;
        }

        pressedPointers.Add(eventData.pointerId);
        game?.SetScanButtonHeld(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Release(eventData.pointerId);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Release(eventData.pointerId);
    }

    private void OnDisable()
    {
        ClearHold();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            ClearHold();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            ClearHold();
        }
    }

    private void ClearHold()
    {
        pressedPointers.Clear();
        game?.SetScanButtonHeld(false);
    }

    private void Release(int pointerId)
    {
        pressedPointers.Remove(pointerId);
        game?.SetScanButtonHeld(pressedPointers.Count > 0);
    }
}
