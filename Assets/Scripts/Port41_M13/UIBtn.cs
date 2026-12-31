using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.Pool;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using SortingGroup = UnityEngine.Rendering.SortingGroup;
using SkeletonRenderer = Spine.Unity.SkeletonRenderer;
using PlantType = MixData.PlantType;
using Towards = Corner.Towards;
using BulletType = CreateBullet.BulletType;
using Layer = PlaceRule.Layer;
using BoardTag = Board.BoardTag;
using RhythmLevelData = RhythmGame.RhythmLevelData;
using EvolutionConfig = PlantEvolution.PlantEvolutionConfigLoader.EvolutionConfig;
using RouteConfig = PlantEvolution.PlantEvolutionConfigLoader.RouteConfig;
using StageConfig = PlantEvolution.PlantEvolutionConfigLoader.StageConfig;
using NumberField = GameLevel.EventNodes.EventDataEditorWindow.NumberField;
using AlmanacDataLoader = AlmanacData.AlmanacDataLoader;
using GameLevel;
using GameLevel.Scene;
using GameLevel.IZ;
using GameLevel.EventNodes;
using GameLevel.OnLine;
using GameLevel.Abyss;
using GameLevel.RogueShooting;
using Core.RightMenu;
using RhythmGame;
using RhythmGameEditor;
using ZenGarden;
using OpenBLive.Runtime;
using AutoChess;
using UI;
using ButtonState = MainMenu.ButtonState;
using Product = HoverGardenPanel.Product;
using TaskType = TreasureTask.TaskType;
using ItemGainEffect = TravelRogueManager.ItemGainEffect;

public class UIBtn : MonoBehaviour
{
    public Sprite highLightSprite;
    public ButtonSoundType buttonSoundType;
    public RectTransform rectTransform;
    public UnityEvent clickEvent;
    private Sprite originSprite;
    private Image image;
    private Vector3 originPosition;
    private int _lastCanvasActivationFrame = -1;

    protected bool UsesCanvasPointer
    {
        get
        {
            var g = image != null ? image : GetComponent<Graphic>();
            return EventSystem.current != null && g != null && g.raycastTarget && g.canvas != null;
        }
    }

    internal void TriggerTapFromCanvas()
    {
        if (!isActiveAndEnabled || !UIModalInput.CanReceive(this) || _lastCanvasActivationFrame == Time.frameCount)
            return;
        _lastCanvasActivationFrame = Time.frameCount;
        OnCanvasTap();
    }

    protected virtual void OnCanvasTap()
    {
        GameAPP.PlaySound(buttonSoundType == ButtonSoundType.MainMenu ? 29 : 1);
        InvokeMouseUpAsButton();
    }

    private void InvokeMouseUpAsButton()
    {
        var mi = GetType().GetMethod("OnMouseUpAsButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (mi != null)
        {
            _suppressCanvasGuard = true;
            try { mi.Invoke(this, null); }
            finally { _suppressCanvasGuard = false; }
        }
    }

    protected bool _suppressCanvasGuard;

    public UIBtn()
    {
    }
    protected virtual void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();
        if (image != null) originSprite = image.sprite;
        if (rectTransform != null)
        {
            FitMobileNavigationControl();
            originPosition = rectTransform.anchoredPosition;
        }
    }

    // Page navigation and return controls are authored at desktop pixel sizes.
    // Enlarge only these edge controls on a phone; leave dense card grids untouched.
    private void FitMobileNavigationControl()
    {
        if (!(this is BackToIndex) && !(this is PageBtn)) return;
        if (!Application.isMobilePlatform || !IOSDisplayAdapter.UsesStretch) return;

        Vector2Int viewport = IOSDisplayAdapter.ViewportSize;
        if (viewport.x <= viewport.y) return;

        Vector2 anchor = (rectTransform.anchorMin + rectTransform.anchorMax) * 0.5f;
        bool left = anchor.x <= 0.08f;
        bool right = anchor.x >= 0.92f;
        bool bottom = anchor.y <= 0.08f;
        bool top = anchor.y >= 0.92f;
        // These are navigation controls even when their authored anchors are centered.
        // Keep the size adaptation, and only apply an inward offset when edge-anchored.

        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            Mathf.Max(rectTransform.rect.width, 128f));
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(rectTransform.rect.height, 112f));

        Vector2 position = rectTransform.anchoredPosition;
        if (left) position.x += 24f;
        if (right) position.x -= 24f;
        if (bottom) position.y += 18f;
        if (top) position.y -= 18f;
        rectTransform.anchoredPosition = position;

        UISafeAreaAdapter.EnsureTouchTarget(image != null ? image : GetComponent<Graphic>());
    }
    private void OnMouseDown()
    {
        GameAPP.PlaySound(buttonSoundType == ButtonSoundType.MainMenu ? 29 : 1);
        if (rectTransform != null)
            rectTransform.anchoredPosition = originPosition + new Vector3(1.5f, -1.5f, 0f);
    }
    protected virtual void OnMouseEnter()
    {
        if (image != null && highLightSprite != null) image.sprite = highLightSprite;
        CursorChange.SetClickCursor();
    }
    protected virtual void OnMouseExit()
    {
        if (image != null && originSprite != null) image.sprite = originSprite;
        if (rectTransform != null) rectTransform.anchoredPosition = originPosition;
        CursorChange.SetDefaultCursor();
    }
    protected virtual void OnMouseUpAsButton()
    {
        if (!_suppressCanvasGuard && UsesCanvasPointer) return;
        if (!UIModalInput.CanReceive(this)) return;
        if (rectTransform != null) rectTransform.anchoredPosition = originPosition;
        if (image != null && originSprite != null) image.sprite = originSprite;
        CursorChange.SetDefaultCursor();
        clickEvent?.Invoke();
    }
}
