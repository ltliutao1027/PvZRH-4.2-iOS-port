using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;

/// <summary>Fits the playable area into the safe viewport and owns panning for opted-in boards.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1010)]
public sealed class BoardViewportController : MonoBehaviour
{
    public readonly struct Layout
    {
        public readonly float HalfHeight;
        public readonly float CenterY;
        public readonly Vector2 HorizontalLimits;
        public readonly float WorldWidth;

        public Layout(float halfHeight, float centerY, Vector2 horizontalLimits, float worldWidth)
        {
            HalfHeight = halfHeight;
            CenterY = centerY;
            HorizontalLimits = horizontalLimits;
            WorldWidth = worldWidth;
        }
    }

    private const float StandardBattleCenterX = 1f;
    private const float SpecialBoardMinimumHalfHeight = 5.4f;

    private Camera view;
    private Board board;
    private bool horizontalPan;
    private bool legacyTracking;
    private SceneType trackedSceneType;
    private Rect presentationBounds;
    private Rect cameraCoverageBounds;
    private Rect backgroundArtworkBounds;
    private bool previousProjection;
    private float previousSize;
    private Vector3 previousPosition;
    private float targetX;
    private Rect lastPixelRect;
    private Rect lastSafeArea;
    private bool layoutValid;
    private bool lastLetterbox;
    private Layout currentLayout;
    private int captureCount;
    private int firstFinger, secondFinger;
    private bool blockedUntilRelease;
    private bool dragging;
    private Vector2 dragOrigin;
    private float dragAnchorX;

    public bool IsTrackingLayout => isActiveAndEnabled && board != null
        && (board.SceneLayout != null || legacyTracking) && Board.Instance == board;

    public bool IsPanDragging => dragging;

    private bool HasPanRange => layoutValid
        && currentLayout.HorizontalLimits.y > currentLayout.HorizontalLimits.x;

    public static bool CanPan(Camera camera) => camera != null
        && camera.TryGetComponent<BoardViewportController>(out var controller) && controller.IsTrackingLayout
        && controller.HasPanRange;

    public static bool TryGetBattleCameraPosition(Camera camera, out Vector3 position)
    {
        position = camera != null ? camera.transform.position : default;
        if (camera == null) return false;
        bool tracking = camera.TryGetComponent<BoardViewportController>(out var controller)
            && controller.IsTrackingLayout && controller.layoutValid;
        bool specialCameraIntro = tracking && controller.board != null
            && (controller.board.IsMaLiangBoard || controller.board.boardTag.isFruitNinjia);
        if (tracking && (!specialCameraIntro || IOSDisplayAdapter.UsesLetterbox))
        {
            // SceneFactory boards already have renderer-aware coverage bounds.
            // Use their computed frame for the intro and card-selection camera,
            // rather than falling back to the legacy fixed -1-to-5 sweep.
            position.x = ClampIntroPanStartX(controller.targetX, 0f,
                controller.cameraCoverageBounds, controller.currentLayout.WorldWidth);
            position.y = controller.currentLayout.CenterY;
            return true;
        }

        var owner = Board.Instance;
        if (IOSDisplayAdapter.UsesLetterbox
            || (owner != null && !owner.isIZ && !owner.IsMaLiangBoard
                && !owner.boardTag.isFruitNinjia && UsesStandardBattleFrame(owner)))
        {
            // Legacy standard lawns have no SceneLayout coverage metadata. Keep
            // them on the authored battle frame in stretch mode; their old fixed
            // horizontal sweep can move beyond the roof/pool background artwork.
            position.x = StandardBattleCenterX;
            position.y = 0f;
            return true;
        }
        return false;
    }

    internal static bool UsesStandardBattleFrame(Board owner) => owner != null
        && (owner.SceneLayout?.UsesStandardLawn ?? (owner.roadNum <= 6 && !owner.isTowerDefense))
        && !owner.TryGetComponent<AutoChess.RoundManager>(out _);

    private bool ShouldAlignStandardLawnArtwork(Board owner)
    {
        if (owner == null) return false;
        if (owner.SceneLayout != null)
            return owner.SceneLayout.UsesStandardLawn && !owner.SceneLayout.IsRoof
                && !owner.SceneLayout.HasSnow;
        if (!legacyTracking || !UsesStandardBattleFrame(owner)) return false;
        // NightPool is the legacy fog lawn. FogBlock is also used by older
        // generated fog variants whose scene enum is shared with a base lawn.
        bool fogLawn = trackedSceneType == SceneType.NightPool
            || owner.GetComponentInChildren<FogBlock>(true) != null;
        return fogLawn || trackedSceneType == SceneType.Day || trackedSceneType == SceneType.Pool
            || trackedSceneType == SceneType.Night || trackedSceneType == SceneType.Night_6;
    }

    internal static void RefreshModeFraming(Board owner)
    {
        var camera = Camera.main;
        if (camera != null && camera.TryGetComponent<BoardViewportController>(out var controller)
            && controller.IsTrackingLayout && controller.board == owner)
        {
            // Keep the camera's zoom frame tied to the authored playable layout.
            // Artwork bounds are used only for horizontal pan limits: decorative or
            // oversized backdrop renderers must not zoom the entire scene out and
            // expose unused pixels above or below the actual board.
            controller.presentationBounds = controller.legacyTracking
                ? ComputeLegacyPlayableBounds(owner) : owner.SceneLayout.Bounds;
            controller.cameraCoverageBounds = controller.legacyTracking
                ? IncludeLegacyArtwork(owner) : IncludeCameraCoverageArtwork(owner);
            controller.backgroundArtworkBounds = GetBackgroundArtworkBounds(owner);
            controller.ApplyLayout(true);
        }
    }

    public static BoardViewportController Attach(Board owner, Camera camera, bool horizontalPan)
    {
        if (owner == null || camera == null || owner.SceneLayout == null) return null;
        if (!camera.TryGetComponent<BoardViewportController>(out var controller))
            controller = camera.gameObject.AddComponent<BoardViewportController>();
        controller.Release();
        controller.board = owner;
        controller.view = camera;
        controller.horizontalPan = horizontalPan;
        // Fit the vertical and zoom frame to the authored playable layout. Keep
        // rendered artwork as a separate horizontal coverage envelope for panning;
        // large decorative/backdrop renderers must not increase orthographic size.
        controller.presentationBounds = owner.SceneLayout.Bounds;
        controller.cameraCoverageBounds = IncludeCameraCoverageArtwork(owner);
        controller.backgroundArtworkBounds = GetBackgroundArtworkBounds(owner);
        controller.previousProjection = camera.orthographic;
        controller.previousSize = camera.orthographicSize;
        controller.previousPosition = camera.transform.position;
        camera.orthographic = true;
        controller.targetX = owner.SceneLayout.Bounds.center.x;
        controller.enabled = true;
        controller.ApplyLayout(true);
        return controller;
    }

    public static BoardViewportController AttachLegacy(Board owner, Camera camera)
    {
        if (owner == null || camera == null || owner.SceneLayout != null || !HasLegacyArtwork(owner)) return null;
        if (!camera.TryGetComponent<BoardViewportController>(out var controller))
            controller = camera.gameObject.AddComponent<BoardViewportController>();
        controller.Release();
        controller.board = owner;
        controller.view = camera;
        controller.horizontalPan = false;
        controller.legacyTracking = true;
        controller.trackedSceneType = (SceneType)UIMgr.GetSceneType(GameAPP.theBoardType, GameAPP.theBoardLevel);
        // Legacy background renderers are coverage metadata, not the playable
        // frame. Use the actual legacy grid rows/columns to place the camera so
        // oversized roof/snow artwork cannot shift the top spawn lane behind HUD.
        controller.presentationBounds = ComputeLegacyPlayableBounds(owner);
        controller.cameraCoverageBounds = IncludeLegacyArtwork(owner);
        controller.backgroundArtworkBounds = GetBackgroundArtworkBounds(owner);
        controller.previousProjection = camera.orthographic;
        controller.previousSize = camera.orthographicSize;
        controller.previousPosition = camera.transform.position;
        camera.orthographic = true;
        controller.targetX = controller.presentationBounds.center.x;
        controller.enabled = true;
        controller.ApplyLayout(true);
        return controller;
    }

    private static bool HasLegacyArtwork(Board owner)
    {
        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
            if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy
                && IsBackgroundCoverageRenderer(owner, renderer) && renderer.bounds.size.x > 0f && renderer.bounds.size.y > 0f)
                return true;
        return false;
    }

    internal static Rect ComputeLegacyPlayableBounds(Board owner)
    {
        if (owner == null) return new Rect(-4.5f, -2.5f, 9f, 5f);

        int columns = owner.boxType != null ? owner.boxType.GetLength(0) : 10;
        int rows = Mathf.Clamp(owner.roadNum, 1,
            owner.boxType != null ? owner.boxType.GetLength(1) : 6);
        float firstX = Lawnf.GetBoxXFromColumn(0);
        float lastX = Lawnf.GetBoxXFromColumn(Mathf.Max(0, columns - 1));
        float firstY = Lawnf.GetBoxYFromRow(0);
        float lastY = Lawnf.GetBoxYFromRow(rows - 1);
        return ComputeLegacyPlayableBounds(firstX, lastX, firstY, lastY, 1.35f, 1.4f);
    }

    internal static Rect ComputeLegacyPlayableBounds(float firstX, float lastX,
        float firstY, float lastY, float cellWidth, float rowHeight)
    {
        float halfWidth = Mathf.Max(0f, cellWidth) * 0.5f;
        float halfHeight = Mathf.Max(0f, rowHeight) * 0.5f;
        return Rect.MinMaxRect(
            Mathf.Min(firstX, lastX) - halfWidth,
            Mathf.Min(firstY, lastY) - halfHeight,
            Mathf.Max(firstX, lastX) + halfWidth,
            Mathf.Max(firstY, lastY) + halfHeight);
    }

    private static Rect GetBackgroundArtworkBounds(Board owner)
    {
        bool found = false;
        Rect bounds = default;
        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                || !IsBackgroundCoverageRenderer(owner, renderer))
                continue;
            Bounds art = renderer.bounds;
            if (art.size.x <= 0f || art.size.y <= 0f) continue;
            bounds = found
                ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, art.min.x), Mathf.Min(bounds.yMin, art.min.y),
                    Mathf.Max(bounds.xMax, art.max.x), Mathf.Max(bounds.yMax, art.max.y))
                : Rect.MinMaxRect(art.min.x, art.min.y, art.max.x, art.max.y);
            found = true;
        }
        return found ? bounds : default;
    }

    internal static float ComputeStandardLawnCenterY(float boardCenterY, float halfHeight, Rect artworkBounds)
    {
        // Correct only a small framing mismatch when real background artwork can cover
        // the complete camera viewport. Keep zoom and grid coordinates unchanged.
        if (halfHeight <= 0f || artworkBounds.height < halfHeight * 2f) return boardCenterY;
        float minimumCenter = artworkBounds.yMin + halfHeight;
        float maximumCenter = artworkBounds.yMax - halfHeight;
        float coveredCenter = Mathf.Clamp(boardCenterY, minimumCenter, maximumCenter);
        return boardCenterY + Mathf.Clamp(coveredCenter - boardCenterY, -0.2f, 0.2f);
    }

    private static Rect IncludeLegacyArtwork(Board owner)
    {
        bool found = false;
        Rect bounds = default;
        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                || !IsBackgroundCoverageRenderer(owner, renderer))
                continue;
            Bounds art = renderer.bounds;
            if (art.size.x <= 0f || art.size.y <= 0f) continue;
            bounds = found ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, art.min.x), Mathf.Min(bounds.yMin, art.min.y),
                Mathf.Max(bounds.xMax, art.max.x), Mathf.Max(bounds.yMax, art.max.y))
                : Rect.MinMaxRect(art.min.x, art.min.y, art.max.x, art.max.y);
            found = true;
        }
        return found ? bounds : new Rect(-4.5f, -2.5f, 9f, 5f);
    }

    private static bool IsBackgroundCoverageRenderer(Board owner, Renderer renderer)
    {
        if (!(renderer is SpriteRenderer) && !(renderer is MeshRenderer)) return false;

        // SceneFactory attaches Board to the authored background prefab root. Several
        // valid scenes (for example NightPool, SuperDay, NightSnow and Travel_roof)
        // put their primary backdrop Renderer directly on that root, whose name is
        // the scene name rather than one of the child-layer names below. Include that
        // root artwork explicitly, while continuing to exclude off-screen props,
        // fog strips, trees, flames, shadows and gameplay actors.
        if (renderer.gameObject == owner.gameObject) return true;

        string name = renderer.gameObject.name;
        return string.Equals(name, "bg", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "background", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "back", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "ground", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "land", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "water", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "floor", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "terrain", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "background_chess_1", System.StringComparison.OrdinalIgnoreCase);
    }

    private static Rect IncludeSceneArtwork(Board owner)
    {
        Rect area = owner.SceneLayout.Bounds;
        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                || !IsBackgroundCoverageRenderer(owner, renderer))
                continue;
            area = Include(area, renderer.bounds);
        }

        if (owner.SceneLayout.Type == SceneType.PVPScaryPot)
        {
            foreach (var label in owner.GetComponentsInChildren<TextMeshPro>())
            {
                if (label.text != "玩家A" && label.text != "玩家B") continue;
                label.ForceMeshUpdate();
                if (label.TryGetComponent<Renderer>(out var renderer))
                    area = Include(area, renderer.bounds);
            }
        }
        return area;
    }

    private static Rect IncludeCameraCoverageArtwork(Board owner)
    {
        // Framing and pan limits must use the same authored background envelope.
        // Including every Renderer here admitted off-screen props and repeated fog
        // tiles into the camera bounds, producing extreme zoom-out on some modes.
        return IncludeSceneArtwork(owner);
    }

    private static Rect Include(Rect area, Bounds art)
    {
        // Ignore a yet-uninitialized optional renderer.
        if (art.size.x <= 0f || art.size.y <= 0f) return area;
        return Rect.MinMaxRect(Mathf.Min(area.xMin, art.min.x), Mathf.Min(area.yMin, art.min.y),
            Mathf.Max(area.xMax, art.max.x), Mathf.Max(area.yMax, art.max.y));
    }

    public static Layout ComputeLayout(Rect boardBounds, Rect pixelBounds, Rect screenSafeArea, bool horizontalPan) =>
        ComputeLayout(boardBounds, pixelBounds, screenSafeArea, horizontalPan, 5f);

    public static Layout ComputeFullScreenLayout(Rect presentationBounds, Rect pixelBounds, Rect screenSafeArea,
        bool horizontalPan, SceneType sceneType, float minimumHalfHeight = 5f)
    {
        // The gameplay camera renders the complete pixelRect in stretch mode.
        // Fitting against the smaller OS safe area (and shrinking it again for
        // HUD clearance) zooms the camera out beyond the rendered artwork,
        // exposing black bands at the physical screen edges. HUD controls have
        // their own safe-area adaptation, so camera coverage must use the full
        // viewport and keep the board artwork centered in that viewport.
        return ComputeLayout(presentationBounds, pixelBounds, pixelBounds, horizontalPan, minimumHalfHeight);
    }

    private static Layout ComputeLayout(Rect boardBounds, Rect pixelBounds, Rect screenSafeArea, bool horizontalPan,
        float minimumHalfHeight, float safeHeightScale = 1f)
    {
        screenSafeArea.height *= safeHeightScale;
        float width = Mathf.Max(pixelBounds.width, 1f);
        float height = Mathf.Max(pixelBounds.height, 1f);
        float worldAspect = IOSDisplayAdapter.UsesStretch
            ? IOSDisplayAdapter.TargetAspect : width / height;
        Rect safe = Rect.MinMaxRect(Mathf.Max(pixelBounds.xMin, screenSafeArea.xMin),
            Mathf.Max(pixelBounds.yMin, screenSafeArea.yMin),
            Mathf.Min(pixelBounds.xMax, screenSafeArea.xMax), Mathf.Min(pixelBounds.yMax, screenSafeArea.yMax));
        if (safe.width <= 0f || safe.height <= 0f) safe = pixelBounds;

        float visibleHeightFraction = Mathf.Max(safe.height, 1f) / height;
        float safeWidthFraction = Mathf.Max(safe.width, 1f) / width;
        float halfHeight = Mathf.Max(minimumHalfHeight, boardBounds.height / (2f * visibleHeightFraction));
        if (!horizontalPan)
            halfHeight = Mathf.Max(halfHeight, boardBounds.width / (2f * worldAspect * safeWidthFraction));

        float worldHeight = 2f * halfHeight;
        // World-space coverage must follow the camera's authored projection aspect,
        // not the physical pixel aspect. The final projection stretches those world
        // coordinates across the complete pixelRect.
        float worldWidth = worldHeight * worldAspect;
        float xOffset = ((safe.center.x - pixelBounds.xMin) / width - 0.5f) * worldWidth;
        float yOffset = ((safe.center.y - pixelBounds.yMin) / height - 0.5f) * worldHeight;
        float centerX = boardBounds.center.x - xOffset;
        // The camera renders the entire pixelRect, not only the safe-area rectangle.
        // Using safe.width here permits the pan limits to expose black strips beyond
        // the artwork at the physical screen edges on notched iPhones.
        float halfViewportWidth = worldWidth * 0.5f;
        float travel = horizontalPan
            ? Mathf.Max(0f, boardBounds.width * 0.5f - halfViewportWidth - Mathf.Abs(xOffset))
            : 0f;
        return new Layout(halfHeight, boardBounds.center.y - yOffset,
            new Vector2(centerX - travel, centerX + travel), worldWidth);
    }

    public static float ClampCenterX(float x, Layout layout, bool dragging)
    {
        float bounded = Mathf.Clamp(x, layout.HorizontalLimits.x, layout.HorizontalLimits.y);
        if (!dragging || layout.HorizontalLimits.x == layout.HorizontalLimits.y) return bounded;
        // A small, bounded overscroll while dragging is returned to the limit on release.
        return bounded + Mathf.Clamp((x - bounded) * 0.22f, -0.55f, 0.55f);
    }

    public static Layout WithPanBounds(Layout layout, Rect artworkBounds)
    {
        float halfViewportWidth = layout.WorldWidth * 0.5f;
        float minimum = artworkBounds.xMin + halfViewportWidth;
        float maximum = artworkBounds.xMax - halfViewportWidth;
        if (minimum > maximum) minimum = maximum = artworkBounds.center.x;
        return new Layout(layout.HalfHeight, layout.CenterY, new Vector2(minimum, maximum), layout.WorldWidth);
    }

    public static float ClampIntroPanStartX(float targetX, float offset, Rect artworkBounds, float worldWidth)
    {
        float halfViewportWidth = Mathf.Max(0f, worldWidth) * 0.5f;
        float minimum = artworkBounds.xMin + halfViewportWidth;
        float maximum = artworkBounds.xMax - halfViewportWidth;
        if (minimum > maximum) return targetX;
        return Mathf.Clamp(targetX - Mathf.Abs(offset), minimum, maximum);
    }

    public static float GetIntroPanStartX(Camera camera, float targetX, float offset)
    {
        if (camera != null && camera.TryGetComponent<BoardViewportController>(out var controller)
            && controller.IsTrackingLayout && controller.layoutValid)
            return ClampIntroPanStartX(targetX, offset, controller.cameraCoverageBounds, controller.currentLayout.WorldWidth);

        // In stretch mode, legacy standard lawns do not have a reliable shared
        // renderer-bound model. A fixed pan can expose black edges, so keep the
        // intro and the following card-selection view on the same safe frame.
        var owner = Board.Instance;
        if (!IOSDisplayAdapter.UsesLetterbox && owner != null && !owner.isIZ && !owner.IsMaLiangBoard
            && !owner.boardTag.isFruitNinjia && UsesStandardBattleFrame(owner))
            return targetX;

        return targetX - Mathf.Abs(offset);
    }

    public bool TryScreenToCell(Vector2 screen, out int column, out int row)
    {
        column = row = -1;
        if (!IsTrackingLayout || board.SceneLayout == null || !layoutValid || view == null || !view.pixelRect.Contains(screen)) return false;
        Ray ray = view.ScreenPointToRay(screen);
        if (!new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float distance)) return false;
        return board.SceneLayout.TryWorldToCell(ray.GetPoint(distance), out column, out row);
    }

    public bool TryCellToScreen(int column, int row, out Vector2 screen)
    {
        screen = default;
        if (!IsTrackingLayout || board.SceneLayout == null || !layoutValid || view == null || column < 0 || row < 0
            || column >= board.SceneLayout.Columns || row >= board.SceneLayout.Rows) return false;
        Vector2 worldPoint = board.SceneLayout.VisualCellCenter(column, row);
        screen = view.WorldToScreenPoint(new Vector3(worldPoint.x, worldPoint.y, 0f));
        return true;
    }

    private void LateUpdate()
    {
        if (!IsTrackingLayout)
        {
            Release();
            enabled = false;
            return;
        }
        if (!layoutValid || lastPixelRect != view.pixelRect || lastSafeArea != IOSDisplayAdapter.SafeArea
            || lastLetterbox != IOSDisplayAdapter.UsesLetterbox)
            ApplyLayout(true);

        if (horizontalPan && (HasPanRange || captureCount > 0 || blockedUntilRelease))
            ReadPan(currentLayout);
    }

    private void ApplyLayout(bool immediate)
    {
        if (view == null || view.pixelWidth <= 0 || view.pixelHeight <= 0)
        {
            if (captureCount > 0) BlockPanUntilRelease();
            layoutValid = false;
            return;
        }
        Rect safeArea = IOSDisplayAdapter.SafeArea;
        Rect safe = safeArea;
        bool letterbox = IOSDisplayAdapter.UsesLetterbox;
        Rect pixels = view.pixelRect;
        var bounds = presentationBounds;
        if (letterbox && board.SceneLayout != null)
        {
            // Include the mower and zombie entrances beyond the playable grid.
            bounds.xMin = Mathf.Min(bounds.xMin, board.SceneLayout.Bounds.xMin - 1.65f);
            bounds.xMax = Mathf.Max(bounds.xMax, board.SceneLayout.Bounds.xMax + 2.45f);
        }
        // Full-screen safe-height reservation is applied by ComputeFullScreenLayout below.
        bool rhythmStage = board != null && board.GetComponentInChildren<RhythmGame.RhythmGameManager>(false) != null;
        // Billiard's table collision area extends past the lawn artwork.
        SceneType sceneType = legacyTracking ? trackedSceneType : board.SceneLayout.Type;
        bool fitsLawnArtwork = legacyTracking || UsesStandardBattleFrame(board) || sceneType == SceneType.BilliardBallDay;
        var nextLayout = rhythmStage
            ? new Layout(7f, -1f, new Vector2(6f, 6f), 14f * (IOSDisplayAdapter.UsesStretch
                ? IOSDisplayAdapter.TargetAspect : pixels.width / Mathf.Max(1f, pixels.height)))
            : letterbox && fitsLawnArtwork
            ? new Layout(IOSDisplayAdapter.BattleOrthoSize, 0f, Vector2.one * StandardBattleCenterX,
                2f * IOSDisplayAdapter.BattleOrthoSize * IOSDisplayAdapter.TargetAspect)
            : letterbox
            ? ComputeLayout(bounds, pixels, safe, horizontalPan, SpecialBoardMinimumHalfHeight)
            : ComputeFullScreenLayout(bounds, pixels, IOSDisplayAdapter.SafeArea,
                horizontalPan || legacyTracking, sceneType,
                5f);
        if (!letterbox && !rhythmStage && ShouldAlignStandardLawnArtwork(board))
        {
            float coveredCenterY = ComputeStandardLawnCenterY(
                nextLayout.CenterY, nextLayout.HalfHeight, backgroundArtworkBounds);
            if (!Mathf.Approximately(coveredCenterY, nextLayout.CenterY))
                nextLayout = new Layout(nextLayout.HalfHeight, coveredCenterY,
                    nextLayout.HorizontalLimits, nextLayout.WorldWidth);
        }
        if ((horizontalPan || legacyTracking) && !rhythmStage)
            nextLayout = WithPanBounds(nextLayout, cameraCoverageBounds);
        if (captureCount > 0 && (lastPixelRect != pixels || lastSafeArea != safeArea || lastLetterbox != letterbox
            || currentLayout.WorldWidth != nextLayout.WorldWidth
            || currentLayout.HorizontalLimits != nextLayout.HorizontalLimits))
            BlockPanUntilRelease();
        currentLayout = nextLayout;
        lastPixelRect = pixels;
        lastSafeArea = safeArea;
        lastLetterbox = letterbox;
        layoutValid = true;
        view.orthographicSize = currentLayout.HalfHeight;
        targetX = ClampCenterX(targetX, currentLayout, false);
        Vector3 position = view.transform.position;
        position.x = targetX;
        position.y = currentLayout.CenterY;
        view.transform.position = position;
    }

    private void ReadPan(Layout layout)
    {
        int status = GameAPP.theGameStatus;
        if (status != (int)GameAPP.GameStatus.InGame)
        {
            EndCapture();
            return;
        }

        var input = EventSystem.current != null ? EventSystem.current.currentInputModule?.input : null;
        int count = input != null ? input.touchCount : Input.touchCount;
        if (!HasPanRange)
        {
            if (count > 0 || (!Application.isMobilePlatform && Input.GetMouseButton(2)))
                BlockPanUntilRelease();
            else
                EndCapture();
            return;
        }
        Vector2 point;
        if (count > 0 || Application.isMobilePlatform)
        {
            if (count == 0)
            {
                EndCapture();
                return;
            }
            if (count != 2)
            {
                // Let a second finger join an untouched lawn, but don't turn an
                // interrupted drag or a card gesture into a pan on the next frame.
                if (captureCount > 0 || count > 2 || (Mouse.Instance != null && Mouse.Instance.ViewportGestureBusy))
                    blockedUntilRelease = true;
                dragging = false;
                return;
            }
            var first = input != null ? input.GetTouch(0) : Input.GetTouch(0);
            var second = input != null ? input.GetTouch(1) : Input.GetTouch(1);
            if (first.phase == TouchPhase.Ended || first.phase == TouchPhase.Canceled
                || second.phase == TouchPhase.Ended || second.phase == TouchPhase.Canceled
                || !view.pixelRect.Contains(first.position) || !view.pixelRect.Contains(second.position))
            {
                blockedUntilRelease = true;
                dragging = false;
                return;
            }
            point = (first.position + second.position) * 0.5f;
            if (count != captureCount)
            {
                firstFinger = first.fingerId;
                secondFinger = second.fingerId;
                if (TouchSkillRouter.IsPointerOverUI(firstFinger, first.position, out _)
                    || TouchSkillRouter.IsPointerOverUI(secondFinger, second.position, out _))
                    blockedUntilRelease = true;
            }
            else if (!((first.fingerId == firstFinger && second.fingerId == secondFinger)
                || (first.fingerId == secondFinger && second.fingerId == firstFinger)))
                blockedUntilRelease = true;
        }
        else
        {
            count = Input.GetMouseButton(2) ? 1 : 0;
            if (count == 0)
            {
                EndCapture();
                return;
            }
            point = Input.mousePosition;
            if (!view.pixelRect.Contains(point))
            {
                BlockPanUntilRelease();
                return;
            }
            if (count != captureCount && TouchSkillRouter.IsPointerOverUI(-1, point, out _))
                blockedUntilRelease = true;
        }

        if (TouchSkillRouter.ModalOpen || (Mouse.Instance != null && Mouse.Instance.ViewportGestureBusy))
            blockedUntilRelease = true;
        if (blockedUntilRelease)
        {
            dragging = false;
            return;
        }

        if (captureCount != count)
        {
            captureCount = count;
            dragOrigin = point;
            dragAnchorX = view.transform.position.x;
            dragging = false;
        }
        float dx = point.x - dragOrigin.x;
        if (!dragging && Mathf.Abs(dx) < 16f) return;
        dragging = true;
        targetX = ClampCenterX(dragAnchorX - dx * layout.WorldWidth / view.pixelWidth, layout, false);
        Vector3 cameraPosition = view.transform.position;
        if (cameraPosition.x != targetX)
        {
            cameraPosition.x = targetX;
            view.transform.position = cameraPosition;
        }
    }

    internal void BlockPanUntilRelease()
    {
        dragging = false;
        blockedUntilRelease = true;
    }

    private void EndCapture()
    {
        dragging = false;
        captureCount = 0;
        blockedUntilRelease = false;
    }

    private void OnDisable() => Release();

    private void Release()
    {
        if (view != null)
        {
            view.orthographic = previousProjection;
            view.orthographicSize = previousSize;
            Vector3 position = view.transform.position;
            position.x = previousPosition.x;
            position.y = previousPosition.y;
            view.transform.position = position;
        }
        view = null;
        board = null;
        legacyTracking = false;
        trackedSceneType = default;
        presentationBounds = default;
        cameraCoverageBounds = default;
        layoutValid = false;
        EndCapture();
    }
}
