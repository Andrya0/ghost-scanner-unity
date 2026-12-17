using UnityEngine;
using UnityEngine.EventSystems;

public class PlaceGhostInput : MonoBehaviour, IPointerDownHandler
{
    private GhostScannerGame game;

    public void Initialize(GhostScannerGame scannerGame)
    {
        game = scannerGame;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            game?.TryPlaceGhost();
        }
    }
}
