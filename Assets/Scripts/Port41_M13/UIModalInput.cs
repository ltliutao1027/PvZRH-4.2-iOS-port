using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One input owner per visible modal, including nested dialogs.</summary>
[DisallowMultipleComponent]
public sealed class UIModalInput : MonoBehaviour
{
    private static readonly List<UIModalInput> stack = new List<UIModalInput>();
    private static int releasedFrame = -1;
    private static Canvas raisedCanvas;
    private static int originalSortingLayer;
    private static int originalSortingOrder;

    public static bool BlocksWorldInput => TopModal() != null || releasedFrame == Time.frameCount;
    public static event Action WorldInputBlocked;

    public static UIModalInput Attach(GameObject owner)
    {
        if (owner == null) return null;
        return owner.TryGetComponent<UIModalInput>(out var existing) ? existing : owner.AddComponent<UIModalInput>();
    }

    public static bool CanReceive(Component control)
    {
        if (control == null) return false;
        var modal = TopModal();
        if (modal == null) return releasedFrame != Time.frameCount;
        return control.transform == modal.transform || control.transform.IsChildOf(modal.transform);
    }

    private static UIModalInput TopModal()
    {
        bool pruned = false;
        for (int index = stack.Count - 1; index >= 0; index--)
        {
            var modal = stack[index];
            if (modal != null && modal.isActiveAndEnabled) continue;
            stack.RemoveAt(index);
            pruned = true;
        }
        var top = stack.Count == 0 ? null : stack[stack.Count - 1];
        if (pruned)
        {
            RefreshModalSortingOrders();
            PresentAboveWorld(top);
        }
        return top;
    }

    private Canvas modalCanvas;
    private GraphicRaycaster modalRaycaster;

    private void EnsureModalCanvas()
    {
        if (modalCanvas == null) modalCanvas = GetComponent<Canvas>();
        if (modalCanvas == null) modalCanvas = gameObject.AddComponent<Canvas>();
        modalCanvas.overrideSorting = true;
        modalCanvas.sortingLayerName = "UI";
        if (modalRaycaster == null) modalRaycaster = GetComponent<GraphicRaycaster>();
        if (modalRaycaster == null) modalRaycaster = gameObject.AddComponent<GraphicRaycaster>();
        modalRaycaster.enabled = true;
    }

    private static void RefreshModalSortingOrders()
    {
        // A confirmation panel may be a nested child of a pause menu. Give
        // each active modal a strictly increasing order so the newest dialog
        // always renders above its owning menu, not merely at the same order.
        int sortingOrder = 32600;
        for (int i = 0; i < stack.Count; i++)
        {
            var modal = stack[i];
            if (modal == null || !modal.isActiveAndEnabled) continue;
            modal.EnsureModalCanvas();
            modal.modalCanvas.sortingOrder = sortingOrder++;
        }
    }

    private static void PresentAboveWorld(UIModalInput top)
    {
        Canvas canvas = null;
        if (top != null)
        {
            top.EnsureModalCanvas();
            if (IOSDisplayAdapter.UsesLetterbox)
            {
                var owner = top.GetComponentInParent<Canvas>();
                if (owner != null && owner.rootCanvas.renderMode == RenderMode.ScreenSpaceCamera)
                    canvas = owner.rootCanvas;
            }
        }
        if (canvas == raisedCanvas) return;
        if (raisedCanvas != null)
        {
            raisedCanvas.sortingLayerID = originalSortingLayer;
            raisedCanvas.sortingOrder = originalSortingOrder;
        }
        raisedCanvas = canvas;
        if (canvas == null) return;
        originalSortingLayer = canvas.sortingLayerID;
        originalSortingOrder = canvas.sortingOrder;
        canvas.sortingLayerName = "UI";
        canvas.sortingOrder = 31000;
    }

    private void OnEnable()
    {
        stack.Remove(this);
        stack.Add(this);
        RefreshModalSortingOrders();
        PresentAboveWorld(this);
        WorldInputBlocked?.Invoke();
    }

    private void OnDisable()
    {
        if (stack.Remove(this)) releasedFrame = Time.frameCount;
        var top = TopModal();
        RefreshModalSortingOrders();
        PresentAboveWorld(top);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStack()
    {
        stack.Clear();
        PresentAboveWorld(null);
        releasedFrame = -1;
        WorldInputBlocked = null;
    }
}
