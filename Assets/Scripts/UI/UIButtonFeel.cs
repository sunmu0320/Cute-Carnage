using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Small grow on hover and shrink on press for the paper-style buttons (PaperUISkin adds it).
/// Pointer events only, no Update; the look itself is the Button's sprite swap.</summary>
[RequireComponent(typeof(Button))]
public class UIButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private float hoverScale = 1.04f;
    [SerializeField] private float pressScale = 0.97f;

    private Button button;
    private bool hovered;

    private void Awake() => button = GetComponent<Button>();

    private void OnDisable()
    {
        hovered = false;
        transform.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Scale(hoverScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        transform.localScale = Vector3.one;
    }

    public void OnPointerDown(PointerEventData eventData) => Scale(pressScale);

    public void OnPointerUp(PointerEventData eventData) => Scale(hovered ? hoverScale : 1f);

    private void Scale(float scale) => transform.localScale = Vector3.one * (button.interactable ? scale : 1f);
}
