// Translated from AoWE.pas.

using System.Diagnostics.CodeAnalysis;
using Aow.Formats.Tree;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Rtl;
namespace Aow.Game.Draw;

// items, generation mode
public partial class ItemHexSprite : SingleHexSprite, ITurnCycle
{
    public new const int ClassId = 131_697;

    // Created with the sprite. Null after Dispose, for which a reader asks ItemsOrNull.
    [AllowNull]
    public ItemHSList Items { get; private set; }

    public ItemHSList? ItemsOrNull => Items;

    private ItemHexSpriteGenerateMode _generateMode;

    // Army.PAS:5221
    public override void Dispose()
    {
        TeardownSequence teardown = new();
        teardown.Step("item sprite", step: base.Dispose);
        teardown.Step("items", step: () => ItemsOrNull?.Dispose());
        Items = null;
        teardown.Finish();
    }

    // Army.PAS:5278
    public override void PersistFields(IPersister persister)
    {
        using (Items.BeginUpdate())
        {
            base.PersistFields(persister);
            persister.Object("Items", objectValue: Items);
            _generateMode = persister.Enum("GenerateMode", value: _generateMode);
        }
    }

    // Army.PAS:5321
    public virtual void StartDayAfterChildren()
    {
        if (Engine.StrategicMap.Day == 1)
        {
            GenerateItems();
        }
    }

    // Army.PAS:5235
    public override int Level => MapObject.StructureSpriteLevel;

    // Army.PAS:5240
    public override int GetShowPriority()
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        int result = MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: pixelY + 33, column: pixelX) + MapObject.ShowPriorityColumnInset;
        HexSprite? hexSprite = Owner.FindMaxLevelNoneTransparentHexSprite();
        if (hexSprite != this && hexSprite is not null)
        {
            if (result <= hexSprite.GetShowPriority())
            {
                return hexSprite.GetShowPriority() + 1;
            }
        }

        return result;
    }

    // Army.PAS:5287
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        GameEngine engine = Engine;
        if (!IsSelected || (engine.StrategicMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            ImageDraw.Required(engine.GamePack.GeneralImages, index: 0).Show(pixelX - pixelXSurface, pixelY - pixelYSurface, lockedSurface);
        }
    }

    // Army.PAS:5267
    public override void Activate()
    {
        base.Activate();
        Items.RegisterItems();
    }

    // Army.PAS:5260
    public override bool CanSelect(int pixelX, int pixelY) => Owner.FogCount != 0 || !Engine.StrategicMap.FogEnabled;

    // Army.PAS:5255
    public override string EditName() => AbilityRules.TranslateResourceString(Engine, text: GameText.ItemBagText);

    // Army.PAS:5228
    public void ItemsChanged(object sender)
    {
        if (Items.Count == 0 && (_generateMode == ItemHexSpriteGenerateMode.UserDefined || Engine.StrategicMap.Day > 0))
        {
            Dispose();
        }
        else
        {
            Changed();
        }
    }

    // Army.PAS:5302
    public void GenerateItems()
    {
        if (_generateMode != ItemHexSpriteGenerateMode.UserDefined)
        {
            GameEngine engine = Engine;
            engine.Random.Seed = engine.StrategicMap.Random(16777215);
            Items.SetChangedHandler(null);
            if (_generateMode == ItemHexSpriteGenerateMode.Random)
            {
                _generateMode = (ItemHexSpriteGenerateMode)(engine.StrategicMap.Random((int)ItemHexSpriteGenerateMode.High) + (int)ItemHexSpriteGenerateMode.Low);
            }

            Items.Clear();
            for (int itemNumber = 1, last = (int)_generateMode; itemNumber <= last; itemNumber++)
            {
                int checkedItemNumber = itemNumber.TruncateToByte();
                Item? item = engine.StrategicMap.ItemControl.GenerateItem(ItemTypes.Head | ItemTypes.Torso | ItemTypes.Attack | ItemTypes.Defense | ItemTypes.Ring | ItemTypes.Use, 0, ushort.MaxValue);
                item?.SetOwner(Items);
            }

            Items.SetChangedHandler(ItemsChanged);
            ItemsChanged(Items);
        }
    }
}

public enum ItemHexSpriteGenerateMode : byte
{
    UserDefined = 0, Low = 1, Average = 2, High = 3, Random = 4
}
