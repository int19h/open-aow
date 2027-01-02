// Translated from HSEngine.pas and AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Mapping;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Movement;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
namespace Aow.Game.World.Map;

// the map. FMouse, FMapContainer, FEngine, FSelection, FStaticVisibleHS, FDynamicVisibleHS (the
// sprites in the view port), FStaticFixedVisibleHS, FDynamicFixedVisibleHS (sprites shown
// wherever the view is), FStaticSceneInvalid, FDynamicSceneInvalid, FVersion,
// HssFileName, _status, _frame, TerrainChanged, OnCenterView, OnChangeView,
// OnViewLevel, OnProgress, _terrainChangedLockCounter, FrameStarted,
// ViewPortChanged, MapDestroying, HexSpriteChanged, _fileName, _viewPixelX, _viewPixelY,
// FViewL, FViewWidth, FViewHeight (the view port in pixels), FViewXhx, FViewYhx, FViewWidthHX,
// FViewHeightHX (the hexagons it covers). Persisted (ReadWrite): 2 FHSSFileName (rwString, not
// in text streams), 3 FVersion (rwByte of a Shortint copy), 4 FViewXhp, 5 FViewYhp, 6 FViewL
// (rwInteger). FVersion is a guessed name: nothing but ReadWrite touches it. The original's FTimer
// (the Delphi timer node, child slot 5) is gone (issue 185 PE-3-i): no file stores it, nothing
// raised a timer event, and the stored children keep their original slots through ChildSlots
public partial class GameMap : OwningNode, IEngineAttachment
{
    public new const int ClassId = 66_048;

    public GameMap(CustomNode? owner) : this(null, owner) { }

    private protected GameMap(ConstructionContext? context, CustomNode? owner) : base(context, owner)
    {
        Mouse = CreateMouse();
        Mouse.HexSpriteMap = this;
        Selection = new HexSpriteSelection(this);
        Selection.SetControlStyle(EngineServices.Shared);
        StaticVisibleHexSprite = new VisibilityList(this);
        StaticVisibleHexSprite.SetControlStyle(EngineServices.Shared);
        DynamicVisibleHexSprite = new VisibilityList(this);
        DynamicVisibleHexSprite.SetControlStyle(EngineServices.Shared);
        StaticFixedVisibleHexSprite = new VisibilityList(this);
        StaticFixedVisibleHexSprite.SetControlStyle(EngineServices.Shared);
        DynamicFixedVisibleHexSprite = new VisibilityList(this);
        DynamicFixedVisibleHexSprite.SetControlStyle(EngineServices.Shared);
        NewFrameEventsStore = new();
        DestroyEventsStore = new();
        _backHexSelector = new CustomFixedVisibleHexSprite(null, show: ShowBackHexSelector) { Holder = CreationHolder() };
        _frontHexSelector = new CustomFixedVisibleHexSprite(null, show: ShowFrontHexSelector) { Holder = CreationHolder() };
        _hexSelectorVisible = false;
        ExplorationEnabled = true;
        FogEnabled = true;
        SeatedPlayer = PlayerId.Player1;
        FPS = 30;
    }

    public string HssFileName { get; private set; } = "";

    internal event EventHandler<TerrainChangedEventArgs>? TerrainChanged;

    private Action<int, int, int>? _centerView;

    internal void SetCenterViewHandler(Action<int, int, int>? handler) => _centerView = handler;

    private Action<int, int, int>? _changeView;

    internal void SetChangeViewHandler(Action<int, int, int> handler) => _changeView = handler;

    private Action<int>? _viewLevel;

    internal void SetViewLevelHandler(Action<int>? handler) => _viewLevel = handler;

    private ProgressEvent? _progress;

    protected void RaiseProgress(EngineObject sender, string message, int progression) => _progress?.Invoke(sender, message, progression);

    protected bool HasProgressHandlers => _progress is not null;

    internal void SetProgressHandler(ProgressEvent? handler) => _progress = handler;

    private int _terrainChangedLockCounter;

    // Issue 326 keeps the ordered store: the battle effects' frame handlers draw from the shared
    // random sequence, so the order decides which effect takes which number, and a handler can
    // end another sprite's animation during the raise, which the live walk then skips.
    internal EventStore NewFrameEventsStore { get; }

    internal event EventHandler FrameStarted
    {
        add => NewFrameEventsStore.Add(value);
        remove => NewFrameEventsStore.Remove(value);
    }

    internal event EventHandler? ViewPortChanged;

    // Issue 326 keeps the ordered store: a top-level animation disposes itself in DestroyEvent and
    // releases the animations it owns, which unsubscribe during the raise and the live walk skips.
    internal EventStore DestroyEventsStore { get; }

    internal event EventHandler MapDestroying
    {
        add => DestroyEventsStore.Add(value);
        remove => DestroyEventsStore.Remove(value);
    }

    internal event EventHandler<HexSpriteEventArgs>? HexSpriteChanged;

    internal void OnHexSpriteChanged(HexSprite hexSprite)
    {
        EventHandler<HexSpriteEventArgs>? handlers = HexSpriteChanged;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(HexSpriteChanged));
        handlers?.Invoke(this, e: new HexSpriteEventArgs(hexSprite));
    }

    // AoWHSMap.PAS:383 around HSMAP.PAS:37. A map whose constructor threw is disposed half built, so the null tests
    // are live.
    // MapDestroying runs before the base dispose detaches this map. Every step still runs, and the
    // first exception leaves the method. The owner detach is the last step, so the map leaves the
    // child list before that exception reaches the caller.
    public override void Dispose()
    {
        TeardownSequence teardown = new();
        teardown.Step("clear showing message", step: () => ShowingMessage = null);
        teardown.Step("clear map changed", step: () => MapChanged = null);
        teardown.Step("hide hex selector", step: HideHexSelector);
        teardown.Step("dispose back hex selector", step: () => _backHexSelector?.Dispose());
        teardown.Step("dispose front hex selector", step: () => _frontHexSelector?.Dispose());
        teardown.Step("clear scanner icons", step: () => ScannerIconsChanged = null);
        teardown.Step("lock terrain", step: LockTerrainChangedEvent);
        teardown.Step("mark destroying", step: () => Status |= HexSpriteMapStatuses.Destroying);
        teardown.Step("clear selected handlers", step: () => Selection?.ClearSelectedHandlers());
        teardown.Step("clear deselect store", step: () => Selection?.OnDeselectStore.Clear());
        teardown.Step("set selection style", step: () => Selection?.SetControlStyle(EngineServices.Shared));
        teardown.Step("unselect all", step: () => Selection?.UnselectAll());
        teardown.Step("raise destroy events", step: () => DestroyEventsStore?.Raise(this, e: EventArgs.Empty));
        teardown.Step("clear hex sprite changed", step: () => HexSpriteChanged = null);
        teardown.Step("clear static visible", step: () => StaticVisibleHexSprite?.QuickClear());
        teardown.Step("clear dynamic visible", step: () => DynamicVisibleHexSprite?.QuickClear());
        teardown.Step("clear static fixed visible", step: () => StaticFixedVisibleHexSprite?.QuickClear());
        teardown.Step("clear dynamic fixed visible", step: () => DynamicFixedVisibleHexSprite?.QuickClear());
        teardown.Step("release map", step: () => IMapRelease.WalkReleaseMapBelow(this));
        teardown.Step("clear new frame events", step: () => NewFrameEventsStore?.Clear());
        teardown.Step("dispose base", step: DisposeBase);
        teardown.Step("clear hex sprite changed after dispose", step: () => HexSpriteChanged = null);
        teardown.Step("clear terrain changed", step: () => TerrainChanged = null);
        teardown.Step("clear view port changed", step: () => ViewPortChanged = null);
        teardown.Step("clear new frame events after dispose", step: () => NewFrameEventsStore?.Clear());
        teardown.Step("clear destroy events", step: () => DestroyEventsStore?.Clear());
        teardown.Step("unlock terrain", step: UnlockTerrainChangedEvent);
        teardown.Step("clear showing message after dispose", step: () => ShowingMessage = null);
        teardown.Step("clear map changed after dispose", step: () => MapChanged = null);
        teardown.Step("detach owner", step: () => SetOwner(null));
        teardown.Finish();

        void DisposeBase() => base.Dispose();
    }

    // HSMAP.PAS:76
    public override ControlStyles GetControlStyle() => base.GetControlStyle() | EngineServices.Reserved2;

    // HSMAP.PAS:240
    // The hex sprite set of a full load reports its progress to the load's handler, as the original
    // ReadWrite passes Stream.ProgressHandler. Everything else follows the original ReadWrite.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        if (persister.Loading && persister.Preview)
        {
            Status |= HexSpriteMapStatuses.PreviewMode;
        }

        // The original leaves the file name out of a text stream. Under the translate stream's mode
        // (read, text only) it still initializes the hexagon sprite set of the name the map holds.
        bool translating = persister.Translating();
        if (!translating)
        {
            HssFileName = persister.String("HssFileName", value: HssFileName);
        }

        if (!persister.Preview && (persister.Loading || translating) && !IsEmpty(HssFileName))
        {
            GameEngine engine = persister.Engine();
            // PersistFields returns nothing. A drop in the scenario set stays in the log.
            _ = engine.InitializeHexSpriteSet(engine.StartupDirectory + HssFileName, progress: persister.Progress());
        }

        Version = persister.UnsignedByte(name: "Version", value: Version);
        ViewPixelX = persister.Int32("ViewPixelX", value: ViewPixelX);
        ViewPixelY = persister.Int32("ViewPixelY", value: ViewPixelY);
        ViewMapLevel = persister.Int32("ViewMapLevel", value: ViewMapLevel);
    }

    // HSMAP.PAS:261
    public override void MainPersist(IPersister persister)
    {
        base.MainPersist(persister);
        if (!Status.Contains(HexSpriteMapStatuses.PreviewMode) && persister.Loading)
        {
            MapContainer.Loaded();
        }
    }

    // The original's node children are the selection, the four visibility lists and the timer at
    // slots 0 to 5, so the map container a map creates stores at slot 6. The timer is gone, and
    // every child after the visibility lists stores one slot past its index, so the document's
    // slot and the original image's id stay as they were and the live list holds no placeholder.
    private const int RetiredTimerSlot = 5;

    public override void PersistChildren(IPersister persister) => persister.Children("Children", children: new ChildSlots(this));

    // The child collection of a map: NodeChildren with the slot table above.
    private sealed class ChildSlots(GameMap map) : IChildCollection
    {
        private readonly NodeChildren _children = new(map);

        public int Count => _children.Count;

        public IPersistable? Get(int index) => _children.Get(index);

        public bool IsStored(int index) => _children.IsStored(index);

        public int Slot(int index) => index < RetiredTimerSlot ? index : index + 1;

        public bool KeepIndex => _children.KeepIndex;

        public void Attach(IPersistable child) => _children.Attach(child);

        public void Place(int slot, IPersistable child) => _children.Place(slot > RetiredTimerSlot ? slot - 1 : slot, child);
    }

    // HSMAP.PAS:81
    public override void Clear()
    {
        StaticVisibleHexSprite?.QuickClear();
        DynamicVisibleHexSprite?.QuickClear();
        Selection?.QuickClear();
        base.Clear();
        MapContainer = null;
        if (StaticVisibleHexSprite is not null && DynamicVisibleHexSprite is not null)
        {
            ClearViewPort();
        }
    }

    // HSMAP.PAS:189. The map takes its engine before the nodes below it and resets its mouse
    // after them.
    public virtual NodeWalk AttachToEngineBeforeChildren(GameEngine engine)
    {
        EngineOrNull = engine;
        return NodeWalk.Continue;
    }

    // HSMAP.PAS:189
    public virtual void AttachToEngineAfterChildren(GameEngine engine) => Mouse.Reset();

    // HSMAP.PAS makes the engine mouse. AoWHSMap.PAS:396 makes the game mouse.
    public virtual GameMapMouse CreateMouse() => new();

    // HSMAP.PAS:236
    public virtual void NotifyProgress(in MapProgress progress)
    {
    }

    // HSMAP.PAS:269
    public virtual void InitializeNewMap()
    {
    }

    // HSMAP.PAS:141, then AoWHSMap.PAS:440.
    public virtual void TriggerTerrainChangedEvent(in Rect rectangle, int mapLevel)
    {
        TerrainChangedNotification.TerrainChangedInfo info = default;
        info.Rectangle = rectangle;
        info.Level = mapLevel;
        MapLevel? level = MapContainer[mapLevel];
        info.MapLevel = level;
        EventHandler<TerrainChangedEventArgs>? handlers = TerrainChanged;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(TerrainChanged));
        handlers?.Invoke(this, e: new TerrainChangedEventArgs(info));

        if (MapChangedLockCount == 0)
        {
            TriggerMapChangedEvent(rectangle, mapLevel);
        }
    }

    // HSMAP.PAS:705
    public virtual void DrawStaticHexSprite(ref readonly LockedSurface lockedSurface)
    {
        if (StaticSceneInvalid)
        {
            throw new InvalidOperationException("Static scene is invalid, call UpdateStaticScene!");
        }

        for (int i = StaticVisibleHexSprite.StoredCount - 1; i >= 0; i--)
        {
            ShowOneSprite(StaticVisibleHexSprite[i], in lockedSurface);
        }
    }

    // HSMAP.PAS:725
    public virtual void DrawDynamicHexSprite(ref readonly LockedSurface lockedSurface)
    {
        if (DynamicSceneInvalid)
        {
            throw new InvalidOperationException("Dynamic scene is invalid, call UpdateDynamicScene!");
        }

        for (int i = DynamicVisibleHexSprite.StoredCount - 1; i >= 0; i--)
        {
            ShowOneSprite(DynamicVisibleHexSprite[i], in lockedSurface);
        }
    }

    // One sprite that throws is left out. The later sprites of that scene still draw.
    private void ShowOneSprite(HexSprite sprite, ref readonly LockedSurface lockedSurface)
    {
        try
        {
            sprite.Show(ViewPixelX, ViewPixelY, lockedSurface);
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: sprite.GetType().Name))
            {
                throw;
            }
        }
    }

    // HSMAP.PAS:715
    public virtual void DrawStaticExtras(ref readonly LockedSurface lockedSurface)
    {
    }

    // HSMAP.PAS:735
    public virtual void DrawDynamicExtras(ref readonly LockedSurface lockedSurface)
    {
    }

    // HSMAP.PAS:273
    public virtual void FillLevelWithResource(int mapLevel, MapObjectResource resource)
    {
        for (int y = 0, last = MapContainer.Height - 1; y <= last; y++)
        {
            for (int x = 0, lastX = MapContainer.Width - 1; x <= lastX; x++)
            {
                _ = resource.PlaceResourceUser(this, x.TruncateToSByte(), y.TruncateToSByte(), mapLevel.TruncateToSByte());
            }
        }
    }

    // HSMAP.PAS:96
    public virtual bool AddMapLevel() => MapContainer.AddLevel(65_794);

    // HSMAP.PAS:101
    public virtual void Activate()
    {
        if (Status.Contains(HexSpriteMapStatuses.Activated))
        {
            throw new InvalidOperationException("HSMap already activated");
        }

        Status |= HexSpriteMapStatuses.Activated;
    }

    // HSMAP.PAS:108
    public virtual void Deactivate()
    {
        if (!Status.Contains(HexSpriteMapStatuses.Activated))
        {
            throw new InvalidOperationException("HSMap wasn't activated");
        }

        Status &= ~HexSpriteMapStatuses.Activated;
    }

    // HSMAP.PAS:128
    // { Tests OnCenterView instead of OnViewLevel (original slip). }
    public virtual void ViewLevel(int hexLevel)
    {
        if (_centerView is not null && hexLevel < MapContainer.LevelCount)
        {
            // The viewer sets this handler with the one that the test asks for, and clears both.
            _viewLevel!(hexLevel);
        }
    }

    // HSMAP.PAS:115
    public virtual void CenterViewTo(int hexX, int hexY, int hexLevel) => _centerView?.Invoke(hexX, hexY, hexLevel);

    // HSMAP.PAS:121
    public virtual void ChangeViewTo(int pixelX, int pixelY, int mapLevel) => _changeView?.Invoke(pixelX, pixelY, mapLevel);

    // HSMAP.PAS:579
    public virtual MapCoordinate ViewCenter
    {
        get
        {
            (int hexX, int hexY) = HexGeometry.PixelToHex(ViewPixelX + (ViewWidth >>> 1), vertical: ViewPixelY + (ViewHeight >>> 1));
            return new MapCoordinate(hexX, hexY, ViewMapLevel);
        }
    }

    // HSMAP.PAS:134
    public virtual void MakeVisible(int hexX, int hexY, int hexLevel, int radius)
    {
        if (ViewMapLevel != hexLevel || hexX - radius < ViewHexX || hexX + radius >= ViewHexX + ViewWidthHex || hexY - radius < ViewHexY || hexY + radius >= ViewHexY + ViewHeightHex)
        {
            CenterViewTo(hexX, hexY, hexLevel);
        }
    }

    // HSMAP.PAS:543
    public virtual bool CreateNewMap(NewHexSpriteMapSettings settings)
    {
        Clear();
        try
        {
            SetHssFileName(settings.HssFileName);
            // The engine activates a map before anything creates its levels.
            // A new map has no dialog. A drop stays in the log.
            _ = EngineOrNull!.InitializeHexSpriteSet(settings.HssFileName, progress: null);
            MapContainer = EngineOrNull.CreateEngineObject<MapContainer>(settings.MapContainerClassId, owner: this);
            EngineOrNull.ActivateEngineObject(MapContainer);
            MapContainer.New(settings);
            InitializeNewMap();
            Activate();
        }
        catch
        {
            Clear();
            throw;
        }

        return true;
    }

    // The rectangle that ChangeTerrain, ChangeTerrainEx and ClearTerrain report as changed. The original
    // clips its right edge into Left, so a change at the right edge of the map reports no hex of the map
    // (deviations.md section 128).
    private static Rect ChangedRectangle(MapLevel mapLevel, int x, int y, int radius)
    {
        int right = x + radius + 1;
        bool clipsIntoLeft = right > mapLevel.Width && GateSwitches.EmulateOriginalBugs;
        return new Rect(
            clipsIntoLeft ? mapLevel.Width : Math.Max(x - radius, val2: 0),
            Math.Max(y - radius, val2: 0),
            clipsIntoLeft ? right : Math.Min(right, val2: mapLevel.Width),
            Math.Min(y + radius + 1, val2: mapLevel.Height));
    }

    // HSMAP.PAS:284. Null takes the terrain away from the fields.
    public virtual int ChangeTerrain(EngineObject? mapObject, int x, int y, int mapLevel, int radius, TerrainType? terrainType)
    {
        List<TerrainType?> list = [];
        HashSet<int> rejected = [];
        MapLevel level = MapContainer[mapLevel];
        // A throw between the walks leaves changed hexes, so it reports them.
        bool isChanged = true;
        using HeldLock terrainLock = LockTerrainChangedEvent(level, x, y, mapLevel: mapLevel, radius: radius, isChanged: () => isChanged);
        // The sprites of the hexes before this number have the new terrain. A finished change leaves no hex to restore.
        int unchangedHexNumber = 0;
        using HeldLock newTerrain = new("terrain of the fields", release: () => RestoreTerrain(level, x, y, radius: radius, firstHexNumber: unchangedHexNumber, restore: (restoredField, hexNumber) =>
        {
            // A rejected hex has its old terrain already.
            if (hexNumber < list.Count && !rejected.Contains(hexNumber))
            {
                restoredField.SetTerrain(list[hexNumber]);
            }
        }));
        int count = 0;
        HexNumberWalkData walk = new(x, y, radius: 0);
        MapField mapField;
        while (walk.Radius <= radius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                mapField = level.GetField(walk.X, walk.Y);
                // A hex number past the stored cells grows the list. A hex in the gap is outside the map, and nothing reads it.
                list.SetGrowing(walk.HexNumber, value: mapField.TryGetTerrain(), fill: null);
                mapField.SetTerrain(terrainType);
            }

            walk.Advance();
        }

        walk = new(x, y, radius: 0);
        while (walk.Radius <= radius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                mapField = level.GetField(walk.X, walk.Y);
                if (!mapField.CanChangeTerrain(mapObject))
                {
                    mapField.SetTerrain(list[walk.HexNumber]);
                    _ = rejected.Add(walk.HexNumber);
                }
            }

            walk.Advance();
        }

        walk = new(x, y, radius: 0);
        while (walk.Radius <= radius)
        {
            if (!rejected.Contains(walk.HexNumber) && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                level.GetField(walk.X, walk.Y).SetTerrain(terrainType);
                unchangedHexNumber = walk.HexNumber + 1;
                level.GetField(walk.X, walk.Y).TerrainChanged();
                count += 1;
            }

            walk.Advance();
        }

        isChanged = count != 0;
        newTerrain.KeepRaised();
        return count;
    }

    // HSMAP.PAS:357
    public virtual int ChangeTerrain(EngineObject? mapObject, int x, int y, int mapLevel, int radius, ChangeTerrainProc changeTerrain, TerrainChangedProc? terrainChanged)
    {
        if (changeTerrain is not null)
        {
            List<(TerrainType? Terrain, OverlayType? Overlay)> original = [];
            List<(TerrainType? Terrain, OverlayType? Overlay)> changes = [];
            HashSet<int> changed = [];
            MapLevel level = MapContainer[mapLevel];
            int count = 0;
            // Every callback answers first, before the lock is taken or any field changes. A callback reads its
            // own field only, so asking all of them before the fields change keeps their answers.
            HexNumberWalkData walk = new(x, y, radius: 0);
            MapField mapField;
            while (walk.Radius <= radius)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    mapField = level.GetField(walk.X, walk.Y);
                    TerrainType? terrainType = mapField.TryGetTerrain();
                    OverlayType? overlayType = mapField.OverlayType;
                    // A hex number past the end grows the lists. A hex in the gap is outside the map, and nothing reads it.
                    original.SetGrowing(walk.HexNumber, value: (terrainType, overlayType), fill: default);
                    changes.SetGrowing(walk.HexNumber, value: (changeTerrain(mapField, terrainType, overlayType), overlayType), fill: default);
                }

                walk.Advance();
            }

            // A throw between the walks leaves changed hexes, so it reports them.
            bool isChanged = true;
            using HeldLock terrainLock = LockTerrainChangedEvent(level, x, y, mapLevel: mapLevel, radius: radius, isChanged: () => isChanged);
            int unchangedHexNumber = 0;
            using HeldLock newTerrain = new("terrain of the fields", release: () => RestoreTerrain(level, x, y, radius: radius, firstHexNumber: unchangedHexNumber, restore: (restoredField, hexNumber) =>
            {
                restoredField.SetTerrain(original[hexNumber].Terrain);
                restoredField.OverlayType = original[hexNumber].Overlay;
            }));
            walk = new(x, y, radius: 0);
            while (walk.Radius <= radius)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    mapField = level.GetField(walk.X, walk.Y);
                    mapField.SetTerrain(changes[walk.HexNumber].Terrain);
                    mapField.OverlayType = changes[walk.HexNumber].Overlay;
                }

                walk.Advance();
            }

            walk = new(x, y, radius: 0);
            while (walk.Radius <= radius)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    mapField = level.GetField(walk.X, walk.Y);
                    if (!mapField.CanChangeTerrain(mapObject))
                    {
                        mapField.SetTerrain(original[walk.HexNumber].Terrain);
                        mapField.OverlayType = original[walk.HexNumber].Overlay;
                        _ = changed.Remove(walk.HexNumber);
                    }
                    else
                    {
                        _ = changed.Add(walk.HexNumber);
                    }
                }

                walk.Advance();
            }

            walk = new(x, y, radius: 0);
            while (walk.Radius <= radius)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    if (changed.Contains(walk.HexNumber))
                    {
                        level.GetField(walk.X, walk.Y).SetTerrain(changes[walk.HexNumber].Terrain);
                        level.GetField(walk.X, walk.Y).OverlayType = changes[walk.HexNumber].Overlay;
                        unchangedHexNumber = walk.HexNumber + 1;
                        level.GetField(walk.X, walk.Y).TerrainChanged();
                        count += 1;
                    }

                    terrainChanged?.Invoke(originalOverlayType: original[walk.HexNumber].Overlay, originalTerrainType: original[walk.HexNumber].Terrain, mapField: level.GetField(walk.X, walk.Y));
                }

                walk.Advance();
            }

            isChanged = count != 0;
            newTerrain.KeepRaised();
            return count;
        }
        else
        {
            return 0;
        }
    }

    // AoWHSMap.PAS:810 shows the explored fields only.
    public virtual void UpdateStaticScene()
    {
        if (ExplorationEnabled && SeatedPlayer is not null && !Status.Contains(HexSpriteMapStatuses.Editting))
        {
            ResetVisibleStaticHexSprite();
            int maxX = ViewHexX + ViewWidthHex - 1;
            int maxY = ViewHexY + ViewHeightHex - 1;
            MapLevel level = MapContainer[ViewMapLevel];
            for (int x = ViewHexX; x <= maxX; x++)
            {
                for (int y = maxY, last = ViewHexY; y >= last; y--)
                {
                    MapField field = level.GetField(x, y);
                    if (field.GetExplored(SeatedPlayer))
                    {
                        field.CopyStaticVisibleHexSprite(StaticVisibleHexSprite);
                    }
                }
            }

            StaticVisibleHexSprite.Sort();
            StaticSceneInvalid = false;
        }
        else
        {
            UpdateWholeStaticScene();
        }
    }

    // HSMAP.PAS:669 shows every field of the view, explored or not.
    private void UpdateWholeStaticScene()
    {
        ResetVisibleStaticHexSprite();
        int maxX = ViewHexX + ViewWidthHex - 1;
        int maxY = ViewHexY + ViewHeightHex - 1;
        MapLevel mapLevel = MapContainer[ViewMapLevel];
        for (int x = ViewHexX; x <= maxX; x++)
        {
            for (int y = maxY, last = ViewHexY; y >= last; y--)
            {
                mapLevel.GetField(x, y).CopyStaticVisibleHexSprite(StaticVisibleHexSprite);
            }
        }

        for (int x = 0, last = StaticFixedVisibleHexSprite.StoredCount - 1; x <= last; x++)
        {
            StaticFixedVisibleHexSprite[x].MakeVisible(StaticVisibleHexSprite);
        }

        StaticVisibleHexSprite.Sort();
        StaticSceneInvalid = false;
    }

    // AoWHSMap.PAS:833 shows the explored fields only.
    public virtual void UpdateDynamicScene()
    {
        if (ExplorationEnabled && !Status.Contains(HexSpriteMapStatuses.Editting))
        {
            ResetVisibleDynamicHexSprite();
            int maxX = ViewHexX + ViewWidthHex - 1;
            int maxY = ViewHexY + ViewHeightHex - 1;
            MapLevel level = MapContainer[ViewMapLevel];
            if (SeatedPlayer is not null)
            {
                for (int x = ViewHexX; x <= maxX; x++)
                {
                    for (int y = maxY, last = ViewHexY; y >= last; y--)
                    {
                        MapField field = level.GetField(x, y);
                        if (field.GetExplored(SeatedPlayer))
                        {
                            field.CopyDynamicVisibleHexSprite(DynamicVisibleHexSprite);
                        }
                    }
                }

                for (int x = 0, last = DynamicFixedVisibleHexSprite.Count - 1; x <= last; x++)
                {
                    DynamicFixedVisibleHexSprite[x].MakeVisible(DynamicVisibleHexSprite);
                }

                DynamicVisibleHexSprite.Sort();
            }

            DynamicSceneInvalid = false;
        }
        else
        {
            UpdateWholeDynamicScene();
        }
    }

    // HSMAP.PAS:687 shows every field of the view, explored or not.
    private void UpdateWholeDynamicScene()
    {
        ResetVisibleDynamicHexSprite();
        int maxX = ViewHexX + ViewWidthHex - 1;
        int maxY = ViewHexY + ViewHeightHex - 1;
        MapLevel mapLevel = MapContainer[ViewMapLevel];
        for (int x = ViewHexX; x <= maxX; x++)
        {
            for (int y = maxY, last = ViewHexY; y >= last; y--)
            {
                mapLevel.GetField(x, y).CopyDynamicVisibleHexSprite(DynamicVisibleHexSprite);
            }
        }

        for (int x = 0, last = DynamicFixedVisibleHexSprite.StoredCount - 1; x <= last; x++)
        {
            DynamicFixedVisibleHexSprite[x].MakeVisible(DynamicVisibleHexSprite);
        }

        DynamicVisibleHexSprite.Sort();
        DynamicSceneInvalid = false;
    }

    // HSMAP.PAS:719
    public virtual void DrawStaticScene(ref readonly LockedSurface lockedSurface)
    {
        DrawStaticHexSprite(in lockedSurface);
        DrawStaticExtras(in lockedSurface);
    }

    // HSMAP.PAS:739
    public virtual void DrawDynamicScene(in LockedSurface lockedSurface)
    {
        DrawDynamicHexSprite(in lockedSurface);
        DrawDynamicExtras(in lockedSurface);
    }

    // HSMAP.PAS:752, then AoWHSMap.PAS:861.
    public virtual void NewFrame()
    {
        Frame += 1;
        if (Frame > 1_048_575)
        {
            Frame = 0;
        }

        NewFrameEventsStore.Raise(this, e: EventArgs.Empty);

        UpdateShowMessage();
        if (_hexSelectorVisible)
        {
            UpdateHexSelector();
        }
    }

    // The visit of the places took the map for one that is saved, and it is changed. The view is a position in the
    // list (HSMAP.PAS:677), here the one from before the removal, which is also the old number of the level. A view
    // of the level that is gone shows the first level, as the editor does (MDIForm.pas:1696).
    internal void LevelsRenumbered(LevelNumbers numbers)
    {
        ViewMapLevel = numbers.PositionOf(ViewMapLevel) ?? 0;
        StaticSceneInvalid = true;
        SetModified();
    }

    // HSMAP.PAS:91
    public void RemoveMapLevel(int index) => MapContainer.RemoveLevel(index);

    // HSMAP.PAS:151
    public void NotifyTerrainChanged(in Rect rectangle, int mapLevel)
    {
        if (_terrainChangedLockCounter == 0)
        {
            TriggerTerrainChangedEvent(rectangle, mapLevel);
        }
    }

    // HSMAP.PAS:157
    public void TerrainChangedRadius(int x, int y, int mapLevel, int radius)
    {
        Rect rectangle = default;
        MapLevel level = MapContainer[mapLevel];
        rectangle.Left = x - radius;
        if (rectangle.Left < 0)
        {
            rectangle.Left = 0;
        }

        rectangle.Right = x + radius + 1;
        if (rectangle.Right > level.Width)
        {
            rectangle.Right = level.Width;
        }

        rectangle.Top = y - radius;
        if (rectangle.Top < 0)
        {
            rectangle.Top = 0;
        }

        rectangle.Bottom = y + radius + 1;
        if (rectangle.Bottom > level.Height)
        {
            rectangle.Bottom = level.Height;
        }

        NotifyTerrainChanged(rectangle, mapLevel);
    }

    // HSMAP.PAS:178
    private void LockTerrainChangedEvent() => _terrainChangedLockCounter += 1;

    // The holder gives the count back and reports the hexes in the radius as changed.
    private HeldLock LockTerrainChangedEvent(MapLevel level, int x, int y, int mapLevel, int radius, Func<bool> isChanged)
    {
        LockTerrainChangedEvent();
        return new HeldLock("terrain change", release: () =>
        {
            UnlockTerrainChangedEvent();
            if (isChanged())
            {
                NotifyTerrainChanged(ChangedRectangle(level, x, y, radius), mapLevel: mapLevel.TruncateToSByte());
            }
        });
    }

    // HSMAP.PAS:183
    private void UnlockTerrainChangedEvent()
    {
        if (_terrainChangedLockCounter == 0)
        {
            Assert(false, message: "Invalid TerrainChangedLockCounter", file: "D:\\GEngine\\HSENGINE\\inc\\HSMAP.PAS", line: 5989);
        }

        _terrainChangedLockCounter -= 1;
    }

    // HSMAP.PAS:198
    public void SetModified()
    {
        Status |= HexSpriteMapStatuses.Modified;
        ChangeCount++;
    }

    /// <summary>How often the map changed. A save that leaves the game compares it, because the player picks the place later.</summary>
    internal long ChangeCount { get; private set; }

    // HSMAP.PAS:203
    public void ResetModified() => Status &= ~HexSpriteMapStatuses.Modified;

    // A tree write clears the flag while it builds the document. A save that then fails puts the flag back.
    internal void RestoreModified(bool modified)
    {
        if (modified)
        {
            Status |= HexSpriteMapStatuses.Modified;
        }
        else
        {
            ResetModified();
        }
    }

    // HSMAP.PAS:208
    public int MaxPixelX
    {
        get
        {
            (int x, _) = HexGeometry.HexToPixel(MapContainer.Width - 1, MapContainer.Height - 1);

            x += 40;
            return x;
        }
    }

    // HSMAP.PAS:218
    public int MaxPixelY
    {
        get
        {
            int y;
            if (MapContainer.Height > 1)
            {
                (_, y) = HexGeometry.HexToPixel(1, MapContainer.Height - 1);
            }
            else
            {
                (_, y) = HexGeometry.HexToPixel(0, MapContainer.Height - 1);
            }

            y += HexGeometry.RowPixels;
            return y;
        }
    }

    // HSMAP.PAS:231
    public void SetHssFileName(string fileName)
    {
        string expandFileName = ExpandFileName(fileName);
        // The engine activates a map before anything names its set.
        HssFileName = RtlHost.Files.ExtractRelativePath(EngineOrNull!.StartupDirectory, destination: expandFileName);
    }

    // HSMAP.PAS:459. Without a terrain the fields keep the one they have.
    public void ClearTerrain(int x, int y, int mapLevel, int radius, TerrainType? terrainType)
    {
        MapLevel level = MapContainer[mapLevel];
        using HeldLock terrainLock = LockTerrainChangedEvent(level, x, y, mapLevel: mapLevel, radius: radius, isChanged: static () => true);
        HexNumberWalkData walk = new(x, y, radius: 0);
        while (walk.Radius <= radius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                level.GetField(walk.X, walk.Y).Visit<IClearableSprite>(static (sprite, visit) => sprite.ClearTerrain(visit));
            }

            walk.Advance();
        }

        if (terrainType is not null)
        {
            _ = ChangeTerrain(null, x, y, mapLevel, radius, terrainType);
        }
    }

    // HSMAP.PAS:561
    public bool PlaceHex(HexSprite hexSprite, int hexX, int hexY, int mapLevel)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(hexX, hexY);
        return hexSprite.MainPlace(MapContainer, pixelX, pixelY, mapLevel);
    }

    // HSMAP.PAS:569
    public bool Place(HexSprite hexSprite, int pixelX, int pixelY, int mapLevel) => hexSprite.MainPlace(MapContainer, pixelX, pixelY, mapLevel);

    // HSMAP.PAS:574
    public void Remove(HexSprite hexSprite) => hexSprite.MainRemove();

    // HSMAP.PAS:585
    public bool SetViewPort(int pixelX, int pixelY, int mapLevel, int width, int height)
    {
        if (pixelX != ViewPixelX || pixelY != ViewPixelY || mapLevel != ViewMapLevel || width != ViewWidth || height != ViewHeight)
        {
            ClearViewPort();
            ViewMapLevel = mapLevel;
            ViewPixelX = pixelX;
            ViewWidth = width;
            ViewPixelY = pixelY;
            ViewHeight = height;
            (int firstHexX, int firstHexY) = HexGeometry.PixelToHex(ViewPixelX - HexGeometry.PixelOrigin, vertical: ViewPixelY - (HexGeometry.RowPixels / 2));
            (int lastHexX, int lastHexY) = HexGeometry.PixelToHex(ViewPixelX + width - 1 + HexGeometry.PixelOrigin, vertical: ViewPixelY + height - 1 + (HexGeometry.RowPixels / 2));
            if (lastHexX >= MapContainer.Width)
            {
                lastHexX = MapContainer.Width - 1;
            }

            if (lastHexY >= MapContainer.Height)
            {
                lastHexY = MapContainer.Height - 1;
            }

            if (firstHexX < 0)
            {
                firstHexX = 0;
            }

            if (firstHexY < 0)
            {
                firstHexY = 0;
            }

            ViewWidthHex = lastHexX - firstHexX + 1;
            ViewHeightHex = lastHexY - firstHexY + 1;
            ViewHexX = firstHexX;
            ViewHexY = firstHexY;
            EventHandler? handlers = ViewPortChanged;
            EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ViewPortChanged));
            handlers?.Invoke(this, e: EventArgs.Empty);
        }
        else
        {
            return false;
        }

        return true;
    }

    // HSMAP.PAS:619
    public void ClearViewPort()
    {
        ResetVisibleStaticHexSprite();
        ResetVisibleDynamicHexSprite();
        StaticSceneInvalid = true;
        DynamicSceneInvalid = true;
        ViewPixelX = -1;
        ViewPixelY = -1;
        ViewMapLevel = -1;
        ViewWidth = 0;
        ViewHeight = 0;
    }

    // HSMAP.PAS:633
    // { Viewing accepts one row below the view port, InvalidateStaticScene does not. }
    public bool Viewing(int hexX, int hexY, int hexLevel) => hexX >= ViewHexX && hexX < ViewHexX + ViewWidthHex && hexY >= ViewHexY && hexY <= ViewHexY + ViewHeightHex && hexLevel == ViewMapLevel;

    // HSMAP.PAS:640
    // { The message names ResetVisibleDynamicHS (original slip). }
    public void ResetVisibleStaticHexSprite()
    {
        try
        {
            for (int i = StaticVisibleHexSprite.StoredCount - 1; i >= 0; i--)
            {
                StaticVisibleHexSprite[i].Visible = false;
            }

            StaticVisibleHexSprite.QuickClear();
            StaticVisibleHexSprite.Sorted = false;
        }
        catch (Exception error)
        {
            const string text = "Exception during ResetVisibleDynamicHS";
            HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
            throw new InvalidOperationException(text);
        }
    }

    // HSMAP.PAS:654
    public void ResetVisibleDynamicHexSprite()
    {
        for (int i = DynamicVisibleHexSprite.StoredCount - 1; i >= 0; i--)
        {
            try
            {
                DynamicVisibleHexSprite[i].Visible = false;
            }
            catch (Exception error)
            {
                const string fallback = "Exception during ResetVisibleDynamicHS";
                string text;
                try
                {
                    text = $"Exception during ResetVisibleDynamicHS ({DynamicVisibleHexSprite.Items[i].Child.GetType().Name})";
                }
                catch (Exception formatError)
                {
                    HostLog.CaughtFailure(RtlHost.Logger, error: error, text: fallback);
                    HostLog.CaughtFailureAgain(RtlHost.Logger, error: formatError, text: fallback);
                    throw new InvalidOperationException(fallback);
                }

                HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
                throw new InvalidOperationException(text);
            }
        }

        DynamicVisibleHexSprite.QuickClear();
        DynamicVisibleHexSprite.Sorted = false;
    }

    // HSMAP.PAS:745
    public void InvalidateStaticScene(int hexX, int hexY, int hexLevel) => StaticSceneInvalid = StaticSceneInvalid || (hexX >= ViewHexX && hexX < ViewHexX + ViewWidthHex && hexY >= ViewHexY && hexY < ViewHexY + ViewHeightHex && hexLevel == ViewMapLevel);

    public GameMapMouse Mouse { get; }
    // Created or loaded with the map. Null before that and after Dispose, for which a reader asks
    // MapContainerOrNull.
    [AllowNull]
    public MapContainer MapContainer { get; internal set; }
    public MapContainer? MapContainerOrNull => MapContainer;
    public GameEngine? EngineOrNull { get; private set; }
    public HexSpriteSelection Selection { get; }

    /// <summary>The army or the unit on the map that the player gives orders to, or null without one.</summary>
    public virtual HexSprite? SelectedSprite => null;

    public VisibilityList StaticVisibleHexSprite { get; }
    public VisibilityList DynamicVisibleHexSprite { get; }
    public VisibilityList StaticFixedVisibleHexSprite { get; }
    public VisibilityList DynamicFixedVisibleHexSprite { get; }
    public bool StaticSceneInvalid { get; set; }
    public bool DynamicSceneInvalid { get; protected set; }
    public int Version { get; private set; }
    public HexSpriteMapStatuses Status { get; set; }
    public int Frame { get; private set; }

    public string FileName { get; set; } = "";
    public int ViewPixelX { get; protected set; }
    public int ViewPixelY { get; protected set; }
    public int ViewMapLevel { get; protected set; }
    public int ViewWidth { get; private set; }
    public int ViewHeight { get; private set; }
    public int ViewHexX { get; private set; }
    public int ViewHexY { get; private set; }
    public int ViewWidthHex { get; private set; }
    public int ViewHeightHex { get; private set; }

    public virtual PlayerId? CurrentPlayer { get; set; } = PlayerId.Independent;

    public PlayerId? SeatedPlayer { get; set; } = PlayerId.Independent;

    public event EventHandler<ShowMessageEventArgs>? ShowingMessage;

    private string _messageText = "";
    private int _messageFrame;

    public int FPS { get; private set; }
    public int MapChangedLockCount { get; private set; }

    public event EventHandler<MapChangedEventArgs>? MapChanged;

    public event EventHandler<MapChangedEventArgs>? ScannerIconsChanged;

    public bool FogEnabled { get; protected set; }
    public bool ExplorationEnabled { get; set; }

    public bool ShowGrid { get; set; }

    // The show priority of a structure-level sprite with no pixel offset. The level shift leaves
    // the pixel fields below it. AoWHSMap.PAS line 800 stores the same value as $68000000.
    private const int GroundShowPriority = MapObject.StructureSpriteLevel << MapObject.ShowPriorityLevelShift;

    // ShowMessage counts down from here. Bit 4 is clear, so the blink is gray. AoWHSMap.PAS:588.
    private const int MessageFrameStart = 0x80;

    // ShowWarning counts down from here. Bit 4 is set, so the blink is white. AoWHSMap.PAS:576.
    private const int WarningFrameStart = 0xA0;

    // A gray message blinks while the low nibble is under this. AoWHSMap.PAS:549.
    private const int GrayBlinkBelow = 7;

    // A warning blinks while the low nibble is under this. AoWHSMap.PAS:550.
    private const int WhiteBlinkBelow = 11;

    // How far the front selector draws in front of a sprite that is already above the ground band.
    private const int SelectorLead = 100;

    // FogArea and UnFogArea reject a wider radius. AoWHSMap.PAS lines 600 and 607.
    private const int MaximumFogRadius = 15;

    private readonly CustomFixedVisibleHexSprite _backHexSelector;
    private readonly CustomFixedVisibleHexSprite _frontHexSelector;
    // The place of the selector. Null when it is on no hexagon.
    private (int X, int Y)? _selector = (0, 0);
    private bool _hexSelectorVisible;

    // AoWHSMap.PAS:759
    public virtual void ShowBackHexSelector(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (_selector is (int selectorX, int selectorY) && Engine.StrategicMap.Mouse.Capture == Engine.StrategicMap.SelectedArmy)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(selectorX, selectorY);
            pixelX = pixelX - pixelXSurface - HexGeometry.PixelOrigin;
            pixelY = pixelY - pixelYSurface - HexGeometry.RowPixels + 2;
            ImageDraw.Required(Engine.GamePack.GeneralImages, index: 7).Show(pixelX, pixelY, lockedSurface);
        }
    }

    // AoWHSMap.PAS:772
    public virtual void ShowFrontHexSelector(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (_selector is (int selectorX, int selectorY) && Engine.StrategicMap.Mouse.Capture == Engine.StrategicMap.SelectedArmy)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(selectorX, selectorY);
            pixelX = pixelX - pixelXSurface - HexGeometry.PixelOrigin;
            pixelY = pixelY - pixelYSurface - HexGeometry.RowPixels + 2;
            ImageDraw.Required(Engine.GamePack.GeneralImages, index: 6).Show(pixelX, pixelY, lockedSurface);
        }
    }

    // AoWHSMap.PAS:785
    public virtual void UpdateHexSelector()
    {
        if (_hexSelectorVisible)
        {
            _selector = Mouse.Hex;
            if (_selector is (int selectorX, int selectorY))
            {
                (int pixelX, int pixelY) = HexGeometry.HexToPixel(selectorX, selectorY);
                HexSprite? hexSprite = MapContainer.GetField(selectorX, selectorY, ViewMapLevel).FindMaxLevelNoneTransparentHexSprite();
                if (hexSprite is not null)
                {
                    if (hexSprite.GetShowPriority() > GroundShowPriority)
                    {
                        int showPriority = hexSprite.GetShowPriority();
                        _frontHexSelector.ShowPriority = showPriority + SelectorLead;
                    }
                    else
                    {
                        _frontHexSelector.ShowPriority = MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: pixelY + HexGeometry.RowPixels + HexGeometry.RowPixels, column: pixelX);
                    }
                }
                else
                {
                    _frontHexSelector.ShowPriority = MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: pixelY + HexGeometry.RowPixels + HexGeometry.RowPixels, column: pixelX);
                }

                _backHexSelector.ShowPriority = MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: pixelY + HexGeometry.RowPixels - 8, column: pixelX);
            }
        }
        else
        {
            _selector = null;
        }
    }

    // AoWHSMap.PAS:590
    public virtual void SetSeatedPlayer(PlayerId? player) => SeatedPlayer = player;

    // AoWHSMap.PAS:401
    public virtual void SetFogEnabled(bool value)
    {
        if (value != FogEnabled)
        {
            FogEnabled = value;
            InvalidateMap();
        }
    }

    // AoWHSMap.PAS:410
    public virtual void SetExplorationEnabled(bool value)
    {
        if (value != ExplorationEnabled)
        {
            ExplorationEnabled = value;
            StaticSceneInvalid = true;
            InvalidateMap();
        }
    }

    // AoWHSMap.PAS:871
    public virtual void DropHeroItem(Hero hero, Item item)
    {
        MapCoordinate location = hero.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = item.PlaceOnMap(this, (sbyte)x, (sbyte)y, (sbyte)mapLevel);
    }

    // AoWHSMap.PAS:878
    public virtual ItemList? GetHeroItemsOnGround(Hero hero)
    {
        MapCoordinate location = hero.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (location.IsPlaced)
        {
            ItemHexSprite? items = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel).FindOwnedChild<ItemHexSprite>(ItemHexSprite.ClassId);
            if (items is not null)
            {
                return items.Items;
            }
        }

        return null;
    }

    // AoWHSMap.PAS:578
    public virtual void ShowMessage(string text)
    {
        if (!Engine.Registry.ReadDebugMode() && !IsEmpty(text))
        {
            _ = AudioPlayback.PlaySample("SFX\\EVENTS\\INFO1.WAV");
        }

        ShowMessageInfo info = new() { Text = text, Color = Color.White };
        EventHandler<ShowMessageEventArgs>? handlers = ShowingMessage;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ShowingMessage));
        handlers?.Invoke(this, e: new ShowMessageEventArgs(info));
        _messageText = text;
        _messageFrame = MessageFrameStart;
    }

    // AoWHSMap.PAS:566
    public virtual void ShowWarning(string text)
    {
        if (!Engine.Registry.ReadDebugMode() && !IsEmpty(text))
        {
            _ = AudioPlayback.PlaySample("SFX\\EVENTS\\INFO2.WAV");
        }

        ShowMessageInfo info = new() { Text = text, Color = Color.White };
        EventHandler<ShowMessageEventArgs>? handlers = ShowingMessage;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ShowingMessage));
        handlers?.Invoke(this, e: new ShowMessageEventArgs(info));
        _messageText = text;
        _messageFrame = WarningFrameStart;
    }

    /// <summary>
    /// Whether <paramref name="verdict"/> allows the order. A refusal shows its text as a warning
    /// (<see cref="ShowRefusalWarning"/>).
    /// </summary>
    public bool WarnUnlessAllowed(Verdict verdict)
    {
        ShowRefusalWarning(verdict);
        return verdict.IsAllowed;
    }

    /// <summary>
    /// Shows the text of a refusal as a warning. A silent refusal, one with no text, opens no window and leaves the line of
    /// the map as it is, because an empty line tells the player nothing and clears what was there (issue 733). With
    /// <see cref="GateSwitches.EmulateOriginalBugs"/> a silent refusal shows the empty warning of the original.
    /// </summary>
    public void ShowRefusalWarning(Verdict verdict)
    {
        if (RefusalLine(verdict) is { } line)
        {
            ShowWarning(line);
        }
    }

    /// <summary>
    /// Shows the text of a refusal as a message, with the rule of <see cref="ShowRefusalWarning"/> for a silent refusal.
    /// </summary>
    public void ShowRefusalMessage(Verdict verdict)
    {
        if (RefusalLine(verdict) is { } line)
        {
            ShowMessage(line);
        }
    }

    // The line a refusal shows, or null when it shows none. An allowed order shows nothing.
    private static string? RefusalLine(Verdict verdict)
        => verdict.IsAllowed ? null : verdict.HasText ? verdict.Text : GateSwitches.EmulateOriginalBugs ? "" : null;

    // AoWHSMap.PAS:420
    public void PlayCenterAnimation(int x, int y, int mapLevel)
    {
        ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
        animation.SetImageSequence(Engine.GamePack.ImageSequences.ItemOrNull(11));
        _ = PlaceHex(animation, x, y, mapLevel);
        _ = AudioPlayback.PlaySample("SFX\\INT\\CENTER.WAV");
    }

    // AoWHSMap.PAS:430
    public HeldLock LockMapChangedEvent()
    {
        MapChangedLockCount += 1;
        return new HeldLock("map changed event", release: UnlockMapChangedEvent);
    }

    /// <summary>The holder gives the count back and reports the whole map as changed, after a failure too.</summary>
    public HeldLock LockMapChangedEventUntilRedraw()
    {
        MapChangedLockCount += 1;
        return new HeldLock("map changed event", release: () =>
        {
            UnlockMapChangedEvent();
            InvalidateMap();
        });
    }

    // AoWHSMap.PAS:435
    private void UnlockMapChangedEvent()
    {
        Assert(MapChangedLockCount != 0, message: "Invalid MapChanged Lock usage", file: "AoWHSMap.PAS", line: 437);
        MapChangedLockCount -= 1;
    }

    // AoWHSMap.PAS:445
    public void NotifyMapChanged(in Rect rectangle, int mapLevel)
    {
        if (MapChangedLockCount == 0 && Status.Contains(HexSpriteMapStatuses.Activated))
        {
            TriggerTerrainChangedEvent(rectangle, mapLevel: mapLevel.TruncateToSByte());
        }
    }

    // AoWHSMap.PAS:451
    public void MapChangedRadius(int x, int y, int mapLevel, int radius)
    {
        Rect rectangle = default;
        MapLevel level = MapContainer[mapLevel];
        rectangle.Left = x - radius;
        if (rectangle.Left < 0)
        {
            rectangle.Left = 0;
        }

        rectangle.Right = x + radius + 1;
        if (rectangle.Right > level.Width)
        {
            rectangle.Right = level.Width;
        }

        rectangle.Top = y - radius;
        if (rectangle.Top < 0)
        {
            rectangle.Top = 0;
        }

        rectangle.Bottom = y + radius + 1;
        if (rectangle.Bottom > level.Height)
        {
            rectangle.Bottom = level.Height;
        }

        NotifyTerrainChanged(rectangle, mapLevel: mapLevel.TruncateToSByte());
    }

    // AoWHSMap.PAS:468
    public void InvalidateMap()
    {
        Rect rectangle = default;
        rectangle.Left = 0;
        rectangle.Right = MapContainer.Width;
        rectangle.Top = 0;
        rectangle.Bottom = MapContainer.Height;
        for (int mapLevel = 0, last = MapContainer.LevelCount - 1; mapLevel <= last; mapLevel++)
        {
            NotifyMapChanged(rectangle, mapLevel: mapLevel);
        }
    }

    // AoWHSMap.PAS:480
    public void TriggerMapChangedEvent(in Rect rectangle, int mapLevel)
    {
        MapChangedInfo info = default;
        info.Bounds = rectangle;
        info.Level = mapLevel;
        MapLevel? level = MapContainer[mapLevel];
        info.MapLevel = level;
        EventHandler<MapChangedEventArgs>? handlers = MapChanged;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(MapChanged));
        handlers?.Invoke(this, e: new MapChangedEventArgs(info));
    }

    // AoWHSMap.PAS:500. LockScannerIconsChangedEvent has no caller in the original, so the notify is not held back.
    public void NotifyScannerIconsChanged(in Rect rectangle, int mapLevel)
    {
        if (((HexSpriteMapStatuses.Activated | HexSpriteMapStatuses.Destroying) & Status) == HexSpriteMapStatuses.Activated)
        {
            TriggerScannerIconsChangedEvent(rectangle, mapLevel);
        }
    }

    // AoWHSMap.PAS:506
    public void ScannerIconsChangedRadius(int hexX, int hexY, int hexLevel, int radius)
    {
        Rect rectangle = default;
        MapLevel level = MapContainer[hexLevel];
        rectangle.Left = hexX - radius;
        if (rectangle.Left < 0)
        {
            rectangle.Left = 0;
        }

        rectangle.Right = hexX + radius + 1;
        if (rectangle.Right > level.Width)
        {
            rectangle.Right = level.Width;
        }

        rectangle.Top = hexY - radius;
        if (rectangle.Top < 0)
        {
            rectangle.Top = 0;
        }

        rectangle.Bottom = hexY + radius + 1;
        if (rectangle.Bottom > level.Height)
        {
            rectangle.Bottom = level.Height;
        }

        NotifyScannerIconsChanged(rectangle, mapLevel: hexLevel);
    }

    // AoWHSMap.PAS:533
    public void TriggerScannerIconsChangedEvent(in Rect rectangle, int mapLevel)
    {
        MapChangedInfo info = default;
        info.Bounds = rectangle;
        info.Level = mapLevel;
        MapLevel? level = MapContainer[mapLevel];
        info.MapLevel = level;
        EventHandler<MapChangedEventArgs>? handlers = ScannerIconsChanged;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ScannerIconsChanged));
        handlers?.Invoke(this, e: new MapChangedEventArgs(info));
    }

    // AoWHSMap.PAS:542
    public void UpdateShowMessage()
    {
        if (_messageFrame != 0)
        {
            _messageFrame = (_messageFrame - 1).TruncateToByte();
            if (((_messageFrame & 0b0001_0000) == 0 && (_messageFrame & 0xF) < GrayBlinkBelow) || ((_messageFrame & 0b0001_0000) == 0b0001_0000 && (_messageFrame & 0xF) < WhiteBlinkBelow))
            {
                _messageFrame &= 0xF0;
                ShowMessageInfo info = new()
                {
                    Text = _messageText,
                    Color = (_messageFrame & 0b0001_0000) == 0 ? new Color(0x35, 0x35, 0x35) : Color.White,
                };
                EventHandler<ShowMessageEventArgs>? handlers = ShowingMessage;
                EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ShowingMessage));
                handlers?.Invoke(this, e: new ShowMessageEventArgs(info));
            }

            if (_messageFrame == 0)
            {
                ShowMessageInfo info = new() { Text = "", Color = Color.White };
                EventHandler<ShowMessageEventArgs>? handlers = ShowingMessage;
                EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ShowingMessage));
                handlers?.Invoke(this, e: new ShowMessageEventArgs(info));
            }
        }
    }

    // AoWHSMap.PAS:598
    public bool FogArea(int x, int y, int mapLevel, int range)
    {
        Assert(range <= MaximumFogRadius, message: "Invalid Unfog Range", file: "AoWHSMap.PAS", line: 600);
        bool result = MapContainer[mapLevel].FogArea(x, y, radius: range);
        if (result && MapChangedLockCount == 0 && FogEnabled)
        {
            MapChangedRadius(x, y, mapLevel: mapLevel, radius: range);
        }

        return result;
    }

    // AoWHSMap.PAS:605
    public bool UnFogArea(int x, int y, int mapLevel, int range)
    {
        Assert(range <= MaximumFogRadius, message: "Invalid Unfog Range", file: "AoWHSMap.PAS", line: 607);
        bool result = MapContainer[mapLevel].UnFogArea(x, y, radius: range);
        if (result && MapChangedLockCount == 0 && FogEnabled)
        {
            MapChangedRadius(x, y, mapLevel: mapLevel, radius: range);
        }

        return result;
    }

    // AoWHSMap.PAS:612
    public bool ExploreArea(int x, int y, int mapLevel, PlayerId? player, int range)
    {
        bool result;
        if (!Status.Contains(HexSpriteMapStatuses.Editting))
        {
            result = MapContainer[mapLevel].ExploreArea(x, y, player, radius: range);
            if (result && MapChangedLockCount == 0 && FogEnabled)
            {
                MapChangedRadius(x, y, mapLevel: mapLevel, radius: range);
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // AoWHSMap.PAS:738
    public void ShowHexSelector()
    {
        if (!_hexSelectorVisible)
        {
            _hexSelectorVisible = true;
            _ = DynamicFixedVisibleHexSprite.AddChild(_backHexSelector);
            _ = DynamicFixedVisibleHexSprite.AddChild(_frontHexSelector);
            UpdateHexSelector();
        }
    }

    // AoWHSMap.PAS:748
    public void HideHexSelector()
    {
        if (_hexSelectorVisible)
        {
            _ = DynamicVisibleHexSprite.RemoveChild(_backHexSelector);
            _ = DynamicVisibleHexSprite.RemoveChild(_frontHexSelector);
            _ = DynamicFixedVisibleHexSprite.RemoveChild(_backHexSelector);
            _ = DynamicFixedVisibleHexSprite.RemoveChild(_frontHexSelector);
            _hexSelectorVisible = false;
        }
    }

    // AoWHSMap.PAS:867
    public void UpdateFPS(int framesPerSecond) => FPS = framesPerSecond;

    // AoWHSMap.PAS:892
    public void DrawSelectionRectangle(int pixelXSurface, int pixelYSurface, in Rect selectionRectangle, in LockedSurface lockedSurface)
    {
        if (selectionRectangle.Left > 0 && selectionRectangle.Top > 0 && pixelXSurface < selectionRectangle.Right && pixelYSurface < selectionRectangle.Bottom && selectionRectangle.Right < ViewWidth + pixelXSurface && selectionRectangle.Bottom < ViewHeight + pixelYSurface)
        {
            Color color = new(0xFF, 0x8F, 0x20);
            DrawLine(selectionRectangle.Left - pixelXSurface, selectionRectangle.Top - pixelYSurface, selectionRectangle.Right - pixelXSurface, selectionRectangle.Top - pixelYSurface, color, lockedSurface);
            DrawLine(selectionRectangle.Right - pixelXSurface, selectionRectangle.Top - pixelYSurface, selectionRectangle.Right - pixelXSurface, selectionRectangle.Bottom - pixelYSurface, color, lockedSurface);
            DrawLine(selectionRectangle.Right - pixelXSurface, selectionRectangle.Bottom - pixelYSurface, selectionRectangle.Left - pixelXSurface, selectionRectangle.Bottom - pixelYSurface, color, lockedSurface);
            DrawLine(selectionRectangle.Left - pixelXSurface, selectionRectangle.Bottom - pixelYSurface, selectionRectangle.Left - pixelXSurface, selectionRectangle.Top - pixelYSurface, color, lockedSurface);
        }
    }

    // AoWHSMap.PAS:666 advances a pointer one row. GetField retains that row order.
    public void DrawFog(in LockedSurface surface)
    {
        bool exploration = ExplorationEnabled || Engine.StrategicMap.SeatedPlayer is null;
        if (!FogEnabled && !exploration)
        {
            return;
        }

        MapLevel level = MapContainer[ViewMapLevel];
        for (int x = ViewHexX; x < ViewHexX + ViewWidthHex; x++)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(x, ViewHexY);
            pixelX -= ViewPixelX + HexGeometry.PixelOrigin;
            pixelY -= ViewPixelY + 4;
            for (int y = ViewHexY; y < ViewHexY + ViewHeightHex; y++, pixelY += HexGeometry.RowPixels)
            {
                MapField field = level.GetField(x, y);
                bool unexplored = exploration && (SeatedPlayer is null || !field.GetExplored(SeatedPlayer));
                if (unexplored)
                {
                    ImageDraw.Required(Engine.GamePack.GeneralImages, index: 3).Show(pixelX, pixelY, lockedSurface: surface);
                }
                else if (FogEnabled && field.FogCount == 0)
                {
                    ImageDraw.Required(Engine.GamePack.GeneralImages, index: 1).Show(pixelX, pixelY, lockedSurface: surface);
                }
            }
        }
    }

    public void DrawGrid(in LockedSurface surface)
    {
        MapLevel level = MapContainer[ViewMapLevel];
        int maxX = ViewHexX + ViewWidthHex - 1, maxY = ViewHexY + ViewHeightHex - 1;
        for (int x = ViewHexX; x <= maxX; x++)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(x, ViewHexY);
            pixelX = pixelX - ViewPixelX - HexGeometry.PixelOrigin;
            pixelY = pixelY - ViewPixelY - 4 + 4;
            for (int y = ViewHexY; y <= maxY; y++, pixelY += HexGeometry.RowPixels)
            {
                // AoWHSMap.PAS:659. The border test reads the stored terrain number, and -1 is not the border.
                if (level.GetField(x, y).TerrainNumber != TerrainType.Border.ToOriginal())
                {
                    ImageDraw.Required(Engine.GamePack.FlagControl.Flags, index: 7).Show(pixelX, pixelY, lockedSurface: surface);
                }
            }
        }
    }

    private static void DrawLine(int startX, int startY, int endX, int endY, Color color, in LockedSurface lockedSurface)
    {
        PixelFormat pixelFormatId = lockedSurface.PixelFormatId;
        if (pixelFormatId is PixelFormat.Rgb555 or PixelFormat.Argb1555 or PixelFormat.Rgb565)
        {
            int colorPixel = PixelFormats.Color2PixelInfo(color, lockedSurface.PixelFormatId, palette: null);
            DrawLine16(startX, startY, endX, endY, skip: 0, color: (ushort)colorPixel, in lockedSurface);
        }
    }

    private static void DrawLine16(int startX, int startY, int endX, int endY, int skip, ushort color, in LockedSurface lockedSurface) => Blit.DrawLine16(startX, startY, endX, endY, skip, color, destination: lockedSurface.View());
}
