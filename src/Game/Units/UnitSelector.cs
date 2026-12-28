// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.Units;

public class UnitSelector : IDisposable
{
    // Ability.PAS:575
    public UnitSelector(EngineObject creator)
    {
        Creator = creator;
        Units = new UnitUserList(null) { Holder = Creator.CreationHolder() };
        IsCanceled = false;
    }

    // The node that created this selector. It and the nodes it creates reach the engine through it.
    public EngineObject Creator { get; }

    public PlayerId? Player { get; private set; } = PlayerId.Independent;
    public string Caption { get; set; } = "";
    public UnitUserList Units { get; }
    public int Selection { get; private set; }
    public bool IsCanceled { get; }
    public int Selectable { get; private set; }

    /// <summary>The unit whose ability asks for a target. It can leave the game while the player chooses.</summary>
    public Troop? SourceUnit { get; private set; }

    private event EventHandler? Selected;
    private event EventHandler? Canceled;

    public bool IsDisposed { get; private set; }

    // Ability.PAS:583
    // The activation that carries the selector disposes it. That gives back the holds of Units on its troops.
    public void Dispose()
    {
        Units.Dispose();
        IsDisposed = true;
    }

    // Ability.PAS:605
    public virtual void SetSelection(int selection) => Selection = selection & Selectable;

    // Ability.PAS:656
    public virtual bool CanSelectUnit(Troop troop) => true;

    // Ability.PAS:662
    public virtual void Setup(Troop? source, UnitCollection units)
    {
        if (source is not null)
        {
            SourceUnit = source;
            Player = source.Player;
        }

        Units.Clear();
        _ = Units.AddUnits(units);
        Units.SortUnits();
        // { Original accumulates FSelectable rather than clearing it on a new setup. }
        for (int i = Units.GetCount() - 1; i >= 0; i--)
        {
            // { The original hard-casts to TUnit, which a hero passes through to the virtual calls. }
            if (CanSelectUnit(Units.GetUnit(i)))
            {
                Selectable = (Selectable | (1 << i)).TruncateToByte();
            }
        }
    }

    // Ability.PAS:623
    public virtual Verdict CanSelect()
        => Selection == 0
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(Creator.GetEngine(), text: GameText.NoUnitSelectedText))
            : Verdict.Allow;

    // Ability.PAS:651
    public virtual void OnCancel() => Canceled?.Invoke(this, e: EventArgs.Empty);

    // Ability.PAS:633
    public virtual bool Select()
    {
        Selected?.Invoke(this, e: EventArgs.Empty);
        return true;
    }
}
