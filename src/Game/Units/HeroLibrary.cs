// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;
using Aow.Rtl;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Units;

// The original's THeroLibrary derives from THeroList. The port's library holds its heroes as
// references in its node children and reads them through Heroes.
public sealed class HeroLibrary(CustomNode? owner) : Engine.Nodes.ReferenceNode(owner), IChildList<Hero>, IHeroHolder
{
    /// <summary>The heroes of this library, in their stored order.</summary>
    public HeroCollection Heroes => new(this);

    Hero IOwner<Hero>.this[int index] => Heroes[index];

    // A library takes heroes only.
    protected sealed override bool AcceptsChild(EngineObject child) => child is Hero;

    int IChildSink<Hero>.AddChild(Hero child) => AddChild(child);

    // Templates end with the library.
    public override void Clear()
    {
        while (Count > 0)
        {
            EngineObject? child = GetChild(Count - 1);
            if (child is Hero hero && !hero.IsDisposed && !HeroList.HasLiveHolder(hero, listBeingCleared: this))
            {
                hero.RetireForLeavePlay();
            }

            if (Count > 0 && ReferenceEquals(GetChild(Count - 1), child))
            {
                _ = RemoveChild(child);
            }
        }
    }

    public string LibraryName { get; set; } = "";

    private int _nextLibraryId;

    // Hero.PAS:2639
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        LibraryName = persister.String("LibraryName", value: LibraryName);
        _nextLibraryId = persister.Int32("NextLibraryId", value: _nextLibraryId);
    }

    // Hero.PAS:2592
    public override int AddChild(EngineObject? child)
    {
        CheckChild(child);
        // CheckChild refuses a non-hero. The cast names the child the library id is written on.
        // The library takes a hero, never an empty slot.
        Hero hero = (Hero)child!;
        // The original looks for the library id among the unit ids. The port looks among the library ids, so no two
        // heroes of a library share one (deviations.md section 339).
        if (hero.LibraryId is not { Value: > 0 } || FindLibraryId(hero.LibraryId) is not null)
        {
            hero.LibraryId = CreateUniqueLibraryId();
        }

        hero.ThrowIfDisposed();
        _ = AppendChild(hero);
        return Heroes.Count - 1;
    }

    // Hero.PAS:2580
    public LibraryId CreateUniqueLibraryId()
    {
        do
        {
            _nextLibraryId += 1;
            if (_nextLibraryId > LibraryId.MaxValue)
            {
                // 0 is no id (deviations.md section 339).
                _nextLibraryId = 1;
            }
        }
        while (Heroes.FindIndex(_nextLibraryId, match: static (sought, hero) => hero.LibraryId?.Value == sought) >= 0);
        return new LibraryId(_nextLibraryId);
    }

    // Hero.PAS:2602
    public Hero CreateHero()
    {
        Hero hero = new(null) { Holder = CreationHolder() };
        hero.SetHeroResourceIndex(0);
        hero.LibraryId = CreateUniqueLibraryId();
        hero.LibraryName = LibraryName;
        hero.SetOwner(this);
        hero.EndCreationHold();
        return hero;
    }

    // Hero.PAS:2614
    public string GetName()
    {
        string result = LibraryName;
        return IsEmpty(result) ? AbilityRules.TranslateResourceString(Engine, text: GameText.SystemText) : result;
    }

    // Hero.PAS:2620
    public Hero? FindLibraryId(LibraryId? id) => Heroes.FindLast(hero => id == hero.LibraryId);

    // Hero.PAS:2633
    public void LoadFromFile(string fileName, ICollection<DroppedObject>? dropped = null) => Engine.ReadFromFile(fileName, engineObject: this, progress: null, profile: GameProfile.HeroList, dropped: dropped);

    // Hero.PAS:2636
    public void SaveToFile(string fileName) => Engine.WriteToFile(fileName, engineObject: this, progress: null, profile: GameProfile.HeroList);

    Hero IReadOnlyList<Hero>.this[int index] => Heroes[index];
}
